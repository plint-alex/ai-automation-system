# AutomationAPI MCP Server v3.4

A standalone Model Context Protocol (MCP) server that provides web automation, process management, and SSH capabilities through a standardized MCP interface. Features advanced screenshot auto-paste functionality, session-based web automation, and timeout support for process operations.

## 🚀 Quick Start

### Running the MCP Server

```bash
# Navigate to the AutomationAPI directory
cd "D:\- Work\Новактив\git\AutomationAPI"

# Run the MCP server
dotnet run --project AutomationAPI.MCP
```

Or build and run the published executable:

```bash
# Build the MCP server
dotnet publish AutomationAPI.MCP -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

# Run the published executable
cd AutomationAPI.MCP\bin\Release\net9.0\win-x64\publish
.\AutomationAPI.MCP.exe
```

The MCP server will start and be ready to accept connections from MCP clients.

## 🎯 Role-Based Targeting

The MCP server supports role-based targeting for screenshots and other operations, allowing you to send content to specific registered Cursor windows based on their assigned roles.

### How It Works

1. **Registration**: Cursor windows register with specific roles using the `register` tool
2. **Targeting**: Operations can target specific roles or fall back to the first available window
3. **Fallback**: If no role is specified or the role is not found, the system uses the first registered window

### Screenshot Targeting

Screenshots can be targeted to specific roles:

```json
{
  "tool": "web_screenshot",
  "arguments": {
    "fullPage": true,
    "prompt": "Check this UI",
    "role": "developer"
  }
}
```

### Role Registration

```json
{
  "tool": "register",
  "arguments": {
    "role": "developer"
  }
}
```

### Benefits

- **Multi-window workflows**: Send screenshots to different Cursor instances based on their role
- **Automatic fallback**: No need to specify roles if you only have one registered window
- **Flexible targeting**: Mix role-based and fallback targeting as needed

## 🛠️ Available Tools

### Process Management

#### `process_start`
Start a new process with stdin/stdout/stderr redirection.

**Parameters:**
- `processId` (required): Unique identifier for the process
- `fileName` (required): Executable file name or path
- `arguments` (optional): Command line arguments

**Example:**
```json
{
  "processId": "my-process",
  "fileName": "cmd.exe",
  "arguments": "/c echo hello world"
}
```

#### `process_start_powershell`
Start an interactive PowerShell session with advanced timeout support.

**Parameters:**
- `processId` (optional): Unique identifier for the process (auto-generated if not provided)
- `workingDirectory` (optional): Working directory for the PowerShell session
- `useLegacy` (optional): Use Windows PowerShell instead of PowerShell Core (default: false)
- `timeoutSeconds` (optional): Timeout in seconds to wait for command completion (default: 0 - no wait)

**Example:**
```json
{
  "processId": "pwsh-session",
  "workingDirectory": "C:\\",
  "useLegacy": false,
  "timeoutSeconds": 10
}
```

#### `process_send_input`
Send input to a process's stdin with optional timeout for output waiting.

**Parameters:**
- `processId` (required): Process identifier
- `text` (required): Text to send
- `addNewline` (optional): Add newline after text (default: true)
- `timeoutSeconds` (optional): Timeout in seconds to wait for output after sending input (default: 0)

**Example:**
```json
{
  "processId": "pwsh-session",
  "text": "Get-Process | Select-Object Name, CPU",
  "addNewline": true,
  "timeoutSeconds": 5
}
```

#### `process_get_output`
Get output from a process (stdout and stderr) with optional timeout for completion.

**Parameters:**
- `processId` (required): Process identifier
- `timeoutSeconds` (optional): Timeout in seconds to wait for output (default: 0)

**Example:**
```json
{
  "processId": "pwsh-session",
  "timeoutSeconds": 10
}
```

#### `process_stop`
Stop a running process.

**Parameters:**
- `processId` (required): Process identifier
- `force` (optional): Force kill the process (default: false)

**Example:**
```json
{
  "processId": "pwsh-session",
  "force": false
}
```

#### `process_list`
List all managed processes.

**Parameters:** None

### Web Automation

#### `web_create_session`
Create a new web automation session (required before other web operations).

**Parameters:** None

**Example:**
```json
{}
```

#### `web_navigate`
Navigate to a URL using browser automation.

**Parameters:**
- `url` (required): URL to navigate to
- `waitSeconds` (optional): Seconds to wait after navigation (default: 2)

**Example:**
```json
{
  "url": "https://www.google.com",
  "waitSeconds": 3
}
```

#### `web_click`
Click elements on webpage.

**Parameters:**
- `selector` (required): CSS selector for the element to click

**Example:**
```json
{
  "selector": "#search-button"
}
```

