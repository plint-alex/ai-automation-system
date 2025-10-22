# AutomationAPI Architecture Documentation

## Overview

AutomationAPI is built using Clean Architecture principles with Domain-Driven Design (DDD) patterns and SOLID principles. The architecture is designed to be maintainable, testable, and extensible.

## Architecture Layers

### 1. Domain Layer (`Domain/`)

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

### 2. Application Layer (`Application/`)

Contains application-specific business logic and use cases.

#### Interfaces (`Interfaces/`)
- **`IProcessManagementService`**: Process management operations
- **`IWebAutomationService`**: Web automation operations
- **`ISshService`**: SSH operations
- **`IWebDriverService`**: WebDriver operations
- **`IProcessInputService`**: Process input/output operations
- **`IRepository<T>`**: Generic repository pattern

#### Services (`Services/`)
- **`ProcessManagementService`**: Implements process management use cases
- **`WebAutomationService`**: Implements web automation use cases

#### DTOs (`DTOs/`)
- **`ProcessManagementDtos`**: Data transfer objects for process operations
- **`WebAutomationDtos`**: Data transfer objects for web automation
- **`SshDtos`**: Data transfer objects for SSH operations

### 3. Infrastructure Layer (`Infrastructure/`)

Handles external concerns and data persistence.

#### Repositories (`Repositories/`)
- **`InMemoryRepository<T>`**: In-memory implementation of repository pattern

#### Services (`Services/`)
- **`ProcessInputServiceAdapter`**: Adapter for legacy ProcessInputService
- **`SshServiceAdapter`**: Adapter for legacy SshService
- **`WebDriverServiceAdapter`**: Adapter for legacy WebDriverService

### 4. Presentation Layer (`Controllers/`)

Handles HTTP requests and responses.

#### Controllers
- **`ProcessManagementController`**: Process management endpoints
- **`WebAutomationController`**: Web automation endpoints
- **`SshController`**: SSH operation endpoints
- **`CursorController`**: Cursor integration endpoints

### 5. Legacy Services (`Services/`)

Maintained for backward compatibility.

- **`ProcessInputService`**: Legacy process management
- **`WebDriverService`**: Legacy web automation
- **`SshService`**: Legacy SSH operations
- **`CursorMessagingService`**: Cursor integration service
- **`TelegramService`**: Telegram notifications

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

