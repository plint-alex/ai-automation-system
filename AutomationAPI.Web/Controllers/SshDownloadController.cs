using AutomationAPI.Services;
using AutomationAPI.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for SSH file download operations with progress tracking
/// </summary>
[ApiController]
[Route("api/ssh/download")]
public class SshDownloadController : ControllerBase
{
    private readonly SshDownloadService _sshDownloadService;
    private readonly ILogger<SshDownloadController> _logger;

    public SshDownloadController(SshDownloadService sshDownloadService, ILogger<SshDownloadController> logger)
    {
        _sshDownloadService = sshDownloadService;
        _logger = logger;
    }

    /// <summary>
    /// Start an SSH download
    /// </summary>
    [HttpPost("start")]
    public async Task<ActionResult<SshDownloadResponse>> StartDownload([FromForm] SshDownloadRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.DownloadId) || string.IsNullOrWhiteSpace(request.Host) || 
                string.IsNullOrWhiteSpace(request.User) || string.IsNullOrWhiteSpace(request.RemotePath) ||
                string.IsNullOrWhiteSpace(request.LocalPath))
            {
                return BadRequest(new SshDownloadResponse { Success = false, Error = "DownloadId, Host, User, RemotePath, and LocalPath are required" });
            }
            if (string.IsNullOrWhiteSpace(request.Password) && string.IsNullOrWhiteSpace(request.PrivateKeyPath))
            {
                return BadRequest(new SshDownloadResponse { Success = false, Error = "Either password or private key path must be provided" });
            }

            var result = await _sshDownloadService.StartDownloadAsync(request, HttpContext.RequestAborted);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start SSH download");
            return Ok(new SshDownloadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Get SSH download progress
    /// </summary>
    [HttpGet("progress/{downloadId}")]
    public async Task<ActionResult<SshDownloadResponse>> GetProgress(string downloadId, [FromQuery] int wait = 0)
    {
        try
        {
            var result = await _sshDownloadService.GetProgressAsync(downloadId, wait, HttpContext.RequestAborted);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get SSH download progress");
            return Ok(new SshDownloadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Cancel an SSH download
    /// </summary>
    [HttpPost("cancel/{downloadId}")]
    public async Task<ActionResult<SshDownloadResponse>> CancelDownload(string downloadId)
    {
        try
        {
            var result = await _sshDownloadService.CancelDownloadAsync(downloadId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel SSH download");
            return Ok(new SshDownloadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// List all SSH downloads
    /// </summary>
    [HttpGet("list")]
    public ActionResult<ListSshDownloadsResponse> ListDownloads()
    {
        try
        {
            var result = _sshDownloadService.ListDownloads();
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list SSH downloads");
            return Ok(new ListSshDownloadsResponse { Success = false, Error = ex.Message });
        }
    }
}
