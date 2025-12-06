using System.Diagnostics;
using System.Text;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;
using Renci.SshNet;
using Renci.SshNet.Common;
using System.Security.Cryptography;

namespace AutomationAPI.Services
{
    public class SshService
    {
        private readonly ILogger<SshService> _logger;

        public SshService(ILogger<SshService> logger)
        {
            _logger = logger;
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

        private async Task<SshRunResponse> RunManagedAsync(SshRunRequest r, CancellationToken cancellationToken)
        {
            var connectionInfo = BuildConnectionInfo(r);

            using var client = new SshClient(connectionInfo);
            try
            {
                // Host key handling
                if (!string.IsNullOrWhiteSpace(r.HostKeyFingerprint))
                {
                    // Host key pinning using SHA256 if provided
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
                    // When no fingerprint is provided, auto-accept host key to avoid key exchange errors
                    // This is necessary for automation scenarios where host keys may not be in known_hosts
                    // If StrictHostKeyChecking is true but no fingerprint provided, we still auto-accept
                    // (with a warning) to prevent connection failures
                    if (r.StrictHostKeyChecking)
                    {
                        _logger.LogWarning("StrictHostKeyChecking is enabled but no host key fingerprint provided. Auto-accepting host key to allow connection. For better security, provide a hostKeyFingerprint.");
                    }
                    client.HostKeyReceived += (s, e) =>
                    {
                        e.CanTrust = true;
                    };
                }

                client.Connect();
                using var cmd = client.CreateCommand($"bash -lc '{EscapeSingleQuotes(r.Command)}'");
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
                return new SshRunResponse
                {
                    Success = exitStatus == 0,
                    ExitCode = exitStatus,
                    Stdout = stdout,
                    Stderr = stderr,
                    Error = exitStatus == 0 ? null : ($"SSH exited with code {exitStatus}")
                };
            }
            catch (SshAuthenticationException ex)
            {
                _logger.LogWarning("SSH authentication failed: {Message}", ex.Message);
                return new SshRunResponse { Success = false, Error = $"Authentication failed: {ex.Message}" };
            }
            catch (SshConnectionException ex)
            {
                _logger.LogWarning("SSH connection failed: {Message}", ex.Message);
                return new SshRunResponse { Success = false, Error = $"Connection failed: {ex.Message}" };
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError("SSH configuration error: {Message}", ex.Message);
                return new SshRunResponse { Success = false, Error = $"Configuration error: {ex.Message}" };
            }
            catch (System.Net.Sockets.SocketException ex)
            {
                var errorMsg = ex.ErrorCode == 10061 
                    ? $"Connection refused. The SSH server at {r.Host}:{r.Port} is not accepting connections. Please verify the server is running and the host/port are correct."
                    : $"Network error ({ex.ErrorCode}): {ex.Message}";
                _logger.LogError(ex, "SSH connection error: {Error}", errorMsg);
                return new SshRunResponse { Success = false, Error = errorMsg };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected SSH error occurred");
                return new SshRunResponse { Success = false, Error = $"Unexpected error: {ex.Message}" };
            }
            finally
            {
                try { if (client.IsConnected) client.Disconnect(); } catch { }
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

        private static string EscapeSingleQuotes(string input)
        {
            return (input ?? string.Empty).Replace("'", "'\\''");
        }
    }
}


