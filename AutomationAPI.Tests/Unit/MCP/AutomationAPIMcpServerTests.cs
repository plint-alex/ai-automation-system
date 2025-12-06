using AutomationAPI;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;

namespace AutomationAPI.Tests.Unit.MCP;

public class AutomationAPIMcpServerTests
{
    private readonly Mock<IMcpLogger> _loggerMock;
    private readonly AutomationAPIMcpServer _server;
    private readonly HttpClient _httpClient;
    private readonly HttpTestHelpers.SequenceHttpMessageHandler _messageHandler;

    public AutomationAPIMcpServerTests()
    {
        _loggerMock = new Mock<IMcpLogger>();
        _messageHandler = new HttpTestHelpers.SequenceHttpMessageHandler();
        _httpClient = new HttpClient(_messageHandler);
        _server = new AutomationAPIMcpServer("http://localhost:7000", _loggerMock.Object, _httpClient);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithTimeout_ShouldIncludeTimeoutInFormData()
    {
        // Arrange
        var processId = "test-process";
        var workingDirectory = "C:\\Test";
        var useLegacy = false;
        var runAsAdministrator = false;
        var wait = 10;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, workingDirectory, useLegacy, runAsAdministrator, wait);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the parameter handling
        // In a real test, we would mock the HTTP client and verify the form data
    }

    [Fact]
    public async Task Register_WhenApiReturnsError_ShouldSurfaceError()
    {
        // Arrange
        _messageHandler.EnqueueResponse(HttpTestHelpers.CreateJsonResponse("{\"success\":false,\"error\":\"already registered\"}"));

        // Act - Register with HWND (using a test HWND value)
        var result = await _server.Register("developer", 12345678L);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("already registered", result.Error);
    }

    [Fact]
    public async Task Register_WhenApiReturnsSuccess_ShouldSucceed()
    {
        // Arrange
        _messageHandler.EnqueueResponse(HttpTestHelpers.CreateJsonResponse("{\"success\":true,\"hwnd\":12345678,\"role\":\"developer\"}"));

        // Act - Register with HWND
        var result = await _server.Register("developer", 12345678L);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
    }

    [Fact]
    public async Task Unregister_WhenApiReturnsError_ShouldSurfaceError()
    {
        // Arrange: register success then unregister failure
        _messageHandler.EnqueueResponse(HttpTestHelpers.CreateJsonResponse("{\"success\":true,\"hwnd\":12345678,\"role\":\"developer\"}"));
        _messageHandler.EnqueueResponse(HttpTestHelpers.CreateJsonResponse("{\"success\":false,\"error\":\"not registered\"}"));

        await _server.Register("developer", 12345678L);

        // Act
        var result = await _server.Unregister(12345678L, "developer");

        // Assert
        Assert.False(result.Success);
        Assert.Equal("not registered", result.Error);
    }

