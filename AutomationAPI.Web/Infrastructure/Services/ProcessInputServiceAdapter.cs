using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Services;

namespace AutomationAPI.Infrastructure.Services;

/// <summary>
/// Adapter for the existing ProcessInputService to implement the new interface
/// </summary>
public class ProcessInputServiceAdapter : IProcessInputService
{
    private readonly ProcessInputService _processInputService;

    public ProcessInputServiceAdapter(ProcessInputService processInputService)
    {
        _processInputService = processInputService;
    }

    public string StartProcess(string processId, string fileName, string arguments = "", bool runAsAdministrator = false)
    {
        return _processInputService.StartProcess(processId, fileName, arguments, runAsAdministrator);
    }

    public bool SendInput(string processId, string text)
    {
        return _processInputService.SendInput(processId, text);
    }

    public bool SendInputNoNewline(string processId, string text)
    {
        return _processInputService.SendInputNoNewline(processId, text);
    }

    public string GetOutput(string processId)
    {
        return _processInputService.GetOutput(processId);
    }

    public async Task<string> GetOutputWithTimeoutAsync(string processId, int timeoutSeconds = 0)
    {
        return await _processInputService.GetOutputWithTimeoutAsync(processId, timeoutSeconds);
    }

    public bool StopProcess(string processId, bool force = false)
    {
        return _processInputService.StopProcess(processId, force);
    }

    public bool IsRunning(string processId)
    {
        return _processInputService.IsRunning(processId);
    }

    public List<(string Id, int Pid, bool IsRunning)> ListProcesses()
    {
        return _processInputService.ListProcesses();
    }

    public int StopAllProcesses()
    {
        return _processInputService.StopAllProcesses();
    }
}
