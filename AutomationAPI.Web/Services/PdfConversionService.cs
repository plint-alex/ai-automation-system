using AutomationAPI.Shared.Application.Interfaces;
using AutomationAPI.Shared.Models;
using Microsoft.Extensions.Logging;
using PuppeteerSharp;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace AutomationAPI.Services;

/// <summary>
/// Service for PDF conversion operations using self-contained libraries
/// </summary>
public class PdfConversionService : IPdfConversionService
{
    private readonly ILogger<PdfConversionService> _logger;

    public PdfConversionService(ILogger<PdfConversionService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PdfToHtmlResponse> ConvertPdfToHtmlAsync(PdfToHtmlRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            
            if (string.IsNullOrWhiteSpace(request.InFilePath))
                throw new ArgumentException("Input file path is required");

            var inputFile = Path.GetFullPath(request.InFilePath);
            if (!File.Exists(inputFile))
            {
                return new PdfToHtmlResponse
                {
                    Success = false,
                    Error = $"Input PDF file not found: {inputFile}"
                };
            }

            _logger.LogInformation("Converting PDF to HTML using PdfPig: {InputFile}", inputFile);

            var htmlContent = await ConvertPdfToHtmlStringAsync(inputFile, cancellationToken);
            string? outputPath = null;

            if (!string.IsNullOrWhiteSpace(request.OutFilePath))
            {
                outputPath = Path.GetFullPath(request.OutFilePath);
                var outputDir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                // Overwrite existing file if it exists
                if (File.Exists(outputPath))
                {
                    _logger.LogInformation("Overwriting existing file: {OutputFile}", outputPath);
                    File.Delete(outputPath);
                }

                await File.WriteAllTextAsync(outputPath, htmlContent, cancellationToken);
                _logger.LogInformation("Saved HTML to: {OutputFile}", outputPath);
            }

            return new PdfToHtmlResponse
            {
                Success = true,
                HtmlContent = htmlContent,
                OutFilePath = outputPath
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to convert PDF to HTML: {InputFile}", request.InFilePath);
            return new PdfToHtmlResponse
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    public async Task<HtmlToPdfResponse> ConvertHtmlToPdfAsync(HtmlToPdfRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            
            if (string.IsNullOrWhiteSpace(request.InFilePath))
                throw new ArgumentException("Input file path is required");

            var inputFile = Path.GetFullPath(request.InFilePath);
            if (!File.Exists(inputFile))
            {
                return new HtmlToPdfResponse
                {
                    Success = false,
                    Error = $"Input HTML file not found: {inputFile}"
                };
            }

            var outputPath = string.IsNullOrWhiteSpace(request.OutFilePath)
                ? Path.ChangeExtension(inputFile, ".pdf")
                : Path.GetFullPath(request.OutFilePath);

            var outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            // Overwrite existing file if it exists
            if (File.Exists(outputPath))
            {
                _logger.LogInformation("Overwriting existing PDF file: {OutputFile}", outputPath);
                File.Delete(outputPath);
            }

            _logger.LogInformation("Converting HTML to PDF using PuppeteerSharp: {InputFile} -> {OutputFile}", inputFile, outputPath);

            await ConvertHtmlToPdfFileAsync(inputFile, outputPath, cancellationToken);

            var fileInfo = new FileInfo(outputPath);
            if (!fileInfo.Exists)
            {
                return new HtmlToPdfResponse
                {
                    Success = false,
                    Error = "PDF file was not created"
                };
            }

            _logger.LogInformation("Successfully created PDF: {OutputFile}, Size: {Size} bytes", outputPath, fileInfo.Length);

            return new HtmlToPdfResponse
            {
                Success = true,
                OutFilePath = outputPath,
                FileSizeBytes = fileInfo.Length
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to convert HTML to PDF: {InputFile}", request.InFilePath);
            return new HtmlToPdfResponse
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    private async Task<string> ConvertPdfToHtmlStringAsync(string inputFile, CancellationToken cancellationToken)
    {
        var html = new StringBuilder();
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"en\">");
        html.AppendLine("<head>");
        html.AppendLine("  <meta charset=\"UTF-8\">");
        html.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        html.AppendLine($"  <title>Converted from {Path.GetFileName(inputFile)}</title>");
        html.AppendLine("  <style>");
        html.AppendLine("    * { box-sizing: border-box; }");
        html.AppendLine("    body { font-family: 'Segoe UI', 'Roboto', -apple-system, BlinkMacSystemFont, Arial, sans-serif; margin: 0; padding: 0; line-height: 1.7; background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); min-height: 100vh; }");
        html.AppendLine("    .document-wrapper { padding: 40px 20px; }");
        html.AppendLine("    .container { max-width: 900px; margin: 0 auto; background: #ffffff; padding: 40px; border-radius: 12px; box-shadow: 0 20px 60px rgba(0,0,0,0.3); position: relative; }");
        html.AppendLine("    .container::before { content: ''; position: absolute; top: 0; left: 0; right: 0; height: 6px; background: linear-gradient(90deg, #667eea 0%, #764ba2 100%); border-radius: 12px 12px 0 0; }");
        html.AppendLine("    .page { page-break-after: always; margin-bottom: 40px; padding: 25px; background: #fafbfc; border-radius: 8px; border-left: 5px solid #667eea; position: relative; }");
        html.AppendLine("    .page::after { content: ''; position: absolute; bottom: 0; left: 10%; right: 10%; height: 1px; background: linear-gradient(90deg, transparent, #e0e0e0, transparent); }");
        html.AppendLine("    .page:last-child { border-bottom: none; }");
        html.AppendLine("    .page:last-child::after { display: none; }");
        html.AppendLine("    .page-header { font-size: 20px; font-weight: 700; color: #667eea; margin-bottom: 25px; padding: 12px 15px; background: #ffffff; border-radius: 6px; border-left: 4px solid #764ba2; text-transform: uppercase; letter-spacing: 0.5px; }");
        html.AppendLine("    .paragraph { margin-bottom: 18px; font-size: 15px; color: #2c3e50; text-align: justify; line-height: 1.8; background: #ffffff; padding: 15px; border-radius: 6px; border: 1px solid #e8ecf0; }");
        html.AppendLine("    .paragraph:empty { display: none; }");
        html.AppendLine("    .image-container { margin: 25px 0; text-align: center; padding: 15px; background: #ffffff; border-radius: 8px; box-shadow: 0 4px 12px rgba(0,0,0,0.1); }");
        html.AppendLine("    .image-container img { max-width: 100%; height: auto; border-radius: 8px; box-shadow: 0 8px 24px rgba(0,0,0,0.15); transition: transform 0.3s ease, box-shadow 0.3s ease; }");
        html.AppendLine("    .image-container img:hover { transform: scale(1.02); box-shadow: 0 12px 32px rgba(0,0,0,0.2); }");
        html.AppendLine("    .word { margin-right: 0.25em; }");
        html.AppendLine("    .word.bold { font-weight: 700; color: #1a1a1a; }");
        html.AppendLine("    .word.italic { font-style: italic; color: #4a5568; }");
        html.AppendLine("    .word.underline { text-decoration: underline; text-decoration-color: #667eea; text-underline-offset: 3px; }");
        html.AppendLine("    .metadata { background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); padding: 20px; border-radius: 8px; margin-bottom: 30px; color: #ffffff; box-shadow: 0 8px 24px rgba(102, 126, 234, 0.3); }");
        html.AppendLine("    .metadata strong { font-weight: 600; display: inline-block; min-width: 90px; color: #ffffff; }");
        html.AppendLine("    .metadata br { margin: 0; }");
        html.AppendLine("    .metadata span { color: #e0e7ff; }");
        html.AppendLine("    @media print { body { background: #fff; } .document-wrapper { padding: 0; } .container { box-shadow: none; } .image-container img:hover { transform: none; } }");
        html.AppendLine("    @media (max-width: 768px) { .container { padding: 20px; } .page { padding: 15px; } .paragraph { font-size: 14px; } }");
        html.AppendLine("  </style>");
        html.AppendLine("</head>");
        html.AppendLine("<body>");
        html.AppendLine("  <div class=\"document-wrapper\">");
        html.AppendLine("    <div class=\"container\">");

        await Task.Run(() =>
        {
            using var document = PdfDocument.Open(inputFile);
            var pageCount = document.NumberOfPages;
            _logger.LogInformation("Processing {Count} pages from PDF", pageCount);

            // Add document metadata
            html.AppendLine("      <div class=\"metadata\">");
            html.AppendLine($"        <strong>Document:</strong> {Path.GetFileName(inputFile)}<br>");
            html.AppendLine($"        <strong>Pages:</strong> {pageCount}<br>");
            html.AppendLine($"        <strong>Converted:</strong> {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            html.AppendLine("      </div>");

            for (var i = 1; i <= pageCount; i++)
            {
                var page = document.GetPage(i);
                html.AppendLine($"          <div class=\"page\">");
                html.AppendLine($"            <div class=\"page-header\">Page {i}</div>");

                // Extract text with formatting
                var words = page.GetWords();
                if (words.Any())
                {
                    html.AppendLine("            <div class=\"paragraph\">");
                    foreach (var word in words)
                    {
                        var wordSpan = $"<span class=\"word";
                        
                        // Check for text formatting
                        if (word.FontName?.ToLower().Contains("bold") == true || 
                            word.FontName?.ToLower().Contains("black") == true)
                        {
                            wordSpan += " bold";
                        }
                        if (word.FontName?.ToLower().Contains("italic") == true || 
                            word.FontName?.ToLower().Contains("oblique") == true)
                        {
                            wordSpan += " italic";
                        }
                        
                        wordSpan += $"\">{EscapeHtml(word.Text)}</span>";
                        html.Append(wordSpan);
                        html.Append(" ");
                    }
                    html.AppendLine("            </div>");
                }

                // Extract images (simplified approach)
                try
                {
                    var images = page.GetImages();
                    foreach (var image in images)
                    {
                        try
                        {
                            var imageBytes = image.RawBytes;
                            if (imageBytes != null && imageBytes.Length > 0)
                            {
                                html.AppendLine("            <div class=\"image-container\">");
                                html.AppendLine($"              <img src=\"data:image/png;base64,{Convert.ToBase64String(imageBytes)}\" alt=\"Image from page {i}\" />");
                                html.AppendLine("            </div>");
                            }
                        }
                        catch (Exception imgEx)
                        {
                            _logger.LogWarning("Failed to extract image from page {Page}: {Error}", i, imgEx.Message);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Failed to access images from page {Page}: {Error}", i, ex.Message);
                }

                html.AppendLine("          </div>");
            }
        }, cancellationToken);

        html.AppendLine("    </div>");
        html.AppendLine("  </div>");
        html.AppendLine("</body>");
        html.AppendLine("</html>");

        return html.ToString();
    }

    private async Task ConvertHtmlToPdfFileAsync(string inputFile, string outputFile, CancellationToken cancellationToken)
    {
        var browserFetcher = new BrowserFetcher();
        await browserFetcher.DownloadAsync();

        var launchOptions = new LaunchOptions
        {
            Headless = true,
            Args = new[] { "--no-sandbox", "--disable-setuid-sandbox" }
        };

        using var browser = await Puppeteer.LaunchAsync(launchOptions);
        using var page = await browser.NewPageAsync();

        var htmlContent = await File.ReadAllTextAsync(inputFile, cancellationToken);
        await page.SetContentAsync(htmlContent);

        var pdfOptions = new PdfOptions
        {
            PrintBackground = true,
            MarginOptions = new PuppeteerSharp.Media.MarginOptions
            {
                Top = "0.75in",
                Right = "0.75in",
                Bottom = "0.75in",
                Left = "0.75in"
            }
        };

        var pdfBytes = await page.PdfDataAsync(pdfOptions);
        await File.WriteAllBytesAsync(outputFile, pdfBytes, cancellationToken);

        _logger.LogInformation("PDF generated successfully: {OutputFile}", outputFile);
    }

    private static string EscapeHtml(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }
}

