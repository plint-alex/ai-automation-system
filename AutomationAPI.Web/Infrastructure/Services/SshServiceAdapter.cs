using AutomationAPI.Shared.Application.DTOs;
using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Services;

namespace AutomationAPI.Infrastructure.Services;

/// <summary>
/// Adapter for the existing SshService to implement the new interface
/// </summary>
public class SshServiceAdapter : ISshService
{
    private readonly SshService _sshService;

    public SshServiceAdapter(SshService sshService)
    {
        _sshService = sshService;
    }

    public async Task<SshRunResponseDto> RunCommandAsync(SshRunRequestDto request, CancellationToken cancellationToken = default)
    {
        var oldRequest = new AutomationAPI.Shared.Models.SshRunRequest
        {
            Host = request.Host,
            Port = request.Port,
            User = request.User,
            Command = request.Command,
            Password = request.Password,
            PrivateKeyPath = request.PrivateKeyPath,
            TimeoutSeconds = request.TimeoutSeconds,
            UsePlink = request.UsePlink,
            StrictHostKeyChecking = request.StrictHostKeyChecking,
            HostKeyFingerprint = request.HostKeyFingerprint,
            UseManaged = request.UseManaged
        };

        var oldResponse = await _sshService.RunAsync(oldRequest, cancellationToken);

        return new SshRunResponseDto
        {
            Success = oldResponse.Success,
            Stdout = oldResponse.Stdout,
            Stderr = oldResponse.Stderr,
            ExitCode = oldResponse.ExitCode,
            Error = oldResponse.Error
        };
    }

    public async Task<SshFingerprintResponseDto> GetFingerprintAsync(SshFingerprintRequestDto request, CancellationToken cancellationToken = default)
    {
        var oldRequest = new AutomationAPI.Shared.Models.SshFingerprintRequest
        {
            Host = request.Host,
            Port = request.Port,
            TimeoutSeconds = request.TimeoutSeconds
        };

        var oldResponse = await _sshService.GetFingerprintAsync(oldRequest);

        return new SshFingerprintResponseDto
        {
            Success = oldResponse.Success,
            Sha256 = oldResponse.Sha256,
            Md5 = oldResponse.Md5,
            Algorithm = oldResponse.Algorithm,
            Error = oldResponse.Error
        };
    }
}
