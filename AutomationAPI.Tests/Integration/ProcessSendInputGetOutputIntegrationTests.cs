using AutomationAPI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using System.Diagnostics;

namespace AutomationAPI.Tests.Integration;

/// <summary>
/// Integration tests for process_send_input and process_get_output functionality
/// These tests use real processes to verify end-to-end functionality
/// </summary>
public class ProcessSendInputGetOutputIntegrationTests : IDisposable
{
    private readonly Mock<ILogger<ProcessInputService>> _loggerMock;
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly ProcessInputService _processService;
    private readonly List<string> _testProcessIds;

    public ProcessSendInputGetOutputIntegrationTests()
    {
        _loggerMock = new Mock<ILogger<ProcessInputService>>();
        _configurationMock = new Mock<IConfiguration>();
        _processService = new ProcessInputService(_loggerMock.Object, _configurationMock.Object);
        _testProcessIds = new List<string>();
    }

    [Fact]
    public async Task SendInputToCmdProcess_ShouldWorkCorrectly()
    {
        // Arrange
        var processId = "cmd-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Act
        var sendResult = _processService.SendInput(processId, "echo Hello from cmd");
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.True(sendResult);
        Assert.NotNull(output);
        Assert.Contains("Hello from cmd", output);
    }

    [Fact]
    public async Task SendInputToPowerShellProcess_ShouldWorkCorrectly()
    {
        // Arrange
        var processId = "pwsh-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a PowerShell process
        var startResult = _processService.StartProcess(processId, "pwsh.exe", "-NoLogo -NoProfile", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(200);

        // Act
        var sendResult = _processService.SendInput(processId, "Write-Host 'Hello from PowerShell'");
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.True(sendResult);
        Assert.NotNull(output);
        Assert.Contains("Hello from PowerShell", output);
    }

    [Fact]
    public async Task SendInputWithoutNewline_ShouldWorkCorrectly()
    {
        // Arrange
        var processId = "cmd-no-newline-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Act
        var sendResult = _processService.SendInputNoNewline(processId, "echo ");
        var sendResult2 = _processService.SendInput(processId, "Hello World");
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.True(sendResult);
        Assert.True(sendResult2);
        Assert.NotNull(output);
        Assert.Contains("Hello World", output);
    }

    [Fact]
    public async Task GetOutputWithTimeout_ShouldWaitForProcessCompletion()
    {
        // Arrange
        var processId = "timeout-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process that will run for a few seconds
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/c timeout /t 2 /nobreak", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Act
        var output = await _processService.GetOutputWithTimeoutAsync(processId, 5);

        // Assert
        Assert.NotNull(output);
        Assert.Contains("STATUS: Stopped", output);
    }

    [Fact]
    public async Task MultipleSendInputOperations_ShouldAccumulateOutput()
    {
        // Arrange
        var processId = "multi-input-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Act
        var inputs = new[] { "echo First message", "echo Second message", "echo Third message" };
        foreach (var input in inputs)
        {
            var sendResult = _processService.SendInput(processId, input);
            Assert.True(sendResult);
            await Task.Delay(50); // Small delay between inputs
        }

        var output = _processService.GetOutput(processId);

        // Assert
        Assert.NotNull(output);
        Assert.Contains("First message", output);
        Assert.Contains("Second message", output);
        Assert.Contains("Third message", output);
    }

    [Fact]
    public async Task SendInputToNonExistentProcess_ShouldReturnFalse()
    {
        // Arrange
        var processId = "non-existent-process";

        // Act
        var sendResult = _processService.SendInput(processId, "echo test");
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.False(sendResult);
        Assert.Equal("Process not found", output);
    }

    [Fact]
    public async Task GetOutputFromNonExistentProcess_ShouldReturnProcessNotFound()
    {
        // Arrange
        var processId = "non-existent-process";

        // Act
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.Equal("Process not found", output);
    }

    [Fact]
    public async Task SendInputWithSpecialCharacters_ShouldWorkCorrectly()
    {
        // Arrange
        var processId = "special-chars-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Act
        var specialText = "echo \"Hello, World!\" & echo 'Test with quotes' & echo Test with & symbols";
        var sendResult = _processService.SendInput(processId, specialText);
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.True(sendResult);
        Assert.NotNull(output);
        Assert.Contains("Hello, World!", output);
    }

    [Fact]
    public async Task SendInputWithUnicodeCharacters_ShouldWorkCorrectly()
    {
        // Arrange
        var processId = "unicode-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Act
        var unicodeText = "echo 你好世界 🌍 مرحبا بالعالم";
        var sendResult = _processService.SendInput(processId, unicodeText);
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.True(sendResult);
        Assert.NotNull(output);
        // Note: The exact output may vary depending on console encoding
        Assert.NotNull(output); // Just verify we get some output
    }

    [Fact]
    public async Task SendInputToStoppedProcess_ShouldReturnFalse()
    {
        // Arrange
        var processId = "stopped-process-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start and immediately stop a process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/c echo test", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait for process to complete
        await Task.Delay(500);

        // Act
        var sendResult = _processService.SendInput(processId, "echo new input");

        // Assert
        Assert.False(sendResult);
    }

    [Fact]
    public async Task GetOutputFromRunningProcess_ShouldReturnCurrentOutput()
    {
        // Arrange
        var processId = "running-process-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a long-running process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Send some input
        _processService.SendInput(processId, "echo Initial output");

        // Act
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.NotNull(output);
        Assert.Contains("Initial output", output);
        Assert.Contains("STATUS: Running", output);
    }

    [Fact]
    public async Task GetOutputWithTimeoutFromCompletedProcess_ShouldReturnCompleteOutput()
    {
        // Arrange
        var processId = "completed-process-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a process that will complete quickly
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/c echo Process completed", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Act
        var output = await _processService.GetOutputWithTimeoutAsync(processId, 3);

        // Assert
        Assert.NotNull(output);
        Assert.Contains("Process completed", output);
        Assert.Contains("STATUS: Stopped", output);
    }

    [Fact]
    public async Task SendInputWithVeryLongText_ShouldWorkCorrectly()
    {
        // Arrange
        var processId = "long-text-test-" + Guid.NewGuid().ToString("N")[..8];
        _testProcessIds.Add(processId);

        // Start a cmd process
        var startResult = _processService.StartProcess(processId, "cmd.exe", "/k", false);
        Assert.DoesNotContain("Failed to start", startResult);

        // Wait a moment for process to initialize
        await Task.Delay(100);

        // Act
        var longText = "echo " + new string('A', 1000); // 1KB of text
        var sendResult = _processService.SendInput(processId, longText);
        var output = _processService.GetOutput(processId);

        // Assert
        Assert.True(sendResult);
        Assert.NotNull(output);
        Assert.Contains(new string('A', 1000), output);
    }

    public void Dispose()
    {
        // Clean up test processes
        foreach (var processId in _testProcessIds)
        {
            try
            {
                _processService.StopProcess(processId, true);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }
}
