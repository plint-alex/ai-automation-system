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
    /// Enhanced process service that combines real-time process management with output persistence
    /// This replaces both ProcessInputService and ProcessManagementService with a single, unified solution
    /// </summary>
    public class EnhancedProcessService
    {
        private readonly ConcurrentDictionary<string, ProcessInfo> _runningProcesses = new();
        private readonly ConcurrentDictionary<string, ProcessOutput> _completedProcesses = new();
        private readonly ILogger<EnhancedProcessService> _logger;
        private readonly IConfiguration _configuration;
        
        public class ProcessInfo
        {
            public Process Process { get; set; } = null!;
            public StreamWriter StandardInput { get; set; } = null!;
            public StringBuilder Output { get; set; } = new();
            public StringBuilder Error { get; set; } = new();
            public bool IsRunning { get; set; } = true;
            public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
            public DateTime? LastAccessedAt { get; set; }
            public string FileName { get; set; } = string.Empty;
            public string? Arguments { get; set; }
            public bool RunAsAdministrator { get; set; } = false;
        }

        public class ProcessOutput
        {
            public string Id { get; set; } = string.Empty;
            public string FileName { get; set; } = string.Empty;
            public string? Arguments { get; set; }
            public int ProcessId { get; set; }
            public bool IsRunning { get; set; } = false;
            public DateTime CreatedAt { get; set; }
            public DateTime? LastAccessedAt { get; set; }
            public DateTime CompletedAt { get; set; }
            public bool RunAsAdministrator { get; set; } = false;
            public string Output { get; set; } = string.Empty;
            public string Error { get; set; } = string.Empty;
        }

        public EnhancedProcessService(ILogger<EnhancedProcessService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
        }

        /// <summary>
        /// Start a console process with input/output redirection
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
                    Error = new StringBuilder(),
                    CreatedAt = DateTime.UtcNow,
                    FileName = fileName,
                    Arguments = arguments,
                    RunAsAdministrator = runAsAdministrator
                };

                // Capture output
                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        _logger.LogDebug("Process {ProcessId} stdout: {Data}", processId, e.Data);
                        processInfo.Output.AppendLine(e.Data);
                    }
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        _logger.LogDebug("Process {ProcessId} stderr: {Data}", processId, e.Data);
                        processInfo.Error.AppendLine(e.Data);
                    }
                };

                process.Exited += (sender, e) =>
                {
                    processInfo.IsRunning = false;
                    // Move completed process to completed processes store
                    MoveToCompletedProcesses(processId, processInfo);
                };

                process.EnableRaisingEvents = true;
                process.Start();

                processInfo.StandardInput = process.StandardInput;
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                _runningProcesses[processId] = processInfo;

                _logger.LogInformation("Started process: {ProcessId} - {FileName} {Arguments} (PID: {Pid})", 
                    processId, fileName, arguments, process.Id);

                return $"Process started: {fileName} {arguments} (PID: {process.Id})";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start process: {ProcessId}", processId);
                return $"Failed to start process: {ex.Message}";
            }
        }

        /// <summary>
        /// Send text input to a process's standard input
        /// </summary>
        public bool SendInput(string processId, string text, bool addNewline = true)
        {
            if (!_runningProcesses.TryGetValue(processId, out var processInfo))
            {
                _logger.LogWarning("Process not found or not running: {ProcessId}", processId);
                return false;
            }

            if (!processInfo.IsRunning)
            {
                _logger.LogWarning("Process is not running: {ProcessId}", processId);
                return false;
            }

            try
            {
                if (addNewline)
                {
                    processInfo.StandardInput.WriteLine(text);
                }
                else
                {
                    processInfo.StandardInput.Write(text);
                }
                processInfo.StandardInput.Flush();
                processInfo.LastAccessedAt = DateTime.UtcNow;
                
                _logger.LogDebug("Sent input to process: {ProcessId}", processId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send input to process: {ProcessId}", processId);
                return false;
            }
        }

        /// <summary>
        /// Get process output (works for both running and completed processes)
        /// </summary>
        public string GetOutput(string processId)
        {
            _logger.LogInformation("Getting output for process: {ProcessId}", processId);
            
            // Check running processes first
            if (_runningProcesses.TryGetValue(processId, out var runningProcess))
            {
                var rawOutput = runningProcess.Output.ToString();
                var rawError = runningProcess.Error.ToString();
                var output = CleanOutput(rawOutput);
                var error = CleanOutput(rawError);
                
                _logger.LogInformation("Process {ProcessId} output - Raw stdout length: {StdoutLength}, Raw stderr length: {StderrLength}, Clean stdout length: {CleanStdoutLength}, Clean stderr length: {CleanStderrLength}", 
                    processId, rawOutput.Length, rawError.Length, output.Length, error.Length);
                
                // Log the actual output content for debugging
                if (!string.IsNullOrEmpty(output))
                {
                    _logger.LogDebug("Process {ProcessId} stdout content: {StdoutContent}", processId, output);
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _logger.LogDebug("Process {ProcessId} stderr content: {StderrContent}", processId, error);
                }
                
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
                result.AppendLine($"=== STATUS: {(runningProcess.IsRunning ? "Running" : "Stopped")} ===");

                runningProcess.LastAccessedAt = DateTime.UtcNow;
                
                var finalResult = result.ToString();
                _logger.LogInformation("Process {ProcessId} final output length: {FinalLength}", processId, finalResult.Length);
                return finalResult;
            }

            // Check completed processes
            if (_completedProcesses.TryGetValue(processId, out var completedProcess))
            {
                _logger.LogInformation("Process {ProcessId} found in completed processes - Output length: {OutputLength}, Error length: {ErrorLength}", 
                    processId, completedProcess.Output.Length, completedProcess.Error.Length);
                
                // Log completed process output content
                if (!string.IsNullOrEmpty(completedProcess.Output))
                {
                    _logger.LogDebug("Completed process {ProcessId} stdout content: {StdoutContent}", processId, completedProcess.Output);
                }
                if (!string.IsNullOrEmpty(completedProcess.Error))
                {
                    _logger.LogDebug("Completed process {ProcessId} stderr content: {StderrContent}", processId, completedProcess.Error);
                }
                
                var result = new StringBuilder();
                if (!string.IsNullOrEmpty(completedProcess.Output))
                {
                    result.AppendLine("=== OUTPUT ===");
                    result.AppendLine(completedProcess.Output);
                }
                if (!string.IsNullOrEmpty(completedProcess.Error))
                {
                    result.AppendLine("=== ERROR ===");
                    result.AppendLine(completedProcess.Error);
                }
                result.AppendLine($"=== STATUS: Completed at {completedProcess.CompletedAt:yyyy-MM-dd HH:mm:ss} ===");

                completedProcess.LastAccessedAt = DateTime.UtcNow;
                
                var finalResult = result.ToString();
                _logger.LogInformation("Completed process {ProcessId} final output length: {FinalLength}", processId, finalResult.Length);
                return finalResult;
            }

            _logger.LogWarning("Process {ProcessId} not found in running or completed processes", processId);
            return "Process not found";
        }

        /// <summary>
        /// Get process output with optional timeout waiting for completion
        /// </summary>
        public async Task<string> GetOutputWithTimeoutAsync(string processId, int timeoutSeconds = 0)
        {
            // If timeout is 0, return current output immediately
            if (timeoutSeconds <= 0)
            {
                return GetOutput(processId);
            }

            // Check if process exists
            if (!_runningProcesses.TryGetValue(processId, out var processInfo))
            {
                // Check completed processes
                if (_completedProcesses.TryGetValue(processId, out var completedProcess))
                {
                    var result = new StringBuilder();
                    if (!string.IsNullOrEmpty(completedProcess.Output))
                    {
                        result.AppendLine("=== OUTPUT ===");
                        result.AppendLine(completedProcess.Output);
                    }
                    if (!string.IsNullOrEmpty(completedProcess.Error))
                    {
                        result.AppendLine("=== ERROR ===");
                        result.AppendLine(completedProcess.Error);
                    }
                    result.AppendLine($"=== STATUS: Completed at {completedProcess.CompletedAt:yyyy-MM-dd HH:mm:ss} ===");
                    return result.ToString();
                }
                return "Process not found";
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
        /// Check if process is running
        /// </summary>
        public bool IsRunning(string processId)
        {
            return _runningProcesses.TryGetValue(processId, out var processInfo) && processInfo.IsRunning;
        }

        /// <summary>
        /// Stop a process
        /// </summary>
        public bool StopProcess(string processId, bool force = false)
        {
            if (!_runningProcesses.TryGetValue(processId, out var processInfo))
            {
                _logger.LogWarning("Process not found: {ProcessId}", processId);
                return false;
            }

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

                // Move to completed processes
                MoveToCompletedProcesses(processId, processInfo);
                _runningProcesses.TryRemove(processId, out _);

                _logger.LogInformation("Stopped process: {ProcessId}", processId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to stop process: {ProcessId}", processId);
                return false;
            }
        }

        /// <summary>
        /// List all processes (both running and completed)
        /// </summary>
        public List<ProcessSummary> ListProcesses()
        {
            var result = new List<ProcessSummary>();

            // Add running processes
            foreach (var kvp in _runningProcesses)
            {
                result.Add(new ProcessSummary
                {
                    ProcessId = kvp.Key,
                    Pid = kvp.Value.Process.Id,
                    IsRunning = kvp.Value.IsRunning,
                    FileName = kvp.Value.FileName,
                    Arguments = kvp.Value.Arguments,
                    CreatedAt = kvp.Value.CreatedAt,
                    LastAccessedAt = kvp.Value.LastAccessedAt
                });
            }

            // Add completed processes
            foreach (var kvp in _completedProcesses)
            {
                result.Add(new ProcessSummary
                {
                    ProcessId = kvp.Key,
                    Pid = kvp.Value.ProcessId,
                    IsRunning = false,
                    FileName = kvp.Value.FileName,
                    Arguments = kvp.Value.Arguments,
                    CreatedAt = kvp.Value.CreatedAt,
                    LastAccessedAt = kvp.Value.LastAccessedAt,
                    CompletedAt = kvp.Value.CompletedAt
                });
            }

            return result.OrderByDescending(p => p.CreatedAt).ToList();
        }

        /// <summary>
        /// Stop all running processes
        /// </summary>
        public int StopAllProcesses()
        {
            var processIds = _runningProcesses.Keys.ToList();
            var stoppedCount = 0;
            
            foreach (var processId in processIds)
            {
                try
                {
                    if (StopProcess(processId, force: true))
                    {
                        stoppedCount++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to stop process: {ProcessId}", processId);
                }
            }
            
            return stoppedCount;
        }

        /// <summary>
        /// Get process details (for advanced queries)
        /// </summary>
        public ProcessDetails? GetProcessDetails(string processId)
        {
            if (_runningProcesses.TryGetValue(processId, out var runningProcess))
            {
                return new ProcessDetails
                {
                    ProcessId = processId,
                    Pid = runningProcess.Process.Id,
                    IsRunning = runningProcess.IsRunning,
                    FileName = runningProcess.FileName,
                    Arguments = runningProcess.Arguments,
                    CreatedAt = runningProcess.CreatedAt,
                    LastAccessedAt = runningProcess.LastAccessedAt,
                    RunAsAdministrator = runningProcess.RunAsAdministrator
                };
            }

            if (_completedProcesses.TryGetValue(processId, out var completedProcess))
            {
                return new ProcessDetails
                {
                    ProcessId = processId,
                    Pid = completedProcess.ProcessId,
                    IsRunning = false,
                    FileName = completedProcess.FileName,
                    Arguments = completedProcess.Arguments,
                    CreatedAt = completedProcess.CreatedAt,
                    LastAccessedAt = completedProcess.LastAccessedAt,
                    CompletedAt = completedProcess.CompletedAt,
                    RunAsAdministrator = completedProcess.RunAsAdministrator
                };
            }

            return null;
        }

        /// <summary>
        /// Move completed process to completed processes store
        /// </summary>
        private void MoveToCompletedProcesses(string processId, ProcessInfo processInfo)
        {
            var completedProcess = new ProcessOutput
            {
                Id = processId,
                ProcessId = processInfo.Process.Id,
                FileName = processInfo.FileName,
                Arguments = processInfo.Arguments,
                IsRunning = false,
                CreatedAt = processInfo.CreatedAt,
                LastAccessedAt = processInfo.LastAccessedAt,
                CompletedAt = DateTime.UtcNow,
                RunAsAdministrator = processInfo.RunAsAdministrator,
                Output = CleanOutput(processInfo.Output.ToString()),
                Error = CleanOutput(processInfo.Error.ToString())
            };

            _completedProcesses[processId] = completedProcess;
            _logger.LogDebug("Moved completed process to completed store: {ProcessId}", processId);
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
    }

    /// <summary>
    /// Process summary for API responses
    /// </summary>
    public class ProcessSummary
    {
        public string ProcessId { get; set; } = string.Empty;
        public int Pid { get; set; }
        public bool IsRunning { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string? Arguments { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastAccessedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }

    /// <summary>
    /// Detailed process information
    /// </summary>
    public class ProcessDetails
    {
        public string ProcessId { get; set; } = string.Empty;
        public int Pid { get; set; }
        public bool IsRunning { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string? Arguments { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastAccessedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool RunAsAdministrator { get; set; }
    }
}
