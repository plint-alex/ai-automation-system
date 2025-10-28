using AutomationAPI.Controllers;
using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AutomationAPI.Tests.Unit.Controllers;

public class PdfConversionControllerTests
{
    private readonly Mock<IPdfConversionService> _pdfConversionServiceMock;
    private readonly Mock<ILogger<PdfConversionController>> _loggerMock;
    private readonly PdfConversionController _controller;

    public PdfConversionControllerTests()
    {
        _pdfConversionServiceMock = new Mock<IPdfConversionService>();
        _loggerMock = new Mock<ILogger<PdfConversionController>>();
        _controller = new PdfConversionController(_pdfConversionServiceMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task ConvertPdfToHtml_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var request = new PdfToHtmlRequest
        {
            InFilePath = "test.pdf",
            OutFilePath = "test.html"
        };

        var expectedResponse = new PdfToHtmlResponse
        {
            Success = true,
            HtmlContent = "<html><body>Test</body></html>",
            OutFilePath = "test.html"
        };

        _pdfConversionServiceMock
            .Setup(x => x.ConvertPdfToHtmlAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _controller.ConvertPdfToHtml(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<PdfToHtmlResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal(expectedResponse.HtmlContent, response.HtmlContent);
        Assert.Equal(expectedResponse.OutFilePath, response.OutFilePath);
    }

    [Fact]
    public async Task ConvertPdfToHtml_WithNullRequest_ShouldReturnBadRequest()
    {
        // Act
        var result = await _controller.ConvertPdfToHtml(null!);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<PdfToHtmlResponse>(badRequestResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Request body is required", response.Error);
    }

    [Fact]
    public async Task ConvertPdfToHtml_WithEmptyInFilePath_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new PdfToHtmlRequest
        {
            InFilePath = "",
            OutFilePath = "test.html"
        };

        // Act
        var result = await _controller.ConvertPdfToHtml(request);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<PdfToHtmlResponse>(badRequestResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Input file path is required", response.Error);
    }

    [Fact]
    public async Task ConvertPdfToHtml_WithServiceException_ShouldReturnError()
    {
        // Arrange
        var request = new PdfToHtmlRequest
        {
            InFilePath = "test.pdf",
            OutFilePath = "test.html"
        };

        _pdfConversionServiceMock
            .Setup(x => x.ConvertPdfToHtmlAsync(request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        // Act
        var result = await _controller.ConvertPdfToHtml(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<PdfToHtmlResponse>(okResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Service error", response.Error);
    }

    [Fact]
    public async Task ConvertHtmlToPdf_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var request = new HtmlToPdfRequest
        {
            InFilePath = "test.html",
            OutFilePath = "test.pdf"
        };

        var expectedResponse = new HtmlToPdfResponse
        {
            Success = true,
            OutFilePath = "test.pdf",
            FileSizeBytes = 1024
        };

        _pdfConversionServiceMock
            .Setup(x => x.ConvertHtmlToPdfAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _controller.ConvertHtmlToPdf(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<HtmlToPdfResponse>(okResult.Value);
        
        Assert.True(response.Success);
        Assert.Equal(expectedResponse.OutFilePath, response.OutFilePath);
        Assert.Equal(expectedResponse.FileSizeBytes, response.FileSizeBytes);
    }

    [Fact]
    public async Task ConvertHtmlToPdf_WithNullRequest_ShouldReturnBadRequest()
    {
        // Act
        var result = await _controller.ConvertHtmlToPdf(null!);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<HtmlToPdfResponse>(badRequestResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Request body is required", response.Error);
    }

    [Fact]
    public async Task ConvertHtmlToPdf_WithEmptyInFilePath_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new HtmlToPdfRequest
        {
            InFilePath = "",
            OutFilePath = "test.pdf"
        };

        // Act
        var result = await _controller.ConvertHtmlToPdf(request);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<HtmlToPdfResponse>(badRequestResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Input file path is required", response.Error);
    }

    [Fact]
    public async Task ConvertHtmlToPdf_WithServiceException_ShouldReturnError()
    {
        // Arrange
        var request = new HtmlToPdfRequest
        {
            InFilePath = "test.html",
            OutFilePath = "test.pdf"
        };

        _pdfConversionServiceMock
            .Setup(x => x.ConvertHtmlToPdfAsync(request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        // Act
        var result = await _controller.ConvertHtmlToPdf(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<HtmlToPdfResponse>(okResult.Value);
        
        Assert.False(response.Success);
        Assert.Equal("Service error", response.Error);
    }
}
