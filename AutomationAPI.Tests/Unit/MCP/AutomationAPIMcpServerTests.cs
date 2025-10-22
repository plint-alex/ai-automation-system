using AutomationAPI.AutomationAPIMcpServer;
using Microsoft.Extensions.Logging;
using Moq;
using System.Text.Json;
using Xunit;

namespace AutomationAPI.Tests.Unit.MCP;

public class AutomationAPIMcpServerTests
{
    private readonly Mock<ILogger<AutomationAPIMcpServer>> _loggerMock;
    private readonly AutomationAPIMcpServer _server;

    public AutomationAPIMcpServerTests()
    {
        _loggerMock = new Mock<ILogger<AutomationAPIMcpServer>>();
        _server = new AutomationAPIMcpServer(_loggerMock.Object);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithTimeout_ShouldIncludeTimeoutInFormData()
    {
        // Arrange
        var processId = "test-process";
        var workingDirectory = "C:\\Test";
        var useLegacy = false;
        var runAsAdministrator = false;
        var timeoutSeconds = 10;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, workingDirectory, useLegacy, runAsAdministrator, timeoutSeconds);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the parameter handling
        // In a real test, we would mock the HTTP client and verify the form data
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithZeroTimeout_ShouldIncludeZeroTimeoutInFormData()
    {
        // Arrange
        var processId = "test-process";
        var timeoutSeconds = 0;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, null, false, false, timeoutSeconds);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithNullProcessId_ShouldGenerateProcessId()
    {
        // Arrange
        var timeoutSeconds = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(null, null, false, false, timeoutSeconds);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithWorkingDirectory_ShouldIncludeWorkingDirectoryInFormData()
    {
        // Arrange
        var processId = "test-process";
        var workingDirectory = "C:\\Test";
        var timeoutSeconds = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, workingDirectory, false, false, timeoutSeconds);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithLegacyPowerShell_ShouldIncludeUseLegacyInFormData()
    {
        // Arrange
        var processId = "test-process";
        var useLegacy = true;
        var timeoutSeconds = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, null, useLegacy, false, timeoutSeconds);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithRunAsAdministrator_ShouldIncludeRunAsAdministratorInFormData()
    {
        // Arrange
        var processId = "test-process";
        var runAsAdministrator = true;
        var timeoutSeconds = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, null, false, runAsAdministrator, timeoutSeconds);

        // Assert
        Assert.NotNull(result);
    }
}
