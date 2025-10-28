# Changelog

All notable changes to this project will be documented in this file.

## [3.5.0] - 2024-12-28

### Added
- **PDF/HTML Conversion**: Added PDF to HTML and HTML to PDF conversion tools
- **PdfConversionService**: New service implementing PDF conversion with external tool support
- **PdfConversionController**: REST API endpoints for PDF/HTML conversion
- **MCP Tools**: Added `pdf_to_html` and `html_to_pdf` MCP tools
- **Comprehensive Unit Tests**: Added 8 unit tests for PDF conversion functionality
- **Multiple Tool Support**: Supports pdf2htmlEX, pdftohtml, wkhtmltopdf, weasyprint, and puppeteer

### Changed
- **MCP Tools Count**: Increased from 38 to 40 total tools
- **API Version**: Updated to v3.5
- **Architecture**: Implemented SOLID principles, DDD, DRY, and TDD patterns for PDF conversion

### Technical Details
- **PDF to HTML**: Converts PDF files to HTML with optional file output or string return
- **HTML to PDF**: Converts HTML files to PDF with automatic output path generation
- **Tool Fallback**: Automatically tries multiple tools in order of preference
- **Error Handling**: Comprehensive error handling with detailed messages
- **File Management**: Automatic directory creation and path validation

### Prerequisites
- Install at least one supported external tool for PDF conversion functionality

## [3.4.0] - 2024-12-28

### Added
- **HTTP File Downloads**: Added HTTP file download functionality with progress tracking and wait parameter support
- **SSH File Downloads**: Added SSH file download functionality with chunked progress tracking for large files
- **Interactive SSH Sessions**: Added interactive SSH session management for handling prompts like sudo password requests
- **Enhanced MCP Server**: Expanded MCP tools from 25 to 38 total tools
- **Windows-Only Warnings Fixed**: Resolved all CA1416 warnings for proper platform-specific attribute handling
- **Enhanced Process Controller**: Updated REST API to support timeout parameters for process input/output operations
- **Timeout Configuration**: Configurable timeout settings for process operations with default value of 0 (no timeout)
- **Process Output Waiting**: Ability to wait for process completion with specified timeout duration
- **Comprehensive Timeout Tests**: Added unit tests for timeout functionality in both MCP server and Web API

### Changed
- **Process Input API**: Enhanced to accept `timeoutSeconds` parameter for waiting after sending input
- **Process Output API**: Enhanced to accept `timeoutSeconds` parameter for waiting for process completion
- **MCP Tool Definitions**: Updated tool schemas to include timeout parameters with proper descriptions
- **Process Service**: Enhanced `EnhancedProcessService` with `GetOutputWithTimeoutAsync` method

### Technical Details
- **Timeout Implementation**: Uses `Task.Delay` with configurable timeout for process completion waiting
- **Backward Compatibility**: All timeout parameters default to 0, maintaining existing behavior
- **Process State Management**: Timeout functionality works with both running and completed processes
- **Error Handling**: Proper timeout handling with graceful fallback to current output

## [3.3.0] - 2024-10-22

### Added
- **Screenshot Auto-Paste Functionality**: Screenshots are now automatically pasted to Cursor chat input with optional AI analysis prompts
- **Web Automation Session Management**: Complete session-based web automation with persistent state across requests
- **Enhanced MCP Web Tools**: New MCP tools for web session management (`web_create_session`, `web_close_session`)
- **Comprehensive Test Coverage**: Added 68 unit tests covering all functionality including new features
- **WebDriverServiceAdapter**: New adapter pattern implementation for web driver services
- **Auto-Paste Integration**: Automatic Cursor window activation and screenshot pasting with customizable prompts

### Changed
- **MCP Server Version**: Updated to 2.5.3.0 with enhanced web automation capabilities
- **Web Automation API**: Updated to use session-based endpoints for better state management
- **Screenshot Functionality**: Enhanced to support auto-paste to Cursor instead of just returning base64 data
- **Session Persistence**: Web sessions now persist across multiple requests using singleton repository pattern
- **Error Handling**: Improved error handling for web automation session management

### Fixed
- **Session Management**: Fixed web automation sessions not persisting between requests
- **Screenshot Auto-Paste**: Fixed screenshot functionality to properly paste to Cursor chat input
- **MCP Web Tools**: Fixed MCP server web automation tools to use proper session-based API endpoints
- **Interface Implementation**: Fixed missing interface implementations for new auto-paste functionality
- **Test Coverage**: Fixed and updated all tests to cover new functionality

### Technical Details
- **Session-Based Architecture**: Web automation now uses persistent sessions with unique GUIDs
- **Auto-Paste Implementation**: Windows API integration for Cursor window activation and input simulation
- **Repository Pattern**: Updated repository registration to use singleton pattern for session persistence
- **Interface Segregation**: Added new interfaces for auto-paste functionality
- **Test Architecture**: Comprehensive test coverage with 68 passing tests

## [3.2.0] - 2024-10-22

### Added
- **New Repository Structure**: Created dedicated AutomationAPI repository with clean project organization
- **Solution Architecture**: Implemented single solution with three projects (Shared, Web, MCP)
- **Comprehensive Documentation**: Added detailed README, architecture documentation, and MCP server guide
- **Git Repository**: Initialized Git repository with proper .gitignore and initial commit
- **Project Separation**: Clear separation between shared library, Web API, and MCP server

