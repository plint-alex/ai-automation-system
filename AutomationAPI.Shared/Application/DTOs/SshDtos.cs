namespace AutomationAPI.Shared.Application.DTOs;

/// <summary>
/// Request DTO for SSH command execution
/// </summary>
public class SshRunRequestDto
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 22;
    public string User { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string? Password { get; set; }
    public string? PrivateKeyPath { get; set; }
    public int TimeoutSeconds { get; set; } = 120;
    public bool UsePlink { get; set; } = false;
    public bool StrictHostKeyChecking { get; set; } = false;
    public string? HostKeyFingerprint { get; set; }
    public bool UseManaged { get; set; } = false;
}

/// <summary>
/// Response DTO for SSH command execution
/// </summary>
public class SshRunResponseDto
{
    public bool Success { get; set; }
    public string Stdout { get; set; } = string.Empty;
    public string Stderr { get; set; } = string.Empty;
    public int ExitCode { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Request DTO for SSH fingerprint
/// </summary>
public class SshFingerprintRequestDto
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 22;
    public int TimeoutSeconds { get; set; } = 15;
}

/// <summary>
/// Response DTO for SSH fingerprint
/// </summary>
public class SshFingerprintResponseDto
{
    public bool Success { get; set; }
    public string? Sha256 { get; set; }
    public string? Md5 { get; set; }
    public string? Algorithm { get; set; }
    public string? Error { get; set; }
}
