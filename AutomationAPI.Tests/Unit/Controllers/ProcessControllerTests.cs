using AutomationAPI.Services;
using AutomationAPI.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Controllers;

public class ProcessControllerTests
{
    private readonly Mock<ILogger<ProcessController>> _loggerMock;
    private readonly Mock<ILogger<EnhancedProcessService>> _serviceLoggerMock;
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly EnhancedProcessService _processService;
    private readonly ProcessController _controller;

    public ProcessControllerTests()
    {
        _loggerMock = new Mock<ILogger<ProcessController>>();
        _serviceLoggerMock = new Mock<ILogger<EnhancedProcessService>>();
        _configurationMock = new Mock<IConfiguration>();
        _processService = new EnhancedProcessService(_serviceLoggerMock.Object, _configurationMock.Object);
        _controller = new ProcessController(_processService, _loggerMock.Object);
    }

    [Fact]
    public void StartProcess_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var request = new StartProcessRequest
        {
            ProcessId = "test-process",
            FileName = "cmd.exe",
            Arguments = "/c echo test",
            RunAsAdministrator = false
        };

        // Act
        var result = _controller.StartProcess(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<StartProcessResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal("test-process", response.ProcessId);
        Assert.Contains("Process started", response.Message);
    }

    [Fact]
    public void StartProcess_WithInvalidFile_ShouldReturnError()
    {
        // Arrange
        var request = new StartProcessRequest
        {
            ProcessId = "test-process",
            FileName = "nonexistent.exe"
        };

        // Act
        var result = _controller.StartProcess(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<StartProcessResponse>(okResult.Value);
        
        Assert.False(response.Success);
        Assert.NotNull(response.Error);
    }

    [Fact]
    public async Task SendInput_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var processId = "test-process";
        var request = new ProcessInputRequest
        {
            Text = "test input",
            AddNewline = true
        };

        // First start a process
        var startRequest = new StartProcessRequest
        {
            ProcessId = processId,
            FileName = "cmd.exe",
            Arguments = "/c echo test"
        };
        _controller.StartProcess(startRequest);

        // Act
        var result = await _controller.SendInput(processId, request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = okResult.Value;
        
        Assert.NotNull(response);
    }

    [Fact]
    public async Task GetOutput_WithValidProcessId_ShouldReturnOutput()
    {
        // Arrange
        var processId = "test-process";
        
        // First start a process
        var startRequest = new StartProcessRequest
        {
            ProcessId = processId,
            FileName = "cmd.exe",
            Arguments = "/c echo test"
        };
        _controller.StartProcess(startRequest);

        // Act
        var result = await _controller.GetOutput(processId);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ProcessOutputResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Output);
    }

    [Fact]
    public void StopProcess_WithValidProcessId_ShouldReturnSuccess()
    {
        // Arrange
        var processId = "test-process";
        var request = new StopProcessRequest { Force = false };

        // First start a process
        var startRequest = new StartProcessRequest
        {
            ProcessId = processId,
            FileName = "cmd.exe",
            Arguments = "/c echo test"
        };
        _controller.StartProcess(startRequest);

        // Act
        var result = _controller.StopProcess(processId, request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = okResult.Value;
        
        Assert.NotNull(response);
    }

    [Fact]
    public void ListProcesses_ShouldReturnProcessList()
    {
        // Arrange
        // Start a test process
        var startRequest = new StartProcessRequest
        {
            ProcessId = "test-process",
            FileName = "cmd.exe",
            Arguments = "/c echo test"
        };
        _controller.StartProcess(startRequest);

        // Act
        var result = _controller.ListProcesses();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ProcessListResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.True(response.Count >= 1);
        Assert.True(response.Processes.Count >= 1);
    }

    [Fact]
    public async Task SendInput_WithTimeout_ShouldWaitAndReturnOutput()
    {
        // Arrange
        var processId = "test-process";
        var fileName = "cmd.exe";
        var arguments = "/c echo test";
        
        // Start a process first
        _processService.StartProcess(processId, fileName, arguments);
        
        var request = new ProcessInputRequest
        {
            Text = "echo timeout test",
            AddNewline = true,
            TimeoutSeconds = 2
        };

        // Act
        var result = await _controller.SendInput(processId, request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = okResult.Value;
        
        // Should return success with output after timeout
        Assert.NotNull(response);
    }

    [Fact]
    public async Task SendInput_WithZeroTimeout_ShouldReturnSuccessImmediately()
    {
        // Arrange
        var processId = "test-process";
        var fileName = "cmd.exe";
        var arguments = "/c echo test";
        
        // Start a process first
        _processService.StartProcess(processId, fileName, arguments);
        
        var request = new ProcessInputRequest
        {
            Text = "echo immediate test",
            AddNewline = true,
            TimeoutSeconds = 0
        };

        // Act
        var result = await _controller.SendInput(processId, request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = okResult.Value;
        
        // Should return success immediately without output
        Assert.NotNull(response);
    }

    [Fact]
    public async Task GetOutput_WithTimeout_ShouldWaitForCompletion()
    {
        // Arrange
        var processId = "test-process";
        var fileName = "cmd.exe";
        var arguments = "/c echo test";
        
        // Start a process first
        _processService.StartProcess(processId, fileName, arguments);

        // Act
        var result = await _controller.GetOutput(processId, 2);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ProcessOutputResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Output);
    }

    [Fact]
    public async Task GetOutput_WithZeroTimeout_ShouldReturnImmediately()
    {
        // Arrange
        var processId = "test-process";
        var fileName = "cmd.exe";
        var arguments = "/c echo test";
        
        // Start a process first
        _processService.StartProcess(processId, fileName, arguments);

        // Act
        var result = await _controller.GetOutput(processId, 0);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ProcessOutputResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Output);
    }
}
