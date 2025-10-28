# AutomationAPI v3.5 - Quick Start Guide

Get up and running with AutomationAPI v3.5 in minutes! This guide covers the essential features and workflows including PDF/HTML conversion, file downloads, and interactive SSH sessions.

## 🚀 Quick Setup

### 1. Prerequisites
- .NET 9.0 SDK
- Google Chrome browser
- Windows OS
- (Optional) PDF conversion tools: pdf2htmlEX, pdftohtml, wkhtmltopdf, weasyprint, or puppeteer

### 2. Clone and Build
```bash
git clone <repository-url>
cd AutomationAPI
dotnet restore
dotnet build
```

### 3. Start Services
```bash
# Terminal 1: Start Web API
cd AutomationAPI.Web
dotnet run

# Terminal 2: Start MCP Server
cd AutomationAPI.MCP
dotnet run
```

## 🌐 Web Automation with Auto-Paste

### Using MCP Tools (Recommended)

1. **Create a web session:**
   ```json
   {
     "tool": "web_create_session"
   }
   ```

2. **Navigate to a website:**
   ```json
   {
     "tool": "web_navigate",
     "arguments": {
       "url": "https://www.google.com",
       "waitSeconds": 3
     }
   }
   ```

3. **Take a screenshot with auto-paste:**
   ```json
   {
     "tool": "web_screenshot",
     "arguments": {
       "fullPage": true,
       "prompt": "Analyze this webpage"
     }
   }
   ```

4. **Close the session:**
   ```json
   {
     "tool": "web_close_session"
   }
   ```

### Using REST API

1. **Create session:**
   ```bash
   curl -X POST http://localhost:7000/api/web/sessions
   ```

2. **Navigate to URL:**
   ```bash
   curl -X POST http://localhost:7000/api/web/sessions/{sessionId}/navigate \
     -d "url=https://www.google.com&waitSeconds=3"
   ```

3. **Take screenshot with auto-paste:**
   ```bash
   curl -X POST http://localhost:7000/api/web/sessions/{sessionId}/screenshot \
     -d "fullPage=true&prompt=Analyze this webpage"
   ```

4. **Close session:**
   ```bash
   curl -X DELETE http://localhost:7000/api/web/sessions/{sessionId}
   ```

## 🔧 Process Management

### PowerShell with Timeout

1. **Start PowerShell session:**
   ```json
   {
     "tool": "process_start_powershell",
     "arguments": {
       "processId": "my-pwsh",
       "timeoutSeconds": 10
     }
   }
   ```

2. **Send command with timeout:**
   ```json
   {
     "tool": "process_send_input",
     "arguments": {
       "processId": "my-pwsh",
       "text": "Get-Process | Select-Object Name, CPU | Sort-Object CPU -Descending",
       "addNewline": true,
       "timeoutSeconds": 5
     }
   }
   ```

3. **Get output with timeout:**
   ```json
   {
     "tool": "process_get_output",
     "arguments": {
       "processId": "my-pwsh",
       "timeoutSeconds": 10
     }
   }
   ```

4. **Stop process:**
   ```json
   {
     "tool": "process_stop",
     "arguments": {
       "processId": "my-pwsh"
     }
   }
   ```

### Regular Process

1. **Start process:**
   ```json
   {
     "tool": "process_start",
     "arguments": {
       "processId": "my-cmd",
       "fileName": "cmd.exe",
       "arguments": "/c dir"
     }
   }
   ```

2. **Get output:**
   ```json
   {
     "tool": "process_get_output",
     "arguments": {
       "processId": "my-cmd"
     }
   }
   ```

## 🌐 Complete Web Automation Workflow

Here's a complete example of automating a web search:

### Step 1: Create Session
```json
{
  "tool": "web_create_session"
}
```

### Step 2: Navigate to Google
```json
{
  "tool": "web_navigate",
  "arguments": {
    "url": "https://www.google.com",
    "waitSeconds": 3
  }
}
```

