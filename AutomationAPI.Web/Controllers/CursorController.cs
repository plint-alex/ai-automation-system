using AutomationAPI.Services;
using Microsoft.AspNetCore.Mvc;
using System.Linq;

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
        public ActionResult<object> Register([FromForm] long hwnd, [FromForm] string role)
        {
            if (hwnd == 0 || string.IsNullOrEmpty(role))
            {
                return BadRequest(new { success = false, error = "Both hwnd and role are required" });
            }

            var ok = _cursorService.RegisterByHwnd(hwnd, role);
            return Ok(new { success = ok, hwnd = hwnd, role = role });
        }

        [HttpPost("unregister")] 
        public ActionResult<object> Unregister([FromForm] string role)
        {
            if (string.IsNullOrEmpty(role))
            {
                return BadRequest(new { success = false, error = "role is required" });
            }

            var hwnd = _cursorService.GetHwndByRole(role);
            if (!hwnd.HasValue)
            {
                return BadRequest(new { success = false, error = $"No registered window found with role '{role}'" });
            }

            var ok = _cursorService.UnregisterByHwnd(hwnd.Value, role);
            return Ok(new { success = ok });
        }

        [HttpGet("list-registered")]
        public ActionResult<object> ListRegistered()
        {
            var registered = _cursorService.GetAllRegistered();
            return Ok(new { success = true, count = registered.Count, registered = registered });
        }

        [HttpGet("messages")]
        public ActionResult<object> GetMessages([FromQuery] string role)
        {
            if (string.IsNullOrEmpty(role))
            {
                return BadRequest(new { success = false, error = "role is required" });
            }

            var hwnd = _cursorService.GetHwndByRole(role);
            if (!hwnd.HasValue)
            {
                return BadRequest(new { success = false, error = $"No registered window found with role '{role}'" });
            }

            var messages = _cursorService.GetMessagesByHwnd(hwnd.Value, role);
            // Return only response strings, not full message objects
            var responseStrings = messages.Select(m => m.Response).ToList();
            return Ok(new { success = true, count = responseStrings.Count, messages = responseStrings });
        }

        /// <summary>
        /// Receive assistant response and associated command from MCP with process id; 
        /// If role is registered, stores message and types command to window.
        /// If role is not registered, skips storing and typing but still sends to Telegram.
        /// </summary>
        [HttpPost("message")] 
        public async Task<ActionResult<object>> PostMessage(
            [FromForm] string? role, 
            [FromForm] string response,
            [FromForm] string? command = null)
        {
            if (string.IsNullOrEmpty(response))
            {
                return BadRequest(new { success = false, error = "response is required" });
            }

            // Try to find window by role
            long? hwnd = null;
            if (!string.IsNullOrEmpty(role))
            {
                hwnd = _cursorService.GetHwndByRole(role);
            }

            int number = 0;
            long? targetHwnd = null;
            string? targetRole = null;
            bool enqueued = false;
            bool typed = false;
            bool messageStored = false;

            // Only store message and type command if we found a registered window
            if (hwnd.HasValue && !string.IsNullOrEmpty(role))
            {
                // Store message without command (command is stored as empty string)
                var result = _cursorService.AddMessageByRole(hwnd.Value, role, null, response);
                number = result.number;
                targetHwnd = result.targetHwnd;
                targetRole = result.targetRole;
                enqueued = result.enqueued;
                messageStored = true;

                // Response is only stored, not typed. Only type command or get_message instruction.
                if (!string.IsNullOrEmpty(command))
                {
                    // Type command with "Use get_message to check message." prefix
                    var commandWithPrefix = "Use get_message to check message. " + command;
                    typed = await _cursorService.TypeCommandToCursorAsync(hwnd.Value, role, commandWithPrefix);
                    if (!typed)
                    {
                        _logger.LogWarning("Failed to type command to Cursor window HWND {Hwnd}", hwnd.Value);
                    }
                }
                else
                {
                    // Type only "Use get_message to check message." when no command is provided
                    var getMessageText = "Use get_message to check message.";
                    typed = await _cursorService.TypeCommandToCursorAsync(hwnd.Value, role, getMessageText);
                    if (!typed)
                    {
                        _logger.LogWarning("Failed to type get_message instruction to Cursor window HWND {Hwnd}", hwnd.Value);
                    }
                }

                _logger.LogInformation("Message stored for HWND {Hwnd} (role: {Role}) as #{Number}", hwnd.Value, role, number);
            }
            else
            {
                _logger.LogInformation("Role '{Role}' not registered or not provided. Skipping message storage and typing, but sending to Telegram.", role ?? "(null)");
            }
            
            // Always send to Telegram, even if role is not registered
            var roleDisplay = !string.IsNullOrEmpty(role) ? role : "unknown";
            var hwndDisplay = hwnd.HasValue ? hwnd.Value.ToString() : "unknown";
            await _telegramService.SendCursorMessageAsync($"HWND {hwndDisplay} ({roleDisplay})", command ?? "", response, number);
            
            return Ok(new { 
                success = true, 
                number, 
                hwnd = hwnd,
                role,
                targetHwnd, 
                targetRole,
                enqueuedCommand = enqueued,
                typed = typed,
                messageStored = messageStored
            });
        }


    }
}
