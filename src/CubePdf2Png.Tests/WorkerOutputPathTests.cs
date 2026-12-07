namespace CubePdf2Png.Tests;

[Trait("Category", "Unit")]
public sealed class WorkerOutputPathTests
{
    [Fact]
    public void BuildOutputPngPath_ReplacesPdfExtensionWithPngInOutputDirectory()
    {
        var pdfPath = Path.Combine("docs", "sample.pdf");
        var outputDir = Path.Combine("out");

        var result = Worker.BuildOutputPngPath(pdfPath, outputDir);

        result.ShouldBe(Path.Join(outputDir, "sample.png"));
    }

    [Fact]
    public void BuildOutputPngPath_WithMultipleDotsInFileName_ReplacesOnlyFinalExtension()
    {
        var pdfPath = Path.Combine("docs", "report.v1.pdf");
        var outputDir = Path.Combine("output");

        var result = Worker.BuildOutputPngPath(pdfPath, outputDir);

        result.ShouldBe(Path.Join(outputDir, "report.v1.png"));
    }

    [Fact]
    public void BuildOutputPngPath_UsesOnlyInputFileNameIgnoringInputDirectory()
    {
        var pdfPath = Path.Combine("nested", "dir", "invoice.pdf");
        var outputDir = Path.Combine("target", "pngs");

        var result = Worker.BuildOutputPngPath(pdfPath, outputDir);

        result.ShouldBe(Path.Join(outputDir, "invoice.png"));
    }
}
