using System.Diagnostics;
using CubePdf2Png.Tests.TestHelpers;

namespace CubePdf2Png.Tests.Scenario;

/// <summary>
/// <c>docs/requirements.md</c> の業務要件（事前準備 → CLI 起動 → 入力検証 / PNG 変換 → 完了通知と終了）を、
/// ビルド済み <c>CubePdf2Png</c> を外部プロセスとして起動して通しで検証する。
/// </summary>
[Trait("Category", "Scenario")]
public sealed class CliScenarioTests : IDisposable
{
    private const string UsageMessage = "Usage: convertpdf2png <PdfFilePath> <OutputDirPath>";
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private static string ResolveDotnetHost()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(processPath) &&
            Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        return "dotnet";
    }

    private static async Task<CliRunResult> RunCliAsync(string[] args, string? workingDirectory = null)
    {
        var dotnetHost = ResolveDotnetHost();
        var appDll = Path.Combine(AppContext.BaseDirectory, "CubePdf2Png.dll");
        File.Exists(appDll).ShouldBeTrue($"Built CLI assembly should exist at {appDll}");

        var startInfo = new ProcessStartInfo
        {
            FileName = dotnetHost,
            WorkingDirectory = workingDirectory ?? AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add(appDll);
        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo);
        process.ShouldNotBeNull();

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();
        return new CliRunResult(process.ExitCode, await stdoutTask, await stderrTask);
    }

    public static TheoryData<string[]> InvalidArgCountCases =>
        new()
        {
            Array.Empty<string>(),
            new[] { "--help" },
            new[] { "a.pdf", "b", "c" },
        };

    [Theory]
    [MemberData(nameof(InvalidArgCountCases))]
    public async Task InputValidation_InvalidArgumentCount_PrintsUsageAndExitsZeroWithoutTouchingOutput(string[] args)
    {
        var existingFile = Path.Combine(_workspace.OutputDir, "keep.png");
        await File.WriteAllTextAsync(existingFile, "keep");

        var result = await RunCliAsync(args, _workspace.RootDir);

        result.ExitCode.ShouldBe(0);
        result.StandardOutput.Trim().ShouldBe(UsageMessage);
        (await File.ReadAllTextAsync(existingFile)).ShouldBe("keep");
    }

    [Fact]
    public async Task InputValidation_MissingPdfFile_PrintsNotFoundAndExitsZero()
    {
        var missingPdf = Path.Combine(_workspace.InputDir, "missing.pdf");

        var result = await RunCliAsync([missingPdf, _workspace.OutputDir], _workspace.RootDir);

        result.ExitCode.ShouldBe(0);
        result.StandardOutput.Trim().ShouldBe("PDF file does not exist.");
        Directory.GetFiles(_workspace.OutputDir).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("note.txt")]
    [InlineData("UPPERCASE.PDF")]
    public async Task InputValidation_NonLowercasePdfExtension_PrintsUsageAndExitsZero(string fileName)
    {
        var inputPath = Path.Combine(_workspace.InputDir, fileName);
        await File.WriteAllTextAsync(inputPath, "dummy");

        var result = await RunCliAsync([inputPath, _workspace.OutputDir], _workspace.RootDir);

        result.ExitCode.ShouldBe(0);
        result.StandardOutput.Trim().ShouldBe(UsageMessage);
        Directory.GetFiles(_workspace.OutputDir).ShouldBeEmpty();
    }

    [Fact]
    public async Task InputValidation_MissingOutputDirectory_PrintsOutputDirNotFoundAndExitsZero()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir);
        var missingOutDir = Path.Combine(_workspace.RootDir, "non-existent-out");

        var result = await RunCliAsync([pdfPath, missingOutDir], _workspace.RootDir);

        result.ExitCode.ShouldBe(0);
        result.StandardOutput.Trim().ShouldBe("Output directory does not exist.");
        Directory.Exists(missingOutDir).ShouldBeFalse();
    }

    [Fact]
    [Trait("Platform", "Windows")]
    public async Task EndToEnd_SinglePagePdf_ConvertsToPngLogsPathAndExitsZero()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir);
        var originalPdfBytes = await File.ReadAllBytesAsync(pdfPath);

        var result = await RunCliAsync([pdfPath, _workspace.OutputDir], _workspace.RootDir);

        var expectedPngPath = Path.Join(_workspace.OutputDir, "single-page.png");
        result.ExitCode.ShouldBe(0, $"stderr: {result.StandardError}");
        result.StandardOutput.ShouldContain($"Convert to png: {expectedPngPath}");
        TestFixtures.AssertValidPngFile(expectedPngPath);
        Directory.GetFiles(_workspace.OutputDir).ShouldHaveSingleItem();
        (await File.ReadAllBytesAsync(pdfPath)).ShouldBe(originalPdfBytes);
    }

    [Fact]
    [Trait("Platform", "Windows")]
    public async Task EndToEnd_MultiPagePdf_OutputsOnlyFirstPageAndExitsZero()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("multi-page.pdf", _workspace.InputDir);

        var result = await RunCliAsync([pdfPath, _workspace.OutputDir], _workspace.RootDir);

        var expectedPngPath = Path.Join(_workspace.OutputDir, "multi-page.png");
        result.ExitCode.ShouldBe(0, $"stderr: {result.StandardError}");
        TestFixtures.AssertValidPngFile(expectedPngPath);
        Directory.GetFiles(_workspace.OutputDir).ShouldHaveSingleItem();
    }

    [Fact]
    [Trait("Platform", "Windows")]
    public async Task EndToEnd_ExistingSameNamePng_OverwritesFileAndExitsZero()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir);
        var expectedPngPath = Path.Join(_workspace.OutputDir, "single-page.png");
        await File.WriteAllTextAsync(expectedPngPath, "old-content");

        var result = await RunCliAsync([pdfPath, _workspace.OutputDir], _workspace.RootDir);

        result.ExitCode.ShouldBe(0, $"stderr: {result.StandardError}");
        TestFixtures.AssertValidPngFile(expectedPngPath);
    }

    [Fact]
    [Trait("Platform", "Windows")]
    public async Task EndToEnd_WithOptionalAppSettingsJson_ConvertsSuccessfully()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir);
        var appSettingsPath = Path.Combine(_workspace.RootDir, "AppSettings.json");
        await File.WriteAllTextAsync(appSettingsPath, """{"Logging":{"LogLevel":{"Default":"Information"}}}""");

        var result = await RunCliAsync([pdfPath, _workspace.OutputDir], _workspace.RootDir);

        var expectedPngPath = Path.Join(_workspace.OutputDir, "single-page.png");
        result.ExitCode.ShouldBe(0, $"stderr: {result.StandardError}");
        TestFixtures.AssertValidPngFile(expectedPngPath);
    }

    [Fact]
    [Trait("Platform", "Windows")]
    public async Task EndToEnd_CorruptedPdf_ExitsNonZeroAndPreservesInputPdf()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("corrupted.pdf", _workspace.InputDir);
        var originalPdfBytes = await File.ReadAllBytesAsync(pdfPath);

        var result = await RunCliAsync([pdfPath, _workspace.OutputDir], _workspace.RootDir);

        result.ExitCode.ShouldNotBe(0);
        (await File.ReadAllBytesAsync(pdfPath)).ShouldBe(originalPdfBytes);
    }

    private sealed record CliRunResult(int ExitCode, string StandardOutput, string StandardError);
}
