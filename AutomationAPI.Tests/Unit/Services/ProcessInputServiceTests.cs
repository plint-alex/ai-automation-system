using AutomationAPI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Services;

public class ProcessInputServiceTests
{
    private readonly Mock<ILogger<ProcessInputService>> _loggerMock;
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly ProcessInputService _service;

    public ProcessInputServiceTests()
    {
        _loggerMock = new Mock<ILogger<ProcessInputService>>();
        _configurationMock = new Mock<IConfiguration>();
        
        _service = new ProcessInputService(_loggerMock.Object, _configurationMock.Object);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithZeroTimeout_ShouldReturnImmediately()
    {
        // Arrange
        var processId = "test-process";
        var expectedOutput = "test output";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = true,
            Output = new System.Text.StringBuilder(expectedOutput)
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 0).Result;

        // Assert
        Assert.Contains(expectedOutput, result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithPositiveTimeout_ShouldWaitForCompletion()
    {
        // Arrange
        var processId = "test-process";
        var expectedOutput = "test output";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = true,
            Output = new System.Text.StringBuilder(expectedOutput)
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 1).Result;

        // Assert
        Assert.Contains(expectedOutput, result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithNonExistentProcess_ShouldReturnProcessNotFound()
    {
        // Arrange
        var processId = "non-existent-process";

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 0).Result;

        // Assert
        Assert.Equal("Process not found", result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithTimeout_ShouldReturnPartialOutput()
    {
        // Arrange
        var processId = "test-process";
        var expectedOutput = "partial output";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = true,
            Output = new System.Text.StringBuilder(expectedOutput)
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 1).Result;

        // Assert
        Assert.Contains(expectedOutput, result);
        Assert.Contains("STATUS: Running", result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithCompletedProcess_ShouldReturnCompleteOutput()
    {
        // Arrange
        var processId = "test-process";
        var expectedOutput = "complete output";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = false, // Process completed
            Output = new System.Text.StringBuilder(expectedOutput)
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 5).Result;

        // Assert
        Assert.Contains(expectedOutput, result);
        Assert.Contains("STATUS: Stopped", result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithNegativeTimeout_ShouldReturnImmediately()
    {
        // Arrange
        var processId = "test-process";
        var expectedOutput = "test output";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = true,
            Output = new System.Text.StringBuilder(expectedOutput)
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, -1).Result;

        // Assert
        Assert.Contains(expectedOutput, result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithErrorOutput_ShouldIncludeErrorInResult()
    {
        // Arrange
        var processId = "test-process";
        var expectedOutput = "test output";
        var expectedError = "test error";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = true,
            Output = new System.Text.StringBuilder(expectedOutput),
            Error = new System.Text.StringBuilder(expectedError)
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 0).Result;

        // Assert
        Assert.Contains(expectedOutput, result);
        Assert.Contains(expectedError, result);
        Assert.Contains("=== OUTPUT ===", result);
        Assert.Contains("=== ERROR ===", result);
    }

    [Fact]
    public void GetOutputWithTimeoutAsync_WithEmptyOutput_ShouldReturnStatusOnly()
    {
        // Arrange
        var processId = "test-process";
        
        // Mock the GetOutput method to return expected output
        var processInfo = new ProcessInputService.ProcessInfo
        {
            IsRunning = true,
            Output = new System.Text.StringBuilder(),
            Error = new System.Text.StringBuilder()
        };
        
        // Use reflection to add the process to the internal dictionary
        var processesField = typeof(ProcessInputService).GetField("_processes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var processes = processesField?.GetValue(_service) as System.Collections.Concurrent.ConcurrentDictionary<string, ProcessInputService.ProcessInfo>;
        processes?.TryAdd(processId, processInfo);

        // Act
        var result = _service.GetOutputWithTimeoutAsync(processId, 0).Result;

        // Assert
        Assert.Contains("STATUS: Running", result);
        Assert.DoesNotContain("=== OUTPUT ===", result);
        Assert.DoesNotContain("=== ERROR ===", result);
    }
}
