namespace CubePdf2Png.Tests;

[Trait("Category", "Unit")]
public sealed class CommandLineArgsTests : IDisposable
{
    private const string UsageMessage = "Usage: convertpdf2png <PdfFilePath> <OutputDirPath>";
    private const string PdfNotFoundMessage = "PDF file does not exist.";
    private const string OutputDirNotFoundMessage = "Output directory does not exist.";

    private readonly string _tempRoot;
    private readonly string _outputDir;

    public CommandLineArgsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"cubepdf2png-tests-{Guid.NewGuid():N}");
        _outputDir = Path.Combine(_tempRoot, "out");
        Directory.CreateDirectory(_outputDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private string CreateTempFile(string fileName)
    {
        var path = Path.Combine(_tempRoot, fileName);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    public static TheoryData<string[]> InvalidArgCountCases =>
        new()
        {
            Array.Empty<string>(),
            new[] { "only-one.pdf" },
            new[] { "--help" },
            new[] { "-v" },
            new[] { "a.pdf", "out", "extra" },
        };

    [Theory]
    [MemberData(nameof(InvalidArgCountCases))]
    public void TryParse_WithInvalidArgumentCount_ReturnsFalseWithUsage(string[] args)
    {
        var result = CommandLineArgs.TryParse(args, out var parsed, out var errorMessage);

        result.ShouldBeFalse();
        parsed.ShouldBeNull();
        errorMessage.ShouldBe(UsageMessage);
    }

    [Fact]
    public void TryParse_WhenPdfFileDoesNotExist_ReturnsFalseWithNotFoundMessage()
    {
        var missingPdf = Path.Combine(_tempRoot, "missing.pdf");

        var result = CommandLineArgs.TryParse([missingPdf, _outputDir], out var parsed, out var errorMessage);

        result.ShouldBeFalse();
        parsed.ShouldBeNull();
        errorMessage.ShouldBe(PdfNotFoundMessage);
    }

    [Fact]
    public void TryParse_WhenPdfMissingAndExtensionInvalidAndOutputMissing_EvaluatesFileExistenceFirst()
    {
        var missingNonPdf = Path.Combine(_tempRoot, "missing.txt");
        var missingDir = Path.Combine(_tempRoot, "missing-dir");

        var result = CommandLineArgs.TryParse([missingNonPdf, missingDir], out var parsed, out var errorMessage);

        result.ShouldBeFalse();
        parsed.ShouldBeNull();
        errorMessage.ShouldBe(PdfNotFoundMessage);
    }

    [Theory]
    [InlineData("document.txt")]
    [InlineData("document")]
    [InlineData("document.PDF")]
    [InlineData("document.Pdf")]
    public void TryParse_WhenFileDoesNotEndWithLowercasePdf_ReturnsFalseWithUsage(string fileName)
    {
        var filePath = CreateTempFile(fileName);

        var result = CommandLineArgs.TryParse([filePath, _outputDir], out var parsed, out var errorMessage);

        result.ShouldBeFalse();
        parsed.ShouldBeNull();
        errorMessage.ShouldBe(UsageMessage);
    }

    [Fact]
    public void TryParse_WhenExtensionInvalidAndOutputMissing_EvaluatesExtensionBeforeOutputDirectory()
    {
        var nonPdfFile = CreateTempFile("document.PDF");
        var missingDir = Path.Combine(_tempRoot, "missing-dir");

        var result = CommandLineArgs.TryParse([nonPdfFile, missingDir], out var parsed, out var errorMessage);

        result.ShouldBeFalse();
        parsed.ShouldBeNull();
        errorMessage.ShouldBe(UsageMessage);
    }

    [Fact]
    public void TryParse_WhenOutputDirectoryDoesNotExist_ReturnsFalseWithOutputDirNotFoundMessage()
    {
        var pdfFile = CreateTempFile("sample.pdf");
        var missingDir = Path.Combine(_tempRoot, "missing-dir");

        var result = CommandLineArgs.TryParse([pdfFile, missingDir], out var parsed, out var errorMessage);

        result.ShouldBeFalse();
        parsed.ShouldBeNull();
        errorMessage.ShouldBe(OutputDirNotFoundMessage);
    }

    [Theory]
    [InlineData("sample.pdf")]
    [InlineData("report.v1.pdf")]
    public void TryParse_WithValidPdfAndOutputDirectory_ReturnsTrueWithParsedArgs(string fileName)
    {
        var pdfFile = CreateTempFile(fileName);

        var result = CommandLineArgs.TryParse([pdfFile, _outputDir], out var parsed, out var errorMessage);

        result.ShouldBeTrue();
        parsed.ShouldNotBeNull();
        parsed.PdfFilePath.ShouldBe(pdfFile);
        parsed.OutputDirPath.ShouldBe(_outputDir);
        errorMessage.ShouldBeEmpty();
    }

    [Fact]
    public void TryParse_WhenValidationFails_DoesNotModifyExistingOutputFiles()
    {
        var existingPng = Path.Combine(_outputDir, "existing.png");
        File.WriteAllText(existingPng, "original");
        var invalidFile = CreateTempFile("invalid.txt");

        var result = CommandLineArgs.TryParse([invalidFile, _outputDir], out _, out _);

        result.ShouldBeFalse();
        File.Exists(existingPng).ShouldBeTrue();
        File.ReadAllText(existingPng).ShouldBe("original");
        Directory.GetFiles(_outputDir).ShouldHaveSingleItem();
    }
}