### Step 3: Fill Search Field
```json
{
  "tool": "web_fill_field",
  "arguments": {
    "selector": "input[name='q']",
    "value": "AutomationAPI .NET"
  }
}
```

### Step 4: Click Search Button
```json
{
  "tool": "web_click",
  "arguments": {
    "selector": "input[name='btnK']"
  }
}
```

### Step 5: Take Screenshot with Analysis
```json
{
  "tool": "web_screenshot",
  "arguments": {
    "fullPage": true,
    "prompt": "Analyze these search results for AutomationAPI"
  }
}
```

### Step 6: Close Session
```json
{
  "tool": "web_close_session"
}
```

## 🔧 PowerShell Automation Example

### Long-Running Command with Timeout

1. **Start PowerShell with timeout:**
   ```json
   {
     "tool": "process_start_powershell",
     "arguments": {
       "processId": "long-task",
       "timeoutSeconds": 30
     }
   }
   ```

2. **Send long-running command:**
   ```json
   {
     "tool": "process_send_input",
     "arguments": {
       "processId": "long-task",
       "text": "for ($i = 1; $i -le 10; $i++) { Write-Host \"Processing item $i\"; Start-Sleep -Seconds 2 }"
     }
   }
   ```

3. **Get partial output (after 30 seconds):**
   ```json
   {
     "tool": "process_get_output",
     "arguments": {
       "processId": "long-task"
     }
   }
   ```

4. **Continue getting output as it runs:**
   - Repeat step 3 to get accumulated output
   - Process continues running until explicitly stopped

## 🎯 Key Features

### Screenshot Auto-Paste
- Screenshots are automatically pasted to Cursor chat
- Optional AI analysis prompts
- Automatic Cursor window activation
- Supports full-page and viewport screenshots

### Session Management
- Web automation uses persistent sessions
- Sessions maintain browser state across requests
- Automatic session creation when needed
- Explicit session cleanup required

### Process Management
- Interactive console application support
- PowerShell integration with timeout support
- Real-time input/output handling
- Process status monitoring

### MCP Integration
- Full MCP protocol support
- Tool-based interface for AI integration
- Comprehensive error handling
- Cross-platform compatibility

## 🚨 Common Issues

### Web Automation Issues

**Problem**: "Session not found or inactive"
**Solution**: Create a session first with `web_create_session`

**Problem**: Screenshot not pasting to Cursor
**Solution**: Ensure Cursor is running and visible, try with `fullPage: true`

### Process Management Issues

**Problem**: Process not starting
**Solution**: Check file path and permissions, ensure executable exists

**Problem**: No output from PowerShell
**Solution**: Use `timeoutSeconds > 0` for long-running commands

### PDF Conversion Issues

**Problem**: "No PDF to HTML conversion tool available"
**Solution**: Install pdf2htmlEX or pdftohtml

**Problem**: "No HTML to PDF conversion tool available"
**Solution**: Install wkhtmltopdf, weasyprint, or puppeteer

### MCP Server Issues

**Problem**: "HTTP Request Error: No connection could be made"
**Solution**: Ensure Web API is running on port 7000

**Problem**: Tools not recognized
**Solution**: Check MCP server is running and properly connected

## 📚 Next Steps

1. **Read the full [API Documentation](API_DOCUMENTATION.md)** for complete reference
2. **Check the [Testing Guide](TESTING_GUIDE.md)** for testing best practices
3. **Explore [MCP Server Guide](MCP_SERVER_README.md)** for advanced MCP usage
4. **Review [Architecture Overview](ARCHITECTURE.md)** for system design

## 🆘 Getting Help

- Check the [API Documentation](API_DOCUMENTATION.md) for detailed examples
- Review the [Testing Guide](TESTING_GUIDE.md) for debugging tips
- Create an issue in the repository for bugs or feature requests
- Check the logs for detailed error information

---

**Version**: 3.5  
**Last Updated**: 2024-12-28  
**Quick Start**: 5 minutes to first automation!

