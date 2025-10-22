using AutomationAPI.Application.Interfaces;
using AutomationAPI.Application.Services;
using AutomationAPI.Controllers;
using AutomationAPI.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Controllers;

public class ProcessManagementControllerTests
{
    private readonly Mock<IProcessManagementService> _processManagementServiceMock;
    private readonly Mock<ILogger<ProcessManagementController>> _loggerMock;
    private readonly ProcessManagementController _controller;

    public ProcessManagementControllerTests()
    {
        _processManagementServiceMock = new Mock<IProcessManagementService>();
        _loggerMock = new Mock<ILogger<ProcessManagementController>>();
        _controller = new ProcessManagementController(_processManagementServiceMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task StartPowerShell_WithTimeout_ShouldCallServiceWithTimeout()
    {
        // Arrange
        var request = new AutomationAPI.Application.DTOs.StartPowerShellRequestDto
        {
            ProcessId = "test-process",
            WorkingDirectory = "C:\\Test",
            UseLegacy = false,
            RunAsAdministrator = false,
            TimeoutSeconds = 10
        };

        var expectedProcess = new ProcessSession
        {
            Id = "test-process",
            FileName = "pwsh.exe",
            Arguments = "-NoLogo -NoProfile -NonInteractive -WorkingDirectory \"C:\\Test\"",
            IsRunning = true,
            CreatedAt = DateTime.UtcNow
        };

        _processManagementServiceMock.Setup(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            request.RunAsAdministrator,
            request.TimeoutSeconds))
            .ReturnsAsync(expectedProcess);

        // Act
        var result = await _controller.StartPowerShell(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<AutomationAPI.Application.DTOs.StartProcessResponseDto>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal("test-process", response.ProcessId);
        Assert.Equal("PowerShell session started", response.Message);

        _processManagementServiceMock.Verify(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            request.RunAsAdministrator,
            request.TimeoutSeconds), Times.Once);
    }

    [Fact]
    public async Task StartPowerShell_WithZeroTimeout_ShouldCallServiceWithZeroTimeout()
    {
        // Arrange
        var request = new AutomationAPI.Application.DTOs.StartPowerShellRequestDto
        {
            ProcessId = "test-process",
            TimeoutSeconds = 0
        };

        var expectedProcess = new ProcessSession
        {
            Id = "test-process",
            FileName = "pwsh.exe",
            Arguments = "-NoLogo -NoProfile -NonInteractive",
            IsRunning = true,
            CreatedAt = DateTime.UtcNow
        };

        _processManagementServiceMock.Setup(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            request.RunAsAdministrator,
            request.TimeoutSeconds))
            .ReturnsAsync(expectedProcess);

        // Act
        var result = await _controller.StartPowerShell(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<AutomationAPI.Application.DTOs.StartProcessResponseDto>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal("test-process", response.ProcessId);

        _processManagementServiceMock.Verify(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            request.RunAsAdministrator,
            request.TimeoutSeconds), Times.Once);
    }

    [Fact]
    public async Task StartPowerShell_WithException_ShouldReturnErrorResponse()
    {
        // Arrange
        var request = new AutomationAPI.Application.DTOs.StartPowerShellRequestDto
        {
            ProcessId = "test-process",
            TimeoutSeconds = 5
        };

        _processManagementServiceMock.Setup(x => x.StartPowerShellAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<bool>(),
            It.IsAny<bool>(),
            It.IsAny<int>()))
            .ThrowsAsync(new Exception("Test exception"));

        // Act
        var result = await _controller.StartPowerShell(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<AutomationAPI.Application.DTOs.StartProcessResponseDto>(okResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Test exception", response.Error);
    }

    [Fact]
    public async Task StartPowerShell_WithLegacyPowerShell_ShouldCallServiceWithLegacyFlag()
    {
        // Arrange
        var request = new AutomationAPI.Application.DTOs.StartPowerShellRequestDto
        {
            ProcessId = "test-process",
            UseLegacy = true,
            TimeoutSeconds = 5
        };

        var expectedProcess = new ProcessSession
        {
            Id = "test-process",
            FileName = "powershell.exe",
            Arguments = "-NoLogo -NoProfile -NonInteractive",
            IsRunning = true,
            CreatedAt = DateTime.UtcNow
        };

        _processManagementServiceMock.Setup(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            request.RunAsAdministrator,
            request.TimeoutSeconds))
            .ReturnsAsync(expectedProcess);

        // Act
        var result = await _controller.StartPowerShell(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<AutomationAPI.Application.DTOs.StartProcessResponseDto>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal("test-process", response.ProcessId);

        _processManagementServiceMock.Verify(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            true, // UseLegacy should be true
            request.RunAsAdministrator,
            request.TimeoutSeconds), Times.Once);
    }

    [Fact]
    public async Task StartPowerShell_WithRunAsAdministrator_ShouldCallServiceWithRunAsAdministratorFlag()
    {
        // Arrange
        var request = new AutomationAPI.Application.DTOs.StartPowerShellRequestDto
        {
            ProcessId = "test-process",
            RunAsAdministrator = true,
            TimeoutSeconds = 5
        };

        var expectedProcess = new ProcessSession
        {
            Id = "test-process",
            FileName = "pwsh.exe",
            Arguments = "-NoLogo -NoProfile -NonInteractive",
            IsRunning = true,
            CreatedAt = DateTime.UtcNow
        };

        _processManagementServiceMock.Setup(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            request.RunAsAdministrator,
            request.TimeoutSeconds))
            .ReturnsAsync(expectedProcess);

        // Act
        var result = await _controller.StartPowerShell(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<AutomationAPI.Application.DTOs.StartProcessResponseDto>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal("test-process", response.ProcessId);

        _processManagementServiceMock.Verify(x => x.StartPowerShellAsync(
            request.ProcessId,
            request.WorkingDirectory,
            request.UseLegacy,
            true, // RunAsAdministrator should be true
            request.TimeoutSeconds), Times.Once);
    }
}
