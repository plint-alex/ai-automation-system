using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;
using Renci.SshNet;
using Renci.SshNet.Common;
using System.Security.Cryptography;

namespace AutomationAPI.Services
{
    public class SshService : IDisposable
    {
        private readonly ILogger<SshService> _logger;
        private readonly ConcurrentDictionary<string, PooledSshConnection> _connectionPool = new();
        private readonly System.Threading.Timer _cleanupTimer;
        private const int IdleTimeoutMinutes = 5;
        private const int CleanupIntervalSeconds = 60;

        internal class PooledSshConnection
        {
            public SshClient Client { get; set; } = null!;
            public DateTime LastUsed { get; set; }
            public SemaphoreSlim Lock { get; set; } = new SemaphoreSlim(1, 1);
            public string PoolKey { get; set; } = string.Empty;
            public bool IsValid { get; set; } = true;
        }

        public SshService(ILogger<SshService> logger)
        {
            _logger = logger;
            _cleanupTimer = new System.Threading.Timer(CleanupIdleConnections, null, TimeSpan.FromSeconds(CleanupIntervalSeconds), TimeSpan.FromSeconds(CleanupIntervalSeconds));
        }

        public void Dispose()
        {
            _cleanupTimer?.Dispose();
            foreach (var kvp in _connectionPool)
            {
                try
                {
                    if (kvp.Value.Client.IsConnected)
                    {
                        kvp.Value.Client.Disconnect();
                    }
                    kvp.Value.Client.Dispose();
                    kvp.Value.Lock.Dispose();
                }
                catch { }
            }
            _connectionPool.Clear();
        }

        public async Task<SshFingerprintResponse> GetFingerprintAsync(SshFingerprintRequest r)
        {
            return await Task.Run(() =>
            {
                // Attempt to fetch server host key using SSH.NET by initiating a connection handshake only
                using var client = new SshClient(new Renci.SshNet.ConnectionInfo(r.Host, r.Port, "fingerprint", new AuthenticationMethod[] { new NoneAuthenticationMethod("fingerprint") }));
                try
                {
                    string? sha256 = null;
                    string? md5 = null;
                    string? algo = null;
                    client.HostKeyReceived += (s, e) =>
                    {
                        sha256 = ComputeSha256Fingerprint(e.HostKey);
                        md5 = BitConverter.ToString(MD5.HashData(e.HostKey)).Replace('-', ':').ToLowerInvariant();
                        algo = e.HostKeyName;
                        // We don't actually want to trust/continue; cancel to avoid auth
                        e.CanTrust = true;
                    };

                    try { client.Connect(); } catch { /* expected to fail auth after host key received */ }
                    try { if (client.IsConnected) client.Disconnect(); } catch { }

                    if (!string.IsNullOrEmpty(sha256))
                    {
                        return new SshFingerprintResponse { Success = true, Sha256 = sha256, Md5 = md5, Algorithm = algo };
                    }
                    return new SshFingerprintResponse { Success = false, Error = "Failed to obtain host key" };
                }
                catch (Exception ex)
                {
                    return new SshFingerprintResponse { Success = false, Error = ex.Message };
                }
            });
        }

        /// <summary>
        /// Get a pooled SSH connection for direct reuse (for chunked transfers)
        /// Returns a wrapper that must be disposed after use
        /// </summary>
        public async Task<SshConnectionWrapper?> GetConnectionAsync(SshRunRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                var pooledConn = await GetOrCreateConnectionAsync(request, cancellationToken);
                if (pooledConn == null || !pooledConn.Client.IsConnected)
                {
                    return null;
                }
                return new SshConnectionWrapper(pooledConn, this);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get SSH connection");
                return null;
            }
        }

        internal void ReturnConnectionWrapper(SshConnectionWrapper wrapper)
        {
            if (wrapper.PooledConnection != null)
            {
                ReturnConnectionToPool(wrapper.PooledConnection.PoolKey, wrapper.PooledConnection);
            }
        }

