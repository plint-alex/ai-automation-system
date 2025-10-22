# Role-Based Cursor Window Management System

## Overview

This system replaces the old PID-based approach with a **pure role-based approach** for managing multiple Cursor instances. Instead of tracking by process ID and assigned numbers, we now identify Cursor instances by their **window title** and **role in the development process**.

**Key principle**: No automatic registration - you must explicitly call the `mcp_automation-api-mcp_register` tool with a role before sending messages.

## Key Changes

### 1. No Environment Variables Needed

The MCP server **no longer uses environment variables** for window detection:
- ❌ Removed `CURSOR_WINDOW_TITLE` (would be the same for all MCP instances from same Cursor process)
- ❌ Removed `CURSOR_ROLE` (set via the register tool instead)

### 2. Dynamic Window Title Detection (On Register)

When you call the `register` tool:
- Gets the **current foreground window** at that moment
- Walks up the process tree to find the Cursor process
- Validates that the foreground window belongs to that Cursor process
- Captures its exact window title
- **No fallbacks** - if detection fails, registration returns an error

### 3. Explicit Registration via Tool

**No automatic registration** - you must explicitly register:

```
Tool: mcp_automation-api-mcp_register
Parameter: role="developer"
```

This calls:
```http
POST /api/cursor/register
windowTitle=Cursor Settings - New-CRM-Documentation - Cursor
role=developer
```

**Old PID-based API**: ❌ Removed completely

### 4. Message Routing by Role

When a message with a command is posted:
1. System finds another registered Cursor window (different from the source)
2. Activates that window by **exact title match**
3. Types the command into the chat
4. **No fallbacks** - if the exact window isn't found, command is NOT sent

### 5. Removed Functionality

- ❌ **Removed**: Number assignment system (completely)
- ❌ **Removed**: PID-to-number mapping (completely)
- ❌ **Removed**: Fallback window activation logic
- ❌ **Removed**: Old PID-based API (completely)
- ❌ **Removed**: `CURSOR_ROLE` environment variable
- ❌ **Removed**: Automatic registration on MCP start
- ❌ **Removed**: `processId` parameter from `PostAssistantMessage`
- ⚠️ **Deprecated**: `GetResponsesByProcessId` and `DrainCommandsForProcess` tools (use role-based storage instead)

## API Reference

### Register Tool

**MCP Tool:** `mcp_automation-api-mcp_register`

**Parameters:**
- `role` (string, required): Role name (e.g., "developer", "tester", "team-lead")

**What it does:**
1. Detects the foreground Cursor window title at the time of call
2. Registers with the API server
3. Sets up auto-unregister on exit

**Response:**
```json
{
  "success": true,
  "data": "{\"success\":true,\"windowTitle\":\"New-CRM-Documentation - Cursor\",\"role\":\"developer\"}"
}
```

**Error if window title not detected:**
```json
{
  "success": false,
  "error": "Could not detect Cursor window title. Ensure a Cursor window is in the foreground when calling register."
}
```

### List Registered Tool

**MCP Tool:** `mcp_automation-api-mcp_list_registered`

**Parameters:** None

**What it does:**
- Returns all currently registered Cursor windows with their roles, message counts, and command counts

**Response:**
```json
{
  "success": true,
  "data": "{\"success\":true,\"count\":2,\"registered\":[{\"windowTitle\":\"New-CRM-Documentation - Cursor\",\"role\":\"developer\",\"messageCount\":0,\"commandCount\":0},{\"windowTitle\":\"Cursor Settings - Untitled (Workspace) - Cursor\",\"role\":\"tester\",\"messageCount\":0,\"commandCount\":0}]}"
}
```

### HTTP API: Register Cursor Window

**Endpoint:** `POST /api/cursor/register`

**Parameters:**
- `windowTitle` (string, required): Exact window title
- `role` (string, required): Role name

**Response:**
```json
{
  "success": true,
  "windowTitle": "Cursor Settings - New-CRM-Documentation - Cursor",
  "role": "developer"
}
```

### Unregister Cursor Window

**Endpoint:** `POST /api/cursor/unregister`

**New Parameters:**
- `windowTitle` (string, required): Exact window title
- `role` (string, required): Must match registered role

### Post Message

**Endpoint:** `POST /api/cursor/message`

**New Parameters:**
- `windowTitle` (string, required): Source window title
- `role` (string, required): Source role
- `command` (string, optional): Command to send to another window
- `response` (string, required): Response text

**Response:**
```json
{
  "success": true,
  "number": 1,
  "windowTitle": "Cursor Settings - New-CRM-Documentation - Cursor",
  "role": "developer",
  "targetWindowTitle": "Cursor Settings - Untitled (Workspace) - Cursor",
  "targetRole": "tester",
  "enqueuedCommand": "test_command Check result by get_responses_by_process_id for Cursor Settings - New-CRM-Documentation - Cursor"
}
```

