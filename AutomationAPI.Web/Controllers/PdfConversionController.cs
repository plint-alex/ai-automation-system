using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace AutomationAPI.Controllers;

/// <summary>
/// Controller for PDF conversion operations
/// </summary>
[ApiController]
[Route("api/pdf")]
public class PdfConversionController : ControllerBase
{
    private readonly IPdfConversionService _pdfConversionService;
    private readonly ILogger<PdfConversionController> _logger;

    public PdfConversionController(
        IPdfConversionService pdfConversionService,
        ILogger<PdfConversionController> logger)
    {
        _pdfConversionService = pdfConversionService ?? throw new ArgumentNullException(nameof(pdfConversionService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Convert PDF to HTML
    /// </summary>
    /// <param name="request">PDF to HTML conversion request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>PDF to HTML conversion response</returns>
    [HttpPost("to-html")]
    public async Task<ActionResult<PdfToHtmlResponse>> ConvertPdfToHtml(
        [FromBody] PdfToHtmlRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request == null)
            {
                return BadRequest(new PdfToHtmlResponse
                {
                    Success = false,
                    Error = "Request body is required"
                });
            }

            if (string.IsNullOrWhiteSpace(request.InFilePath))
            {
                return BadRequest(new PdfToHtmlResponse
                {
                    Success = false,
                    Error = "Input file path is required"
                });
            }

            _logger.LogInformation("Converting PDF to HTML: {InputFile}", request.InFilePath);

            var result = await _pdfConversionService.ConvertPdfToHtmlAsync(request, cancellationToken);
            
            if (result.Success)
            {
                _logger.LogInformation("Successfully converted PDF to HTML: {InputFile}", request.InFilePath);
            }
            else
            {
                _logger.LogWarning("Failed to convert PDF to HTML: {InputFile}, Error: {Error}", 
                    request.InFilePath, result.Error);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error converting PDF to HTML: {InputFile}", request?.InFilePath);
            return Ok(new PdfToHtmlResponse
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Convert HTML to PDF
    /// </summary>
    /// <param name="request">HTML to PDF conversion request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>HTML to PDF conversion response</returns>
    [HttpPost("from-html")]
    public async Task<ActionResult<HtmlToPdfResponse>> ConvertHtmlToPdf(
        [FromBody] HtmlToPdfRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request == null)
            {
                return BadRequest(new HtmlToPdfResponse
                {
                    Success = false,
                    Error = "Request body is required"
                });
            }

            if (string.IsNullOrWhiteSpace(request.InFilePath))
            {
                return BadRequest(new HtmlToPdfResponse
                {
                    Success = false,
                    Error = "Input file path is required"
                });
            }

            _logger.LogInformation("Converting HTML to PDF: {InputFile}", request.InFilePath);

            var result = await _pdfConversionService.ConvertHtmlToPdfAsync(request, cancellationToken);
            
            if (result.Success)
            {
                _logger.LogInformation("Successfully converted HTML to PDF: {InputFile} -> {OutputFile}", 
                    request.InFilePath, result.OutFilePath);
            }
            else
            {
                _logger.LogWarning("Failed to convert HTML to PDF: {InputFile}, Error: {Error}", 
                    request.InFilePath, result.Error);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error converting HTML to PDF: {InputFile}", request?.InFilePath);
            return Ok(new HtmlToPdfResponse
            {
                Success = false,
                Error = ex.Message
            });
        }
    }
}