        internal void InvalidateConnection(SshConnectionWrapper wrapper)
        {
            if (wrapper.PooledConnection != null)
            {
                wrapper.PooledConnection.IsValid = false;
                RemoveConnectionFromPool(wrapper.PooledConnection.PoolKey, wrapper.PooledConnection);
            }
        }

        /// <summary>
        /// Wrapper for pooled SSH connection that allows direct command execution
        /// </summary>
        public class SshConnectionWrapper : IDisposable
        {
            internal PooledSshConnection? PooledConnection { get; private set; }
            private readonly SshService _sshService;

            internal SshConnectionWrapper(PooledSshConnection pooledConn, SshService sshService)
            {
                PooledConnection = pooledConn;
                _sshService = sshService;
            }

            public async Task<SshRunResponse> RunCommandAsync(string command, CancellationToken cancellationToken = default)
            {
                if (PooledConnection == null || !PooledConnection.Client.IsConnected || !PooledConnection.IsValid)
                {
                    return new SshRunResponse { Success = false, Error = "Connection is not available" };
                }

                try
                {
                    using var cmd = PooledConnection.Client.CreateCommand($"bash -lc '{EscapeSingleQuotes(command)}'");
                    var asyncResult = cmd.BeginExecute();
                    while (!asyncResult.IsCompleted)
                    {
                        if (cancellationToken.IsCancellationRequested) break;
                        await Task.Delay(50, cancellationToken);
                    }
                    cmd.EndExecute(asyncResult);
                    
                    PooledConnection.LastUsed = DateTime.Now;
                    
                    var stdout = cmd.Result ?? string.Empty;
                    var stderr = cmd.Error ?? string.Empty;
                    var exitStatus = cmd.ExitStatus;
                    var success = exitStatus == 0;
                    
                    // Log command execution details - always log for visibility
                    var commandPreview = command.Length > 200 ? command.Substring(0, 200) + "..." : command;
                    if (!success || !string.IsNullOrEmpty(stderr))
                    {
                        _sshService._logger.LogWarning("SSH command execution: ExitCode={ExitCode}, Command='{Command}', StdoutLength={StdoutLength}, StderrLength={StderrLength}", 
                            exitStatus, commandPreview, stdout.Length, stderr.Length);
                        if (!string.IsNullOrEmpty(stderr))
                        {
                            _sshService._logger.LogWarning("SSH stderr: {Stderr}", stderr);
                        }
                        if (!string.IsNullOrEmpty(stdout))
                        {
                            var stdoutPreview = stdout.Length > 500 ? stdout.Substring(0, 500) + "..." : stdout;
                            _sshService._logger.LogInformation("SSH stdout: {Stdout}", stdoutPreview);
                        }
                    }
                    else
                    {
                        // Log successful commands at Information level so user can see what's happening
                        _sshService._logger.LogInformation("SSH command executed: ExitCode={ExitCode}, Command='{Command}', StdoutLength={StdoutLength}", 
                            exitStatus, commandPreview, stdout.Length);
                        if (!string.IsNullOrEmpty(stdout) && stdout.Length <= 500)
                        {
                            _sshService._logger.LogDebug("SSH stdout: {Stdout}", stdout);
                        }
                    }
                    
                    return new SshRunResponse
                    {
                        Success = success,
                        ExitCode = exitStatus,
                        Stdout = stdout,
                        Stderr = stderr,
                        Error = success ? null : ($"SSH exited with code {exitStatus}")
                    };
                }
                catch (SshConnectionException ex)
                {
                    _sshService._logger.LogError(ex, "SSH connection exception during command execution: {Command}", command);
                    PooledConnection.IsValid = false;
                    _sshService.InvalidateConnection(this);
                    return new SshRunResponse { Success = false, Error = $"Connection failed: {ex.Message}" };
                }
                catch (Exception ex)
                {
                    _sshService._logger.LogError(ex, "Unexpected error during SSH command execution: {Command}", command);
                    PooledConnection.IsValid = false;
                    _sshService.InvalidateConnection(this);
                    return new SshRunResponse { Success = false, Error = $"Unexpected error: {ex.Message}" };
                }
            }

