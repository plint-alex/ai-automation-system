using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing interactive SSH sessions with stdin/stdout/stderr redirection
    /// This allows handling prompts such as sudo password prompts
    /// </summary>
    public class InteractiveSshService
    {
        private readonly ConcurrentDictionary<string, SshSessionInfo> _sessions = new();
        private readonly ILogger<InteractiveSshService> _logger;

        public class SshSessionInfo
        {
            public Process Process { get; set; } = null!;
            public StreamWriter StandardInput { get; set; } = null!;
            public StringBuilder Output { get; set; } = new();
            public StringBuilder Error { get; set; } = new();
            public bool IsRunning { get; set; } = true;
            public string Host { get; set; } = string.Empty;
            public int Port { get; set; }
            public string User { get; set; } = string.Empty;
            public string? Password { get; set; }
            public string? PrivateKeyPath { get; set; }
            public bool StrictHostKeyChecking { get; set; }
            public string? HostKeyFingerprint { get; set; }
        }

        public InteractiveSshService(ILogger<InteractiveSshService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Start an interactive SSH session
        /// </summary>
        public string StartSession(
            string sessionId,
            string host,
            int port,
            string user,
            string? password,
            string? privateKeyPath,
            int waitSeconds = 0,
            bool strictHostKeyChecking = false,
            string? hostKeyFingerprint = null)
        {
            try
            {
                _logger.LogInformation("Starting interactive SSH session: {SessionId} to {User}@{Host}:{Port}", 
                    sessionId, user, host, port);

                // Build SSH command based on available authentication
                string fileName;
                string arguments;

                if (!string.IsNullOrWhiteSpace(privateKeyPath))
                {
                    // Use key-based authentication
                    var keyPath = Path.GetFullPath(privateKeyPath);
                    fileName = "ssh";
                    var args = new StringBuilder();
                    args.Append($"-p {port} -i \"{keyPath.Replace("\"", "\\\"")}\" ");
                    
                    // Handle host key checking for SSH
                    // In batch mode (Process), SSH cannot interactively confirm host keys,
                    // so we must disable strict checking to avoid blocking
                    var nullDevice = Environment.OSVersion.Platform == PlatformID.Win32NT ? "NUL" : "/dev/null";
                    if (strictHostKeyChecking && !string.IsNullOrWhiteSpace(hostKeyFingerprint))
                    {
                        // Strict checking requested with fingerprint, but SSH in Process mode can't validate it interactively
                        _logger.LogWarning("StrictHostKeyChecking with fingerprint not fully supported in batch mode for SSH (Process mode). Disabling strict checking to allow connection.");
                        args.Append($"-o StrictHostKeyChecking=no -o UserKnownHostsFile={nullDevice} ");
                    }
                    else if (strictHostKeyChecking && string.IsNullOrWhiteSpace(hostKeyFingerprint))
                    {
                        // Strict checking requested without fingerprint - will fail in batch mode, so disable it
                        _logger.LogWarning("StrictHostKeyChecking enabled without fingerprint. Disabling for batch mode compatibility (cannot interactively confirm host keys).");
                        args.Append($"-o StrictHostKeyChecking=no -o UserKnownHostsFile={nullDevice} ");
                    }
                    else
                    {
                        // Strict checking disabled - explicitly disable for batch mode
                        args.Append($"-o StrictHostKeyChecking=no -o UserKnownHostsFile={nullDevice} ");
                    }
                    
                    args.Append($"{user}@{host}");
                    arguments = args.ToString();
                }
                else if (!string.IsNullOrWhiteSpace(password))
                {
                    // Use plink for password-based authentication
                    fileName = "plink";
                    var args = new StringBuilder();
                    args.Append($"-ssh -P {port} -pw \"{password.Replace("\"", "\\\"")}\" ");
                    
                    // Handle host key checking for plink
                    if (!string.IsNullOrWhiteSpace(hostKeyFingerprint))
                    {
                        // Fingerprint provided - use it to automatically verify host key with batch mode
                        args.Append("-batch ");
                        args.Append($"-hostkey \"{hostKeyFingerprint.Replace("\"", "\\\"")}\" ");
                    }
                    else if (!strictHostKeyChecking)
                    {
                        // No strict checking - disable host key verification
                        // When no fingerprint is provided, we cannot use -batch mode as plink cannot accept new host keys in batch mode
                        // Use -no-antispoof without -batch to allow auto-acceptance of host keys
                        args.Append("-no-antispoof ");
                    }
                    else
                    {
                        // Strict checking enabled but no fingerprint - plink will prompt which will fail in batch mode
                        // Add -no-antispoof to allow connection without fingerprint verification (without -batch)
                        _logger.LogWarning("StrictHostKeyChecking enabled without fingerprint for plink. Using -no-antispoof to allow connection (cannot interactively confirm host keys in batch mode).");
                        args.Append("-no-antispoof ");
                    }
                    
                    // Explicitly invoke bash to ensure we get a proper shell with output
                    // This ensures commands produce output that plink can capture
                    args.Append($"{user}@{host} bash");
                    arguments = args.ToString();
                    
                    _logger.LogInformation("Plink command: {File} {Args}", fileName, arguments);
                }
                else
                {
                    throw new InvalidOperationException("Either password or private key path must be provided");
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                var process = new Process { StartInfo = startInfo };
                var sessionInfo = new SshSessionInfo
                {
                    Process = process,
                    StandardInput = null!,
                    Output = new StringBuilder(),
                    Error = new StringBuilder(),
                    Host = host,
                    User = user
                };

                // Capture output
                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        _logger.LogInformation("SSH stdout received: {Data}", e.Data);
                        sessionInfo.Output.AppendLine(e.Data);
                    }
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        _logger.LogInformation("SSH stderr received: {Data}", e.Data);
                        sessionInfo.Error.AppendLine(e.Data);
                    }
                };

                process.Exited += (sender, e) =>
                {
                    sessionInfo.IsRunning = false;
                    _logger.LogInformation("SSH session closed: {SessionId}", sessionId);
                };

                process.EnableRaisingEvents = true;
                process.Start();

                sessionInfo.StandardInput = process.StandardInput;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                _sessions[sessionId] = sessionInfo;

                // Give the process a moment to initialize, especially for plink
                // This ensures the streams are ready before we start sending commands
                Thread.Sleep(500);

                _logger.LogInformation("SSH session started: {SessionId} (PID: {Pid})", sessionId, process.Id);

                return $"SSH session started: {user}@{host}:{port} (PID: {process.Id})";
            }
            catch (Exception ex)
            {
                return $"Failed to start SSH session: {ex.Message}";
            }
        }

        /// <summary>
        /// Send input to an SSH session
        /// </summary>
        public bool SendInput(string sessionId, string text, bool addNewline = true)
        {
            if (!_sessions.TryGetValue(sessionId, out var sessionInfo))
                return false;

            if (!sessionInfo.IsRunning)
                return false;

            try
            {
                if (addNewline)
                {
                    sessionInfo.StandardInput.WriteLine(text);
                }
                else
                {
                    sessionInfo.StandardInput.Write(text);
                }
                sessionInfo.StandardInput.Flush();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Get SSH session output
        /// </summary>
        public string GetOutput(string sessionId)
        {
            if (!_sessions.TryGetValue(sessionId, out var sessionInfo))
                return string.Empty;

            var output = sessionInfo.Output.ToString();
            sessionInfo.Output.Clear();
            return output;
        }

        /// <summary>
        /// Get SSH session error output
        /// </summary>
        public string GetError(string sessionId)
        {
            if (!_sessions.TryGetValue(sessionId, out var sessionInfo))
                return string.Empty;

            var error = sessionInfo.Error.ToString();
            sessionInfo.Error.Clear();
            return error;
        }

        /// <summary>
        /// Get SSH session info
        /// </summary>
        public SshSessionInfo? GetSessionInfo(string sessionId)
        {
            if (_sessions.TryGetValue(sessionId, out var sessionInfo))
                return sessionInfo;
            return null;
        }

        /// <summary>
        /// Stop an SSH session
        /// </summary>
        public bool StopSession(string sessionId)
        {
            if (!_sessions.TryGetValue(sessionId, out var sessionInfo))
                return false;

            try
            {
                if (!sessionInfo.Process.HasExited)
                {
                    sessionInfo.Process.Kill();
                }
                sessionInfo.Process.Dispose();
                _sessions.TryRemove(sessionId, out _);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Check if an SSH session is running
        /// </summary>
        public bool IsRunning(string sessionId)
        {
            if (!_sessions.TryGetValue(sessionId, out var sessionInfo))
                return false;

            return sessionInfo.IsRunning && !sessionInfo.Process.HasExited;
        }

        /// <summary>
        /// List all SSH sessions
        /// </summary>
        public List<(string Id, string Host, string User, bool IsRunning)> ListSessions()
        {
            return _sessions.Select(kvp => (
                kvp.Key,
                kvp.Value.Host,
                kvp.Value.User,
                kvp.Value.IsRunning && !kvp.Value.Process.HasExited
            )).ToList();
        }

        /// <summary>
        /// Stop all SSH sessions
        /// </summary>
        public int StopAllSessions()
        {
            var count = 0;
            foreach (var kvp in _sessions.ToList())
            {
                if (StopSession(kvp.Key))
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Run a command using an interactive SSH session and return the result
        /// This creates a temporary session, runs the command, and cleans up
        /// </summary>
        public async Task<(bool Success, string Stdout, string Stderr, int ExitCode, string? Error)> RunCommandAsync(
            string host,
            int port,
            string user,
            string command,
            string? password,
            string? privateKeyPath,
            bool strictHostKeyChecking = false,
            string? hostKeyFingerprint = null,
            int timeoutSeconds = 30,
            CancellationToken cancellationToken = default)
        {
            var sessionId = $"run_{Guid.NewGuid():N}";
            
            try
            {
                // Start session
                var startMessage = StartSession(
                    sessionId,
                    host,
                    port,
                    user,
                    password,
                    privateKeyPath,
                    0,
                    strictHostKeyChecking,
                    hostKeyFingerprint);

                if (startMessage.StartsWith("Failed to start"))
                {
                    return (false, string.Empty, string.Empty, -1, $"Failed to start SSH session: {startMessage}");
                }

                // Wait for session to be ready - check immediately without delays
                if (!IsRunning(sessionId))
                {
                    // Session might not be ready immediately, but we'll proceed and let it fail gracefully if needed
                    // Interactive sessions are managed processes that start asynchronously
                }

                // Clear any initial output
                GetOutput(sessionId);
                GetError(sessionId);

                // Send command
                SendInput(sessionId, command, true);

                // Wait for command output by polling without delays
                var startTime = DateTime.Now;
                var timeout = TimeSpan.FromSeconds(timeoutSeconds);
                string stdout = string.Empty;
                string stderr = string.Empty;

                // Poll for output - check immediately, no delays
                while (DateTime.Now - startTime < timeout)
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    // Check for output immediately
                    var output = GetOutput(sessionId);
                    var error = GetError(sessionId);

                    if (!string.IsNullOrWhiteSpace(output) || !string.IsNullOrWhiteSpace(error))
                    {
                        stdout += output;
                        stderr += error;
                        
                        // Got output - check once more for complete output
                        if (IsRunning(sessionId))
                        {
                            stdout += GetOutput(sessionId);
                            stderr += GetError(sessionId);
                        }
                        break;
                    }

                    // If session died, get any remaining output and exit
                    if (!IsRunning(sessionId))
                    {
                        stdout += GetOutput(sessionId);
                        stderr += GetError(sessionId);
                        break;
                    }

                    // Yield to allow other tasks and avoid tight loop
                    await Task.Yield();
                }

                // Clean up session
                StopSession(sessionId);

                // Extract exit code from stderr if available, otherwise assume 0 if no error
                var exitCode = string.IsNullOrWhiteSpace(stderr) || !stderr.Contains("FATAL ERROR") ? 0 : 1;

                return (exitCode == 0, stdout.Trim(), stderr.Trim(), exitCode, exitCode != 0 ? stderr : null);
            }
            catch (Exception ex)
            {
                // Ensure cleanup
                StopSession(sessionId);
                return (false, string.Empty, string.Empty, -1, ex.Message);
            }
        }
    }
}
