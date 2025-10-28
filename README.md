# AutomationAPI v3.5

A comprehensive .NET 9.0 solution providing web automation, process management, SSH capabilities, and PDF/HTML conversion through both REST API and MCP (Model Context Protocol) server interfaces. Features advanced screenshot auto-paste functionality, session-based web automation, interactive SSH sessions, and comprehensive test coverage.

## Solution Structure

This solution consists of three main projects:

### 1. AutomationAPI.Shared
A shared class library containing common models, interfaces, and DTOs used across all projects.

**Key Components:**
- **Application Layer**: DTOs and interfaces for business logic
- **Domain Layer**: Entities, enums, and value objects
- **Models**: Shared data models and request/response objects

### 2. AutomationAPI.Web
A REST API built with ASP.NET Core providing web automation, process management, and SSH capabilities.

**Features:**
- Process management (start, stop, monitor, input/output)
- Web automation (Selenium WebDriver integration with session management)
- SSH command execution and file transfers
- Interactive SSH sessions for sudo prompts
- HTTP and SSH downloads with progress tracking
- PDF to HTML conversion
- HTML to PDF conversion
- Real-time process monitoring
- Enhanced process service with output persistence
- Screenshot auto-paste functionality for Cursor integration
- Session-based web automation with persistent state
- Timeout support for process input/output operations

**API Endpoints:**
- `/api/process/*` - Process management
- `/api/web/*` - Web automation
- `/api/ssh/*` - SSH operations
- `/api/download/*` - HTTP file downloads
- `/api/download/ssh/*` - SSH file downloads
- `/api/ssh/interactive/*` - Interactive SSH sessions
- `/api/pdf/*` - PDF/HTML conversion

### 3. AutomationAPI.MCP
A standalone MCP (Model Context Protocol) server that provides the same automation capabilities through the MCP protocol.

**Features:**
- Single-file executable deployment
- Cross-platform MCP protocol support
- All automation capabilities available via MCP tools (40 total tools)
- Web automation session management
- Screenshot auto-paste to Cursor chat
- Role-based Cursor messaging system
- Timeout support for process input/output operations
- Interactive SSH session management
- HTTP and SSH file downloads with progress tracking
- PDF/HTML conversion tools

## Technologies Used

- **.NET 9.0** - Latest .NET framework
- **ASP.NET Core** - Web API framework
- **Selenium WebDriver** - Web automation
- **SSH.NET** - SSH connectivity and file transfers
- **System.Management** - Process management
- **Serilog** - Structured logging
- **Swagger/OpenAPI** - API documentation
- **External PDF Tools** - pdf2htmlEX, pdftohtml, wkhtmltopdf, weasyprint, puppeteer

## Getting Started

### Prerequisites
- .NET 9.0 SDK
- Visual Studio 2022 or VS Code
- Chrome browser (for web automation)

### Building the Solution

```bash
# Clone the repository
git clone <repository-url>
cd AutomationAPI

# Restore packages
dotnet restore

# Build the solution
dotnet build

# Run the Web API
dotnet run --project AutomationAPI.Web

# Run the MCP Server
dotnet run --project AutomationAPI.MCP
```

### Running Individual Projects

**Web API:**
```bash
cd AutomationAPI.Web
dotnet run
```

**MCP Server:**
```bash
cd AutomationAPI.MCP
dotnet run
```

## Architecture

The solution follows Clean Architecture principles with clear separation of concerns:

- **Shared Library**: Common contracts and models
- **Web API**: RESTful interface with dependency injection
- **MCP Server**: Protocol-based interface for AI integration

## Key Features

### Process Management
- Start and manage external processes
- Real-time input/output handling
- Process monitoring and status tracking
- PowerShell integration
- Output persistence for completed processes
- Timeout support for input/output operations
- Configurable wait times for process completion

### Web Automation
- Selenium WebDriver integration with session management
- Page navigation and interaction
- Form filling and submission
- Screenshot capture with auto-paste to Cursor
- JavaScript execution
- Network request monitoring
- Session-based state persistence
- Automatic Cursor window activation and pasting

### SSH Operations
- Secure shell command execution
- Host key fingerprint management
- Multiple authentication methods
- Timeout handling

## Configuration

The projects use `appsettings.json` for configuration. Key settings include:

- **Process Management**: Timeout settings, output buffer sizes
- **Web Automation**: Chrome driver settings, default timeouts
- **SSH**: Default ports, authentication settings
- **Logging**: Serilog configuration

## Deployment

### Web API
Deploy as a standard ASP.NET Core application to your preferred hosting platform.

### MCP Server
The MCP server can be published as a single executable:

```bash
dotnet publish AutomationAPI.MCP -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Contributing

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Add tests if applicable
5. Submit a pull request

## License

Copyright © Novactiv 2024. All rights reserved.

## 📚 Documentation

- **[Quick Start Guide](QUICK_START_GUIDE.md)** - Get up and running in 5 minutes! 🚀
- **[API Documentation](API_DOCUMENTATION.md)** - Complete REST API and MCP tool reference
- **[Testing Guide](TESTING_GUIDE.md)** - Comprehensive testing documentation and best practices
- **[MCP Server Guide](MCP_SERVER_README.md)** - Detailed MCP server usage and configuration
- **[Architecture Overview](ARCHITECTURE.md)** - System architecture and design principles

## Support

For support and questions, please contact the development team or create an issue in the repository.
