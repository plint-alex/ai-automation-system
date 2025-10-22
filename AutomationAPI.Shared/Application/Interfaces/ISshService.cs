using AutomationAPI.Shared.Application.DTOs;

namespace AutomationAPI.Shared.Application.Interfaces;

/// <summary>
/// Service for SSH operations
/// </summary>
public interface ISshService
{
    Task<SshRunResponseDto> RunCommandAsync(SshRunRequestDto request, CancellationToken cancellationToken = default);
    Task<SshFingerprintResponseDto> GetFingerprintAsync(SshFingerprintRequestDto request, CancellationToken cancellationToken = default);
}
