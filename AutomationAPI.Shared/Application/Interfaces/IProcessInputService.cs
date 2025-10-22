namespace AutomationAPI.Shared.Application.Interfaces;

/// <summary>
/// Service for process input/output operations
/// </summary>
public interface IProcessInputService
{
    string StartProcess(string processId, string fileName, string arguments = "", bool runAsAdministrator = false);
    bool SendInput(string processId, string text);
    bool SendInputNoNewline(string processId, string text);
    string GetOutput(string processId);
    Task<string> GetOutputWithTimeoutAsync(string processId, int timeoutSeconds = 0);
    bool StopProcess(string processId, bool force = false);
    bool IsRunning(string processId);
    List<(string Id, int Pid, bool IsRunning)> ListProcesses();
    int StopAllProcesses();
}
