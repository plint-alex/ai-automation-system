# AutomationAPI v3.5 - API Documentation

Comprehensive API documentation for the AutomationAPI solution including REST API endpoints and MCP tools with timeout support for process operations.

## 🆕 What's New in v3.5

### Window Activation Improvements
- **Enhanced window activation** with retry logic and verification for both screenshot and post_assistant_message operations
- **Robust activation mechanism**: Up to 5 retry attempts with foreground window verification
- **Fixed Ctrl+I issue**: Removed Ctrl+I activation that was closing the chat window unexpectedly
- **Better logging**: Detailed logging for window activation attempts and results

### Bug Fixes
- Fixed `CancelDownloadAsync` async/await warnings in both HTTP and SSH download services
- Improved error handling and logging for window activation failures

## 📋 Table of Contents

- [REST API Endpoints](#rest-api-endpoints)
- [MCP Tools](#mcp-tools)
- [Role-Based Targeting](#role-based-targeting)
- [Web Automation Sessions](#web-automation-sessions)
- [Process Management](#process-management)
- [SSH Operations](#ssh-operations)
- [Error Handling](#error-handling)
- [Authentication](#authentication)

## 🌐 REST API Endpoints

### Base URL
```
http://localhost:7000/api
```

### Process Management

#### Start Process
```http
POST /api/process/start
Content-Type: application/x-www-form-urlencoded

processId=my-process&fileName=cmd.exe&arguments=/c echo hello&runAsAdministrator=false
```

**Response:**
```json
{
  "success": true,
  "message": "Process started: cmd.exe /c echo hello (PID: 1234)",
  "processId": "my-process",
  "error": null
}
```

#### Send Input to Process
```http
POST /api/process/send-input
Content-Type: application/x-www-form-urlencoded

processId=my-process&text=dir&addNewline=true&wait=5
```

**Parameters:**
- `processId` (required): Process identifier
- `text` (required): Text to send to the process
- `addNewline` (optional): Add newline after text (default: true)
- `wait` (optional): Seconds to wait for output after sending input (default: 0)

**Response with timeout:**
```json
{
  "success": true,
  "output": "Directory listing output...",
  "isRunning": false,
  "message": "Input sent and waited 5 seconds"
}
```

#### Get Process Output
```http
GET /api/process/output/my-process?wait=10
```

**Parameters:**
- `processId` (required): Process identifier (in URL path)
- `wait` (optional): Seconds to wait for output (default: 0)

#### Stop Process
```http
POST /api/process/stop
Content-Type: application/x-www-form-urlencoded

processId=my-process&force=false
```

#### List All Processes
```http
GET /api/process/list
```

### Web Automation

#### Create Session
```http
POST /api/web/sessions
```

**Response:**
```json
{
  "success": true,
  "data": "550e8400-e29b-41d4-a716-446655440000"
}
```

#### Navigate to URL
```http
POST /api/web/sessions/{sessionId}/navigate
Content-Type: application/x-www-form-urlencoded

url=https://www.google.com&waitSeconds=3
```

#### Click Element
```http
POST /api/web/sessions/{sessionId}/click
Content-Type: application/x-www-form-urlencoded

selector=#search-button
```

#### Fill Form Field
```http
POST /api/web/sessions/{sessionId}/fill-field
Content-Type: application/x-www-form-urlencoded

selector=#search-input&value=AutomationAPI
```

#### Execute JavaScript
```http
POST /api/web/sessions/{sessionId}/execute-script
Content-Type: application/x-www-form-urlencoded

script=document.title = 'Modified Title';&waitSeconds=2
```

#### Take Screenshot with Auto-Paste
```http
POST /api/web/sessions/{sessionId}/screenshot
Content-Type: application/x-www-form-urlencoded

x1=0&y1=0&x2=0&y2=0&grid=true&prompt=Analyze this webpage layout&role=developer
```

**Parameters:**
- `x1` (integer, optional): Top-left X coordinate for cropping (absolute from full page). Omit for full page screenshot (defaults to 0).
- `y1` (integer, optional): Top-left Y coordinate for cropping (absolute from full page). Omit for full page screenshot (defaults to 0).
- `x2` (integer, optional): Bottom-right X coordinate for cropping (absolute from full page, inclusive). Omit for full page screenshot (defaults to 0).
- `y2` (integer, optional): Bottom-right Y coordinate for cropping (absolute from full page, inclusive). Omit for full page screenshot (defaults to 0).
- `grid` (boolean, optional): If true, adds red grid lines through the image every 50px with 1px width. Rulers with numbers are always present regardless of this parameter (default: false).
- `prompt` (string, optional): Optional prompt for AI analysis
- `role` (string, optional): Role to send screenshot to. If not specified, sends to first registered window

**Usage Guidelines:**
- **Full page screenshot (no coordinates or all 0):** Use to see the entire webpage layout. Use `grid=true` to measure and identify element coordinates.
- **Cropped screenshot (with x1, y1, x2, y2):** Use to focus on specific areas after identifying coordinates from a full page screenshot. Typically use `grid=false` for cleaner content extraction.
- **Grid parameter:** Use `grid=true` with full page screenshots to measure coordinates. Use `grid=false` with cropped screenshots when coordinates are already known.

**Workflow:** First take a full page screenshot with `grid=true` to see the site and measure coordinates. Then take cropped screenshots with `grid=false` to extract specific information from identified areas.

#### Get Page Information
```http
GET /api/web/sessions/{sessionId}/page-info
```

#### Close Session
```http
DELETE /api/web/sessions/{sessionId}
```

### SSH Operations

#### Execute SSH Command
```http
POST /api/ssh/run
Content-Type: application/x-www-form-urlencoded

host=192.168.1.100&user=admin&command=ls -la&port=22&wait=30
```

#### Get SSH Fingerprint
```http
POST /api/ssh/fingerprint
Content-Type: application/x-www-form-urlencoded

host=192.168.1.100&port=22
```

## 🛠️ MCP Tools

### Process Management Tools

#### `process_start`
Start a new process with stdin/stdout/stderr redirection.

**Parameters:**
- `processId` (string, required): Unique identifier for the process
- `fileName` (string, required): Executable file name or path
- `arguments` (string, optional): Command line arguments

#### `process_start_powershell`
Start an interactive PowerShell session.

**Parameters:**
- `processId` (string, optional): Unique identifier (auto-generated if not provided)
- `workingDirectory` (string, optional): Working directory
- `useLegacy` (boolean, optional): Use Windows PowerShell instead of PowerShell Core
- `wait` (integer, optional): Seconds to wait (default: 0)

#### `process_send_input`
Send input to a process's stdin with optional timeout for output waiting.

**Parameters:**
- `processId` (string, required): Process identifier
- `text` (string, required): Text to send
- `addNewline` (boolean, optional): Add newline after text (default: true)
- `wait` (integer, optional): Seconds to wait for output after sending input (default: 0)

**Example:**
```json
{
  "processId": "my-process",
  "text": "Get-Process",
  "addNewline": true,
  "wait": 5
}
```

#### `process_get_output`
Get output from a process (stdout and stderr) with optional timeout for completion.

**Parameters:**
- `processId` (string, required): Process identifier
- `wait` (integer, optional): Seconds to wait for output (default: 0)

**Example:**
```json
{
  "processId": "my-process",
  "wait": 10
}
```

#### `process_stop`
Stop a running process.

**Parameters:**
- `processId` (string, required): Process identifier
- `force` (boolean, optional): Force kill the process (default: false)

#### `process_list`
List all managed processes.

**Parameters:** None

### Web Automation Tools

#### `web_create_session`
Create a new web automation session.

**Parameters:** None

#### `web_navigate`
Navigate to a URL using browser automation.

**Parameters:**
- `url` (string, required): URL to navigate to
- `waitSeconds` (integer, optional): Seconds to wait after navigation (default: 2)

#### `web_click`
Click elements on webpage.

**Parameters:**
- `selector` (string, required): CSS selector for the element to click

#### `web_fill_field`
Fill form fields.

**Parameters:**
- `selector` (string, required): CSS selector for the field to fill
- `value` (string, required): Value to fill into the field

#### `web_execute_script`
Execute JavaScript on page.

**Parameters:**
- `script` (string, required): JavaScript code to execute
- `waitSeconds` (integer, optional): Seconds to wait after execution (default: 1)

#### `web_screenshot`
Take screenshot with auto-paste to Cursor.

**Parameters:**
- `fullPage` (boolean, optional): Capture full page (default: false)
- `prompt` (string, optional): Optional prompt for AI analysis
- `role` (string, optional): Role to send screenshot to. If not specified, sends to first registered window

#### `web_get_page_info`
Get current page information (title, URL).

**Parameters:** None

#### `web_close_session`
Close the current web automation session.

**Parameters:** None

### SSH Tools

#### `ssh_run`
Execute commands on remote servers via SSH.

**Parameters:**
- `host` (string, required): Hostname or IP
- `user` (string, required): SSH username
- `command` (string, required): Command to run on remote
- `port` (integer, optional): SSH port (default: 22)
- `password` (string, optional): Password (use with plink)
- `privateKeyPath` (string, optional): Private key path on host
- `waitSeconds` (integer, optional): Seconds to wait (default: 120)
- `usePlink` (boolean, optional): Use PuTTY plink (supports -pw)
- `strictHostKeyChecking` (boolean, optional): Require strict host key checking
- `hostKeyFingerprint` (string, optional): Server host key fingerprint for plink -hostkey

#### `ssh_fingerprint`
Get SSH host key fingerprint.

**Parameters:**
- `host` (string, required): Hostname or IP
- `port` (integer, optional): SSH port (default: 22)

### Cursor Integration Tools

#### `register`
Register this Cursor window with a role for messaging.

**Parameters:**
- `role` (string, required): Role in the development process
- `windowTitle` (string, optional): Window title to register with

#### `unregister`
Unregister this Cursor window from the API.

**Parameters:** None

#### `list_registered`
List all currently registered Cursor windows.

**Parameters:** None

#### `post_assistant_message`
Post AI response and command to API.

**Parameters:**
- `response` (string, required): AI response text
- `command` (string, optional): Command to send to another Cursor window

#### `get_messages`
Get and delete all messages for the currently registered Cursor window.

**Parameters:** None

## 🎯 Role-Based Targeting

The AutomationAPI supports role-based targeting for screenshots and other operations, allowing you to send content to specific registered Cursor windows based on their assigned roles.

### How It Works

1. **Registration**: Cursor windows register with specific roles using the `register` tool
2. **Targeting**: Operations can target specific roles or fall back to the first available window
3. **Fallback**: If no role is specified or the role is not found, the system uses the first registered window

### Screenshot Targeting

Screenshots can be targeted to specific roles:

```bash
# Send screenshot to specific role
mcp_automation-api-mcp_web_screenshot --role="developer" --fullPage=true --prompt="Check this UI"

# Send screenshot to first available window (fallback)
mcp_automation-api-mcp_web_screenshot --fullPage=true --prompt="Check this UI"
```

### Window Activation (v3.5+)

The system now uses enhanced window activation with retry logic:

- **Automatic window activation**: The target Cursor window is automatically brought to foreground
- **Retry mechanism**: Up to 5 attempts with delays to ensure successful activation
- **Foreground verification**: The system verifies that the window is actually in the foreground before pasting
- **Improved reliability**: Prevents screenshots and messages from being sent to wrong windows
- **No Ctrl+I toggle**: Removed problematic Ctrl+I activation that was closing the chat unexpectedly

### Role Registration

```bash
# Register current Cursor window with a role
mcp_automation-api-mcp_register --role="developer"

# List all registered windows and their roles
mcp_automation-api-mcp_list_registered
```

### Benefits

- **Multi-window workflows**: Send screenshots to different Cursor instances based on their role
- **Automatic fallback**: No need to specify roles if you only have one registered window
- **Flexible targeting**: Mix role-based and fallback targeting as needed

## 🌐 Web Automation Sessions

### Session Management

Web automation now uses session-based management for better state persistence:

1. **Create Session**: Call `web_create_session` or let `web_navigate` create one automatically
2. **Use Session**: All web operations use the session ID
3. **Close Session**: Call `web_close_session` when done

### Session Lifecycle

```mermaid
graph TD
    A[Create Session] --> B[Navigate to URL]
    B --> C[Interact with Page]
    C --> D[Take Screenshots]
    D --> E[Execute JavaScript]
    E --> F[Close Session]
    
    B --> B
    C --> C
    D --> D
    E --> E
```

### Session Persistence

- Sessions persist across multiple API calls
- Each session maintains its own browser state
- Sessions are identified by unique GUIDs
- Sessions must be explicitly closed to free resources

## 🔧 Process Management

### Process Lifecycle

1. **Start Process**: Create new process with unique ID
2. **Send Input**: Send commands or data to process stdin
3. **Get Output**: Retrieve stdout and stderr output
4. **Monitor Status**: Check if process is still running
5. **Stop Process**: Terminate process when done

### PowerShell Integration

PowerShell processes support advanced timeout functionality:

- **Timeout = 0**: Returns immediately with current output
- **Timeout > 0**: Waits up to timeout seconds for completion
- **Process continues running** after timeout unless explicitly stopped

## 📥 HTTP File Downloads

### Start Download
```http
POST /api/download/start
Content-Type: application/x-www-form-urlencoded

downloadId=my-download&url=https://example.com/file.zip&filePath=C:\Downloads\file.zip&waitSeconds=0
```

**Parameters:**
- `downloadId` (required): Unique identifier for the download
- `url` (required): URL to download from
- `filePath` (required): Local file path to save the download
- `waitSeconds` (optional): Seconds to wait for download completion (default: 0)

**Response:**
```json
{
  "success": true,
  "message": "Download started",
  "progress": {
    "id": "my-download",
    "url": "https://example.com/file.zip",
    "filePath": "C:\\Downloads\\file.zip",
    "status": "Starting",
    "progressPercentage": 0
  }
}
```

### Get Download Progress
```http
GET /api/download/progress/my-download?wait=30
```

**Parameters:**
- `downloadId` (required): Download identifier (in URL path)
- `wait` (optional): Seconds to wait for download completion (default: 0)

**Response:**
```json
{
  "success": true,
  "progress": {
    "id": "my-download",
    "status": "Completed",
    "progressPercentage": 100,
    "totalBytes": 1024000,
    "downloadedBytes": 1024000,
    "downloadSpeedBytesPerSecond": 512000,
    "duration": "00:00:02"
  }
}
```

### Cancel Download
```http
POST /api/download/cancel/my-download
```

### List All Downloads
```http
GET /api/download/list
```

## 📥 SSH File Downloads

SSH file downloads use **chunked transfers with base64 encoding** and **pipeline optimization** for efficient handling of large files.

### Implementation Details

- **Chunked Transfers**: Files are downloaded in 24KB chunks (~32KB base64) to stay within SSH packet size limits (~68KB)
- **Pipeline Optimization**: While decoding and writing the current chunk, the next chunk is downloaded in parallel
- **Base64 Encoding**: Remote file chunks are encoded to base64 using `dd` and `base64` commands
- **Progress Tracking**: Real-time progress updates with bytes downloaded, percentage, and speed

### Start SSH Download
```http
POST /api/ssh/download/start
Content-Type: application/x-www-form-urlencoded

downloadId=my-ssh-download&host=192.168.1.100&user=admin&password=secret&remotePath=/home/admin/file.tar.gz&localPath=C:\Downloads\file.tar.gz&waitSeconds=0
```

**Parameters:**
- `downloadId` (required): Unique identifier for the download
- `host` (required): SSH host
- `port` (optional): SSH port (default: 22)
- `user` (required): SSH username
- `password` (optional): Password for authentication
- `privateKeyPath` (optional): Private key path for authentication
- `remotePath` (required): Remote file path
- `localPath` (required): Local file path
- `wait` (optional): Seconds to wait for download completion (default: 0)
- `useManaged` (optional): Use managed SSH client (default: true)
- `strictHostKeyChecking` (optional): Require strict host key checking (default: false)
- `hostKeyFingerprint` (optional): SSH host key fingerprint

### Get SSH Download Progress
```http
GET /api/ssh/download/progress/my-ssh-download?wait=60
```

**Parameters:**
- `downloadId` (required): Download identifier (in URL path)
- `wait` (optional): Seconds to wait for download completion (default: 0)

**How wait parameter works:**
- `wait = 0`: Returns immediately with current progress
- `wait > 0`: Waits up to the specified number of seconds for download to complete or timeout
- **Download continues** in the background - the wait parameter doesn't stop the download
- Returns early if download completes successfully or fails with an error
- Returns current progress and status if timeout is reached and download is still in progress

### Cancel SSH Download
```http
POST /api/ssh/download/cancel/my-ssh-download
```

### List All SSH Downloads
```http
GET /api/ssh/download/list
```

## 📤 SSH File Uploads

SSH file uploads use **chunked transfers with base64 encoding** and **pipeline optimization** for efficient handling of large files.

### Implementation Details

- **Chunked Transfers**: Files are uploaded in 24KB chunks (~32KB base64) to stay within SSH packet size limits (~68KB)
- **Pipeline Optimization**: While uploading the current chunk, the next chunk is read and encoded in parallel
- **Base64 Encoding**: Local file chunks are encoded to base64 and appended to remote temp file using `printf`
- **Progress Tracking**: Real-time progress updates with bytes uploaded, percentage, and speed

### Start SSH Upload
```http
POST /api/ssh/upload/start
Content-Type: application/x-www-form-urlencoded

uploadId=my-ssh-upload&host=192.168.1.100&user=admin&password=secret&remotePath=/home/admin/file.tar.gz&localPath=C:\Downloads\file.tar.gz&waitSeconds=0
```

**Parameters:**
- `uploadId` (required): Unique identifier for the upload
- `host` (required): SSH host
- `port` (optional): SSH port (default: 22)
- `user` (required): SSH username
- `password` (optional): Password for authentication
- `privateKeyPath` (optional): Private key path for authentication
- `remotePath` (required): Remote file path
- `localPath` (required): Local file path
- `wait` (optional): Seconds to wait for upload completion (default: 0)
- `useManaged` (optional): Use managed SSH client (default: true)
- `strictHostKeyChecking` (optional): Require strict host key checking (default: false)
- `hostKeyFingerprint` (optional): SSH host key fingerprint

### Get SSH Upload Progress
```http
GET /api/ssh/upload/progress/my-ssh-upload?wait=60
```

**Parameters:**
- `uploadId` (required): Upload identifier (in URL path)
- `wait` (optional): Seconds to wait for upload completion (default: 0)

**How wait parameter works:**
- `wait = 0`: Returns immediately with current progress
- `wait > 0`: Waits up to the specified number of seconds for upload to complete or timeout
- **Upload continues** in the background - the wait parameter doesn't stop the upload
- Returns early if upload completes successfully or fails with an error
- Returns current progress and status if timeout is reached and upload is still in progress

### Cancel SSH Upload
```http
POST /api/ssh/upload/cancel/my-ssh-upload
```

### List All SSH Uploads
```http
GET /api/ssh/upload/list
```

## 🔌 Interactive SSH Sessions

### Start Interactive SSH Session
```http
POST /api/ssh/interactive/start
Content-Type: application/x-www-form-urlencoded

sessionId=my-ssh-session&host=192.168.1.100&user=admin&password=secret&waitSeconds=300
```

**Parameters:**
- `sessionId` (required): Unique session identifier
- `host` (required): Hostname or IP address
- `port` (optional): SSH port (default: 22)
- `user` (required): SSH username
- `password` (optional): Password for authentication
- `privateKeyPath` (optional): Private key path for authentication
- `waitSeconds` (optional): Session timeout in seconds (default: 300)

**Response:**
```json
{
  "success": true,
  "message": "SSH session started: admin@192.168.1.100:22 (PID: 1234)",
  "sessionId": "my-ssh-session"
}
```

### Send Input to SSH Session
```http
POST /api/ssh/interactive/my-ssh-session/input
Content-Type: application/x-www-form-urlencoded

text=sudo apt update&addNewline=true&wait=5
```

**Parameters:**
- `text` (required): Text to send
- `addNewline` (optional): Add newline after text (default: true)
- `wait` (optional): Seconds to wait for output after sending (default: 0)

### Get SSH Session Output
```http
GET /api/ssh/interactive/my-ssh-session/output
```

**Response:**
```json
{
  "success": true,
  "output": "Password:",
  "error": "",
  "isRunning": true,
  "sessionId": "my-ssh-session"
}
```

### Stop SSH Session
```http
POST /api/ssh/interactive/my-ssh-session/stop
```

### List All SSH Sessions
```http
GET /api/ssh/interactive/list
```

**Use Case: Handling Sudo Prompts**

```bash
# 1. Start interactive SSH session
curl -X POST http://localhost:7000/api/ssh/interactive/start \
  -d "sessionId=session1&host=192.168.1.100&user=admin&password=secret"

# 2. Send command that requires sudo
curl -X POST http://localhost:7000/api/ssh/interactive/session1/input \
  -d "text=sudo apt update&addNewline=true&wait=2"

# 3. Get output (password prompt)
curl -X GET http://localhost:7000/api/ssh/interactive/session1/output

# 4. Send password
curl -X POST http://localhost:7000/api/ssh/interactive/session1/input \
  -d "text=mypassword&addNewline=true&wait=10"

# 5. Get final output
curl -X GET http://localhost:7000/api/ssh/interactive/session1/output

# 6. Stop session
curl -X POST http://localhost:7000/api/ssh/interactive/session1/stop
```

## 📄 PDF Conversion

### Convert PDF to HTML
```http
POST /api/pdf/to-html
Content-Type: application/json

{
  "inFilePath": "C:\\Documents\\report.pdf",
  "outFilePath": "C:\\Documents\\report.html"
}
```

**Parameters:**
- `inFilePath` (required): Path to input PDF file
- `outFilePath` (optional): Path to output HTML file. If not provided, returns HTML as string

**Response:**
```json
{
  "success": true,
  "htmlContent": "<html><body>Converted PDF content</body></html>",
  "outFilePath": "C:\\Documents\\report.html"
}
```

### Convert HTML to PDF
```http
POST /api/pdf/from-html
Content-Type: application/json

{
  "inFilePath": "C:\\Documents\\report.html",
  "outFilePath": "C:\\Documents\\report.pdf"
}
```

**Parameters:**
- `inFilePath` (required): Path to input HTML file
- `outFilePath` (optional): Path to output PDF file. If not provided, defaults to same name as input with .pdf extension

**Response:**
```json
{
  "success": true,
  "outFilePath": "C:\\Documents\\report.pdf",
  "fileSizeBytes": 1024000
}
```

**Supported Tools:**
- **PDF to HTML**: pdf2htmlEX, pdftohtml
- **HTML to PDF**: wkhtmltopdf, weasyprint, puppeteer

**Prerequisites:**
Install at least one of the supported tools on your system:
- For PDF to HTML: `pdf2htmlEX` or `pdftohtml`
- For HTML to PDF: `wkhtmltopdf`, `weasyprint`, or `puppeteer`

## 🔐 Error Handling

### Common Error Responses

#### Process Not Found
```json
{
  "success": false,
  "error": "Process not found: my-process"
}
```

#### Session Not Found
```json
{
  "success": false,
  "error": "Session not found or inactive: 550e8400-e29b-41d4-a716-446655440000"
}
```

#### Invalid Parameters
```json
{
  "success": false,
  "error": "Invalid parameters: 'url' is required"
}
```

#### Timeout Exceeded
```json
{
  "success": false,
  "error": "Request timeout: Operation took longer than 30 seconds"
}
```

### HTTP Status Codes

- **200 OK**: Request successful
- **400 Bad Request**: Invalid parameters
- **404 Not Found**: Resource not found
- **500 Internal Server Error**: Server error

## 🔐 Authentication

Currently, the API does not require authentication. For production use, consider implementing:

- API key authentication
- JWT token authentication
- OAuth 2.0 integration
- Rate limiting

## 📊 Rate Limiting

Consider implementing rate limiting for production use:

- Per-IP rate limiting
- Per-session rate limiting
- Burst protection
- Request queuing

## 🚀 Performance Considerations

### Process Management
- Processes continue running until explicitly stopped
- Output is accumulated in memory
- Consider stopping long-running processes
- Multiple processes can run simultaneously

### Web Automation
- Each session uses a separate browser instance
- Sessions consume memory and CPU resources
- Close sessions when not needed
- Consider session pooling for high throughput

### SSH Operations
- SSH connections are established per request
- Consider connection pooling for frequent operations
- Implement proper timeout handling
- Use SSH key authentication when possible

## 📝 Examples

### Complete Web Automation Workflow

```bash
# 1. Create session
curl -X POST http://localhost:7000/api/web/sessions

# 2. Navigate to page
curl -X POST http://localhost:7000/api/web/sessions/{sessionId}/navigate \
  -d "url=https://www.google.com&waitSeconds=3"

# 3. Fill search field
curl -X POST http://localhost:7000/api/web/sessions/{sessionId}/fill-field \
  -d "selector=#search-input&value=AutomationAPI"

# 4. Click search button
curl -X POST http://localhost:7000/api/web/sessions/{sessionId}/click \
  -d "selector=#search-button"

# 5. Take screenshot
curl -X POST http://localhost:7000/api/web/sessions/{sessionId}/screenshot \
  -d "fullPage=true&prompt=Analyze search results&role=developer"

# 6. Close session
curl -X DELETE http://localhost:7000/api/web/sessions/{sessionId}
```

### PowerShell Process Management

```bash
# 1. Start PowerShell
curl -X POST http://localhost:7000/api/process/start \
  -d "processId=pwsh-session&fileName=pwsh.exe&arguments="

# 2. Send command
curl -X POST http://localhost:7000/api/process/send-input \
  -d "processId=pwsh-session&text=Get-Process | Select-Object Name, CPU"

# 3. Get output
curl -X GET http://localhost:7000/api/process/output/pwsh-session

# 4. Stop process
curl -X POST http://localhost:7000/api/process/stop \
  -d "processId=pwsh-session&force=false"
```

---

**Version**: 3.5  
**Last Updated**: 2024-12-28  
**Framework**: .NET 9.0  
**Platform**: Windows (x64)

## What's New in v3.5

- **PDF/HTML Conversion**: Added PDF to HTML and HTML to PDF conversion tools
- **Enhanced MCP Server**: Expanded MCP tools from 38 to 40 total tools
- **Clean Architecture**: Implemented SOLID principles, DDD, DRY, and TDD patterns
- **Comprehensive Testing**: Added unit tests for PDF conversion functionality
- **External Tool Integration**: Supports multiple PDF conversion tools (pdf2htmlEX, pdftohtml, wkhtmltopdf, weasyprint, puppeteer)

## What's New in v3.4

- **HTTP File Downloads**: Added HTTP file download functionality with progress tracking and wait parameter support
- **SSH File Downloads**: Added SSH file download functionality with chunked transfers (24KB chunks) and pipeline optimization
- **SSH File Uploads**: Added SSH file upload functionality with chunked transfers (24KB chunks) and pipeline optimization
- **Pipeline Optimization**: Both upload and download use parallel I/O operations - prepare next chunk while current one transfers
- **Interactive SSH Sessions**: Added interactive SSH session management for handling prompts like sudo password requests
- **Enhanced MCP Server**: Expanded MCP tools from 25 to 38 total tools
- **Windows-Only Warnings Fixed**: Resolved all CA1416 warnings for proper platform-specific attribute handling

