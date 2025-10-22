using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System.Security;
using System.Security.Principal;

namespace AutomationAPI.Services
{
    /// <summary>
    /// Service for managing process input/output for console applications
    /// This is used when running external console applications that need stdin input
    /// </summary>
    public class ProcessInputService
    {
        private readonly ConcurrentDictionary<string, ProcessInfo> _processes = new();
        private readonly ILogger<ProcessInputService> _logger;
        private readonly IConfiguration _configuration;
        
        public class ProcessInfo
        {
            public Process Process { get; set; } = null!;
            public StreamWriter StandardInput { get; set; } = null!;
            public StringBuilder Output { get; set; } = new();
            public StringBuilder Error { get; set; } = new();
            public bool IsRunning { get; set; } = true;
        }

        public ProcessInputService(ILogger<ProcessInputService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
        }

        /// <summary>
        /// Start a console process with input/output redirection
        /// </summary>
        public string StartProcess(string processId, string fileName, string arguments = "")
        {
            return StartProcess(processId, fileName, arguments, false);
        }

        /// <summary>
        /// Start a console process with input/output redirection and optional elevation
        /// </summary>
        public string StartProcess(string processId, string fileName, string arguments = "", bool runAsAdministrator = false)
        {
            try
            {
                var processStartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                // Configure elevation if requested
                if (runAsAdministrator)
                {
                    var elevationConfig = _configuration.GetSection("ProcessElevation");
                    var username = elevationConfig["Username"];
                    var password = elevationConfig["Password"];
                    var domain = elevationConfig["Domain"];

                    if (!string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(password))
                    {
                        // Try credential-based elevation first
                        processStartInfo.UseShellExecute = false;
                        processStartInfo.UserName = username;
                        processStartInfo.Domain = domain ?? Environment.UserDomainName;
                        
                        var securePassword = new SecureString();
                        foreach (char c in password)
                        {
                            securePassword.AppendChar(c);
                        }
                        processStartInfo.Password = securePassword;
                        
                        _logger.LogDebug("Starting process as administrator with user: {Domain}\\{Username}", domain, username);
                    }
                    else
                    {
                        // Fallback to UAC elevation
                        processStartInfo.UseShellExecute = true;
                        processStartInfo.Verb = "runas";
                        _logger.LogDebug("Starting process with UAC elevation (runas)");
                    }
                }

                // Set environment variables for proper encoding
                processStartInfo.Environment["PYTHONIOENCODING"] = "utf-8";
                processStartInfo.Environment["LANG"] = "en_US.UTF-8";
                processStartInfo.Environment["LC_ALL"] = "en_US.UTF-8";

                var process = new Process { StartInfo = processStartInfo };
                var processInfo = new ProcessInfo
                {
                    Process = process,
                    StandardInput = null!,
                    Output = new StringBuilder(),
                    Error = new StringBuilder()
                };

                // Capture output
                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        processInfo.Output.AppendLine(e.Data);
                    }
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        processInfo.Error.AppendLine(e.Data);
                    }
                };

                process.Exited += (sender, e) =>
                {
                    processInfo.IsRunning = false;
                };

                process.EnableRaisingEvents = true;
                process.Start();

                processInfo.StandardInput = process.StandardInput;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                _processes[processId] = processInfo;

