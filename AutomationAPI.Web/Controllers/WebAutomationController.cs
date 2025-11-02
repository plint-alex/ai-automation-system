using AutomationAPI.Shared.Application.DTOs;
using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for web automation operations
/// </summary>
[ApiController]
[Route("api/web")]
public class WebAutomationController : ControllerBase
{
    private readonly IWebAutomationService _webAutomationService;
    private readonly ILogger<WebAutomationController> _logger;

    public WebAutomationController(
        IWebAutomationService webAutomationService,
        ILogger<WebAutomationController> logger)
    {
        _webAutomationService = webAutomationService;
        _logger = logger;
    }

    /// <summary>
    /// Create a new web automation session
    /// </summary>
    [HttpPost("sessions")]
    public async Task<ActionResult<WebActionResponseDto>> CreateSession()
    {
        try
        {
            var session = await _webAutomationService.CreateSessionAsync();
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = "Session created successfully",
                Data = session.Id.ToString()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating web session");
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Navigate to a URL
    /// </summary>
    [HttpPost("sessions/{sessionId}/navigate")]
    public async Task<ActionResult<WebActionResponseDto>> Navigate(Guid sessionId, [FromForm] NavigateRequestDto request)
    {
        try
        {
            await _webAutomationService.NavigateToUrlAsync(sessionId, request.Url);
            await Task.Delay(request.WaitSeconds * 1000);
            
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = $"Successfully navigated to {request.Url}"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error navigating to {Url}", request.Url);
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Click an element by selector or coordinates
    /// </summary>
    [HttpPost("sessions/{sessionId}/click")]
    public async Task<ActionResult<WebActionResponseDto>> Click(Guid sessionId, [FromForm] ClickRequestDto request)
    {
        try
        {
            if (!string.IsNullOrEmpty(request.Selector))
            {
                await _webAutomationService.ClickElementAsync(sessionId, request.Selector);
                return Ok(new WebActionResponseDto
                {
                    Success = true,
                    Message = $"Successfully clicked element: {request.Selector}"
                });
            }
            else if (request.X.HasValue && request.Y.HasValue)
            {
                await _webAutomationService.ClickByCoordinatesAsync(sessionId, request.X.Value, request.Y.Value);
                return Ok(new WebActionResponseDto
                {
                    Success = true,
                    Message = $"Successfully clicked at coordinates: ({request.X}, {request.Y})"
                });
            }
            else
            {
                return BadRequest(new WebActionResponseDto
                {
                    Success = false,
                    Error = "Either selector or coordinates (x, y) must be provided"
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clicking element");
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Fill a form field
    /// </summary>
    [HttpPost("sessions/{sessionId}/fill-field")]
    public async Task<ActionResult<WebActionResponseDto>> FillField(Guid sessionId, [FromForm] FillFormRequestDto request)
    {
        try
        {
            await _webAutomationService.FillFormFieldAsync(sessionId, request.Selector, request.Value);
            
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = $"Successfully filled field {request.Selector} with value: {request.Value}"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error filling field {Selector}", request.Selector);
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Submit a form
    /// </summary>
    [HttpPost("sessions/{sessionId}/submit-form")]
    public async Task<ActionResult<WebActionResponseDto>> SubmitForm(Guid sessionId, [FromForm] SubmitFormRequestDto request)
    {
        try
        {
            await _webAutomationService.SubmitFormAsync(sessionId, request.FormSelector);
            
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = $"Successfully submitted form: {request.FormSelector}"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting form {FormSelector}", request.FormSelector);
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Execute JavaScript on the page
    /// </summary>
    [HttpPost("sessions/{sessionId}/execute-script")]
    public async Task<ActionResult<WebActionResponseDto>> ExecuteScript(Guid sessionId, [FromForm] ExecuteScriptRequestDto request)
    {
        try
        {
            await _webAutomationService.ExecuteJavaScriptAsync(sessionId, request.Script);
            await Task.Delay(request.WaitSeconds * 1000);
            
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = "JavaScript executed successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing JavaScript");
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Take a screenshot with auto-paste to Cursor (unified endpoint for full page and cropped screenshots)
    /// </summary>
    [HttpPost("sessions/{sessionId}/screenshot")]
    public async Task<ActionResult<WebActionResponseDto>> TakeScreenshot(Guid sessionId, [FromForm] ScreenshotRequestDto request)
    {
        try
        {
            // Determine coordinates - if not provided, default to full page (0,0,0,0)
            int x1 = request.X1 ?? 0;
            int y1 = request.Y1 ?? 0;
            int x2 = request.X2 ?? 0;
            int y2 = request.Y2 ?? 0;
            
            // Grid parameter - default to false if not provided
            bool grid = request.Grid ?? false;
            
            // Always use auto-paste (prompt/role may be null, but that's fine)
            await _webAutomationService.TakeScreenshotWithAutoPasteAsync(
                sessionId,
                x1,
                y1,
                x2,
                y2,
                grid,
                request.Prompt,
                request.Role);
            
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = "Screenshot taken and pasted to Cursor successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error taking screenshot with auto-paste");
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Get current page information
    /// </summary>
    [HttpGet("sessions/{sessionId}/page-info")]
    public async Task<ActionResult<PageInfoResponseDto>> GetPageInfo(Guid sessionId)
    {
        try
        {
            var title = await _webAutomationService.GetPageTitleAsync(sessionId);
            var url = await _webAutomationService.GetPageUrlAsync(sessionId);
            
            return Ok(new PageInfoResponseDto
            {
                Success = true,
                Title = title,
                Url = url
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting page info");
            return Ok(new PageInfoResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Get console logs for a session
    /// </summary>
    [HttpGet("sessions/{sessionId}/console-logs")]
    public async Task<ActionResult<ConsoleLogsResponseDto>> GetConsoleLogs(Guid sessionId)
    {
        try
        {
            var logs = await _webAutomationService.GetConsoleLogsAsync(sessionId);
            var logDtos = logs.Select(log => new ConsoleLogDto
            {
                Message = log.Message,
                Level = log.Level,
                Source = log.Source,
                LineNumber = log.LineNumber,
                Timestamp = log.Timestamp
            }).ToList();
            
            return Ok(new ConsoleLogsResponseDto
            {
                Success = true,
                ConsoleLogs = logDtos,
                Count = logDtos.Count
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting console logs for session {SessionId}", sessionId);
            return Ok(new ConsoleLogsResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Get network requests for a session
    /// </summary>
    [HttpGet("sessions/{sessionId}/network-requests")]
    public async Task<ActionResult<NetworkRequestsResponseDto>> GetNetworkRequests(Guid sessionId)
    {
        try
        {
            var requests = await _webAutomationService.GetNetworkRequestsAsync(sessionId);
            var requestDtos = requests.Select(req => new NetworkRequestDto
            {
                Url = req.Url,
                Method = req.Method,
                StatusCode = req.StatusCode,
                Headers = req.Headers,
                Timestamp = req.Timestamp
            }).ToList();
            
            return Ok(new NetworkRequestsResponseDto
            {
                Success = true,
                NetworkRequests = requestDtos,
                Count = requestDtos.Count
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting network requests for session {SessionId}", sessionId);
            return Ok(new NetworkRequestsResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Close a session
    /// </summary>
    [HttpDelete("sessions/{sessionId}")]
    public async Task<ActionResult<WebActionResponseDto>> CloseSession(Guid sessionId)
    {
        try
        {
            await _webAutomationService.CloseSessionAsync(sessionId);
            
            return Ok(new WebActionResponseDto
            {
                Success = true,
                Message = "Session closed successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error closing session {SessionId}", sessionId);
            return Ok(new WebActionResponseDto
            {
                Success = false,
                Error = ex.Message
            });
        }
    }
}
