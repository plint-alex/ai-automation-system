using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace AutomationAPI.Services
{
    public class TelegramService
    {
        private readonly ITelegramBotClient? _botClient;
        private readonly string _chatId;
        private readonly bool _enabled;
        private readonly ILogger<TelegramService> _logger;

        public TelegramService(string botToken, string chatId, bool enabled, ILogger<TelegramService> logger)
        {
            _enabled = enabled;
            _chatId = chatId;
            _logger = logger;
            
            if (_enabled && !string.IsNullOrEmpty(botToken))
            {
                _botClient = new TelegramBotClient(botToken);
                _logger.LogInformation("Telegram bot client initialized");
            }
            else
            {
                _logger.LogWarning("Telegram bot disabled or token not provided");
            }
        }

        public async Task<bool> SendMessageAsync(string message)
        {
            if (!_enabled || _botClient == null || string.IsNullOrEmpty(_chatId))
            {
                _logger.LogDebug("Telegram send skipped - disabled or not configured");
                return false;
            }

            try
            {
                var chatIdLong = long.Parse(_chatId);
                await _botClient.SendTextMessageAsync(chatIdLong, message);
                _logger.LogInformation("Message sent to Telegram successfully");
                return true;
            }
            catch (ApiRequestException ex)
            {
                _logger.LogError(ex, "Telegram API error: {Message}", ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Telegram send error: {Message}", ex.Message);
                return false;
            }
        }

        public async Task<bool> SendCursorMessageAsync(string processId, string command, string response, int messageNumber)
        {
            var message = $"🤖 **Cursor AI Assistant Message**\n\n" +
                         $"🆔 Process ID: {processId}\n" +
                         $"📝 Command: {command}\n" +
                         $"🔢 Message #: {messageNumber}\n" +
                         $"⏰ Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n\n" +
                         $"💬 Response:\n{response}";

            return await SendMessageAsync(message);
        }

        public async Task<bool> SendCursorMoveEndMessageAsync(string processId, string command, string details = "")
        {
            var message = $"🎯 **Cursor Move Complete**\n\n" +
                         $"🆔 Process ID: {processId}\n" +
                         $"📝 Command: {command}\n" +
                         $"⏰ Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
            
            if (!string.IsNullOrEmpty(details))
            {
                message += $"\n📝 Details: {details}";
            }

            return await SendMessageAsync(message);
        }
    }
}
