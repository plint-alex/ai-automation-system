using AutomationAPI.Shared.Models;

namespace AutomationAPI.Shared.Application.Interfaces;

/// <summary>
/// Service interface for PDF conversion operations
/// </summary>
public interface IPdfConversionService
{
    /// <summary>
    /// Converts a PDF file to HTML
    /// </summary>
    /// <param name="request">The PDF to HTML conversion request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>PDF to HTML conversion response</returns>
    Task<PdfToHtmlResponse> ConvertPdfToHtmlAsync(PdfToHtmlRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Converts an HTML file to PDF
    /// </summary>
    /// <param name="request">The HTML to PDF conversion request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>HTML to PDF conversion response</returns>
    Task<HtmlToPdfResponse> ConvertHtmlToPdfAsync(HtmlToPdfRequest request, CancellationToken cancellationToken = default);
}
