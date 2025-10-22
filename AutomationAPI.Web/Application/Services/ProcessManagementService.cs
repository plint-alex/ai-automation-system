using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Domain.Entities;
using AutomationAPI.Shared.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AutomationAPI.Application.Services;

/// <summary>
/// Service for process management operations
/// </summary>
public class ProcessManagementService : IProcessManagementService
{
    private readonly IRepository<ProcessSession> _processRepository;
    private readonly IProcessInputService _processInputService;
    private readonly ILogger<ProcessManagementService> _logger;

    public ProcessManagementService(
        IRepository<ProcessSession> processRepository,
        IProcessInputService processInputService,
        ILogger<ProcessManagementService> logger)
    {
        _processRepository = processRepository;
        _processInputService = processInputService;
        _logger = logger;
    }

    public async Task<ProcessSession> StartProcessAsync(string processId, string fileName, string? arguments = null, bool runAsAdministrator = false)
    {
        var message = _processInputService.StartProcess(processId, fileName, arguments ?? string.Empty, runAsAdministrator);
        
        var processSession = new ProcessSession
        {
            Id = processId,
            FileName = fileName,
            Arguments = arguments,
            RunAsAdministrator = runAsAdministrator,
            CreatedAt = DateTime.UtcNow,
            IsRunning = true
        };

        await _processRepository.AddAsync(processSession);
        _logger.LogInformation("Started process: {ProcessId} - {Message}", processId, message);
        
        return processSession;
    }

    public async Task<bool> SendInputAsync(string processId, string text, bool addNewline = true)
    {
        // Check if process is actually running in ProcessInputService
        if (!_processInputService.IsRunning(processId))
        {
            _logger.LogWarning("Process {ProcessId} is not running", processId);
            return false;
        }
        
        bool success;
        if (addNewline)
        {
            success = _processInputService.SendInput(processId, text);
        }
        else
        {
            success = _processInputService.SendInputNoNewline(processId, text);
        }

        if (success)
        {
            // Update repository entry if it exists
            var process = await _processRepository.GetByIdAsync(processId);
            if (process != null)
            {
                process.LastAccessedAt = DateTime.UtcNow;
                await _processRepository.UpdateAsync(process);
            }
        }

        _logger.LogInformation("Sent input to process: {ProcessId}, Success: {Success}", processId, success);
        return success;
    }

    public async Task<string> GetOutputAsync(string processId)
    {
        // Try to get output from ProcessInputService first (for running processes)
        var output = _processInputService.GetOutput(processId);
        
        // If ProcessInputService doesn't have the process, check repository
        if (output == "Process not found")
        {
            var process = await _processRepository.GetByIdAsync(processId);
            if (process == null)
            {
                throw new InvalidOperationException($"Process {processId} not found");
            }
            // Process exists in repository but not in ProcessInputService (completed)
            // Return a message indicating the process has completed
            output = "=== PROCESS COMPLETED ===\nProcess has finished execution and output is no longer available.\nUse a running process to capture output in real-time.";
        }
        
        // Update repository entry
        var processSession = await _processRepository.GetByIdAsync(processId);
        if (processSession != null)
        {
            processSession.LastAccessedAt = DateTime.UtcNow;
            await _processRepository.UpdateAsync(processSession);
        }
        
        _logger.LogInformation("Retrieved output for process: {ProcessId}", processId);
        return output;
    }

    public async Task<bool> StopProcessAsync(string processId, bool force = false)
    {
        var success = _processInputService.StopProcess(processId, force);
        
        if (success)
        {
            // Update repository entry if it exists
            var process = await _processRepository.GetByIdAsync(processId);
            if (process != null)
            {
                process.IsRunning = false;
                process.LastAccessedAt = DateTime.UtcNow;
                await _processRepository.UpdateAsync(process);
            }
        }

        _logger.LogInformation("Stopped process: {ProcessId}, Force: {Force}, Success: {Success}", processId, force, success);
        return success;
    }