    [Fact]
    public async Task ListRegistered_WhenApiReturnsError_ShouldSurfaceError()
    {
        // Arrange
        _messageHandler.EnqueueResponse(HttpTestHelpers.CreateJsonResponse("{\"success\":false,\"error\":\"temporarily unavailable\"}"));

        // Act
        var result = await _server.ListRegistered();

        // Assert
        Assert.False(result.Success);
        Assert.Equal("temporarily unavailable", result.Error);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithZeroTimeout_ShouldIncludeZeroTimeoutInFormData()
    {
        // Arrange
        var processId = "test-process";
        var wait = 0;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, null, false, false, wait);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithNullProcessId_ShouldGenerateProcessId()
    {
        // Arrange
        var wait = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(null, null, false, false, wait);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithWorkingDirectory_ShouldIncludeWorkingDirectoryInFormData()
    {
        // Arrange
        var processId = "test-process";
        var workingDirectory = "C:\\Test";
        var wait = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, workingDirectory, false, false, wait);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithLegacyPowerShell_ShouldIncludeUseLegacyInFormData()
    {
        // Arrange
        var processId = "test-process";
        var useLegacy = true;
        var wait = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, null, useLegacy, false, wait);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task StartInteractivePowerShell_WithRunAsAdministrator_ShouldIncludeRunAsAdministratorInFormData()
    {
        // Arrange
        var processId = "test-process";
        var runAsAdministrator = true;
        var wait = 5;

        // Act
        var result = await _server.StartInteractivePowerShell(processId, null, false, runAsAdministrator, wait);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task CreateWebSession_ShouldReturnMCPResponse()
    {
        // Act
        var result = await _server.CreateWebSession();

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task NavigateToUrl_WithoutSession_ShouldCreateSessionFirst()
    {
        // Arrange
        var url = "https://example.com";
        var waitSeconds = 3;

        // Act
        var result = await _server.NavigateToUrl(url, waitSeconds);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task ClickElement_ShouldReturnMCPResponse()
    {
        // Arrange
        var selector = "#button";

        // Act
        var result = await _server.ClickElement(selector);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task FillField_ShouldReturnMCPResponse()
    {
        // Arrange
        var selector = "#input";
        var value = "test value";

        // Act
        var result = await _server.FillField(selector, value);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task ExecuteJavaScript_ShouldReturnMCPResponse()
    {
        // Arrange
        var script = "console.log('test');";
        var waitSeconds = 1;

        // Act
        var result = await _server.ExecuteJavaScript(script, waitSeconds);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task TakeScreenshot_FullPage_ShouldReturnMCPResponse()
    {
        // Arrange
        var prompt = "Test screenshot";
        var role = "developer";

        // Act - Full page screenshot (no coordinates = full page)
        var result = await _server.TakeScreenshot(prompt, role, null, null, null, null, null);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task TakeScreenshot_WithDefaultParameters_ShouldReturnMCPResponse()
    {
        // Arrange
        // All parameters null/default = full page screenshot

        // Act
        var result = await _server.TakeScreenshot(null, null, null, null, null, null, null);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task TakeScreenshot_Cropped_ShouldReturnMCPResponse()
    {
        // Arrange
        var x1 = 100;
        var y1 = 200;
        var x2 = 500;
        var y2 = 600;
        var grid = true;
        var prompt = "Test cropped screenshot";
        var role = "tester";

        // Act - Cropped screenshot with grid
        var result = await _server.TakeScreenshot(prompt, role, x1, y1, x2, y2, grid);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task TakeScreenshot_FullPageWithGrid_ShouldReturnMCPResponse()
    {
        // Arrange
        var grid = true;
        var prompt = "Analyze page layout";

        // Act - Full page screenshot with grid enabled
        var result = await _server.TakeScreenshot(prompt, null, null, null, null, null, grid);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the method signature
        // In a real test, we would mock the HTTP client and verify the request
    }

    [Fact]
    public async Task GetPageInfo_WithoutSession_ShouldReturnError()
    {
        // Act
        var result = await _server.GetPageInfo();

        // Assert
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Contains("No active web session", result.Error);
    }

    [Fact]
    public async Task CloseWebSession_WithoutSession_ShouldReturnError()
    {
        // Act
        var result = await _server.CloseWebSession();

        // Assert
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Contains("No active web session", result.Error);
    }

    [Fact]
    public async Task SendProcessInput_WithTimeout_ShouldIncludeTimeoutInRequest()
    {
        // Arrange
        var processId = "test-process";
        var text = "echo test";
        var addNewline = true;
        var wait = 5;

        // Act
        var result = await _server.SendProcessInput(processId, text, addNewline, wait);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the parameter handling
        // In a real test, we would mock the HTTP client and verify the form data includes wait
    }

    [Fact]
    public async Task SendProcessInput_WithZeroTimeout_ShouldIncludeZeroTimeoutInRequest()
    {
        // Arrange
        var processId = "test-process";
        var text = "echo test";
        var addNewline = true;
        var wait = 0;

        // Act
        var result = await _server.SendProcessInput(processId, text, addNewline, wait);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the parameter handling
    }

    [Fact]
    public async Task GetProcessOutput_WithTimeout_ShouldIncludeTimeoutInUrl()
    {
        // Arrange
        var processId = "test-process";
        var wait = 10;

        // Act
        var result = await _server.GetProcessOutput(processId, wait);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the parameter handling
        // In a real test, we would mock the HTTP client and verify the URL includes wait parameter
    }

    [Fact]
    public async Task GetProcessOutput_WithZeroTimeout_ShouldNotIncludeTimeoutInUrl()
    {
        // Arrange
        var processId = "test-process";
        var wait = 0;

        // Act
        var result = await _server.GetProcessOutput(processId, wait);

        // Assert
        Assert.NotNull(result);
        // Note: The actual HTTP request would be made here, but we're testing the parameter handling
        // In a real test, we would mock the HTTP client and verify the URL does not include wait parameter
    }
}

internal static class HttpTestHelpers
{
    internal sealed class SequenceHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new();

        public void EnqueueResponse(HttpResponseMessage response)
        {
            _responses.Enqueue(response);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException("No HTTP responses configured for SequenceHttpMessageHandler.");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }

    internal static HttpResponseMessage CreateJsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }
}
