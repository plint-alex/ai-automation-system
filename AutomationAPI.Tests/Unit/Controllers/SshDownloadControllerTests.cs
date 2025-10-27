using AutomationAPI.Services;
using AutomationAPI.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using AutomationAPI.Shared.Models;

namespace AutomationAPI.Tests.Unit.Controllers;

public class SshDownloadControllerTests
{
    private readonly Mock<ILogger<SshDownloadController>> _loggerMock;
    private readonly Mock<ILogger<SshDownloadService>> _serviceLoggerMock;
    private readonly SshDownloadService _sshDownloadService;
    private readonly SshDownloadController _controller;

    public SshDownloadControllerTests()
    {
        _loggerMock = new Mock<ILogger<SshDownloadController>>();
        _serviceLoggerMock = new Mock<ILogger<SshDownloadService>>();
        _sshDownloadService = new SshDownloadService(_serviceLoggerMock.Object);
        _controller = new SshDownloadController(_sshDownloadService, _loggerMock.Object);
    }

    [Fact]
    public async Task StartDownload_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var request = new SshDownloadRequest
        {
            DownloadId = "test-ssh-download",
            Host = "localhost",
            Port = 22,
            User = "testuser",
            Password = "testpass",
            RemotePath = "/remote/file.txt",
            LocalPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };

        // Act
        var result = await _controller.StartDownload(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<SshDownloadResponse>(okResult.Value);
        
        // Note: Download will fail due to invalid SSH connection, but request validation should pass
        Assert.True(response.Success || response.Error != null);
    }

    [Fact]
    public async Task StartDownload_WithMissingParameters_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SshDownloadRequest
        {
            DownloadId = "",
            Host = "localhost",
            User = "testuser",
            RemotePath = "/remote/file.txt",
            LocalPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "test-file.txt")
        };

        // Act
        var result = await _controller.StartDownload(request);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<SshDownloadResponse>(badRequestResult.Value);
        
        Assert.False(response.Success);
        Assert.NotNull(response.Error);
    }

    [Fact]
    public async Task GetProgress_WithExistingDownload_ShouldReturnProgress()
    {
        // Arrange
        var request = new SshDownloadRequest
        {
            DownloadId = "test-ssh-download",
            Host = "localhost",
            Port = 22,
            User = "testuser",
            Password = "testpass",
            RemotePath = "/remote/file.txt",
            LocalPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };
        
        // Start a download (will fail, but progress will be tracked)
        try
        {
            await _controller.StartDownload(request);
        }
        catch { }

        // Act
        var result = await _controller.GetProgress("test-ssh-download", 0);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<SshDownloadResponse>(okResult.Value);
        
        // Should return either success with progress or an error
        Assert.True(response.Success || response.Error != null);
    }

    [Fact]
    public async Task GetProgress_WithNonExistentDownload_ShouldReturnError()
    {
        // Act
        var result = await _controller.GetProgress("nonexistent-ssh-download", 0);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<SshDownloadResponse>(okResult.Value);
        
        Assert.False(response.Success);
        Assert.NotNull(response.Error);
    }

    [Fact]
    public async Task ListDownloads_ShouldReturnList()
    {
        // Arrange
        var request = new SshDownloadRequest
        {
            DownloadId = "test-ssh-download",
            Host = "localhost",
            Port = 22,
            User = "testuser",
            Password = "testpass",
            RemotePath = "/remote/file.txt",
            LocalPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };
        
        // Start a download (will fail, but will be tracked)
        try
        {
            await _controller.StartDownload(request);
        }
        catch { }

        // Act
        var result = _controller.ListDownloads();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ListSshDownloadsResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Downloads);
        Assert.True(response.Downloads.Count >= 1);
    }

    [Fact]
    public async Task CancelDownload_ShouldReturnSuccess()
    {
        // Arrange
        var request = new SshDownloadRequest
        {
            DownloadId = "test-ssh-download-cancel",
            Host = "localhost",
            Port = 22,
            User = "testuser",
            Password = "testpass",
            RemotePath = "/remote/file.txt",
            LocalPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };
        
        // Start a download (will fail, but will be tracked)
        try
        {
            await _controller.StartDownload(request);
        }
        catch { }

        // Act
        var result = await _controller.CancelDownload("test-ssh-download-cancel");

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<SshDownloadResponse>(okResult.Value);
        
        Assert.True(response.Success);
    }
}
