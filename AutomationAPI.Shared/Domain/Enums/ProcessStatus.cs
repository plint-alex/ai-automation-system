namespace AutomationAPI.Shared.Domain.Enums;

/// <summary>
/// Status of a managed process
/// </summary>
public enum ProcessStatus
{
    Starting,
    Running,
    Stopped,
    Failed,
    Timeout
}
