using AutomationAPI.Shared.Domain.Entities;
using AutomationAPI.Shared.Domain.Enums;

namespace AutomationAPI.Shared.Application.Interfaces;

/// <summary>
/// Service for process management operations
/// </summary>
public interface IProcessManagementService
{
    Task<ProcessSession> StartProcessAsync(string processId, string fileName, string? arguments = null, bool runAsAdministrator = false);
    Task<bool> SendInputAsync(string processId, string text, bool addNewline = true);
    Task<string> GetOutputAsync(string processId);
    Task<bool> StopProcessAsync(string processId, bool force = false);
    Task<bool> IsRunningAsync(string processId);
    Task<List<ProcessSession>> ListProcessesAsync();
    Task<ProcessSession> StartPowerShellAsync(string? processId = null, string? workingDirectory = null, bool useLegacy = false, bool runAsAdministrator = false, int timeoutSeconds = 0);
    Task<int> StopAllProcessesAsync();
}