            public void Dispose()
            {
                _sshService.ReturnConnectionWrapper(this);
                PooledConnection = null;
            }
        }

        public async Task<SshRunResponse> RunAsync(SshRunRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                // Reduced logging - only log debug info at debug level
                _logger.LogDebug("SSH Service: UseManaged={UseManaged}, UsePlink={UsePlink}, HasPassword={HasPassword}, HasPrivateKey={HasPrivateKey}", 
                    request.UseManaged, request.UsePlink, !string.IsNullOrEmpty(request.Password), !string.IsNullOrEmpty(request.PrivateKeyPath));

                // Automatically use managed client when StrictHostKeyChecking is false and no fingerprint provided
                // This allows proper host key acceptance without plink's batch mode limitations
                if (request.UseManaged || (!request.StrictHostKeyChecking && string.IsNullOrWhiteSpace(request.HostKeyFingerprint) && request.UsePlink))
                {
                    if (!request.UseManaged && request.UsePlink)
                    {
                        _logger.LogInformation("Auto-switching to managed SSH client for non-strict host key checking without fingerprint");
                    }
                    _logger.LogInformation("Using managed SSH client (SSH.NET)");
                    return await RunManagedAsync(request, cancellationToken);
                }
                
                _logger.LogDebug("Using external SSH client");
                var (fileName, arguments) = BuildCommand(request);
                _logger.LogDebug("Built command: {File} {Args}", fileName, arguments);

                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = false };

                var stdout = new StringBuilder();
                var stderr = new StringBuilder();

                process.OutputDataReceived += (s, e) => { 
                    if (e.Data != null) 
                    {
                        _logger.LogDebug("SSH stdout: {Data}", e.Data);
                        stdout.AppendLine(e.Data); 
                    }
                };
                process.ErrorDataReceived += (s, e) => { 
                    if (e.Data != null) 
                    {
                        _logger.LogDebug("SSH stderr: {Data}", e.Data);
                        stderr.AppendLine(e.Data); 
                    }
                };

                _logger.LogInformation("Starting SSH process: {File} {Args}", fileName, arguments);

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                // Calculate timeout: use WaitSeconds if provided, otherwise default to 30 seconds
                var timeoutMs = request.WaitSeconds > 0 
                    ? request.WaitSeconds * 1000 
                    : 30000; // Default 30 seconds for SSH commands
                
                _logger.LogInformation("Waiting for SSH process to complete (timeout: {Timeout}ms)", timeoutMs);
                
                var completed = await Task.Run(() => process.WaitForExit(timeoutMs), cancellationToken);
                
                if (!completed)
                {
                    _logger.LogWarning("SSH process did not complete within timeout ({Timeout}ms). Killing process.", timeoutMs);
                    try
                    {
                        if (!process.HasExited)
                        {
                            process.Kill();
                            process.WaitForExit(5000); // Wait up to 5 seconds for kill to complete
                        }
                    }
                    catch (Exception killEx)
                    {
                        _logger.LogError(killEx, "Error killing SSH process");
                    }
                    
                    return new SshRunResponse
                    {
                        Success = false,
                        ExitCode = -1,
                        Stdout = stdout.ToString(),
                        Stderr = stderr.ToString(),
                        Error = $"SSH command timed out after {timeoutMs / 1000} seconds"
                    };
                }

                var exitCode = process.ExitCode;
                var stdoutResult = stdout.ToString();
                var stderrResult = stderr.ToString();
                
                _logger.LogDebug("SSH process completed. ExitCode: {ExitCode}", exitCode);
                _logger.LogDebug("SSH stdout: {Stdout}", stdoutResult);
                _logger.LogDebug("SSH stderr: {Stderr}", stderrResult);
                
