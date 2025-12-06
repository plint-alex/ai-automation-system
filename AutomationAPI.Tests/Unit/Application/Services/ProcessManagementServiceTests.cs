using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Application.Services;
using AutomationAPI.Shared.Domain.Entities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Application.Services;

public class ProcessManagementServiceTests
{
    private readonly Mock<IRepository<ProcessSession>> _processRepositoryMock;
    private readonly Mock<IProcessInputService> _processInputServiceMock;
    private readonly Mock<ILogger<ProcessManagementService>> _loggerMock;
    private readonly ProcessManagementService _service;

    public ProcessManagementServiceTests()
    {
        _processRepositoryMock = new Mock<IRepository<ProcessSession>>();
        _processInputServiceMock = new Mock<IProcessInputService>();
        _loggerMock = new Mock<ILogger<ProcessManagementService>>();
        
        _service = new ProcessManagementService(
            _processRepositoryMock.Object,
            _processInputServiceMock.Object,
            _loggerMock.Object);
    }

    [Fact]
    public async Task StartProcessAsync_ShouldCreateProcessSession()
    {
        // Arrange
        var processId = "test-process";
        var fileName = "test.exe";
        var arguments = "--test";
        var message = "Process started successfully";
        
        _processInputServiceMock.Setup(x => x.StartProcess(processId, fileName, arguments, false))
            .Returns(message);

        // Act
        var result = await _service.StartProcessAsync(processId, fileName, arguments, false);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        Assert.Equal(fileName, result.FileName);
        Assert.Equal(arguments, result.Arguments);
        Assert.True(result.IsRunning);
        Assert.True(result.CreatedAt > DateTime.MinValue);
        
        _processRepositoryMock.Verify(x => x.AddAsync(It.IsAny<ProcessSession>()), Times.Once);
    }

    [Fact]
    public async Task SendInputAsync_WithNewline_ShouldCallProcessInputService()
    {
        // Arrange
        var processId = "test-process";
        var text = "test input";
        var process = new ProcessSession { Id = processId, IsRunning = true };
        
        _processRepositoryMock.Setup(x => x.GetByIdAsync(processId))
            .ReturnsAsync(process);
        _processInputServiceMock.Setup(x => x.IsRunning(processId))
            .Returns(true);
        _processInputServiceMock.Setup(x => x.SendInput(processId, text))
            .Returns(true);

        // Act
        var result = await _service.SendInputAsync(processId, text, true);

        // Assert
        Assert.True(result);
        _processInputServiceMock.Verify(x => x.IsRunning(processId), Times.Once);
        _processInputServiceMock.Verify(x => x.SendInput(processId, text), Times.Once);
        _processRepositoryMock.Verify(x => x.UpdateAsync(It.IsAny<ProcessSession>()), Times.Once);
    }

    [Fact]
    public async Task SendInputAsync_WithoutNewline_ShouldCallProcessInputService()
    {
        // Arrange
        var processId = "test-process";
        var text = "test input";
        var process = new ProcessSession { Id = processId, IsRunning = true };
        
        _processRepositoryMock.Setup(x => x.GetByIdAsync(processId))
            .ReturnsAsync(process);
        _processInputServiceMock.Setup(x => x.IsRunning(processId))
            .Returns(true);
        _processInputServiceMock.Setup(x => x.SendInputNoNewline(processId, text))
            .Returns(true);

        // Act
        var result = await _service.SendInputAsync(processId, text, false);

        // Assert
        Assert.True(result);
        _processInputServiceMock.Verify(x => x.IsRunning(processId), Times.Once);
        _processInputServiceMock.Verify(x => x.SendInputNoNewline(processId, text), Times.Once);
    }

    [Fact]
    public async Task GetOutputAsync_ShouldReturnOutput()
    {
        // Arrange
        var processId = "test-process";
        var process = new ProcessSession { Id = processId, IsRunning = true };
        var output = "test output";
        
        _processRepositoryMock.Setup(x => x.GetByIdAsync(processId))
            .ReturnsAsync(process);
        _processInputServiceMock.Setup(x => x.GetOutput(processId))
            .Returns(output);

        // Act
        var result = await _service.GetOutputAsync(processId);

        // Assert
        Assert.Equal(output, result);
        _processRepositoryMock.Verify(x => x.UpdateAsync(It.IsAny<ProcessSession>()), Times.Once);
    }

    [Fact]
    public async Task StopProcessAsync_ShouldStopProcessAndUpdateSession()
    {
        // Arrange
        var processId = "test-process";
        var process = new ProcessSession { Id = processId, IsRunning = true };
        
        _processRepositoryMock.Setup(x => x.GetByIdAsync(processId))
            .ReturnsAsync(process);
        _processInputServiceMock.Setup(x => x.StopProcess(processId, false))
            .Returns(true);

        // Act
        var result = await _service.StopProcessAsync(processId, false);

        // Assert
        Assert.True(result);
        _processInputServiceMock.Verify(x => x.StopProcess(processId, false), Times.Once);
        _processRepositoryMock.Verify(x => x.UpdateAsync(It.Is<ProcessSession>(p => !p.IsRunning)), Times.Once);
    }

