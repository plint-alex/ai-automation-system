using Microsoft.AspNetCore.Mvc;
using AutomationAPI.Services;
using AutomationAPI.Shared.Models;

namespace AutomationAPI.Controllers
{
    /// <summary>
    /// Simplified process controller that works directly with EnhancedProcessService
    /// This replaces the complex ProcessManagementController with a clean, reliable solution
    /// </summary>
    [ApiController]
    [Route("api/process")]
    public class ProcessController : ControllerBase
    {
        private readonly EnhancedProcessService _processService;
        private readonly ILogger<ProcessController> _logger;

        public ProcessController(EnhancedProcessService processService, ILogger<ProcessController> logger)
        {
            _processService = processService;
            _logger = logger;
        }

        /// <summary>
        /// Start a new process with stdin/stdout/stderr redirection
        /// </summary>
        [HttpPost("start")]
        public ActionResult<StartProcessResponse> StartProcess([FromForm] StartProcessRequest request)
        {
            try
            {
                var message = _processService.StartProcess(
                    request.ProcessId, 
                    request.FileName, 
                    request.Arguments ?? string.Empty,
                    request.RunAsAdministrator
                );
                
                // Check if the process actually started successfully
                var success = !message.StartsWith("Failed to start");
                
                return Ok(new StartProcessResponse 
                { 
                    Success = success, 
                    Message = message,
                    ProcessId = request.ProcessId,
                    Error = success ? null : message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting process: {ProcessId}", request.ProcessId);
                return Ok(new StartProcessResponse 
                { 
                    Success = false, 
                    Error = ex.Message 
                });
            }
        }

        /// <summary>
        /// Send input to a process's stdin
        /// </summary>
        [HttpPost("{processId}/input")]
        public async Task<ActionResult<object>> SendInput(string processId, [FromForm] ProcessInputRequest request)
        {
            try
            {
                var success = _processService.SendInput(processId, request.Text ?? string.Empty, request.AddNewline);

                if (!success)
                {
                    return Ok(new { success = false, error = "Process not found or not running" });
                }

                // If timeout is specified, wait and return output
                if (request.TimeoutSeconds > 0)
                {
                    await Task.Delay(request.TimeoutSeconds * 1000);
                    var output = await _processService.GetOutputWithTimeoutAsync(processId, 0); // Get current output
                    var isRunning = _processService.IsRunning(processId);
                    
                    return Ok(new { 
                        success = true, 
                        output = output,
                        isRunning = isRunning,
                        message = $"Input sent and waited {request.TimeoutSeconds} seconds"
                    });
                }

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending input to process: {ProcessId}", processId);
                return Ok(new { success = false, error = ex.Message });
            }
        }

        /// <summary>
        /// Get process output (works for both running and completed processes)
        /// </summary>
        [HttpGet("{processId}/output")]
        public async Task<ActionResult<ProcessOutputResponse>> GetOutput(string processId, [FromQuery] int timeoutSeconds = 0)
        {
            _logger.LogInformation("Getting output for process {ProcessId} with timeout {TimeoutSeconds} seconds", processId, timeoutSeconds);
            
            try
            {
                string output;
                if (timeoutSeconds > 0)
                {
                    _logger.LogInformation("Using timeout-based output retrieval for process {ProcessId}", processId);
                    output = await _processService.GetOutputWithTimeoutAsync(processId, timeoutSeconds);
                }
                else
                {
                    _logger.LogInformation("Using immediate output retrieval for process {ProcessId}", processId);
                    // For timeout=0, ensure we respond quickly by using a timeout on the operation
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    output = await Task.Run(() => _processService.GetOutput(processId), cts.Token);
                }
                
                var isRunning = _processService.IsRunning(processId);
                
                _logger.LogInformation("Process {ProcessId} output retrieved - Length: {OutputLength}, IsRunning: {IsRunning}", 
                    processId, output.Length, isRunning);
                
                // Log the actual output content for debugging (truncated for large outputs)
                var logOutput = output.Length > 1000 ? output.Substring(0, 1000) + "..." : output;
                _logger.LogDebug("Process {ProcessId} output content: {OutputContent}", processId, logOutput);

                return Ok(new ProcessOutputResponse 
                { 
                    Success = true, 
                    Output = output,
                    IsRunning = isRunning
                });
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Timeout getting output for process: {ProcessId}", processId);
                return Ok(new ProcessOutputResponse 
                { 
                    Success = false, 
                    Error = "Request timeout - process may be unresponsive" 
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting output for process: {ProcessId}", processId);
                return Ok(new ProcessOutputResponse 
                { 
                    Success = false, 
                    Error = ex.Message 
                });
            }
        }

        /// <summary>
        /// Stop a process
        /// </summary>
        [HttpPost("{processId}/stop")]
        public ActionResult<object> StopProcess(string processId, [FromForm] StopProcessRequest? request)
        {
            try
            {
                var force = request?.Force ?? false;
                var success = _processService.StopProcess(processId, force);

                if (!success)
                {
                    return Ok(new { success = false, error = "Process not found" });
                }

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error stopping process: {ProcessId}", processId);
                return Ok(new { success = false, error = ex.Message });
            }
        }

        /// <summary>
        /// List all processes (both running and completed)
        /// </summary>
        [HttpGet("list")]
        public ActionResult<ProcessListResponse> ListProcesses()
        {
            try
            {
                var processes = _processService.ListProcesses();
                var list = processes.Select(p => new ProcessSummaryDto
                {
                    ProcessId = p.ProcessId,
                    Pid = p.Pid,
                    IsRunning = p.IsRunning,
                    FileName = p.FileName,
                    Arguments = p.Arguments,
                    CreatedAt = p.CreatedAt,
                    LastAccessedAt = p.LastAccessedAt,
                    CompletedAt = p.CompletedAt
                }).ToList();

                return Ok(new ProcessListResponse 
                { 
                    Success = true, 
                    Processes = list,
                    Count = list.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing processes");
                return Ok(new ProcessListResponse 
                { 
                    Success = false, 
                    Error = ex.Message,
                    Processes = new List<ProcessSummaryDto>(),
                    Count = 0
                });
            }
        }

        /// <summary>
        /// Get detailed process information
        /// </summary>
        [HttpGet("{processId}/details")]
        public ActionResult<ProcessDetailsResponse> GetProcessDetails(string processId)
        {
            try
            {
                var details = _processService.GetProcessDetails(processId);
                if (details == null)
                {
                    return Ok(new ProcessDetailsResponse 
                    { 
                        Success = false, 
                        Error = "Process not found" 
                    });
                }

                return Ok(new ProcessDetailsResponse 
                { 
                    Success = true, 
                    Process = details
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting process details: {ProcessId}", processId);
                return Ok(new ProcessDetailsResponse 
                { 
                    Success = false, 
                    Error = ex.Message 
                });
            }
        }

        /// <summary>
        /// Start an interactive PowerShell session
        /// </summary>
        [HttpPost("start-powershell")]
        public ActionResult<StartProcessResponse> StartPowerShell([FromForm] StartPowerShellRequest request)
        {
            try
            {
                var processId = request.ProcessId ?? $"pwsh-{Guid.NewGuid():N}";
                var pwshPath = request.UseLegacy ? "powershell.exe" : "pwsh.exe";
                var arguments = "-NoLogo -NoProfile -NonInteractive";

                if (!string.IsNullOrEmpty(request.WorkingDirectory))
                {
                    arguments += $" -WorkingDirectory \"{request.WorkingDirectory}\"";
                }

                var message = _processService.StartProcess(processId, pwshPath, arguments, request.RunAsAdministrator);
                
                return Ok(new StartProcessResponse 
                { 
                    Success = true, 
                    Message = message,
                    ProcessId = processId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting PowerShell session");
                return Ok(new StartProcessResponse 
                { 
                    Success = false, 
                    Error = ex.Message 
                });
            }
        }

        /// <summary>
        /// Stop all running processes
        /// </summary>
        [HttpPost("stop-all")]
        public ActionResult<object> StopAllProcesses()
        {
            try
            {
                var stoppedCount = _processService.StopAllProcesses();
                return Ok(new { success = true, stoppedCount = stoppedCount });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error stopping all processes");
                return Ok(new { success = false, error = ex.Message });
            }
        }
    }

    // Request/Response Models
    public class StartProcessRequest
    {
        public string ProcessId { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string? Arguments { get; set; }
        public bool RunAsAdministrator { get; set; } = false;
    }

    public class StartProcessResponse
    {
        public bool Success { get; set; }
        public string? ProcessId { get; set; }
        public string? Message { get; set; }
        public string? Error { get; set; }
    }

    public class ProcessInputRequest
    {
        public string? Text { get; set; }
        public bool AddNewline { get; set; } = true;
        public int TimeoutSeconds { get; set; } = 0;
    }

    public class ProcessOutputResponse
    {
        public bool Success { get; set; }
        public string? Output { get; set; }
        public bool IsRunning { get; set; }
        public string? Error { get; set; }
    }

    public class StopProcessRequest
    {
        public bool Force { get; set; } = false;
    }

    public class ProcessSummaryDto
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

    public class ProcessListResponse
    {
        public bool Success { get; set; }
        public List<ProcessSummaryDto> Processes { get; set; } = new List<ProcessSummaryDto>();
        public int Count { get; set; }
        public string? Error { get; set; }
    }

    public class ProcessDetailsResponse
    {
        public bool Success { get; set; }
        public ProcessDetails? Process { get; set; }
        public string? Error { get; set; }
    }

    public class StartPowerShellRequest
    {
        public string? ProcessId { get; set; }
        public string? WorkingDirectory { get; set; }
        public bool UseLegacy { get; set; } = false;
        public bool RunAsAdministrator { get; set; } = false;
    }
}
