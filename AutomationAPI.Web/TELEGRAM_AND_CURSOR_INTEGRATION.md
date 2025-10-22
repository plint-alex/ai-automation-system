# Telegram and Cursor Integration

This document explains the new Telegram integration and Cursor command functionality added to the AutomationAPI project.

## Features Added

### 1. Telegram Integration
- **Automatic Telegram Notifications**: All `post_assistant_message` calls now automatically send formatted messages to Telegram
- **Manual Telegram Messages**: New `send_to_telegram` MCP tool for custom messages
- **Configuration**: Supports both environment variables and appsettings.json configuration

### 2. Cursor Command Functionality
- **Auto Screenshot Command**: New `auto_screenshot_command` MCP tool (without image, shows popup instead)
- **Cursor Command Forwarding**: New `send_cursor_command` MCP tool for sending commands to other Cursor processes
- **Popup Notifications**: New `show_popup` MCP tool for user notifications

## Configuration

### Environment Variables (Recommended)
```bash
set TELEGRAM_BOT_TOKEN=your-bot-token
set TELEGRAM_CHAT_ID=your-chat-id
set TELEGRAM_ENABLED=true
```

### appsettings.json
```json
{
  "TelegramBot": {
    "BotToken": "your-bot-token",
    "ChatId": "your-chat-id",
    "Enabled": true
  }
}
```

## New MCP Tools

### 1. `show_popup`
Shows a popup window (like auto screenshot but without image)
```json
{
  "text": "Message to display",
  "title": "Optional title"
}
```

### 2. `send_cursor_command`
Send command to another cursor process
```json
{
  "command": "command to send",
  "targetProcessId": "optional target process ID"
}
```

### 3. `auto_screenshot_command`
Execute auto screenshot command (without image)
```json
{
  "targetProcessId": "optional target process ID"
}
```

### 4. `send_to_telegram`
Send message to Telegram
```json
{
  "message": "message to send"
}
```

## How It Works

### Post Assistant Message Flow
1. **Message Storage**: Stores message with unique number and timestamp
2. **Telegram Notification**: Automatically sends formatted message to Telegram
3. **Command Forwarding**: Forwards command to other Cursor processes (if any registered)
4. **Return Values**: Returns process ID, message number, and target process info

### Command Forwarding
- When a message is posted, the system looks for other registered Cursor processes
- Commands are forwarded to the closest process ID (minimal difference)
- Commands include the original command plus "check response by process id X"

## API Endpoints

### New Endpoints Added
- `POST /api/cursor/show-popup` - Show popup window
- `POST /api/cursor/send-command` - Send cursor command
- `POST /api/cursor/auto-screenshot` - Auto screenshot command
- `POST /api/cursor/send-telegram` - Send to Telegram

## Testing

### Test the Integration
1. **Restart the MCP server** to pick up new tools
2. **Configure Telegram** settings in appsettings.Development.json
3. **Test with post_assistant_message** - should now send to Telegram
4. **Test new MCP tools** once server is restarted

### Expected Behavior
- All `post_assistant_message` calls should now send to Telegram
- Commands should be forwarded to other Cursor processes
- New MCP tools should be available after server restart

## Implementation Details

### Services Added
- `TelegramService` - Handles Telegram bot integration
- `CursorCommandService` - Handles cursor command execution and popups

### Dependencies Added
- `Telegram.Bot` NuGet package (version 19.0.0)

### Files Modified
- `AutomationAPI.csproj` - Added Telegram.Bot package
- `Program.cs` - Registered new services
- `Controllers/CursorController.cs` - Added new endpoints and Telegram integration
- `AutomationAPIMcpServer.cs` - Added new MCP tool methods
- `AutomationAPIMcpServerProgram.cs` - Added new tool definitions and handlers
- `appsettings.json` - Added Telegram configuration
- `appsettings.Development.json` - Added Telegram credentials

## Next Steps

1. **Restart the MCP server** to enable new tools
2. **Test the integration** with the new MCP tools
3. **Configure your Telegram bot** if not already done
4. **Verify command forwarding** works with multiple Cursor processes

The integration is now complete and ready for testing!
