using AutomationAPI.Services;
using AutomationAPI.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Http;
using Moq;
using Xunit;
using AutomationAPI.Shared.Models;
using System.IO;

namespace AutomationAPI.Tests.Unit.Controllers;

public class DownloadControllerTests
{
    private readonly Mock<ILogger<DownloadController>> _loggerMock;
    private readonly Mock<ILogger<DownloadService>> _serviceLoggerMock;
    private readonly Mock<IHttpClientFactory> _httpClientFactoryMock;
    private readonly DownloadService _downloadService;
    private readonly DownloadController _controller;

    public DownloadControllerTests()
    {
        _loggerMock = new Mock<ILogger<DownloadController>>();
        _serviceLoggerMock = new Mock<ILogger<DownloadService>>();
        _httpClientFactoryMock = new Mock<IHttpClientFactory>();
        _httpClientFactoryMock.Setup(x => x.CreateClient()).Returns(new System.Net.Http.HttpClient());
        _downloadService = new DownloadService(_serviceLoggerMock.Object, _httpClientFactoryMock.Object);
        _controller = new DownloadController(_downloadService, _loggerMock.Object);
    }

    [Fact]
    public async Task StartDownload_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var request = new DownloadRequest
        {
            DownloadId = "test-download",
            Url = "https://example.com/file.txt",
            FilePath = Path.Combine(Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };

        // Act
        var result = await _controller.StartDownload(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<DownloadResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Progress);
    }

    [Fact]
    public async Task StartDownload_WithMissingParameters_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new DownloadRequest
        {
            DownloadId = "",
            Url = "https://example.com/file.txt",
            FilePath = Path.Combine(Path.GetTempPath(), "test-file.txt")
        };

        // Act
        var result = await _controller.StartDownload(request);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<DownloadResponse>(badRequestResult.Value);
        
        Assert.False(response.Success);
        Assert.NotNull(response.Error);
    }

    [Fact]
    public async Task GetProgress_WithExistingDownload_ShouldReturnProgress()
    {
        // Arrange
        var request = new DownloadRequest
        {
            DownloadId = "test-download",
            Url = "https://example.com/file.txt",
            FilePath = Path.Combine(Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };
        await _controller.StartDownload(request);

        // Act
        var result = await _controller.GetProgress("test-download", 0);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<DownloadResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Progress);
    }

    [Fact]
    public async Task GetProgress_WithNonExistentDownload_ShouldReturnError()
    {
        // Act
        var result = await _controller.GetProgress("nonexistent-download", 0);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<DownloadResponse>(okResult.Value);
        
        Assert.False(response.Success);
        Assert.NotNull(response.Error);
    }

    [Fact]
    public async Task ListDownloads_ShouldReturnList()
    {
        // Arrange
        var request = new DownloadRequest
        {
            DownloadId = "test-download",
            Url = "https://example.com/file.txt",
            FilePath = Path.Combine(Path.GetTempPath(), "test-file.txt"),
            WaitSeconds = 0
        };
        await _controller.StartDownload(request);

        // Act
        var result = _controller.ListDownloads();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ListDownloadsResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.NotNull(response.Downloads);
        Assert.True(response.Downloads.Count >= 1);
    }
}
