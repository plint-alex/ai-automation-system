using AutomationAPI.Services;
using AutomationAPI.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for HTTP file download operations with progress tracking
/// </summary>
[ApiController]
[Route("api/download")]
public class DownloadController : ControllerBase
{
    private readonly DownloadService _downloadService;
    private readonly ILogger<DownloadController> _logger;

    public DownloadController(DownloadService downloadService, ILogger<DownloadController> logger)
    {
        _downloadService = downloadService;
        _logger = logger;
    }

    /// <summary>
    /// Start a file download
    /// </summary>
    [HttpPost("start")]
    public async Task<ActionResult<DownloadResponse>> StartDownload([FromForm] DownloadRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.DownloadId) || string.IsNullOrWhiteSpace(request.Url) || 
                string.IsNullOrWhiteSpace(request.FilePath))
            {
                return BadRequest(new DownloadResponse { Success = false, Error = "DownloadId, Url, and FilePath are required" });
            }

            var result = await _downloadService.StartDownloadAsync(request, HttpContext.RequestAborted);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start download");
            return Ok(new DownloadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Get download progress
    /// </summary>
    [HttpGet("progress/{downloadId}")]
    public async Task<ActionResult<DownloadResponse>> GetProgress(string downloadId, [FromQuery] int wait = 0)
    {
        try
        {
            var result = await _downloadService.GetProgressAsync(downloadId, wait, HttpContext.RequestAborted);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get download progress");
            return Ok(new DownloadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Cancel a download
    /// </summary>
    [HttpPost("cancel/{downloadId}")]
    public async Task<ActionResult<DownloadResponse>> CancelDownload(string downloadId)
    {
        try
        {
            var result = await _downloadService.CancelDownloadAsync(downloadId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel download");
            return Ok(new DownloadResponse { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// List all downloads
    /// </summary>
    [HttpGet("list")]
    public ActionResult<ListDownloadsResponse> ListDownloads()
    {
        try
        {
            var result = _downloadService.ListDownloads();
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list downloads");
            return Ok(new ListDownloadsResponse { Success = false, Error = ex.Message });
        }
    }
}
