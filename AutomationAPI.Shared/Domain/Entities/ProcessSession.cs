using System.ComponentModel.DataAnnotations;

namespace AutomationAPI.Shared.Domain.Entities;

/// <summary>
/// Represents a managed process session
/// </summary>
public class ProcessSession
{
    public string Id { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public int ProcessId { get; set; }
    public bool IsRunning { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastAccessedAt { get; set; }
    public bool RunAsAdministrator { get; set; }
    public Dictionary<string, string> Environment { get; set; } = new();
}
