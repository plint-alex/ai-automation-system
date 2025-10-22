# Changelog

All notable changes to this project will be documented in this file.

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
- **.NET 8**: Built on .NET 8 framework
- **ASP.NET Core**: Web API framework
- **Selenium WebDriver**: Browser automation
- **SSH.NET**: SSH operations
- **Serilog**: Structured logging