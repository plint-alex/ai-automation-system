# AutomationAPI MCP Server v2.2

A standalone Model Context Protocol (MCP) server that provides web automation, process management, and SSH capabilities through a standardized MCP interface.

## 🚀 Quick Start

### Running the MCP Server

```bash
# Navigate to the publish directory
cd "D:\- Work\Новактив\git\New-CRM-Documentation\AutomationAPI\publish\mcp-server"

# Run the MCP server
.\AutomationAPIMcp.exe
```

The MCP server will start and be ready to accept connections from MCP clients.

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
Send input to a process's stdin.

**Parameters:**
- `processId` (required): Process identifier
- `text` (required): Text to send
- `addNewline` (optional): Add newline after text (default: true)

**Example:**
```json
{
  "processId": "pwsh-session",
  "text": "Get-Process | Select-Object Name, CPU",
  "addNewline": true
}
```

#### `process_get_output`
Get output from a process (stdout and stderr).

**Parameters:**
- `processId` (required): Process identifier

**Example:**
```json
{
  "processId": "pwsh-session"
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

#### `web_navigate`
Navigate to a URL using browser automation.

**Parameters:**
- `url` (required): URL to navigate to
- `waitSeconds` (optional): Seconds to wait after navigation (default: 2)

#### `web_click`
Click elements on webpage.

**Parameters:**
- `selector` (required): CSS selector for the element to click

#### `web_fill_field`
Fill form fields.

**Parameters:**
- `selector` (required): CSS selector for the field to fill
- `value` (required): Value to fill into the field

#### `web_screenshot`
Take screenshot with auto-paste to Cursor.

**Parameters:**
- `fullPage` (optional): Capture full page (default: false)
- `prompt` (optional): Optional prompt for AI analysis

### SSH Operations

#### `ssh_run`
Execute HTTP requests like curl for web APIs.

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

---

**Version**: 2.2  
**MCP Protocol**: Model Context Protocol  
**Framework**: .NET 9.0  
**Platform**: Windows (x64)
