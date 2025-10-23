using AutomationAPI.Services;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Integration
{
    public class ScreenshotRoleBasedIntegrationTests
    {
        private readonly Mock<ILogger<CursorMessagingService>> _cursorLoggerMock;
        private readonly CursorMessagingService _cursorMessagingService;

        public ScreenshotRoleBasedIntegrationTests()
        {
            _cursorLoggerMock = new Mock<ILogger<CursorMessagingService>>();
            _cursorMessagingService = new CursorMessagingService(_cursorLoggerMock.Object);
        }

        [Fact]
        public void GetAllRegistered_WithNoRegisteredWindows_ShouldReturnEmptyList()
        {
            // Act
            var result = _cursorMessagingService.GetAllRegistered();

            // Assert
            Assert.NotNull(result);
            Assert.Empty(result);
        }

        [Fact]
        public void RegisterByWindowTitle_WithValidParameters_ShouldReturnTrue()
        {
            // Arrange
            var windowTitle = "Test Window - Cursor";
            var role = "developer";

            // Act
            var result = _cursorMessagingService.RegisterByWindowTitle(windowTitle, role);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void RegisterByWindowTitle_WithEmptyParameters_ShouldReturnFalse()
        {
            // Arrange
            var windowTitle = "";
            var role = "";

            // Act
            var result = _cursorMessagingService.RegisterByWindowTitle(windowTitle, role);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void RegisterByWindowTitle_WithNullParameters_ShouldReturnFalse()
        {
            // Arrange
            string? windowTitle = null;
            string? role = null;

            // Act
            var result = _cursorMessagingService.RegisterByWindowTitle(windowTitle!, role!);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void RegisterByWindowTitle_WithDuplicateWindow_ShouldReturnFalse()
        {
            // Arrange
            var windowTitle = "Test Window - Cursor";
            var role1 = "developer";
            var role2 = "tester";

            // Act
            var firstResult = _cursorMessagingService.RegisterByWindowTitle(windowTitle, role1);
            var secondResult = _cursorMessagingService.RegisterByWindowTitle(windowTitle, role2);

            // Assert
            Assert.True(firstResult);
            Assert.False(secondResult);
        }

        [Fact]
        public void GetAllRegistered_WithRegisteredWindows_ShouldReturnRegisteredWindows()
        {
            // Arrange
            var windowTitle1 = "Test Window 1 - Cursor";
            var role1 = "developer";
            var windowTitle2 = "Test Window 2 - Cursor";
            var role2 = "tester";

            _cursorMessagingService.RegisterByWindowTitle(windowTitle1, role1);
            _cursorMessagingService.RegisterByWindowTitle(windowTitle2, role2);

            // Act
            var result = _cursorMessagingService.GetAllRegistered();

            // Assert
            Assert.NotNull(result);
            Assert.Equal(2, result.Count);
            Assert.Contains(result, w => w.WindowTitle == windowTitle1 && w.Role == role1);
            Assert.Contains(result, w => w.WindowTitle == windowTitle2 && w.Role == role2);
        }

        [Fact]
        public void UnregisterByWindowTitle_WithValidParameters_ShouldReturnTrue()
        {
            // Arrange
            var windowTitle = "Test Window - Cursor";
            var role = "developer";
            _cursorMessagingService.RegisterByWindowTitle(windowTitle, role);

            // Act
            var result = _cursorMessagingService.UnregisterByWindowTitle(windowTitle, role);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void UnregisterByWindowTitle_WithNonExistentWindow_ShouldReturnFalse()
        {
            // Arrange
            var windowTitle = "Non Existent Window - Cursor";
            var role = "developer";

            // Act
            var result = _cursorMessagingService.UnregisterByWindowTitle(windowTitle, role);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void UnregisterByWindowTitle_WithEmptyParameters_ShouldReturnFalse()
        {
            // Arrange
            var windowTitle = "";
            var role = "";

            // Act
            var result = _cursorMessagingService.UnregisterByWindowTitle(windowTitle, role);

            // Assert
            Assert.False(result);
        }
    }
}
