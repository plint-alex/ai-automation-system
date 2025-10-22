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
                    client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(Math.Max(1, r.TimeoutSeconds));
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
                _logger.LogInformation("=== SSH SERVICE DEBUG ===");
                _logger.LogInformation("UseManaged: {UseManaged}", request.UseManaged);
                _logger.LogInformation("UsePlink: {UsePlink}", request.UsePlink);
                _logger.LogInformation("HasPassword: {HasPassword}", !string.IsNullOrEmpty(request.Password));
                _logger.LogInformation("HasPrivateKey: {HasPrivateKey}", !string.IsNullOrEmpty(request.PrivateKeyPath));
                _logger.LogInformation("=========================");

                if (request.UseManaged)
                {
                    _logger.LogInformation("Using managed SSH client (SSH.NET)");
                    return await RunManagedAsync(request, cancellationToken);
                }
                
                _logger.LogInformation("Using external SSH client");
                var (fileName, arguments) = BuildCommand(request);
                _logger.LogInformation("Built command: {File} {Args}", fileName, arguments);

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

                var timeoutMs = Math.Max(1, request.TimeoutSeconds) * 1000;
                _logger.LogInformation("Waiting for SSH process to complete (timeout: {Timeout}ms)", timeoutMs);
                
                var exited = await Task.Run(() => process.WaitForExit(timeoutMs), cancellationToken);
                if (!exited)
                {
                    _logger.LogWarning("SSH command timed out after {Timeout}ms", timeoutMs);
                    try { process.Kill(true); } catch { /* ignore */ }
                    return new SshRunResponse { Success = false, Error = "SSH command timed out", Stdout = stdout.ToString(), Stderr = stderr.ToString(), ExitCode = -1 };
                }

                var exitCode = process.ExitCode;
                var stdoutResult = stdout.ToString();
                var stderrResult = stderr.ToString();
                
                _logger.LogInformation("SSH process completed. ExitCode: {ExitCode}", exitCode);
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
                client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(Math.Max(1, r.TimeoutSeconds));

                // Host key pinning using SHA256 if provided
                if (!string.IsNullOrWhiteSpace(r.HostKeyFingerprint))
                {
                    var expected = NormalizeSha256Fingerprint(r.HostKeyFingerprint);
                    client.HostKeyReceived += (s, e) =>
                    {
                        var actual = ComputeSha256Fingerprint(e.HostKey);
                        e.CanTrust = string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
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
                // non-interactive mode; only specify -hostkey when a real fingerprint is provided
                if (!r.StrictHostKeyChecking)
                {
                    args.Append("-batch -no-antispoof ");
                    if (!string.IsNullOrWhiteSpace(r.HostKeyFingerprint))
                    {
                        args.Append("-hostkey \"").Append(r.HostKeyFingerprint.Replace("\"", "\\\"")).Append("\" ");
                    }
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


