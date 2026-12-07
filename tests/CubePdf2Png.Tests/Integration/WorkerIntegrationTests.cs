using System.Collections.Concurrent;
using CubePdf2Png.Tests.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CubePdf2Png.Tests.Integration;

/// <summary>
/// <c>docs/specification.md</c> の PDF から PNG への変換規則・入出力仕様・エラー通知仕様を、
/// 本物の <see cref="Worker"/>・<c>Cube.Pdf.Converter</c>・ローカルファイルシステムを結合して検証する。
/// </summary>
[Trait("Category", "Integration")]
[Trait("Platform", "Windows")]
public sealed class WorkerIntegrationTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    private static async Task<IReadOnlyList<LogEntry>> RunWorkerHostAsync(string pdfPath, string outputDir)
    {
        CommandLineArgs.TryParse([pdfPath, outputDir], out var commandLineArgs, out var errorMessage)
            .ShouldBeTrue(errorMessage);

        var logCollector = new InMemoryLoggerProvider();
        using var host = Host.CreateDefaultBuilder()
            .ConfigureServices((_, services) =>
            {
                services.AddHostedService<Worker>();
                services.AddTransient(_ => commandLineArgs!);
            })
            .ConfigureLogging((_, logging) =>
            {
                logging.ClearProviders();
                logging.AddProvider(logCollector);
            })
            .Build();

        await host.RunAsync();
        return logCollector.Entries.ToArray();
    }

    [Fact]
    public async Task SinglePagePdf_ConvertsToValidPng_LogsCompletion_AndPreservesInputPdf()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir);
        var originalPdfBytes = await File.ReadAllBytesAsync(pdfPath);

        var logs = await RunWorkerHostAsync(pdfPath, _workspace.OutputDir);

        var expectedPngPath = Path.Join(_workspace.OutputDir, "single-page.png");
        TestFixtures.AssertValidPngFile(expectedPngPath);
        Directory.GetFiles(_workspace.OutputDir).ShouldHaveSingleItem();
        (await File.ReadAllBytesAsync(pdfPath)).ShouldBe(originalPdfBytes);
        logs.ShouldContain(e =>
            e.Level == LogLevel.Information &&
            e.Message.Contains($"Convert to png: {expectedPngPath}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MultiPagePdf_ConvertsOnlyFirstPageToSinglePng()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("multi-page.pdf", _workspace.InputDir);
        var originalPdfBytes = await File.ReadAllBytesAsync(pdfPath);

        await RunWorkerHostAsync(pdfPath, _workspace.OutputDir);

        var expectedPngPath = Path.Join(_workspace.OutputDir, "multi-page.png");
        TestFixtures.AssertValidPngFile(expectedPngPath);
        Directory.GetFiles(_workspace.OutputDir).ShouldHaveSingleItem();
        (await File.ReadAllBytesAsync(pdfPath)).ShouldBe(originalPdfBytes);
    }

    [Fact]
    public async Task DottedPdfFileName_PreservesBaseNameWithPngExtension()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir, "report.v1.pdf");

        await RunWorkerHostAsync(pdfPath, _workspace.OutputDir);

        var expectedPngPath = Path.Join(_workspace.OutputDir, "report.v1.png");
        TestFixtures.AssertValidPngFile(expectedPngPath);
    }

    [Fact]
    public async Task ExistingSameNamePng_IsOverwrittenWithConvertedPng()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("single-page.pdf", _workspace.InputDir);
        var expectedPngPath = Path.Join(_workspace.OutputDir, "single-page.png");
        await File.WriteAllTextAsync(expectedPngPath, "stale-png-content");

        await RunWorkerHostAsync(pdfPath, _workspace.OutputDir);

        TestFixtures.AssertValidPngFile(expectedPngPath);
    }

    [Fact]
    public async Task CorruptedPdf_ThrowsException_AndPreservesInputPdf()
    {
        var pdfPath = TestFixtures.CopyFixtureTo("corrupted.pdf", _workspace.InputDir);
        var originalPdfBytes = await File.ReadAllBytesAsync(pdfPath);

        await Should.ThrowAsync<Exception>(() => RunWorkerHostAsync(pdfPath, _workspace.OutputDir));

        (await File.ReadAllBytesAsync(pdfPath)).ShouldBe(originalPdfBytes);
    }

    private sealed record LogEntry(LogLevel Level, string Message);

    private sealed class InMemoryLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new InMemoryLogger(Entries);

        public void Dispose() { }

        private sealed class InMemoryLogger(ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                entries.Enqueue(new LogEntry(logLevel, formatter(state, exception)));
            }
        }
    }
}
