using AutomationAPI.Shared.Application.DTOs;
using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Services;

namespace AutomationAPI.Infrastructure.Services;

/// <summary>
/// Adapter that uses InteractiveSshService for run commands and SshService for fingerprint
/// Uses interactive SSH sessions like upload/download operations for running commands
/// </summary>
public class SshServiceAdapter : ISshService
{
    private readonly InteractiveSshService _interactiveSshService;
    private readonly AutomationAPI.Services.SshService _sshService;

    public SshServiceAdapter(InteractiveSshService interactiveSshService, AutomationAPI.Services.SshService sshService)
    {
        _interactiveSshService = interactiveSshService;
        _sshService = sshService;
    }

    public async Task<SshRunResponseDto> RunCommandAsync(SshRunRequestDto request, CancellationToken cancellationToken = default)
    {
        // Use managed SSH service (with connection pooling) when UseManaged is true or not specified
        // This is more reliable and faster for single commands
        if (request.UseManaged)
        {
            var sshRequest = new AutomationAPI.Shared.Models.SshRunRequest
            {
                Host = request.Host,
                Port = request.Port,
                User = request.User,
                Command = request.Command,
                Password = request.Password,
                PrivateKeyPath = request.PrivateKeyPath,
                WaitSeconds = request.WaitSeconds,
                UseManaged = true,
                StrictHostKeyChecking = request.StrictHostKeyChecking,
                HostKeyFingerprint = request.HostKeyFingerprint
            };

            var result = await _sshService.RunAsync(sshRequest, cancellationToken);

            return new SshRunResponseDto
            {
                Success = result.Success,
                Stdout = result.Stdout,
                Stderr = result.Stderr,
                ExitCode = result.ExitCode,
                Error = result.Error
            };
        }

        // Use interactive SSH service for interactive scenarios or when explicitly requested
        var timeoutSeconds = request.WaitSeconds > 0 ? request.WaitSeconds : 30;
        
        var result2 = await _interactiveSshService.RunCommandAsync(
            request.Host,
            request.Port,
            request.User,
            request.Command,
            request.Password,
            request.PrivateKeyPath,
            request.StrictHostKeyChecking,
            request.HostKeyFingerprint,
            timeoutSeconds,
            cancellationToken);

        return new SshRunResponseDto
        {
            Success = result2.Success,
            Stdout = result2.Stdout,
            Stderr = result2.Stderr,
            ExitCode = result2.ExitCode,
            Error = result2.Error
        };
    }

    public async Task<SshFingerprintResponseDto> GetFingerprintAsync(SshFingerprintRequestDto request, CancellationToken cancellationToken = default)
    {
        var oldRequest = new AutomationAPI.Shared.Models.SshFingerprintRequest
        {
            Host = request.Host,
            Port = request.Port,
            WaitSeconds = request.WaitSeconds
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
