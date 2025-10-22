namespace AutomationAPI.Shared.Domain.ValueObjects;

/// <summary>
/// Represents a console log entry
/// </summary>
public class ConsoleLog
{
    public string Message { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int LineNumber { get; set; }
    public long Timestamp { get; set; }
}
