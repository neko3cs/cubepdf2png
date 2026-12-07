using Cube.Pdf.Ghostscript;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CubePdf2Png;

public class Worker(
    ILogger<Worker> logger,
    IHostApplicationLifetime applicationLifetime,
    CommandLineArgs commandLineArgs
) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var converter = new ImageConverter(Format.Png)
        {
            Paper = Paper.Auto,
            Orientation = Orientation.Auto,
            Resolution = 600,
        };

        var pngFilePath = BuildOutputPngPath(
            commandLineArgs.PdfFilePath,
            commandLineArgs.OutputDirPath);
        converter.Invoke(commandLineArgs.PdfFilePath, pngFilePath);
        if (!File.Exists(pngFilePath))
        {
            throw new InvalidOperationException($"Failed to convert PDF to PNG: {commandLineArgs.PdfFilePath}");
        }

        logger.LogInformation($"Convert to png: {pngFilePath}");

        applicationLifetime.StopApplication();
        return Task.CompletedTask;
    }

    public static string BuildOutputPngPath(string pdfFilePath, string outputDirPath) =>
        Path.ChangeExtension(
            Path.Join(outputDirPath, Path.GetFileName(pdfFilePath)),
            ".png");
}