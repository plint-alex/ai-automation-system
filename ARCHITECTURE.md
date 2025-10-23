# AutomationAPI Architecture Documentation

## Overview

AutomationAPI is built using Clean Architecture principles with Domain-Driven Design (DDD) patterns and SOLID principles. The architecture is designed to be maintainable, testable, and extensible across multiple projects in a single solution.

## Solution Structure

The solution consists of three main projects:

### 1. AutomationAPI.Shared
A shared class library containing common models, interfaces, and DTOs used across all projects.

### 2. AutomationAPI.Web
A REST API built with ASP.NET Core providing web automation, process management, and SSH capabilities.

### 3. AutomationAPI.MCP
A standalone MCP (Model Context Protocol) server that provides the same automation capabilities through the MCP protocol.

## Architecture Layers

### 1. Domain Layer (`AutomationAPI.Shared/Domain/`)

The innermost layer containing business logic and domain concepts.

#### Entities
- **`WebSession`**: Represents a web automation session with unique ID and state
- **`ProcessSession`**: Represents a managed process with input/output capabilities

#### Value Objects
- **`NetworkRequest`**: Immutable representation of network requests
- **`ConsoleLog`**: Immutable representation of console log entries
- **`Screenshot`**: Immutable representation of screenshots with metadata

#### Enums
- **`AutomationActionType`**: Types of web automation actions
- **`ProcessStatus`**: Status of managed processes

### 2. Application Layer (`AutomationAPI.Shared/Application/`)

Contains application-specific business logic and use cases.

#### Interfaces (`Interfaces/`)
- **`IProcessManagementService`**: Process management operations
- **`IWebAutomationService`**: Web automation operations
- **`ISshService`**: SSH operations
- **`IWebDriverService`**: WebDriver operations
- **`IProcessInputService`**: Process input/output operations
- **`IRepository<T>`**: Generic repository pattern

#### DTOs (`DTOs/`)
- **`ProcessManagementDtos`**: Data transfer objects for process operations
- **`WebAutomationDtos`**: Data transfer objects for web automation
- **`SshDtos`**: Data transfer objects for SSH operations

### 3. Infrastructure Layer (`AutomationAPI.Web/Infrastructure/`)

Handles external concerns and data persistence.

#### Repositories (`Repositories/`)
- **`InMemoryRepository<T>`**: In-memory implementation of repository pattern

#### Services (`Services/`)
- **`ProcessInputServiceAdapter`**: Adapter for legacy ProcessInputService
- **`SshServiceAdapter`**: Adapter for legacy SshService
- **`WebDriverServiceAdapter`**: Adapter for legacy WebDriverService

### 4. Presentation Layer

#### Web API (`AutomationAPI.Web/Controllers/`)
Handles HTTP requests and responses.

- **`ProcessController`**: Process management endpoints
- **`WebAutomationController`**: Web automation endpoints
- **`SshController`**: SSH operation endpoints
- **`CursorController`**: Cursor integration endpoints

#### MCP Server (`AutomationAPI.MCP/`)
Handles MCP protocol communication.

- **`AutomationAPIMcpServer`**: Core MCP server implementation
- **`AutomationAPIMcpServerProgram`**: Entry point and tool handling

### 5. Application Services (`AutomationAPI.Web/Application/Services/`)

Implements business logic and use cases.

- **`ProcessManagementService`**: Implements process management use cases
- **`WebAutomationService`**: Implements web automation use cases

### 6. Legacy Services (`AutomationAPI.Web/Services/`)

Maintained for backward compatibility and core functionality.

- **`ProcessInputService`**: Core process management
- **`WebDriverService`**: Core web automation
- **`SshService`**: Core SSH operations
- **`CursorMessagingService`**: Cursor integration service
- **`TelegramService`**: Telegram notifications
- **`EnhancedProcessService`**: Enhanced process management with output persistence

## Design Patterns

### 1. Repository Pattern

```csharp
public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(string id);
    Task<IEnumerable<T>> GetAllAsync();
    Task<T> AddAsync(T entity);
    Task UpdateAsync(T entity);
    Task DeleteAsync(string id);
}
```

**Benefits:**
- Abstracts data access logic
- Makes testing easier with mock implementations
- Provides consistent interface for data operations

### 2. Adapter Pattern

Legacy services are wrapped with adapters to implement new interfaces:

```csharp
public class ProcessInputServiceAdapter : IProcessInputService
{
    private readonly ProcessInputService _legacyService;
    
    public ProcessInputServiceAdapter(ProcessInputService legacyService)
    {
        _legacyService = legacyService;
    }
    
    // Implement interface methods by delegating to legacy service
}
```

**Benefits:**
- Maintains backward compatibility
- Allows gradual migration to new architecture
- Isolates legacy code from new code

### 3. Dependency Injection

All dependencies are injected through constructor injection:

