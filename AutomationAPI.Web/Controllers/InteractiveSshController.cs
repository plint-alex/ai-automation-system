using AutomationAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for interactive SSH session operations
/// </summary>
[ApiController]
[Route("api/ssh/interactive")]
public class InteractiveSshController : ControllerBase
{
    private readonly InteractiveSshService _sshService;
    private readonly ILogger<InteractiveSshController> _logger;

    public InteractiveSshController(InteractiveSshService sshService, ILogger<InteractiveSshController> logger)
    {
        _sshService = sshService;
        _logger = logger;
    }

    /// <summary>
    /// Start an interactive SSH session
    /// </summary>
    [HttpPost("start")]
    public ActionResult<object> StartSession([FromForm] InteractiveSshStartRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.SessionId) || string.IsNullOrWhiteSpace(request.Host) || 
                string.IsNullOrWhiteSpace(request.User))
            {
                return BadRequest(new { success = false, error = "SessionId, Host, and User are required" });
            }
            if (string.IsNullOrWhiteSpace(request.Password) && string.IsNullOrWhiteSpace(request.PrivateKeyPath))
            {
                return BadRequest(new { success = false, error = "Either password or private key path must be provided" });
            }

            var message = _sshService.StartSession(
                request.SessionId,
                request.Host,
                request.Port,
                request.User,
                request.Password,
                request.PrivateKeyPath,
                request.WaitSeconds,
                request.StrictHostKeyChecking,
                request.HostKeyFingerprint);

            var success = !message.StartsWith("Failed to start");

            return Ok(new { success, message, sessionId = request.SessionId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting interactive SSH session");
            return Ok(new { success = false, error = ex.Message });
        }
    }

    /// <summary>
    /// Send input to an interactive SSH session
    /// </summary>
    [HttpPost("{sessionId}/input")]
    public ActionResult<object> SendInput(string sessionId, [FromForm] InteractiveSshInputRequest request)
    {
        try
        {
            var success = _sshService.SendInput(sessionId, request.Text, request.AddNewline);
            
            if (request.WaitSeconds > 0)
            {
                Task.Delay(request.WaitSeconds * 1000).Wait();
            }

            return Ok(new { success, sessionId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending input to SSH session: {SessionId}", sessionId);
            return Ok(new { success = false, error = ex.Message });
        }
    }

    /// <summary>
    /// Get output from an interactive SSH session
    /// </summary>
    [HttpGet("{sessionId}/output")]
    public ActionResult<object> GetOutput(string sessionId, [FromQuery] int waitSeconds = 0)
    {
        try
        {
            if (waitSeconds > 0)
            {
                Task.Delay(waitSeconds * 1000).Wait();
            }

            var output = _sshService.GetOutput(sessionId);
            var error = _sshService.GetError(sessionId);
            var isRunning = _sshService.IsRunning(sessionId);

            return Ok(new 
            { 
                success = true, 
                output, 
                error, 
                isRunning,
                sessionId 
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting SSH session output: {SessionId}", sessionId);
            return Ok(new { success = false, error = ex.Message });
        }
    }

    /// <summary>
    /// Stop an interactive SSH session
    /// </summary>
    [HttpPost("{sessionId}/stop")]
    public ActionResult<object> StopSession(string sessionId)
    {
        try
        {
            var success = _sshService.StopSession(sessionId);
            return Ok(new { success, sessionId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping SSH session: {SessionId}", sessionId);
            return Ok(new { success = false, error = ex.Message });
        }
    }

    /// <summary>
    /// List all interactive SSH sessions
    /// </summary>
    [HttpGet("list")]
    public ActionResult<object> ListSessions()
    {
        try
        {
            var sessions = _sshService.ListSessions();
            return Ok(new { success = true, sessions });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing SSH sessions");
            return Ok(new { success = false, error = ex.Message });
        }
    }

    // Request DTOs
    public class InteractiveSshStartRequest
    {
        public string SessionId { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 22;
        public string User { get; set; } = string.Empty;
        public string? Password { get; set; }
        public string? PrivateKeyPath { get; set; }
        public int WaitSeconds { get; set; } = 0;
        public bool StrictHostKeyChecking { get; set; } = false;
        public string? HostKeyFingerprint { get; set; }
    }

    public class InteractiveSshInputRequest
    {
        public string Text { get; set; } = string.Empty;
        public bool AddNewline { get; set; } = true;
        public int WaitSeconds { get; set; } = 0;
    }
}