#### `web_fill_field`
Fill form fields.

**Parameters:**
- `selector` (required): CSS selector for the field to fill
- `value` (required): Value to fill into the field

**Example:**
```json
{
  "selector": "#search-input",
  "value": "AutomationAPI"
}
```

#### `web_execute_script`
Execute JavaScript on page.

**Parameters:**
- `script` (required): JavaScript code to execute
- `waitSeconds` (optional): Seconds to wait after execution (default: 1)

**Example:**
```json
{
  "script": "document.title = 'Modified Title';",
  "waitSeconds": 2
}
```

#### `web_screenshot`
Take screenshot with auto-paste to Cursor.

**Parameters:**
- `fullPage` (optional): Capture full page (default: false)
- `prompt` (optional): Optional prompt for AI analysis
- `role` (optional): Role to send screenshot to. If not specified, sends to first registered window

**Example:**
```json
{
  "fullPage": true,
  "prompt": "Analyze this webpage layout",
  "role": "developer"
}
```

#### `web_get_page_info`
Get current page information (title, URL).

**Parameters:** None

#### `web_close_session`
Close the current web automation session.

**Parameters:** None

### SSH Operations

#### `ssh_run`
Execute commands on remote servers via SSH.

**Parameters:**
- `host` (required): Hostname or IP
- `user` (required): SSH username
- `command` (required): Command to run on remote
- `port` (optional): SSH port (default: 22)
- `password` (optional): Password (use with plink)
- `privateKeyPath` (optional): Private key path on host
- `timeoutSeconds` (optional): Timeout in seconds (default: 120)
- `usePlink` (optional): Use PuTTY plink (supports -pw)
- `strictHostKeyChecking` (optional): Require strict host key checking
- `hostKeyFingerprint` (optional): Server host key fingerprint for plink -hostkey

#### `ssh_fingerprint`
Get SSH host key fingerprint.

**Parameters:**
- `host` (required): Hostname or IP
- `port` (optional): SSH port (default: 22)

### Cursor Integration

#### `register`
Register this Cursor window with a role for messaging.

**Parameters:**
- `role` (required): Role in the development process (e.g., 'developer', 'tester', 'team-lead', 'analyst')
- `windowTitle` (optional): Window title to register with (auto-detected if not provided)

#### `unregister`
Unregister this Cursor window from the API.

**Parameters:** None

#### `list_registered`
List all currently registered Cursor windows with their roles and message counts.

**Parameters:** None

#### `post_assistant_message`
Post AI response and command to API for routing to another Cursor window.

**Parameters:**
- `response` (required): AI response text
- `command` (optional): Command to send to another Cursor window

#### `get_messages`
Get and delete all messages for the currently registered Cursor window.

**Parameters:** None

## 🌐 Web Automation Workflow

The web automation system now uses session-based management for better state persistence:

### Basic Workflow

1. **Create Session:**
   ```json
   {
     "tool": "web_create_session"
   }
   ```

2. **Navigate to URL:**
   ```json
   {
     "tool": "web_navigate",
     "arguments": {
       "url": "https://www.google.com",
       "waitSeconds": 3
     }
   }
   ```

3. **Interact with Page:**
   ```json
   {
     "tool": "web_fill_field",
     "arguments": {
       "selector": "#search-input",
       "value": "AutomationAPI"
     }
   }
   ```

4. **Take Screenshot with Auto-Paste:**
   
   **Full page screenshot with grid (for measuring coordinates):**
   ```json
   {
     "tool": "web_screenshot",
     "arguments": {
       "grid": true,
       "prompt": "Analyze this search results page",
       "role": "developer"
     }
   }
   ```
   
   **Cropped screenshot without grid (for content extraction):**
   ```json
   {
     "tool": "web_screenshot",
     "arguments": {
       "x1": 100,
       "y1": 200,
       "x2": 500,
       "y2": 600,
       "grid": false,
       "prompt": "Extract information from this section"
     }
   }
   ```

5. **Close Session:**
   ```json
   {
     "tool": "web_close_session"
   }
   ```

### Session Management

- **Automatic Session Creation**: If no session exists, `web_navigate` will automatically create one
- **Session Persistence**: Sessions persist across multiple tool calls
- **State Management**: Each session maintains its own browser state and page context
- **Resource Cleanup**: Always close sessions when done to free up browser resources

### Screenshot Auto-Paste

The screenshot functionality now automatically:
1. Captures the screenshot (full page or cropped)
2. Adds rulers with numbers (always present) showing absolute coordinates
3. Conditionally adds grid lines (every 50px, 1px width) if `grid=true`
4. Copies it to the clipboard
5. Activates the Cursor window
6. Pastes the screenshot to the chat input
7. Adds an optional AI analysis prompt
8. Sends the message