### Changed
- **Project Organization**: Moved from single project to multi-project solution structure
- **Documentation Structure**: Updated all documentation to reflect new repository structure
- **Build Configuration**: Updated solution file and project references for new structure
- **File Organization**: Organized files into logical project directories

### Technical Details
- **Solution Structure**: AutomationAPI.sln with three projects
- **Shared Library**: Common models, interfaces, and DTOs in AutomationAPI.Shared
- **Web API**: REST API in AutomationAPI.Web with all automation capabilities
- **MCP Server**: Standalone MCP server in AutomationAPI.MCP
- **Clean Architecture**: Maintained Clean Architecture principles across all projects
- **Dependency Management**: Proper project references and package management

## [3.1.0] - 2024-10-21

### Added
- **Role-Based Cursor Messaging System**: Complete replacement of PID-based system with window title and role-based identification
- **New MCP Tools**: `register`, `unregister`, `list_registered`, `get_messages` for role-based Cursor management
- **Comprehensive Unit Tests**: Added extensive test coverage for all services and controllers
- **Architecture Documentation**: Complete architecture documentation with DDD and SOLID principles
- **Clean Code Refactoring**: Applied DRY, SOLID, and DDD principles throughout the codebase

### Changed
- **MCP Server Version**: Updated to 2.5.2.0 with improved window detection and unregistration
- **API Routes**: Consolidated controller routes (`/api/process`, `/api/web`, `/api/cursor`, `/api/ssh`)
- **Service Architecture**: Clean separation between legacy services and new application services
- **Error Handling**: Improved error handling with structured responses
- **Logging**: Enhanced logging with structured messages and proper log levels

### Removed
- **Deprecated Controllers**: Removed old `ProcessController` and `WebController`
- **PID-Based System**: Completely removed process ID-based registration and messaging
- **Unused PowerShell Scripts**: Cleaned up 8 unused PowerShell debugging scripts
- **Deprecated API Endpoints**: Removed `drain` and `drain-commands` endpoints
- **Legacy Test Files**: Removed outdated test files and simple placeholder tests

### Fixed
- **Window Detection**: Fixed Cursor window detection to work with any Cursor process
- **Process Unregistration**: Fixed automatic unregistration when MCP server closes
- **Memory Leaks**: Improved resource management and disposal patterns
- **Code Duplication**: Eliminated duplicate code through proper abstraction
- **Test Coverage**: Achieved comprehensive test coverage for critical components

### Technical Details
- **Clean Architecture**: Implemented proper layer separation (Domain, Application, Infrastructure, Presentation)
- **SOLID Principles**: Applied Single Responsibility, Open/Closed, Liskov Substitution, Interface Segregation, and Dependency Inversion
- **Domain-Driven Design**: Implemented entities, value objects, and enums for domain modeling
- **Dependency Injection**: Proper constructor injection throughout the application
- **Repository Pattern**: Implemented generic repository pattern for data access
- **Adapter Pattern**: Used adapters to maintain backward compatibility with legacy services

## [2.2.0] - 2024-10-20

### Added
- **Clean Architecture**: Refactored to follow Clean Architecture principles
- **Domain-Driven Design**: Implemented DDD patterns with entities, value objects, and enums
- **SOLID Principles**: Applied SOLID principles throughout the codebase
- **New Application Services**: `ProcessManagementService`, `WebAutomationService`
- **Repository Pattern**: Generic repository implementation for data access
- **Enhanced PowerShell Support**: Advanced timeout functionality for PowerShell processes

### Changed
- **Service Registration**: Updated dependency injection configuration
- **API Structure**: Reorganized API endpoints with new controllers
- **Error Handling**: Improved error handling with structured responses
- **Logging**: Enhanced logging with Serilog integration

### Technical Details
- **Layer Separation**: Clear separation between Domain, Application, Infrastructure, and Presentation layers
- **Interface Segregation**: Created focused interfaces for each service
- **Dependency Inversion**: Depend on abstractions, not concretions
- **Testability**: Improved testability with dependency injection

## [2.1.0] - 2024-10-19

### Added
- **MCP Server Integration**: Standalone MCP server for Cursor integration
- **Cursor Messaging**: Process-based messaging between Cursor instances
- **Telegram Integration**: Optional Telegram notifications for automation events
- **Process Management**: Enhanced process management with input/output redirection
- **Web Automation**: Selenium WebDriver integration for browser automation

### Changed
- **API Versioning**: Updated to version 2.1
- **Service Architecture**: Improved service organization and registration
- **Error Handling**: Better error handling and logging

### Technical Details
- **MCP Protocol**: Implemented Model Context Protocol for Cursor integration
- **Windows API**: Used Windows API for window management and input simulation
- **Process Tree Walking**: Implemented process tree traversal for Cursor detection
- **Session Management**: Stateful web automation sessions

## [2.0.0] - 2024-10-18

### Added
- **Initial Release**: First version of AutomationAPI
- **Web Automation**: Basic Selenium WebDriver integration
- **Process Management**: Console application management
- **SSH Operations**: Remote command execution
- **Screenshot Capture**: Full-page and cropped screenshots

### Technical Details
- **.NET 9.0**: Built on .NET 9.0 framework
- **ASP.NET Core**: Web API framework
- **Selenium WebDriver**: Browser automation
- **SSH.NET**: SSH operations
- **Serilog**: Structured logging
