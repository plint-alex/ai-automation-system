using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Application.Services;
using AutomationAPI.Shared.Domain.Entities;
using AutomationAPI.Shared.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Application.Services;

public class WebAutomationServiceTests
{
    private readonly Mock<IRepository<WebSession>> _sessionRepositoryMock;
    private readonly Mock<IWebDriverService> _webDriverServiceMock;
    private readonly Mock<ILogger<WebAutomationService>> _loggerMock;
    private readonly WebAutomationService _service;

    public WebAutomationServiceTests()
    {
        _sessionRepositoryMock = new Mock<IRepository<WebSession>>();
        _webDriverServiceMock = new Mock<IWebDriverService>();
        _loggerMock = new Mock<ILogger<WebAutomationService>>();
        
        _service = new WebAutomationService(
            _sessionRepositoryMock.Object,
            _webDriverServiceMock.Object,
            _loggerMock.Object);
    }

    [Fact]
    public async Task CreateSessionAsync_ShouldCreateAndReturnSession()
    {
        // Act
        var result = await _service.CreateSessionAsync();

        // Assert
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.True(result.IsActive);
        Assert.True(result.CreatedAt > DateTime.MinValue);
        
        _sessionRepositoryMock.Verify(x => x.AddAsync(It.IsAny<WebSession>()), Times.Once);
    }

    [Fact]
    public async Task NavigateToUrlAsync_ShouldUpdateSessionAndCallWebDriver()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var url = "https://example.com";
        var session = new WebSession { Id = sessionId, IsActive = true };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act
        await _service.NavigateToUrlAsync(sessionId, url);

        // Assert
        _webDriverServiceMock.Verify(x => x.NavigateToUrlAsync(url), Times.Once);
        _sessionRepositoryMock.Verify(x => x.UpdateAsync(It.Is<WebSession>(s => s.Url == url)), Times.AtLeastOnce);
    }

    [Fact]
    public async Task NavigateToUrlAsync_WithInactiveSession_ShouldThrowException()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = false };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.NavigateToUrlAsync(sessionId, "https://example.com"));
    }

    [Fact]
    public async Task ClickElementAsync_ShouldCallWebDriver()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var selector = "#button";
        var session = new WebSession { Id = sessionId, IsActive = true };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act
        await _service.ClickElementAsync(sessionId, selector);

        // Assert
        _webDriverServiceMock.Verify(x => x.ClickElementAsync(selector), Times.Once);
    }

    [Fact]
    public async Task GetNetworkRequestsAsync_ShouldReturnNetworkRequests()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var networkRequests = new List<NetworkRequest>
        {
            new() { Url = "https://example.com", Method = "GET", StatusCode = 200 }
        };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);
        _webDriverServiceMock.Setup(x => x.GetNetworkRequests())
            .Returns(networkRequests);

        // Act
        var result = await _service.GetNetworkRequestsAsync(sessionId);

        // Assert
        Assert.NotNull(result);
        Assert.Single(result);
        Assert.Equal("https://example.com", result[0].Url);
    }

    [Fact]
    public async Task TakeScreenshotWithAutoPasteAsync_FullPage_ShouldCallWebDriverService()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var prompt = "Test screenshot";
        var role = "developer";
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act - Full page screenshot (default coordinates 0,0,0,0)
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId, 0, 0, 0, 0, false, prompt, role);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyCroppedScreenshotAndAutoPasteAsync(0, 0, 0, 0, false, prompt, role), Times.Once);
    }

    [Fact]
    public async Task TakeScreenshotWithAutoPasteAsync_WithDefaultParameters_ShouldCallWebDriverService()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act - Default parameters (full page, no grid, no prompt, no role)
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyCroppedScreenshotAndAutoPasteAsync(0, 0, 0, 0, false, null, null), Times.Once);
    }

    [Fact]
    public async Task TakeScreenshotWithAutoPasteAsync_Cropped_ShouldCallWebDriverService()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var x1 = 100;
        var y1 = 200;
        var x2 = 500;
        var y2 = 600;
        var grid = true;
        var prompt = "Test cropped screenshot";
        var role = "tester";
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act - Cropped screenshot with grid
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId, x1, y1, x2, y2, grid, prompt, role);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyCroppedScreenshotAndAutoPasteAsync(x1, y1, x2, y2, grid, prompt, role), Times.Once);
    }

    [Fact]
    public async Task TakeScreenshotWithAutoPasteAsync_FullPageWithGrid_ShouldCallWebDriverService()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var grid = true;
        var prompt = "Analyze page layout";
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act - Full page screenshot with grid enabled
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId, 0, 0, 0, 0, grid, prompt, null);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyCroppedScreenshotAndAutoPasteAsync(0, 0, 0, 0, grid, prompt, null), Times.Once);
    }

    [Fact]
    public async Task CloseSessionAsync_ShouldDeactivateSession()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act
        await _service.CloseSessionAsync(sessionId);

        // Assert
        _sessionRepositoryMock.Verify(x => x.UpdateAsync(It.Is<WebSession>(s => !s.IsActive)), Times.AtLeastOnce);
    }
}