```csharp
public class ProcessManagementService
{
    private readonly IRepository<ProcessSession> _repository;
    private readonly IProcessInputService _processInputService;
    private readonly ILogger<ProcessManagementService> _logger;
    
    public ProcessManagementService(
        IRepository<ProcessSession> repository,
        IProcessInputService processInputService,
        ILogger<ProcessManagementService> logger)
    {
        _repository = repository;
        _processInputService = processInputService;
        _logger = logger;
    }
}
```

**Benefits:**
- Loose coupling between classes
- Easy to test with mock objects
- Configurable at runtime

## Role-Based Targeting System

The AutomationAPI implements a sophisticated role-based targeting system for screenshots and other operations, allowing content to be sent to specific registered Cursor windows based on their assigned roles.

### Architecture Components

#### 1. CursorMessagingService
- **Location**: `AutomationAPI.Web/Services/CursorMessagingService.cs`
- **Purpose**: Manages Cursor window registration and role-based targeting
- **Key Features**:
  - Window registration with roles
  - Role-based window lookup
  - Message routing between windows
  - Fallback to first available window

#### 2. WebDriverService Integration
- **Location**: `AutomationAPI.Web/Services/WebDriverService.cs`
- **Purpose**: Integrates screenshot functionality with role-based targeting
- **Key Methods**:
  - `ActivateCursorWindowByRoleAsync()`: Targets specific role
  - `ActivateFirstAvailableCursorWindowAsync()`: Fallback mechanism
  - `ActivateWindowByTitleAsync()`: Window activation by title

#### 3. MCP Server Integration
- **Location**: `AutomationAPI.MCP/AutomationAPIMcpServer.cs`
- **Purpose**: Exposes role-based targeting through MCP protocol
- **Key Features**:
  - Role parameter in screenshot tools
  - Automatic fallback handling
  - Backward compatibility

### Data Flow

```mermaid
graph TD
    A[MCP Client] -->|web_screenshot with role| B[MCP Server]
    B --> C[WebAutomationController]
    C --> D[WebAutomationService]
    D --> E[WebDriverService]
    E --> F[CursorMessagingService]
    F --> G{Role Found?}
    G -->|Yes| H[Activate Window by Role]
    G -->|No| I[Activate First Available]
    H --> J[Take Screenshot]
    I --> J
    J --> K[Paste to Cursor]
```

### Key Design Decisions

1. **Fallback Strategy**: If no role is specified or role not found, use first available registered window
2. **Type Safety**: `RegisteredWindow` record ensures proper typing
3. **Backward Compatibility**: All existing functionality preserved
4. **Error Handling**: Graceful degradation with comprehensive logging

### Benefits

- **Multi-window Workflows**: Send content to different Cursor instances
- **Flexible Targeting**: Mix role-based and fallback targeting
- **Automatic Fallback**: No need to specify roles for single-window setups
- **Extensible**: Easy to add new targeting mechanisms

## Project Dependencies

### AutomationAPI.Shared
- **Dependencies**: None (pure class library)
- **Purpose**: Common contracts and models
- **Used by**: AutomationAPI.Web, AutomationAPI.MCP

### AutomationAPI.Web
- **Dependencies**: AutomationAPI.Shared
- **External Dependencies**: 
  - ASP.NET Core
  - Selenium WebDriver
  - SSH.NET
  - Serilog
- **Purpose**: REST API interface

### AutomationAPI.MCP
- **Dependencies**: AutomationAPI.Shared
- **External Dependencies**:
  - System.Text.Json
  - System.Management
- **Purpose**: MCP protocol interface

## SOLID Principles

### 1. Single Responsibility Principle (SRP)

Each class has one reason to change:
- **`ProcessManagementService`**: Only handles process management
- **`WebAutomationService`**: Only handles web automation
- **`CursorMessagingService`**: Only handles Cursor messaging

### 2. Open/Closed Principle (OCP)

Classes are open for extension but closed for modification:
- New services can be added by implementing interfaces
- New repositories can be added by implementing `IRepository<T>`
- New DTOs can be added without changing existing code

### 3. Liskov Substitution Principle (LSP)

Derived classes are substitutable for base classes:
- Any implementation of `IRepository<T>` can be used
- Any implementation of `IProcessInputService` can be used
- Adapters can be substituted for their interfaces

### 4. Interface Segregation Principle (ISP)

Clients depend only on interfaces they use:
- `IProcessManagementService` only contains process-related methods
- `IWebAutomationService` only contains web automation methods
- `ISshService` only contains SSH-related methods

### 5. Dependency Inversion Principle (DIP)

Depend on abstractions, not concretions:
- Services depend on interfaces, not concrete implementations
- Controllers depend on service interfaces, not concrete services
- Repositories are injected as interfaces

## Domain-Driven Design (DDD)

### 1. Entities

Entities have identity and lifecycle:

```csharp
public class WebSession
{
    public string Id { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public bool IsActive { get; private set; }
    
    public WebSession(string id)
    {
        Id = id;
        CreatedAt = DateTime.UtcNow;
        IsActive = true;
    }
    
    public void Deactivate()
    {
        IsActive = false;
    }
}
```