    public async Task<bool> IsRunningAsync(string processId)
    {
        // Check if process is actually running in ProcessInputService
        var isRunning = _processInputService.IsRunning(processId);
        
        // Update or create repository entry
        var process = await _processRepository.GetByIdAsync(processId);
        if (process == null)
        {
            // Create new entry if process is running but not in repository
            if (isRunning)
            {
                var runningProcesses = _processInputService.ListProcesses();
                var runningProcess = runningProcesses.FirstOrDefault(p => p.Id == processId);
                if (runningProcess != default)
                {
                    process = new ProcessSession
                    {
                        Id = processId,
                        ProcessId = runningProcess.Pid,
                        IsRunning = isRunning,
                        CreatedAt = DateTime.UtcNow,
                        LastAccessedAt = DateTime.UtcNow
                    };
                    await _processRepository.AddAsync(process);
                }
            }
        }
        else
        {
            // Update existing process status
            if (process.IsRunning != isRunning)
            {
                process.IsRunning = isRunning;
                process.LastAccessedAt = DateTime.UtcNow;
                await _processRepository.UpdateAsync(process);
            }
        }
        
        return isRunning;
    }

    public async Task<List<ProcessSession>> ListProcessesAsync()
    {
        // Get processes from ProcessInputService (the actual running processes)
        var runningProcesses = _processInputService.ListProcesses();
        
        // Sync with repository - add any processes that are running but not in repository
        foreach (var (processId, pid, isRunning) in runningProcesses)
        {
            var existingProcess = await _processRepository.GetByIdAsync(processId);
            if (existingProcess == null)
            {
                // Create a new ProcessSession for this running process
                var processSession = new ProcessSession
                {
                    Id = processId,
                    ProcessId = pid,
                    IsRunning = isRunning,
                    CreatedAt = DateTime.UtcNow,
                    LastAccessedAt = DateTime.UtcNow
                };
                await _processRepository.AddAsync(processSession);
            }
            else
            {
                // Update existing process status
                existingProcess.ProcessId = pid;
                existingProcess.IsRunning = isRunning;
                existingProcess.LastAccessedAt = DateTime.UtcNow;
                await _processRepository.UpdateAsync(existingProcess);
            }
        }
        
        // Remove processes from repository that are no longer running
        var allRepositoryProcesses = await _processRepository.GetAllAsync();
        foreach (var repoProcess in allRepositoryProcesses)
        {
            var isStillRunning = runningProcesses.Any(p => p.Id == repoProcess.Id);
            if (!isStillRunning && repoProcess.IsRunning)
            {
                repoProcess.IsRunning = false;
                await _processRepository.UpdateAsync(repoProcess);
            }
        }
        
        // Return all processes from repository
        var processes = await _processRepository.GetAllAsync();
        return processes.ToList();
    }

    public async Task<ProcessSession> StartPowerShellAsync(string? processId = null, string? workingDirectory = null, bool useLegacy = false, bool runAsAdministrator = false, int timeoutSeconds = 0)
    {
        processId ??= $"pwsh-{Guid.NewGuid():N}";
        var pwshPath = useLegacy ? "powershell.exe" : "pwsh.exe";
        var arguments = "-NoLogo -NoProfile -NonInteractive";

        if (!string.IsNullOrEmpty(workingDirectory))
        {
            arguments += $" -WorkingDirectory \"{workingDirectory}\"";
        }

        var processSession = await StartProcessAsync(processId, pwshPath, arguments, runAsAdministrator);
        
        // If timeout is specified, wait for command completion and get output
        if (timeoutSeconds > 0)
        {
            var output = await _processInputService.GetOutputWithTimeoutAsync(processId, timeoutSeconds);
            _logger.LogInformation("PowerShell process {ProcessId} completed with timeout {TimeoutSeconds}s. Output length: {OutputLength}", 
                processId, timeoutSeconds, output.Length);
        }

        return processSession;
    }

    public async Task<int> StopAllProcessesAsync()
    {
        var stoppedCount = _processInputService.StopAllProcesses();
        
        // Update all processes in repository
        var processes = await _processRepository.FindAsync(p => p.IsRunning);
        foreach (var process in processes)
        {
            process.IsRunning = false;
            await _processRepository.UpdateAsync(process);
        }
        
        _logger.LogInformation("Stopped all processes: {Count}", stoppedCount);
        return stoppedCount;
    }

    private async Task<ProcessSession> GetProcessAsync(string processId)
    {
        var process = await _processRepository.GetByIdAsync(processId);
        if (process == null)
        {
            throw new InvalidOperationException($"Process {processId} not found");
        }
        
        return process;
    }
}
