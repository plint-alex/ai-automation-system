# AutomationAPI v3.1 (.NET 9)

A comprehensive web automation and process management API built with Clean Architecture, Domain-Driven Design (DDD), and SOLID principles.

## 🏗️ Architecture

This project follows Clean Architecture principles with clear separation of concerns:

```
AutomationAPI/
├── Domain/                    # Domain Layer
│   ├── Entities/             # Domain entities
│   ├── ValueObjects/         # Value objects
│   └── Enums/               # Domain enumerations
├── Application/              # Application Layer
│   ├── Interfaces/          # Application service interfaces
│   ├── Services/            # Application services
│   └── DTOs/                # Data Transfer Objects
├── Infrastructure/          # Infrastructure Layer
│   ├── Repositories/        # Data access implementations
│   └── Services/            # External service adapters
├── Controllers/             # Presentation Layer
├── Services/                # Legacy services (for backward compatibility)
├── Middleware/              # Custom middleware
└── Tests/                   # Unit tests
```

## 🎯 Key Features

- **Web Automation**: Selenium WebDriver integration for browser automation
- **Process Management**: Interactive console application management with timeout support
- **PowerShell Integration**: Advanced PowerShell session management with configurable timeouts
- **SSH Operations**: Remote command execution via SSH
- **Screenshot Capture**: Full-page and cropped screenshot functionality
- **Session Management**: Stateful web automation sessions
- **Cursor Integration**: Role-based messaging between Cursor instances
- **Comprehensive Logging**: Structured logging with Serilog

## 🚀 Getting Started

### Prerequisites

- .NET 9.0 SDK
- Google Chrome browser
- Windows OS (for process management features)

### Running the Application

```bash
# Clone the repository
git clone <repository-url>
cd AutomationAPI

# Restore dependencies
dotnet restore

# Run the application
dotnet run --project AutomationAPI.csproj

# Or specify a port
dotnet run --project AutomationAPI.csproj -- --port 7000
```

### Running Tests

```bash
# Run all tests
dotnet test

# Run with coverage
dotnet test --collect:"XPlat Code Coverage"
```

## 📚 API Documentation

### Web Automation

#### Create Session
```http
POST /api/web/sessions
```

#### Navigate to URL
```http
POST /api/web/navigate
Content-Type: application/x-www-form-urlencoded

sessionId=<session-id>&url=https://example.com
```

#### Take Screenshot
```http
POST /api/web/screenshot
Content-Type: application/x-www-form-urlencoded

sessionId=<session-id>&fullPage=true
```

### Process Management

#### Start Process
```http
POST /api/process/processes
Content-Type: application/x-www-form-urlencoded

processId=<process-id>&fileName=notepad.exe&arguments=&runAsAdministrator=false
```

#### Send Input
```http
POST /api/process/processes/{processId}/input
Content-Type: application/x-www-form-urlencoded

text=Hello World&addNewline=true
```

#### Get Output
```http
GET /api/process/processes/{processId}/output?timeoutSeconds=5
```

### Cursor Integration

#### Register Window
```http
POST /api/cursor/register
Content-Type: application/x-www-form-urlencoded

windowTitle=Cursor - My Project&role=developer
```

#### Post Message
```http
POST /api/cursor/post-message
Content-Type: application/x-www-form-urlencoded

windowTitle=Cursor - My Project&role=developer&response=Task completed&command=check results
```

#### List Registered
```http
GET /api/cursor/list-registered
```

### SSH Operations

#### Run Command
```http
POST /api/ssh/run
Content-Type: application/x-www-form-urlencoded

host=192.168.1.100&username=user&password=pass&command=ls -la
```

## 🔧 Configuration

### Environment Variables

- `TELEGRAM_BOT_TOKEN`: Telegram bot token for notifications
- `TELEGRAM_CHAT_ID`: Telegram chat ID for notifications
- `TELEGRAM_ENABLED`: Enable/disable Telegram notifications

### Configuration Files

- `appsettings.json`: Base configuration
- `appsettings.Development.json`: Development-specific settings
- `appsettings.Local.json`: Local overrides (not committed to git)

## 🏛️ Design Patterns

### Domain-Driven Design (DDD)
- **Entities**: `WebSession`, `ProcessSession`
- **Value Objects**: `NetworkRequest`, `ConsoleLog`, `Screenshot`
- **Enums**: `AutomationActionType`, `ProcessStatus`

### SOLID Principles
- **Single Responsibility**: Each class has one reason to change
- **Open/Closed**: Open for extension, closed for modification
- **Liskov Substitution**: Derived classes are substitutable for base classes
- **Interface Segregation**: Clients depend only on interfaces they use
- **Dependency Inversion**: Depend on abstractions, not concretions

### Clean Architecture
- **Dependency Rule**: Dependencies point inward
- **Separation of Concerns**: Each layer has distinct responsibilities
- **Testability**: Easy to unit test with dependency injection

## 🧪 Testing

The project includes comprehensive unit tests covering:

- **Services**: Process management, web automation, SSH operations
- **Controllers**: API endpoints and request/response handling
- **MCP Server**: Tool handling and message processing

### Running Tests

```bash
# Run all tests
dotnet test

# Run specific test project
dotnet test AutomationAPI.Tests.csproj

# Run with detailed output
dotnet test --logger "console;verbosity=detailed"
```

## 📝 Development Guidelines

### Adding New Features

1. **Domain Layer**: Define entities, value objects, and enums
2. **Application Layer**: Create interfaces and services
3. **Infrastructure Layer**: Implement data access and external services
4. **Controllers**: Create focused, single-responsibility controllers
5. **Tests**: Write comprehensive unit tests

### Code Quality

- Follow SOLID principles
- Write small, focused methods
- Use dependency injection
- Implement proper error handling
- Add comprehensive logging
- Write unit tests for new features

## 🔄 Migration from v2.x

The refactored version maintains backward compatibility with the existing API endpoints while providing:

1. **Better Structure**: Clean separation of concerns
2. **Improved Testability**: Comprehensive unit test coverage
3. **Enhanced Maintainability**: SOLID principles and DDD
4. **Better Error Handling**: Structured error responses
5. **Session Management**: Stateful web automation sessions
6. **Role-Based Cursor Integration**: Modern messaging system

## 📋 Changelog

### v3.1.0
- Upgraded to .NET 9
- Implemented role-based Cursor messaging system
- Removed PID-based registration
- Added comprehensive unit tests
- Improved error handling and logging
- Cleaned up deprecated code

### v2.2.0
- Refactored to Clean Architecture
- Added DDD patterns
- Implemented SOLID principles
- Enhanced PowerShell timeout support

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Add tests for new functionality
5. Ensure all tests pass
6. Submit a pull request

## 📄 License

This project is licensed under the MIT License - see the LICENSE file for details.

## 🆘 Support

For support and questions:
- Create an issue in the repository
- Check the documentation
- Review the test cases for usage examples