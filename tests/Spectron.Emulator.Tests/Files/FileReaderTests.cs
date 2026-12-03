using System.IO.Compression;
using OldBit.Spectron.Emulation.Files;

namespace OldBit.Spectron.Emulator.Tests.Files;

public sealed class FileReaderTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("spectron-").FullName;

    [Fact]
    public async Task ReadAsync_ShouldReturnFileContent()
    {
        var filePath = Path.Combine(_directory, "test.tap");
        await File.WriteAllBytesAsync(filePath, [1, 2, 3], TestContext.Current.CancellationToken);

        await using var stream = await FileReader.ReadAsync(filePath);

        stream.ToArray().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task ReadAsync_WhenFileMissing_ShouldThrowFileNotFound()
    {
        var filePath = Path.Combine(_directory, "missing.tap");

        await Should.ThrowAsync<FileNotFoundException>(() => FileReader.ReadAsync(filePath));
    }

    [Fact]
    public async Task RunAsync_WhenActionBlocks_ShouldThrowTimeout()
    {
        using var release = new ManualResetEventSlim();

        try
        {
            var exception = await Should.ThrowAsync<TimeoutException>(() =>
                FileReader.RunAsync("\\\\server\\share\\game.tap", () => release.Wait(Timeout.Infinite), TimeSpan.FromMilliseconds(50)));

            exception.Message.ShouldContain("\\\\server\\share\\game.tap");
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    public async Task ExistsAsync_ShouldReturnWhetherFileExists()
    {
        var filePath = Path.Combine(_directory, "test.pok");
        await File.WriteAllTextAsync(filePath, "Y", TestContext.Current.CancellationToken);

        (await FileReader.ExistsAsync(filePath)).ShouldBeTrue();
        (await FileReader.ExistsAsync(Path.Combine(_directory, "missing.pok"))).ShouldBeFalse();
    }

    [Fact]
    public async Task ZipArchiveReader_ShouldReadArchiveFromStream()
    {
        var filePath = Path.Combine(_directory, "test.zip");

        await using (var zip = await ZipFile.OpenAsync(filePath, ZipArchiveMode.Create, TestContext.Current.CancellationToken))
        {
            zip.CreateEntry("game.tap");
            zip.CreateEntry("readme.txt");
        }

        using var archive = new ZipArchiveReader(await FileReader.ReadAsync(filePath));

        archive.GetSupportedFiles().ShouldBe([new ArchiveEntry("game.tap", FileType.Tap)]);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
