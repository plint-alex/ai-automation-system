using AutomationAPI.Services;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Services;

public class CursorMessagingServiceTests
{
    private readonly Mock<ILogger<CursorMessagingService>> _mockLogger;
    private readonly CursorMessagingService _service;

    public CursorMessagingServiceTests()
    {
        _mockLogger = new Mock<ILogger<CursorMessagingService>>();
        _service = new CursorMessagingService(_mockLogger.Object);
    }

    [Fact]
    public void RegisterByWindowTitle_WithValidParameters_ShouldReturnTrue()
    {
        // Arrange
        var windowTitle = "Test Window";
        var role = "developer";

        // Act
        var result = _service.RegisterByWindowTitle(windowTitle, role);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void RegisterByWindowTitle_WithEmptyWindowTitle_ShouldReturnFalse()
    {
        // Arrange
        var windowTitle = "";
        var role = "developer";

        // Act
        var result = _service.RegisterByWindowTitle(windowTitle, role);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void RegisterByWindowTitle_WithEmptyRole_ShouldReturnFalse()
    {
        // Arrange
        var windowTitle = "Test Window";
        var role = "";

        // Act
        var result = _service.RegisterByWindowTitle(windowTitle, role);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void RegisterByWindowTitle_WithSameWindowTitle_ShouldReturnFalse()
    {
        // Arrange
        var windowTitle = "Test Window";
        var role1 = "developer";
        var role2 = "tester";

        // Act
        var firstResult = _service.RegisterByWindowTitle(windowTitle, role1);
        var secondResult = _service.RegisterByWindowTitle(windowTitle, role2);

        // Assert
        Assert.True(firstResult);
        Assert.False(secondResult);
    }

    [Fact]
    public void UnregisterByWindowTitle_WithValidParameters_ShouldReturnTrue()
    {
        // Arrange
        var windowTitle = "Test Window";
        var role = "developer";
        _service.RegisterByWindowTitle(windowTitle, role);

        // Act
        var result = _service.UnregisterByWindowTitle(windowTitle, role);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void UnregisterByWindowTitle_WithNonExistentWindow_ShouldReturnFalse()
    {
        // Arrange
        var windowTitle = "Non Existent Window";
        var role = "developer";

        // Act
        var result = _service.UnregisterByWindowTitle(windowTitle, role);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void UnregisterByWindowTitle_WithWrongRole_ShouldReturnFalse()
    {
        // Arrange
        var windowTitle = "Test Window";
        var correctRole = "developer";
        var wrongRole = "tester";
        _service.RegisterByWindowTitle(windowTitle, correctRole);

        // Act
        var result = _service.UnregisterByWindowTitle(windowTitle, wrongRole);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void GetAllRegistered_WithNoRegistrations_ShouldReturnEmptyList()
    {
        // Act
        var result = _service.GetAllRegistered();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void GetAllRegistered_WithRegistrations_ShouldReturnAllRegistrations()
    {
        // Arrange
        _service.RegisterByWindowTitle("Window 1", "developer");
        _service.RegisterByWindowTitle("Window 2", "tester");

        // Act
        var result = _service.GetAllRegistered();

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void GetMessagesByWindowTitle_WithNonExistentWindow_ShouldReturnEmptyList()
    {
        // Arrange
        var windowTitle = "Non Existent Window";
        var role = "developer";

        // Act
        var result = _service.GetMessagesByWindowTitle(windowTitle, role);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void GetMessagesByWindowTitle_WithWrongRole_ShouldReturnEmptyList()
    {
        // Arrange
        var windowTitle = "Test Window";
        var correctRole = "developer";
        var wrongRole = "tester";
        _service.RegisterByWindowTitle(windowTitle, correctRole);

        // Act
        var result = _service.GetMessagesByWindowTitle(windowTitle, wrongRole);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void AddMessageByRole_WithValidParameters_ShouldReturnMessageNumber()
    {
        // Arrange
        var windowTitle = "Test Window";
        var role = "developer";
        var command = "test command";
        var response = "test response";
        _service.RegisterByWindowTitle(windowTitle, role);

        // Act
        var result = _service.AddMessageByRole(windowTitle, role, command, response);

        // Assert
        Assert.True(result.number > 0);
        Assert.False(result.enqueued); // No other windows to send to
    }

    [Fact]
    public void AddMessageByRole_WithEmptyResponse_ShouldReturnZero()
    {
        // Arrange
        var windowTitle = "Test Window";
        var role = "developer";
        var command = "test command";
        var response = "";
        _service.RegisterByWindowTitle(windowTitle, role);

        // Act
        var result = _service.AddMessageByRole(windowTitle, role, command, response);

        // Assert
        Assert.Equal(0, result.number);
        Assert.False(result.enqueued);
    }

    [Fact]
    public void AddMessageByRole_WithNonExistentWindow_ShouldReturnZero()
    {
        // Arrange
        var windowTitle = "Non Existent Window";
        var role = "developer";
        var command = "test command";
        var response = "test response";

        // Act
        var result = _service.AddMessageByRole(windowTitle, role, command, response);

        // Assert
        Assert.Equal(0, result.number);
        Assert.False(result.enqueued);
    }
}