**Usage Workflow:**
1. **First**: Take a full page screenshot with `grid=true` to see the entire site and measure element coordinates using the rulers
2. **Then**: Take cropped screenshots with `grid=false` to extract clean content from specific areas using the coordinates identified in step 1

**Key Features:**
- **Rulers**: Always present with numbers showing absolute coordinates (numbers every 100px)
- **Grid lines**: Only shown when `grid=true`, drawn every 50px with 1px width through the image content
- **Full page**: Omit coordinates (or use 0,0,0,0) for full page screenshots
- **Cropped**: Provide x1, y1, x2, y2 coordinates for specific regions

## 🔧 PowerShell Timeout Behavior

The PowerShell process management includes advanced timeout functionality:

### Timeout = 0 (Default)
- Returns immediately with current output
- No waiting for command completion
- Process continues running in background

### Timeout > 0
- Waits up to timeout seconds for command completion
- Returns complete output if command finishes within timeout
- Returns partial output if command still running after timeout
- Process continues running after timeout

### Example Workflow

1. **Start PowerShell with timeout:**
   ```json
   {
     "processId": "test-session",
     "timeoutSeconds": 5
   }
   ```

2. **Send long-running command:**
   ```json
   {
     "processId": "test-session",
     "text": "for ($i = 1; $i -le 10; $i++) { Write-Host \"Line $i\"; Start-Sleep -Seconds 1 }"
   }
   ```

3. **Get output (partial after 5 seconds):**
   ```json
   {
     "processId": "test-session"
   }
   ```

4. **Continue getting output as process runs:**
   - Each call returns accumulated output
   - Process status shows "Running" until completion
   - Can get complete output when process finishes

## 📋 Process Status

All process operations return status information:

- **Success**: Boolean indicating if operation succeeded
- **IsRunning**: Boolean indicating if process is still running
- **Output**: Combined stdout and stderr output
- **Error**: Error message if operation failed

## 🔍 Debugging

### Console Logs
Use `web_get_console_logs` to get detailed console logs including debug information.

### Network Requests
Use `web_get_network_requests` to get all network requests made by the browser.

### Console Errors
Use `web_get_console_errors` to get console errors only.

## 🚨 Error Handling

The MCP server provides comprehensive error handling:

- **Process not found**: Returns error when trying to interact with non-existent process
- **Process already stopped**: Returns error when trying to interact with stopped process
- **Invalid parameters**: Returns validation errors for malformed requests
- **Timeout exceeded**: Returns partial results when timeout is reached

## 📊 Performance Considerations

- **Process Management**: Processes continue running until explicitly stopped
- **Memory Usage**: Output is accumulated in memory, consider stopping long-running processes
- **Concurrent Processes**: Multiple processes can run simultaneously
- **Resource Cleanup**: Use `process_stop` to clean up resources

## 🔐 Security

- **Process Isolation**: Each process runs in its own context
- **Input Validation**: All inputs are validated before processing
- **Error Sanitization**: Error messages are sanitized to prevent information leakage
- **Resource Limits**: Consider implementing resource limits for production use

## 🏗️ Architecture

The MCP server is built using:

- **.NET 9.0**: Latest .NET framework
- **Clean Architecture**: Proper separation of concerns
- **Dependency Injection**: Constructor injection for all dependencies
- **Shared Library**: Common models and interfaces from AutomationAPI.Shared
- **MCP Protocol**: Standard Model Context Protocol implementation

## 📁 Project Structure

```
AutomationAPI.MCP/
├── AutomationAPI.MCP.csproj    # Project file
├── AutomationAPIMcpServer.cs   # Core MCP server implementation
├── AutomationAPIMcpServerProgram.cs  # Entry point and tool handling
└── Program.cs                  # Additional program logic
```

## 🔧 Configuration

The MCP server uses configuration from `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Warning",
      "Microsoft.Hosting.Lifetime": "Information"
    }
  },
  "ProcessManagement": {
    "DefaultTimeout": 30,
    "MaxConcurrentProcesses": 10
  }
}
```

## 🚀 Deployment

### Development
```bash
dotnet run --project AutomationAPI.MCP
```

### Production
```bash
dotnet publish AutomationAPI.MCP -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The published executable will be in `AutomationAPI.MCP\bin\Release\net9.0\win-x64\publish\AutomationAPI.MCP.exe`

---

**Version**: 3.3  
**MCP Protocol**: Model Context Protocol  
**Framework**: .NET 9.0  
**Platform**: Windows (x64)  
**Repository**: AutomationAPI