### 2. Value Objects

Value objects are immutable and defined by their attributes:

```csharp
public record ConsoleLog(DateTime Timestamp, string Level, string Message)
{
    public static ConsoleLog Create(string level, string message) =>
        new(DateTime.UtcNow, level, message);
}
```

### 3. Enums

Domain concepts are represented as enums:

```csharp
public enum ProcessStatus
{
    Starting,
    Running,
    Stopped,
    Failed
}
```

## Error Handling

### 1. Structured Error Responses

All API endpoints return consistent error responses:

```csharp
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Error { get; set; }
    public string? Message { get; set; }
}
```

### 2. Exception Handling

Exceptions are caught and converted to appropriate HTTP responses:

```csharp
try
{
    var result = await _service.ProcessRequestAsync(request);
    return Ok(new ApiResponse<ResultType> { Success = true, Data = result });
}
catch (ValidationException ex)
{
    return BadRequest(new ApiResponse<ResultType> { Success = false, Error = ex.Message });
}
catch (Exception ex)
{
    _logger.LogError(ex, "Unexpected error processing request");
    return StatusCode(500, new ApiResponse<ResultType> { Success = false, Error = "Internal server error" });
}
```

## Logging

### 1. Structured Logging

Using Serilog for structured logging:

```csharp
_logger.LogInformation("Process {ProcessId} started with command {Command}", 
    processId, command);
```

### 2. Log Levels

- **Trace**: Detailed diagnostic information
- **Debug**: Diagnostic information for debugging
- **Information**: General information about application flow
- **Warning**: Warning messages for potential issues
- **Error**: Error messages for handled exceptions
- **Fatal**: Critical errors that may cause application to stop

## Testing Strategy

### 1. Unit Tests

Each service and controller has comprehensive unit tests:

```csharp
[Fact]
public async Task StartProcess_WithValidRequest_ShouldReturnSuccess()
{
    // Arrange
    var request = new StartProcessRequestDto { ProcessId = "test", FileName = "notepad.exe" };
    _mockService.Setup(s => s.StartProcessAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync(new ProcessSession { Id = "test" });
    
    // Act
    var result = await _controller.StartProcess(request);
    
    // Assert
    Assert.IsType<OkObjectResult>(result.Result);
}
```

### 2. Integration Tests

API endpoints are tested with real HTTP requests:

```csharp
[Fact]
public async Task StartProcess_ShouldReturnSuccess()
{
    // Arrange
    var client = _factory.CreateClient();
    var content = new FormUrlEncodedContent(new[]
    {
        new KeyValuePair<string, string>("processId", "test"),
        new KeyValuePair<string, string>("fileName", "notepad.exe")
    });
    
    // Act
    var response = await client.PostAsync("/api/process/processes", content);
    
    // Assert
    response.EnsureSuccessStatusCode();
}
```

## Performance Considerations

### 1. Async/Await

All I/O operations are asynchronous:

```csharp
public async Task<ProcessSession> StartProcessAsync(string processId, string fileName, string arguments, bool runAsAdministrator)
{
    // Async implementation
}
```

### 2. Memory Management

- Services are registered as singletons where appropriate
- Repositories use in-memory storage for simplicity
- Proper disposal of resources (IDisposable)

### 3. Caching

- Process sessions are cached in memory
- Web sessions maintain state for automation
- No external caching dependencies

## Security Considerations

### 1. Input Validation

All inputs are validated:

```csharp
if (string.IsNullOrEmpty(processId))
{
    return BadRequest(new { success = false, error = "ProcessId is required" });
}
```

### 2. Process Security

- Processes can be run with administrator privileges when needed
- SSH credentials are not logged
- Sensitive data is not exposed in logs

### 3. CORS

CORS is configured to allow all origins in development:

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});
```

## Future Improvements

### 1. Database Integration

- Replace in-memory repositories with database implementations
- Add Entity Framework Core for data persistence
- Implement database migrations

### 2. Caching

- Add Redis for distributed caching
- Cache frequently accessed data
- Implement cache invalidation strategies

### 3. Monitoring

- Add health checks
- Implement metrics collection
- Add distributed tracing

### 4. Security

- Implement authentication and authorization
- Add rate limiting
- Implement request validation middleware

### 5. Scalability

- Add message queuing for background tasks
- Implement horizontal scaling
- Add load balancing support

## Deployment

### Web API
Deploy as a standard ASP.NET Core application to your preferred hosting platform.

### MCP Server
The MCP server can be published as a single executable:

```bash
dotnet publish AutomationAPI.MCP -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Development Workflow

1. **Shared Library**: Update common models and interfaces
2. **Web API**: Implement REST endpoints and business logic
3. **MCP Server**: Implement MCP protocol tools
4. **Tests**: Add comprehensive unit and integration tests
5. **Documentation**: Update architecture and API documentation