                return new SshRunResponse
                {
                    Success = exitCode == 0,
                    ExitCode = exitCode,
                    Stdout = stdoutResult,
                    Stderr = stderrResult,
                    Error = exitCode == 0 ? null : ($"SSH exited with code {exitCode}")
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SSH execution failed with exception");
                return new SshRunResponse { Success = false, Error = ex.Message };
            }
        }

        private string GeneratePoolKey(SshRunRequest r)
        {
            // Generate a unique key based on connection parameters
            var connectionInfo = BuildConnectionInfo(r);
            var authHash = string.Empty;
            
            // Hash authentication methods for uniqueness
            if (!string.IsNullOrWhiteSpace(r.PrivateKeyPath))
            {
                var keyPath = Path.GetFullPath(r.PrivateKeyPath);
                var keyHash = BitConverter.ToString(SHA256.HashData(Encoding.UTF8.GetBytes(keyPath))).Replace("-", "").Substring(0, 8);
                authHash = $"key:{keyHash}";
            }
            else if (!string.IsNullOrWhiteSpace(r.Password))
            {
                var passHash = BitConverter.ToString(SHA256.HashData(Encoding.UTF8.GetBytes(r.Password))).Replace("-", "").Substring(0, 8);
                authHash = $"pass:{passHash}";
            }
            
            return $"{r.Host}:{r.Port}:{r.User}:{authHash}";
        }

        private async Task<PooledSshConnection?> GetOrCreateConnectionAsync(SshRunRequest r, CancellationToken cancellationToken)
        {
            var poolKey = GeneratePoolKey(r);
            var connectionInfo = BuildConnectionInfo(r);
            
            // Try to get existing connection
            if (_connectionPool.TryGetValue(poolKey, out var pooledConn))
            {
                await pooledConn.Lock.WaitAsync(cancellationToken);
                try
                {
                    // Check if connection is still valid
                    if (pooledConn.IsValid && pooledConn.Client.IsConnected)
                    {
                        pooledConn.LastUsed = DateTime.Now;
                        _logger.LogDebug("Reusing pooled SSH connection: {PoolKey}", poolKey);
                        return pooledConn;
                    }
                    else
                    {
                        // Connection is dead, remove it and create new one
                        _logger.LogDebug("Pooled connection invalid, removing: {PoolKey}", poolKey);
                        RemoveConnectionFromPool(poolKey, pooledConn);
                    }
                }
                finally
                {
                    pooledConn.Lock.Release();
                }
            }
            
            // Create new connection
            _logger.LogDebug("Creating new SSH connection: {PoolKey}", poolKey);
            var client = new SshClient(connectionInfo);
            
            try
            {
                // Host key handling
                if (!string.IsNullOrWhiteSpace(r.HostKeyFingerprint))
                {
                    var expected = NormalizeSha256Fingerprint(r.HostKeyFingerprint);
                    client.HostKeyReceived += (s, e) =>
                    {
                        var actual = ComputeSha256Fingerprint(e.HostKey);
                        e.CanTrust = string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
                        if (!e.CanTrust)
                        {
                            _logger.LogWarning("Host key fingerprint mismatch. Expected: {Expected}, Actual: {Actual}", expected, actual);
                        }
                    };
                }
                else
                {
                    if (r.StrictHostKeyChecking)
                    {
                        _logger.LogWarning("StrictHostKeyChecking is enabled but no host key fingerprint provided. Auto-accepting host key to allow connection. For better security, provide a hostKeyFingerprint.");
                    }
                    client.HostKeyReceived += (s, e) => { e.CanTrust = true; };
                }
                
                client.Connect();
                
                var newPooledConn = new PooledSshConnection
                {
                    Client = client,
                    PoolKey = poolKey,
                    LastUsed = DateTime.Now,
                    IsValid = true
                };
                
                _connectionPool.TryAdd(poolKey, newPooledConn);
                await newPooledConn.Lock.WaitAsync(cancellationToken);
                
                return newPooledConn;
            }
            catch
            {
                client?.Dispose();
                throw;
            }
        }

        private void ReturnConnectionToPool(string poolKey, PooledSshConnection pooledConn)
        {
            try
            {
                pooledConn.Lock.Release();
            }
            catch
            {
                // Lock may have been disposed or already released
            }
        }

        private void RemoveConnectionFromPool(string poolKey, PooledSshConnection pooledConn)
        {
            try
            {
                pooledConn.Lock.Wait();
                try
                {
                    if (pooledConn.Client.IsConnected)
                    {
                        pooledConn.Client.Disconnect();
                    }
                    pooledConn.Client.Dispose();
                    pooledConn.Lock.Dispose();
                    _connectionPool.TryRemove(poolKey, out _);
                }
                finally
                {
                    pooledConn.Lock.Release();
                }
            }
            catch { }
        }

        private void CleanupIdleConnections(object? state)
        {
            var now = DateTime.Now;
            var keysToRemove = new List<string>();
            
            foreach (var kvp in _connectionPool)
            {
                try
                {
                    if (kvp.Value.Lock.Wait(0))
                    {
                        try
                        {
                            var idleTime = now - kvp.Value.LastUsed;
                            if (idleTime.TotalMinutes >= IdleTimeoutMinutes || !kvp.Value.Client.IsConnected || !kvp.Value.IsValid)
                            {
                                keysToRemove.Add(kvp.Key);
                            }
                        }
                        finally
                        {
                            kvp.Value.Lock.Release();
                        }
                    }
                }
                catch { }
            }
            
            foreach (var key in keysToRemove)
            {
                if (_connectionPool.TryGetValue(key, out var conn))
                {
                    _logger.LogDebug("Removing idle/invalid connection from pool: {PoolKey}", key);
                    RemoveConnectionFromPool(key, conn);
                }
            }
        }

        private async Task<SshRunResponse> RunManagedAsync(SshRunRequest r, CancellationToken cancellationToken)
        {
            PooledSshConnection? pooledConn = null;
            
            try
            {
                pooledConn = await GetOrCreateConnectionAsync(r, cancellationToken);
                
                if (pooledConn == null || !pooledConn.Client.IsConnected)
                {
                    return new SshRunResponse { Success = false, Error = "Failed to establish SSH connection" };
                }
                
                using var cmd = pooledConn.Client.CreateCommand($"bash -lc '{EscapeSingleQuotes(r.Command)}'");
                var asyncResult = cmd.BeginExecute();
                while (!asyncResult.IsCompleted)
                {
                    if (cancellationToken.IsCancellationRequested) break;
                    await Task.Delay(50, cancellationToken);
                }
                cmd.EndExecute(asyncResult);
                var stdout = cmd.Result ?? string.Empty;
                var stderr = cmd.Error ?? string.Empty;
                var exitStatus = cmd.ExitStatus;
                var success = exitStatus == 0;
                
                pooledConn.LastUsed = DateTime.Now;
                
                // Log command execution details - always log for visibility
                var commandPreview = r.Command.Length > 200 ? r.Command.Substring(0, 200) + "..." : r.Command;
                if (!success || !string.IsNullOrEmpty(stderr))
                {
                    _logger.LogWarning("SSH command execution: ExitCode={ExitCode}, Command='{Command}', StdoutLength={StdoutLength}, StderrLength={StderrLength}", 
                        exitStatus, commandPreview, stdout.Length, stderr.Length);
                    if (!string.IsNullOrEmpty(stderr))
                    {
                        _logger.LogWarning("SSH stderr: {Stderr}", stderr);
                    }
                    if (!string.IsNullOrEmpty(stdout))
                    {
                        var stdoutPreview = stdout.Length > 500 ? stdout.Substring(0, 500) + "..." : stdout;
                        _logger.LogInformation("SSH stdout: {Stdout}", stdoutPreview);
                    }
                }
                else
                {
                    // Log successful commands at Information level so user can see what's happening
                    _logger.LogInformation("SSH command executed: ExitCode={ExitCode}, Command='{Command}', StdoutLength={StdoutLength}", 
                        exitStatus, commandPreview, stdout.Length);
                    if (!string.IsNullOrEmpty(stdout) && stdout.Length <= 500)
                    {
                        _logger.LogDebug("SSH stdout: {Stdout}", stdout);
                    }
                }
                
                return new SshRunResponse
                {
                    Success = success,
                    ExitCode = exitStatus,
                    Stdout = stdout,
                    Stderr = stderr,
                    Error = success ? null : ($"SSH exited with code {exitStatus}")
                };
            }
            catch (SshAuthenticationException ex)
            {
                if (pooledConn != null)
                {
                    pooledConn.IsValid = false;
                    RemoveConnectionFromPool(pooledConn.PoolKey, pooledConn);
                }
                _logger.LogError(ex, "SSH authentication failed: {Message}", ex.Message);
                return new SshRunResponse { Success = false, Error = $"Authentication failed: {ex.Message}" };
            }
            catch (SshConnectionException ex)
            {
                if (pooledConn != null)
                {
                    pooledConn.IsValid = false;
                    RemoveConnectionFromPool(pooledConn.PoolKey, pooledConn);
                }
                _logger.LogError(ex, "SSH connection failed: {Message}", ex.Message);
                return new SshRunResponse { Success = false, Error = $"Connection failed: {ex.Message}" };
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "SSH configuration error: {Message}", ex.Message);
                return new SshRunResponse { Success = false, Error = $"Configuration error: {ex.Message}" };
            }
            catch (System.Net.Sockets.SocketException ex)
            {
                if (pooledConn != null)
                {
                    pooledConn.IsValid = false;
                    RemoveConnectionFromPool(pooledConn.PoolKey, pooledConn);
                }
                var errorMsg = ex.ErrorCode == 10061 
                    ? $"Connection refused. The SSH server at {r.Host}:{r.Port} is not accepting connections. Please verify the server is running and the host/port are correct."
                    : $"Network error ({ex.ErrorCode}): {ex.Message}";
                _logger.LogError(ex, "SSH connection error: {Error}", errorMsg);
                return new SshRunResponse { Success = false, Error = errorMsg };
            }
            catch (Exception ex)
            {
                if (pooledConn != null)
                {
                    pooledConn.IsValid = false;
                    RemoveConnectionFromPool(pooledConn.PoolKey, pooledConn);
                }
                _logger.LogError(ex, "Unexpected SSH error occurred. Command: '{Command}'", r.Command);
                return new SshRunResponse { Success = false, Error = $"Unexpected error: {ex.Message}" };
            }
            finally
            {
                if (pooledConn != null)
                {
                    ReturnConnectionToPool(pooledConn.PoolKey, pooledConn);
                }
            }
        }

        private static Renci.SshNet.ConnectionInfo BuildConnectionInfo(SshRunRequest r)
        {
            var authMethods = new List<AuthenticationMethod>();
            
            // Add private key authentication if key path is provided
            if (!string.IsNullOrWhiteSpace(r.PrivateKeyPath))
            {
                try
                {
                    var keyFile = new PrivateKeyFile(r.PrivateKeyPath);
                    authMethods.Add(new PrivateKeyAuthenticationMethod(r.User, keyFile));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Failed to load private key from '{r.PrivateKeyPath}': {ex.Message}");
                }
            }
            
            // Add password authentication if password is provided
            if (!string.IsNullOrWhiteSpace(r.Password))
            {
                authMethods.Add(new PasswordAuthenticationMethod(r.User, r.Password));
            }
            
            // If no authentication methods are provided, throw an error instead of using NoneAuthenticationMethod
            if (authMethods.Count == 0)
            {
                throw new InvalidOperationException("No authentication method provided. Please specify either a private key path or password.");
            }
            
            var ci = new Renci.SshNet.ConnectionInfo(r.Host, r.Port, r.User, authMethods.ToArray());
            return ci;
        }

        private static string NormalizeSha256Fingerprint(string fp)
        {
            // Accept formats: "SHA256:xxxx", "ssh-ed25519 SHA256:xxxx", possibly whitespace around
            var trimmed = (fp ?? string.Empty).Trim();
            var idx = trimmed.IndexOf("SHA256:", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return "SHA256:" + trimmed.Substring(idx + "SHA256:".Length).Trim();
            }
            return trimmed.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase) ? trimmed : "SHA256:" + trimmed;
        }

        private static string ComputeSha256Fingerprint(byte[] hostKey)
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(hostKey);
            var b64 = Convert.ToBase64String(hash);
            return "SHA256:" + b64;
        }

        private static (string fileName, string arguments) BuildCommand(SshRunRequest r)
        {
            // Prefer OpenSSH when PrivateKeyPath provided or when UsePlink is false and no password given.
            if (!r.UsePlink && (string.IsNullOrWhiteSpace(r.Password) || !string.IsNullOrWhiteSpace(r.PrivateKeyPath)))
            {
                // OpenSSH ssh.exe; password auth isn't non-interactive without sshpass. Recommend key-based.
                var args = new StringBuilder();
                args.Append("-p ").Append(r.Port).Append(' ');
                if (!r.StrictHostKeyChecking)
                {
                    // Use NUL instead of /dev/null on Windows
                    var nullDevice = Environment.OSVersion.Platform == PlatformID.Win32NT ? "NUL" : "/dev/null";
                    args.Append("-o StrictHostKeyChecking=no -o UserKnownHostsFile=").Append(nullDevice).Append(' ');
                }
                if (!string.IsNullOrWhiteSpace(r.PrivateKeyPath))
                {
                    // Ensure proper path escaping for Windows
                    var keyPath = Path.GetFullPath(r.PrivateKeyPath);
                    args.Append("-i \"").Append(keyPath.Replace("\"", "\\\"")).Append("\" ");
                }
                args.Append(r.User).Append('@').Append(r.Host).Append(' ');
                args.Append("\"bash -lc '").Append(EscapeSingleQuotes(r.Command)).Append("'\"");
                return ("ssh", args.ToString());
            }
            else
            {
                // PuTTY plink supports -pw for password-based auth
                var args = new StringBuilder();
                args.Append("-ssh -P ").Append(r.Port).Append(' ');
                // non-interactive mode
                if (!r.StrictHostKeyChecking)
                {
                    if (!string.IsNullOrWhiteSpace(r.HostKeyFingerprint))
                    {
                        // Use provided fingerprint for host key pinning - batch mode is safe
                        args.Append("-batch -no-antispoof ");
                        args.Append("-hostkey \"").Append(r.HostKeyFingerprint.Replace("\"", "\\\"")).Append("\" ");
                    }
                    else
                    {
                        // When StrictHostKeyChecking is false but no fingerprint provided,
                        // plink in -batch mode cannot accept new host keys.
                        // We use -no-antispoof without -batch to allow auto-acceptance of host keys.
                        // Note: This may cause a brief prompt, but allows connections when strict checking is disabled.
                        args.Append("-no-antispoof ");
                    }
                }
                else
                {
                    // Strict host key checking enabled - use batch mode
                    args.Append("-batch ");
                }
                if (!string.IsNullOrWhiteSpace(r.PrivateKeyPath))
                {
                    // Ensure proper path escaping for Windows
                    var keyPath = Path.GetFullPath(r.PrivateKeyPath);
                    args.Append("-i \"").Append(keyPath.Replace("\"", "\\\"")).Append("\" ");
                }
                if (!string.IsNullOrWhiteSpace(r.Password))
                {
                    args.Append("-pw \"").Append(r.Password.Replace("\"", "\\\""))
                        .Append("\" ");
                }
                args.Append(r.User).Append('@').Append(r.Host).Append(' ');
                args.Append("\"bash -lc '").Append(EscapeSingleQuotes(r.Command)).Append("'\"");
                return ("plink", args.ToString());
            }
        }

        internal static string EscapeSingleQuotes(string input)
        {
            return (input ?? string.Empty).Replace("'", "'\\''");
        }
    }
}