    [Fact]
    public async Task IsRunningAsync_ShouldCheckProcessStatus()
    {
        // Arrange
        var processId = "test-process";
        var process = new ProcessSession { Id = processId, IsRunning = true };
        
        _processRepositoryMock.Setup(x => x.GetByIdAsync(processId))
            .ReturnsAsync(process);
        _processInputServiceMock.Setup(x => x.IsRunning(processId))
            .Returns(true);

        // Act
        var result = await _service.IsRunningAsync(processId);

        // Assert
        Assert.True(result);
        _processInputServiceMock.Verify(x => x.IsRunning(processId), Times.Once);
    }

    [Fact]
    public async Task StartPowerShellAsync_ShouldStartPowerShellProcess()
    {
        // Arrange
        var processId = "pwsh-test";
        var workingDirectory = "/test";
        var message = "PowerShell started";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "pwsh.exe", 
            It.IsAny<string>(), 
            false))
            .Returns(message);

        // Act
        var result = await _service.StartPowerShellAsync(processId, workingDirectory, false, false, 0);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        Assert.Equal("pwsh.exe", result.FileName);
        Assert.Contains("-WorkingDirectory", result.Arguments);
        Assert.Contains(workingDirectory, result.Arguments);
    }

    [Fact]
    public async Task StartPowerShellAsync_WithTimeout_ShouldCallGetOutputWithTimeout()
    {
        // Arrange
        var processId = "pwsh-test";
        var wait = 5;
        var message = "PowerShell started";
        var output = "test output";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "pwsh.exe", 
            It.IsAny<string>(), 
            false))
            .Returns(message);
        
        _processInputServiceMock.Setup(x => x.GetOutputWithTimeoutAsync(processId, wait))
            .ReturnsAsync(output);

        // Act
        var result = await _service.StartPowerShellAsync(processId, null, false, false, wait);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        _processInputServiceMock.Verify(x => x.GetOutputWithTimeoutAsync(processId, wait), Times.Once);
    }

    [Fact]
    public async Task StartPowerShellAsync_WithZeroTimeout_ShouldNotCallGetOutputWithTimeout()
    {
        // Arrange
        var processId = "pwsh-test";
        var message = "PowerShell started";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "pwsh.exe", 
            It.IsAny<string>(), 
            false))
            .Returns(message);

        // Act
        var result = await _service.StartPowerShellAsync(processId, null, false, false, 0);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        _processInputServiceMock.Verify(x => x.GetOutputWithTimeoutAsync(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task StartPowerShellAsync_WithLegacyPowerShell_ShouldUsePowershellExe()
    {
        // Arrange
        var processId = "pwsh-test";
        var message = "PowerShell started";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "powershell.exe", 
            It.IsAny<string>(), 
            false))
            .Returns(message);

        // Act
        var result = await _service.StartPowerShellAsync(processId, null, true, false, 0);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        _processInputServiceMock.Verify(x => x.StartProcess(
            processId, 
            "powershell.exe", 
            It.IsAny<string>(), 
            false), Times.Once);
    }

    [Fact]
    public async Task StartPowerShellAsync_WithRunAsAdministrator_ShouldPassRunAsAdministratorFlag()
    {
        // Arrange
        var processId = "pwsh-test";
        var message = "PowerShell started";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "pwsh.exe", 
            It.IsAny<string>(), 
            true))
            .Returns(message);

        // Act
        var result = await _service.StartPowerShellAsync(processId, null, false, true, 0);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        _processInputServiceMock.Verify(x => x.StartProcess(
            processId, 
            "pwsh.exe", 
            It.IsAny<string>(), 
            true), Times.Once);
    }

    [Fact]
    public async Task StartPowerShellAsync_WithoutWorkingDirectory_ShouldNotIncludeWorkingDirectoryArgument()
    {
        // Arrange
        var processId = "pwsh-test";
        var message = "PowerShell started";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "pwsh.exe", 
            It.IsAny<string>(), 
            false))
            .Returns(message);

        // Act
        var result = await _service.StartPowerShellAsync(processId, null, false, false, 0);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(processId, result.Id);
        Assert.DoesNotContain("-WorkingDirectory", result.Arguments);
    }

    [Fact]
    public async Task StartPowerShellAsync_WithAutoGeneratedProcessId_ShouldGenerateUniqueId()
    {
        // Arrange
        var message = "PowerShell started";
        
        _processInputServiceMock.Setup(x => x.StartProcess(
            It.IsAny<string>(), 
            "pwsh.exe", 
            It.IsAny<string>(), 
            false))
            .Returns(message);

        // Act
        var result = await _service.StartPowerShellAsync(null, null, false, false, 0);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Id);
        Assert.StartsWith("pwsh-", result.Id);
        Assert.Equal(37, result.Id.Length); // "pwsh-" + 32 character GUID (without dashes)
    }

    [Fact]
    public async Task StopAllProcessesAsync_ShouldStopAllProcesses()
    {
        // Arrange
        var processes = new List<ProcessSession>
        {
            new() { Id = "process1", IsRunning = true },
            new() { Id = "process2", IsRunning = true }
        };
        
        _processRepositoryMock.Setup(x => x.FindAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ProcessSession, bool>>>()))
            .ReturnsAsync(processes);
        _processInputServiceMock.Setup(x => x.StopAllProcesses())
            .Returns(2);

        // Act
        var result = await _service.StopAllProcessesAsync();

        // Assert
        Assert.Equal(2, result);
        _processInputServiceMock.Verify(x => x.StopAllProcesses(), Times.Once);
        _processRepositoryMock.Verify(x => x.UpdateAsync(It.IsAny<ProcessSession>()), Times.Exactly(2));
    }
}
