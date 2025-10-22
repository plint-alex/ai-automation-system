namespace AutomationAPI.Shared.Application.DTOs;

/// <summary>
/// Request DTO for starting a process
/// </summary>
public class StartProcessRequestDto
{
    public string ProcessId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public bool RunAsAdministrator { get; set; } = false;
}

/// <summary>
/// Response DTO for starting a process
/// </summary>
public class StartProcessResponseDto
{
    public bool Success { get; set; }
    public string? ProcessId { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Request DTO for process input
/// </summary>
public class ProcessInputRequestDto
{
    public string? Text { get; set; }
    public bool AddNewline { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 0;
}

/// <summary>
/// Response DTO for process output
/// </summary>
public class ProcessOutputResponseDto
{
    public bool Success { get; set; }
    public string? Output { get; set; }
    public bool IsRunning { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Request DTO for stopping a process
/// </summary>
public class StopProcessRequestDto
{
    public bool Force { get; set; } = false;
}

/// <summary>
/// DTO for process summary
/// </summary>
public class ProcessSummaryDto
{
    public string ProcessId { get; set; } = string.Empty;
    public int Pid { get; set; }
    public bool IsRunning { get; set; }
}

/// <summary>
/// Response DTO for process list
/// </summary>
public class ProcessListResponseDto
{
    public bool Success { get; set; }
    public List<ProcessSummaryDto> Processes { get; set; } = new();
    public int Count { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Request DTO for starting PowerShell
/// </summary>
public class StartPowerShellRequestDto
{
    public string? ProcessId { get; set; }
    public string? WorkingDirectory { get; set; }
    public bool UseLegacy { get; set; } = false;
    public bool RunAsAdministrator { get; set; } = false;
    public int TimeoutSeconds { get; set; } = 0;
}
