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
    public async Task TakeScreenshotAsync_ShouldReturnScreenshot()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var screenshotData = new byte[] { 1, 2, 3, 4 };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);
        _webDriverServiceMock.Setup(x => x.TakeScreenshotAsync(false))
            .ReturnsAsync(screenshotData);

        // Act
        var result = await _service.TakeScreenshotAsync(sessionId, false);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(screenshotData, result.Data);
        Assert.Equal("PNG", result.Format);
        Assert.False(result.IsFullPage);
        Assert.True(result.TakenAt > DateTime.MinValue);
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
    public async Task TakeScreenshotWithAutoPasteAsync_ShouldCallWebDriverService()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var fullPage = true;
        var prompt = "Test screenshot";
        var role = "developer";
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId, fullPage, prompt, role);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyScreenshotAndAutoPasteAsync(fullPage, prompt, role), Times.Once);
    }

    [Fact]
    public async Task TakeScreenshotWithAutoPasteAsync_WithDefaultParameters_ShouldCallWebDriverService()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyScreenshotAndAutoPasteAsync(false, null, null), Times.Once);
    }

    [Fact]
    public async Task TakeScreenshotWithAutoPasteAsync_WithRole_ShouldCallWebDriverServiceWithRole()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new WebSession { Id = sessionId, IsActive = true };
        var fullPage = false;
        var prompt = "Test with role";
        var role = "tester";
        
        _sessionRepositoryMock.Setup(x => x.GetByIdAsync(sessionId))
            .ReturnsAsync(session);

        // Act
        await _service.TakeScreenshotWithAutoPasteAsync(sessionId, fullPage, prompt, role);

        // Assert
        _webDriverServiceMock.Verify(x => x.CopyScreenshotAndAutoPasteAsync(fullPage, prompt, role), Times.Once);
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