## Configuration

**No configuration needed!** Just use the standard MCP config:

```json
{
  "mcpServers": {
    "automation-api": {
      "command": "dotnet",
      "args": ["run", "--project", "AutomationAPIMcp.csproj"],
      "cwd": "D:\\path\\to\\AutomationAPI"
    }
  }
}
```

## Usage

1. **Make sure the Cursor window you want to register is in the foreground (focused)**

2. **Call the register tool:**
```
mcp_automation-api-mcp_register(role="developer")
```

3. **List all registered windows (optional):**
```
mcp_automation-api-mcp_list_registered()
```

4. **Send messages:**
```
post_assistant_message(response="Task completed", command="check_status")
```

Note: No `processId` parameter needed!

## Example Roles

- **`team-lead`**: Team leader who reviews code and assigns tasks
- **`developer`**: Primary developer writing code
- **`tester`**: QA tester running tests
- **`analyst`**: Business analyst writing requirements
- **`reviewer`**: Code reviewer
- **`devops`**: DevOps engineer managing deployments

## Behavior

### No Fallbacks

The system is **strict** about window matching:
- ✅ Exact window title match required
- ❌ No "first window found" fallback
- ❌ No "any Cursor window" fallback
- ❌ If window not found, command is NOT sent

### Logging

All operations are logged with detailed information:
```
[INFO] Environment variables: CURSOR_WINDOW_TITLE='...', CURSOR_ROLE='developer'
[INFO] Registering Cursor with windowTitle='...', role='developer'
[INFO] Looking for Cursor window with title: '...'
[INFO] Found exact match for window title: '...'
[INFO] Window activated successfully: '...'
[WARN] Window with title '...' not found
[WARN] Failed to activate target window '...' - command NOT sent
```

## Usage Flow

1. **Start MCP Server**: Window title is detected (env var or foreground)
2. **Call Register Tool**: `mcp_automation-api-mcp_register(role="developer")`
3. **Send Messages**: `post_assistant_message(response="...", command="...")` - no processId needed!
4. **Exit**: Auto-unregisters

## Migration Guide

### From PID-Based to Role-Based

**Old Code:**
```
post_assistant_message(processId="12345", response="...", command="...")
```

**New Code:**
```
// First: Register once after MCP starts
mcp_automation-api-mcp_register(role="developer")

// Then: Send messages without processId
post_assistant_message(response="...", command="...")
```

**Key Changes:**
- ❌ No more `processId` parameter in `post_assistant_message`
- ❌ No auto-registration
- ✅ Explicit `register` tool call with role
- ✅ Window title detected automatically
- ✅ All messages automatically use registered windowTitle + role

**Action Required:**
1. Remove any `CURSOR_WINDOW_TITLE` or `CURSOR_ROLE` environment variables from MCP config
2. Focus the Cursor window you want to register
3. Call `mcp_automation-api-mcp_register(role="your-role")`
4. Remove `processId` parameter from all `post_assistant_message` calls

## Troubleshooting

### "Could not detect Cursor window title"

**Cause:** No Cursor window was in the foreground when you called the register tool.

**Solution:** Focus a Cursor window (click on it to bring it to the front) and then call the register tool again.

### "Window with title '...' not found"

**Cause:** The exact window title doesn't exist or window was closed.

**Solution:**
1. Verify the window title is exactly correct (case-sensitive)
2. Ensure the window is still open and visible
3. Use the PowerShell script `find-cursor-windows.ps1` to list all Cursor windows

### "Failed to activate target window '...' - command NOT sent"

**Cause:** System found the window but couldn't bring it to foreground.

**Solution:**
1. Check if another application is preventing window activation
2. Try manually clicking the window to ensure it can be activated
3. Check Windows focus assist settings

## Files Modified

1. **AutomationAPI/AutomationAPIMcpServer.cs**
   - Added `GetForegroundWindow` API
   - Added `GetForegroundCursorWindowTitle` method
   - Updated `TryRegisterParentCursor` to use environment variables
   - Updated `PostAssistantMessage` to send windowTitle and role

2. **AutomationAPI/Controllers/CursorController.cs**
   - Updated `Register` endpoint to accept windowTitle and role
   - Updated `Unregister` endpoint to accept windowTitle and role
   - Updated `PostMessage` endpoint to accept windowTitle and role

3. **AutomationAPI/Services/CursorMessagingService.cs**
   - Added `RoleBasedCursorMessage` record
   - Added role-based storage dictionaries
   - Added `RegisterByWindowTitle` method
   - Added `UnregisterByWindowTitle` method
   - Added `AddMessageByRole` method
   - Added `SendCommandToTargetCursorByWindowTitle` method
   - Added `ActivateWindowByTitle` method (no fallbacks)

4. **AutomationAPI/find-cursor-windows.ps1**
   - PowerShell script to enumerate all Cursor windows and their children
   - Helps debugging window title issues

