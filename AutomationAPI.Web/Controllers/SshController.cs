using AutomationAPI.Shared.Application.DTOs;
using AutomationAPI.Shared.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for SSH operations
/// </summary>
[ApiController]
[Route("api/ssh")]
public class SshController : ControllerBase
{
    private readonly ISshService _sshService;
    private readonly ILogger<SshController> _logger;

    public SshController(ISshService sshService, ILogger<SshController> logger)
    {
        _sshService = sshService;
        _logger = logger;
    }

    /// <summary>
    /// Run a remote SSH command
    /// </summary>
    [HttpPost("run")]
    public async Task<ActionResult<SshRunResponseDto>> Run([FromForm] SshRunRequestDto request)
    {
        using var _ = _logger.BeginScope(new Dictionary<string, object>
        {
            ["Action"] = "SSH_Run",
            ["Host"] = request.Host ?? "null",
            ["User"] = request.User ?? "null",
            ["Command"] = request.Command ?? "null"
        });

        try
        {
            _logger.LogDebug("SSH request: {Host}:{Port}@{User} - {Command}", 
                request.Host, request.Port, request.User, request.Command);

            if (string.IsNullOrWhiteSpace(request.Host) || string.IsNullOrWhiteSpace(request.User))
            {
                return BadRequest(new SshRunResponseDto { Success = false, Error = "Host and User are required" });
            }
            if (string.IsNullOrWhiteSpace(request.Command))
            {
                return BadRequest(new SshRunResponseDto { Success = false, Error = "Command is required" });
            }
            if (string.IsNullOrWhiteSpace(request.Password) && string.IsNullOrWhiteSpace(request.PrivateKeyPath))
            {
                return BadRequest(new SshRunResponseDto { Success = false, Error = "Either password or private key path must be provided for authentication" });
            }
            if (!string.IsNullOrWhiteSpace(request.PrivateKeyPath) && !System.IO.File.Exists(request.PrivateKeyPath))
            {
                return BadRequest(new SshRunResponseDto { Success = false, Error = $"Private key file not found: {request.PrivateKeyPath}" });
            }

            var result = await _sshService.RunCommandAsync(request, HttpContext.RequestAborted);
            
            if (!result.Success)
            {
                _logger.LogWarning("SSH execution failed: {Error}", result.Error);
            }
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSH run failed with exception");
            return Ok(new SshRunResponseDto { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Get SSH host key fingerprint
    /// </summary>
    [HttpPost("fingerprint")]
    public async Task<ActionResult<SshFingerprintResponseDto>> Fingerprint([FromForm] SshFingerprintRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Host))
            {
                return BadRequest(new SshFingerprintResponseDto { Success = false, Error = "Host is required" });
            }

            var result = await _sshService.GetFingerprintAsync(request);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSH fingerprint failed");
            return Ok(new SshFingerprintResponseDto { Success = false, Error = ex.Message });
        }
    }
}