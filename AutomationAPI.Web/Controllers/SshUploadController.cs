using AutomationAPI.Services;
using AutomationAPI.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for SSH file upload operations with progress tracking
/// </summary>
[ApiController]
[Route("api/ssh/upload")]
public class SshUploadController : ControllerBase
{
    private readonly SshUploadService _sshUploadService;
    private readonly ILogger<SshUploadController> _logger;

    public SshUploadController(SshUploadService sshUploadService, ILogger<SshUploadController> logger)
    {
        _sshUploadService = sshUploadService;
        _logger = logger;
    }

    /// <summary>
    /// Start an SSH upload
    /// </summary>
    [HttpPost("start")]
    public async Task<ActionResult<SshUploadResponse>> StartUpload([FromForm] SshUploadRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UploadId) || string.IsNullOrWhiteSpace(request.Host) || 
                string.IsNullOrWhiteSpace(request.User) || string.IsNullOrWhiteSpace(request.RemotePath) ||
                string.IsNullOrWhiteSpace(request.LocalPath))
            {
                return BadRequest(new SshUploadResponse { Success = false, Error = "UploadId, Host, User, RemotePath, and LocalPath are required" });
            }
            if (string.IsNullOrWhiteSpace(request.Password) && string.IsNullOrWhiteSpace(request.PrivateKeyPath))
            {
                return BadRequest(new SshUploadResponse { Success = false, Error = "Either password or private key path must be provided" });
            }

            var result = await _sshUploadService.StartUploadAsync(request, HttpContext.RequestAborted);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start SSH upload");
            return Ok(new SshUploadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Get SSH upload progress
    /// </summary>
    [HttpGet("progress/{uploadId}")]
    public async Task<ActionResult<SshUploadResponse>> GetProgress(string uploadId, [FromQuery] int wait = 0)
    {
        try
        {
            var result = await _sshUploadService.GetProgressAsync(uploadId, wait, HttpContext.RequestAborted);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get SSH upload progress");
            return Ok(new SshUploadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Cancel an SSH upload
    /// </summary>
    [HttpPost("cancel/{uploadId}")]
    public async Task<ActionResult<SshUploadResponse>> CancelUpload(string uploadId)
    {
        try
        {
            var result = await _sshUploadService.CancelUploadAsync(uploadId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel SSH upload");
            return Ok(new SshUploadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// List all SSH uploads
    /// </summary>
    [HttpGet("list")]
    public ActionResult<ListSshUploadsResponse> ListUploads()
    {
        try
        {
            var result = _sshUploadService.ListUploads();
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list SSH uploads");
            return Ok(new ListSshUploadsResponse { Success = false, Error = ex.Message });
        }
    }
}









