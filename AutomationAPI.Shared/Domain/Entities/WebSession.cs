using System.ComponentModel.DataAnnotations;

namespace AutomationAPI.Shared.Domain.Entities;

/// <summary>
/// Represents a web automation session
/// </summary>
public class WebSession
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string? Url { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastAccessedAt { get; set; }
    public bool IsActive { get; set; }
    public Dictionary<string, string> Metadata { get; set; } = new();
}
