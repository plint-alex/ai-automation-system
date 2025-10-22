namespace AutomationAPI.Shared.Domain.ValueObjects;

/// <summary>
/// Represents a network request captured during web automation
/// </summary>
public class NetworkRequest
{
    public string Url { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public Dictionary<string, string> Headers { get; set; } = new();
    public long Timestamp { get; set; }
    public TimeSpan Duration { get; set; }
    public long Size { get; set; }
}
