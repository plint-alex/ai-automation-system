using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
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
            public string User { get; set; } = string.Empty;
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
            int timeoutSeconds = 300)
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
                    arguments = $"-p {port} -i \"{keyPath.Replace("\"", "\\\"")}\" " +
                              $"-o StrictHostKeyChecking=no -o UserKnownHostsFile=NUL " +
                              $"{user}@{host}";
                }
                else if (!string.IsNullOrWhiteSpace(password))
                {
                    // Use plink for password-based authentication
                    fileName = "plink";
                    arguments = $"-ssh -P {port} -pw \"{password.Replace("\"", "\\\"")}\" " +
                              $"-batch -no-antispoof {user}@{host}";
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
                        _logger.LogDebug("SSH stdout: {Data}", e.Data);
                        sessionInfo.Output.AppendLine(e.Data);
                    }
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        _logger.LogDebug("SSH stderr: {Data}", e.Data);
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

                _logger.LogInformation("SSH session started: {SessionId}", sessionId);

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
    }
}
