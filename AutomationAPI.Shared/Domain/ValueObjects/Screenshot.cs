namespace AutomationAPI.Shared.Domain.ValueObjects;

/// <summary>
/// Represents a screenshot taken during web automation
/// </summary>
public class Screenshot
{
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public string Format { get; set; } = "PNG";
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsFullPage { get; set; }
    public DateTime TakenAt { get; set; }
    public Dictionary<string, string> Metadata { get; set; } = new();
}
