using System.Runtime.InteropServices;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using TheArtOfDev.HtmlRenderer.Core.Entities;
using TheArtOfDev.HtmlRenderer.Demo.Common;
using TheArtOfDev.HtmlRenderer.PdfSharp;

namespace HtmlRenderer.PdfSharp.Test;

// Parallel full layout passes race on the adapter singletons.
[TestClass]
[DoNotParallelize]
public sealed class PdfGeneratorTests
{
    [TestMethod]
    public async Task GeneratePdf_FromHtml_CreatesPdfDocument()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            PageSize = PageSize.A4
        };
        config.SetMargins(20);

        const string html = """
            <html>
                <head>
                    <link rel="Stylesheet" href="StyleSheet" />
                </head>
                <body>
                    <h1>PdfSharp</h1>
                    <p>This is html rendered text <img src="ImageIcon" /></p>
                </body>
            </html>
            """;

        // Act
        using var document = await PdfGenerator.GeneratePdfAsync(html, config, null, DemoUtils.OnStylesheetLoad, OnImageLoadPdfSharp);

        // Assert
        Assert.AreEqual(1, document.Pages.Count);

        using var stream = new MemoryStream();
        document.Save(stream, false);

        var pdf = stream.ToArray();
        Assert.IsGreaterThan(4, pdf.Length);
        Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

        var pdfOutputDirectory = Environment.GetEnvironmentVariable("PDF_OUTPUT_DIRECTORY");
        if (string.IsNullOrWhiteSpace(pdfOutputDirectory))
        {
            pdfOutputDirectory = Path.Combine(Path.GetTempPath(), "html-renderer-pdf-artifacts");
        }

        Directory.CreateDirectory(pdfOutputDirectory);

        var pdfPath = Path.Combine(
            pdfOutputDirectory,
            $"{nameof(GeneratePdf_FromHtml_CreatesPdfDocument)}-{GetPlatformName()}.pdf");
        File.WriteAllBytes(pdfPath, pdf);
    }

    [TestMethod]
    public async Task GeneratePdf_FromHtml_WithMultipleFonts_CreatesPdfDocument()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            PageSize = PageSize.A4
        };
        config.SetMargins(20);

        const string html = """
            <html>
                <head>
                    <link rel="Stylesheet" href="StyleSheet" />
                    <style>
                        .helvetica { font-family: Helvetica; }
                        .mono { font-family: monospace; }
                    </style>
                </head>
                <body>
                    <p class="helvetica">Helvetica text</p>
                    <p class="mono">Monospace text</p>
                </body>
            </html>
            """;

        // Act
        using var document = await PdfGenerator.GeneratePdfAsync(html, config, null, DemoUtils.OnStylesheetLoad, null);

        // Assert
        Assert.AreEqual(1, document.Pages.Count);

        using var stream = new MemoryStream();
        document.Save(stream, false);

        var pdf = stream.ToArray();
        Assert.IsGreaterThan(4, pdf.Length);
        Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

        var pdfOutputDirectory = Environment.GetEnvironmentVariable("PDF_OUTPUT_DIRECTORY");
        if (string.IsNullOrWhiteSpace(pdfOutputDirectory))
        {
            pdfOutputDirectory = Path.Combine(Path.GetTempPath(), "html-renderer-pdf-artifacts");
        }

        Directory.CreateDirectory(pdfOutputDirectory);

        var pdfPath = Path.Combine(
            pdfOutputDirectory,
            $"{nameof(GeneratePdf_FromHtml_WithMultipleFonts_CreatesPdfDocument)}-{GetPlatformName()}.pdf");
        File.WriteAllBytes(pdfPath, pdf);
    }

    [TestMethod]
    public async Task GeneratePdf_SimpleHtml_ProducesAtLeastOnePage()
    {
        // Act
        using var document = await PdfGenerator.GeneratePdfAsync("<p>Hello</p>", PageSize.A4);

        // Assert
        Assert.IsTrue(document.Pages.Count >= 1);
    }

    [TestMethod]
    public async Task GeneratePdf_SimpleHtml_CanBeSaved()
    {
        // Arrange
        using var document = await PdfGenerator.GeneratePdfAsync("<p>Hello</p>", PageSize.A4);

        // Act
        using var stream = new MemoryStream();
        document.Save(stream, false);

        // Assert
        var pdf = stream.ToArray();
        Assert.IsGreaterThan(4, pdf.Length);
        Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [TestMethod]
    public async Task GeneratePdf_MarginsExceedPageSize_ThrowsArgumentExceptionWithSizes()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            PageSize = PageSize.A4
        };
        config.SetMargins(400);

        // Act
        var ex = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => PdfGenerator.GeneratePdfAsync("<p>text</p>", config));

        // Assert
        StringAssert.Contains(ex.Message, "no page area");
        StringAssert.Contains(ex.Message, "page size");
        StringAssert.Contains(ex.Message, "margins left 400");
        Assert.AreEqual("config", ex.ParamName);
    }

    [TestMethod]
    public async Task GeneratePdf_MarginsExceedManualPageSize_ThrowsArgumentException()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            ManualPageSize = new XSize(100, 100),
            MarginLeft = 60,
            MarginRight = 60
        };

        // Act
        var ex = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => PdfGenerator.GeneratePdfAsync("<p>text</p>", config));

        // Assert
        StringAssert.Contains(ex.Message, "no page area");
        StringAssert.Contains(ex.Message, "100 x 100");
    }

    [TestMethod]
    public async Task AddPdfPagesAsync_MarginsExceedPageSize_ThrowsArgumentException()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            PageSize = PageSize.A4
        };
        config.SetMargins(400);
        using var document = new PdfDocument();

        // Act
        var ex = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => PdfGenerator.AddPdfPagesAsync(document, "<p>text</p>", config));

        // Assert
        StringAssert.Contains(ex.Message, "no page area");
    }

    [TestMethod]
    public async Task GeneratePdf_LandscapeMarginsExceedPageHeight_ThrowsArgumentException()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            PageSize = PageSize.A4,
            PageOrientation = PageOrientation.Landscape
        };
        config.SetMargins(400);

        // Act
        var ex = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => PdfGenerator.GeneratePdfAsync("<p>text</p>", config));

        // Assert
        StringAssert.Contains(ex.Message, "no page area");
    }

    [TestMethod]
    public async Task GeneratePdf_MarginsEqualToPageSize_ThrowsArgumentException()
    {
        // Arrange
        var config = new PdfGenerateConfig
        {
            ManualPageSize = new XSize(100, 100)
        };
        config.SetMargins(50);

        // Act
        var ex = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => PdfGenerator.GeneratePdfAsync("<p>text</p>", config));

        // Assert
        StringAssert.Contains(ex.Message, "no page area (0 x 0 points)");
    }

    [TestMethod]
    public async Task GeneratePdf_NoPageSize_ThrowsArgumentException()
    {
        // Arrange
        var config = new PdfGenerateConfig();

        // Act
        var ex = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => PdfGenerator.GeneratePdfAsync("<p>text</p>", config));

        // Assert
        StringAssert.Contains(ex.Message, "page size 0 x 0");
    }

    [TestMethod]
    public async Task GeneratePdf_NullConfig_ThrowsArgumentNullException()
    {
        // Act & Assert
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => PdfGenerator.GeneratePdfAsync("<p>text</p>", null!));
    }

    private static void OnImageLoadPdfSharp(object? sender, HtmlImageLoadEventArgs e)
    {
        if (!string.Equals(e.Src, "ImageIcon", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        using var imageStream = DemoUtils.GetImageStream(e.Src);
        if (imageStream == null)
        {
            throw new InvalidOperationException("Expected demo image resource was not found.");
        }

        e.Callback(XImage.FromStream(imageStream));
    }

    private static string GetPlatformName()
    {
        if (OperatingSystem.IsWindows())
        {
            return "windows";
        }

        if (OperatingSystem.IsMacOS())
        {
            return "macos";
        }

        if (OperatingSystem.IsLinux())
        {
            return "linux";
        }

        return RuntimeInformation.RuntimeIdentifier;
    }
}