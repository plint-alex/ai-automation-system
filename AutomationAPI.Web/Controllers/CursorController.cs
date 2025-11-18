using AutomationAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers
{
    [ApiController]
    [Route("api/cursor")] 
    public class CursorController : ControllerBase
    {
        private readonly CursorMessagingService _cursorService;
        private readonly TelegramService _telegramService;
        private readonly ILogger<CursorController> _logger;

        public CursorController(
            CursorMessagingService cursorService, 
            TelegramService telegramService,
            ILogger<CursorController> logger)
        {
            _cursorService = cursorService;
            _telegramService = telegramService;
            _logger = logger;
        }

        [HttpPost("register")] 
        public ActionResult<object> Register([FromForm] string windowTitle, [FromForm] string role)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role))
            {
                return BadRequest(new { success = false, error = "Both windowTitle and role are required" });
            }

            var ok = _cursorService.RegisterByWindowTitle(windowTitle, role);
            return Ok(new { success = ok, windowTitle = windowTitle, role = role });
        }

        [HttpPost("unregister")] 
        public ActionResult<object> Unregister([FromForm] string windowTitle, [FromForm] string role)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role))
            {
                return BadRequest(new { success = false, error = "Both windowTitle and role are required" });
            }

            var ok = _cursorService.UnregisterByWindowTitle(windowTitle, role);
            return Ok(new { success = ok });
        }

        [HttpGet("list-registered")]
        public ActionResult<object> ListRegistered()
        {
            var registered = _cursorService.GetAllRegistered();
            return Ok(new { success = true, count = registered.Count, registered = registered });
        }

        [HttpGet("messages")]
        public ActionResult<object> GetMessages([FromQuery] string windowTitle, [FromQuery] string role)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role))
            {
                return BadRequest(new { success = false, error = "Both windowTitle and role are required" });
            }

            var messages = _cursorService.GetMessagesByWindowTitle(windowTitle, role);
            return Ok(new { success = true, count = messages.Count, messages = messages });
        }

        /// <summary>
        /// Receive assistant response and associated command from MCP with process id; 
        /// assigns an order number, stores it, enqueues helper command to a neighbor process, 
        /// and returns number and current process id.
        /// </summary>
        [HttpPost("message")] 
        public async Task<ActionResult<object>> PostMessage(
            [FromForm] string windowTitle, 
            [FromForm] string role, 
            [FromForm] string response,
            [FromForm] string? command = null)
        {
            if (string.IsNullOrEmpty(windowTitle) || string.IsNullOrEmpty(role) || string.IsNullOrEmpty(response))
            {
                return BadRequest(new { success = false, error = "windowTitle, role, and response are required" });
            }

            var (number, targetWindowTitle, targetRole, enqueued) = _cursorService.AddMessageByRole(windowTitle, role, command, response);
            
            // Activate window and type the message (like screenshot but without image)
            var typed = await _cursorService.TypeMessageToCursorAsync(windowTitle, role, response);
            if (!typed)
            {
                _logger.LogWarning("Failed to type message to Cursor window '{WindowTitle}'", windowTitle);
            }
            
            // Send to Telegram
            await _telegramService.SendCursorMessageAsync($"{windowTitle} ({role})", command ?? "", response, number);
            
            _logger.LogInformation("Message stored for '{WindowTitle}' (role: {Role}) as #{Number}", windowTitle, role, number);
            return Ok(new { 
                success = true, 
                number, 
                windowTitle,
                role,
                targetWindowTitle, 
                targetRole,
                enqueuedCommand = enqueued,
                typed = typed
            });
        }


    }
}
