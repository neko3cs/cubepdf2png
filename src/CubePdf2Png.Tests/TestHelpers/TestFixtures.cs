using System.Buffers.Binary;

namespace CubePdf2Png.Tests.TestHelpers;

internal static class TestFixtures
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static string GetFixturePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);

    public static string CopyFixtureTo(string fixtureName, string destinationDir, string? destinationFileName = null)
    {
        var source = GetFixturePath(fixtureName);
        var destination = Path.Combine(destinationDir, destinationFileName ?? fixtureName);
        File.Copy(source, destination, overwrite: true);
        return destination;
    }

    public static void AssertValidPngFile(string pngPath)
    {
        File.Exists(pngPath).ShouldBeTrue($"PNG file should exist at {pngPath}");
        var bytes = File.ReadAllBytes(pngPath);
        bytes.Length.ShouldBeGreaterThan(24);
        bytes.AsSpan(0, PngSignature.Length).SequenceEqual(PngSignature).ShouldBeTrue("File should start with PNG signature");

        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        width.ShouldBeGreaterThan(0);
        height.ShouldBeGreaterThan(0);
    }
}

internal sealed class TempWorkspace : IDisposable
{
    public string RootDir { get; }
    public string InputDir { get; }
    public string OutputDir { get; }

    public TempWorkspace()
    {
        RootDir = Path.Combine(Path.GetTempPath(), $"cubepdf2png-tests-{Guid.NewGuid():N}");
        InputDir = Path.Combine(RootDir, "in");
        OutputDir = Path.Combine(RootDir, "out");
        Directory.CreateDirectory(InputDir);
        Directory.CreateDirectory(OutputDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(RootDir))
        {
            Directory.Delete(RootDir, recursive: true);
        }
    }
}