                return $"Process started: {fileName} {arguments} (PID: {process.Id})";
            }
            catch (Exception ex)
            {
                return $"Failed to start process: {ex.Message}";
            }
        }

        /// <summary>
        /// Send text input to a process's standard input
        /// </summary>
        public bool SendInput(string processId, string text)
        {
            if (!_processes.TryGetValue(processId, out var processInfo))
                return false;

            if (!processInfo.IsRunning)
                return false;

            try
            {
                processInfo.StandardInput.WriteLine(text);
                processInfo.StandardInput.Flush();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Send input without newline
        /// </summary>
        public bool SendInputNoNewline(string processId, string text)
        {
            if (!_processes.TryGetValue(processId, out var processInfo))
                return false;

            if (!processInfo.IsRunning)
                return false;

            try
            {
                processInfo.StandardInput.Write(text);
                processInfo.StandardInput.Flush();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Get process output
        /// </summary>
        public string GetOutput(string processId)
        {
            if (!_processes.TryGetValue(processId, out var processInfo))
                return "Process not found";

            var output = CleanOutput(processInfo.Output.ToString());
            var error = CleanOutput(processInfo.Error.ToString());
            
            var result = new StringBuilder();
            if (!string.IsNullOrEmpty(output))
            {
                result.AppendLine("=== OUTPUT ===");
                result.AppendLine(output);
            }
            if (!string.IsNullOrEmpty(error))
            {
                result.AppendLine("=== ERROR ===");
                result.AppendLine(error);
            }
            result.AppendLine($"=== STATUS: {(processInfo.IsRunning ? "Running" : "Stopped")} ===");

            return result.ToString();
        }

        /// <summary>
        /// Get process output with optional timeout waiting for completion
        /// </summary>
        public async Task<string> GetOutputWithTimeoutAsync(string processId, int timeoutSeconds = 0)
        {
            if (!_processes.TryGetValue(processId, out var processInfo))
                return "Process not found";

            // If timeout is 0, return current output immediately
            if (timeoutSeconds <= 0)
            {
                return GetOutput(processId);
            }

            // Wait for process completion with timeout
            var timeout = TimeSpan.FromSeconds(timeoutSeconds);
            var startTime = DateTime.UtcNow;
            
            while (processInfo.IsRunning && DateTime.UtcNow - startTime < timeout)
            {
                await Task.Delay(100); // Check every 100ms
            }

            return GetOutput(processId);
        }

        /// <summary>
        /// Clean output by removing ANSI escape sequences and fixing encoding issues
        /// </summary>
        private string CleanOutput(string output)
        {
            if (string.IsNullOrEmpty(output))
                return output;

            // Remove ANSI escape sequences (color codes, etc.)
            var cleaned = System.Text.RegularExpressions.Regex.Replace(
                output, 
                @"\x1B\[[0-9;]*[a-zA-Z]", 
                string.Empty
            );

            // Fix common encoding issues with Cyrillic characters
            cleaned = cleaned.Replace("????????", "Новактив");

            // Clean up extra whitespace and line endings
            cleaned = cleaned.Trim();

            return cleaned;
        }

        /// <summary>
        /// Stop a process
        /// </summary>
        public bool StopProcess(string processId, bool force = false)
        {
            if (!_processes.TryGetValue(processId, out var processInfo))
                return false;

            try
            {
                if (force)
                {
                    processInfo.Process.Kill();
                }
                else
                {
                    processInfo.StandardInput.Close();
                    if (!processInfo.Process.WaitForExit(5000))
                    {
                        processInfo.Process.Kill();
                    }
                }

                _processes.TryRemove(processId, out _);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Check if process is running
        /// </summary>
        public bool IsRunning(string processId)
        {
            return _processes.TryGetValue(processId, out var processInfo) && processInfo.IsRunning;
        }

        /// <summary>
        /// List all managed processes
        /// </summary>
        public List<(string Id, int Pid, bool IsRunning)> ListProcesses()
        {
            return _processes.Select(kvp => (
                kvp.Key,
                kvp.Value.Process.Id,
                kvp.Value.IsRunning
            )).ToList();
        }

        /// <summary>
        /// Stop all managed processes (cleanup on shutdown)
        /// </summary>
        /// <returns>Number of processes stopped</returns>
        public int StopAllProcesses()
        {
            var processIds = _processes.Keys.ToList();
            var stoppedCount = 0;
            
            foreach (var processId in processIds)
            {
                try
                {
                    if (_processes.TryGetValue(processId, out var processInfo))
                    {
                        var pid = processInfo.Process.Id;
                        StopProcess(processId, force: true);
                        _logger.LogDebug("Stopped process: {ProcessId} (PID: {Pid})", processId, pid);
                        stoppedCount++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, $"Failed to stop process: {processId}");
                }
            }
            
            return stoppedCount;
        }
    }
}

