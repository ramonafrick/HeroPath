using HeroPath.Maui.Services;

namespace HeroPath.Maui.Tests;

public sealed class ExportFilesTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData("kaese-weg.heropath.json", "kaese-weg.heropath.json")]
    [InlineData("level.heropath.JSON", "level.heropath.json")]
    [InlineData("level", "level.json")]
    [InlineData("Mein Level 1", "Mein-Level-1.json")]
    [InlineData("a_b-c", "a_b-c.json")]
    [InlineData("..", "level.json")]
    [InlineData("../../etc/passwd", "etc-passwd.json")]
    [InlineData("/etc/passwd", "etc-passwd.json")]
    [InlineData("C:\\x\\y.json", "C-x-y.json")]
    [InlineData("", "level.json")]
    [InlineData(null, "level.json")]
    [InlineData("   ", "level.json")]
    [InlineData("<script>alert(1)</script>", "script-alert-1-script.json")]
    [InlineData("a....b", "a.b.json")]
    [InlineData(".hidden", "hidden.json")]
    [InlineData("---", "level.json")]
    public void SanitizeFileName_GivesASafeName(string? input, string expected)
    {
        Assert.Equal(expected, ExportFiles.SanitizeFileName(input));
    }

    [Fact]
    public void SanitizeFileName_NonAsciiLetters_BecomeHyphens()
    {
        Assert.Equal("k-se.json", ExportFiles.SanitizeFileName("k" + (char)0xE4 + "se"));
    }

    [Fact]
    public void SanitizeFileName_LongName_IsShortened_AndEndsWithJson()
    {
        var result = ExportFiles.SanitizeFileName(new string('a', 300) + ".heropath.json");

        Assert.Equal(ExportFiles.MaxBaseLength + ExportFiles.Extension.Length, result.Length);
        Assert.EndsWith(".json", result, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a*b?c")]
    [InlineData("na\0me")]
    public void SanitizeFileName_NeverContainsAPathOrSpecialCharacter(string input)
    {
        var result = ExportFiles.SanitizeFileName(input);

        Assert.All(result, c => Assert.True(c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_' or '.'));
        Assert.DoesNotContain("..", result, StringComparison.Ordinal);
    }

    [Fact]
    public void SanitizeFileName_BidiOverride_IsRemoved()
    {
        var result = ExportFiles.SanitizeFileName(((char)0x202E) + "evil");

        Assert.Equal("evil.json", result);
    }

    [Fact]
    public async Task WriteAsync_WritesUtf8WithoutByteOrderMark_UnderTheSanitizedName()
    {
        var content = "{\"name\":\"K" + (char)0xE4 + "se\"}";

        var path = await ExportFiles.WriteAsync(_temp.Path, "../../x.heropath.json", content, _ct);

        Assert.NotNull(path);
        Assert.Equal(_temp.Path, Path.GetDirectoryName(path));
        Assert.Equal("x.heropath.json", Path.GetFileName(path));
        var bytes = await File.ReadAllBytesAsync(path, _ct);
        Assert.Equal(content, System.Text.Encoding.UTF8.GetString(bytes));
        Assert.Equal((byte)'{', bytes[0]);
        Assert.Empty(Directory.EnumerateFiles(_temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task WriteAsync_SameNameTwice_Overwrites()
    {
        await ExportFiles.WriteAsync(_temp.Path, "a.json", "one", _ct);
        var path = await ExportFiles.WriteAsync(_temp.Path, "a.json", "two", _ct);

        Assert.Equal("two", await File.ReadAllTextAsync(path!, _ct));
        Assert.Single(Directory.EnumerateFiles(_temp.Path));
    }

    [Fact]
    public async Task WriteAsync_DirectoryCannotBeCreated_ReturnsNull()
    {
        Directory.CreateDirectory(_temp.Path);
        var blocker = Path.Combine(_temp.Path, "blocker");
        await File.WriteAllTextAsync(blocker, "x", _ct);

        Assert.Null(await ExportFiles.WriteAsync(Path.Combine(blocker, "exports"), "a.json", "x", _ct));
    }

    [Fact]
    public async Task WriteAsync_CancelledToken_Throws_AndWritesNothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ExportFiles.WriteAsync(_temp.Path, "a.json", "x", cancelled.Token));
        Assert.False(Directory.Exists(_temp.Path));
    }

    [Fact]
    public async Task DeleteOlderThan_RemovesOnlyOldFiles()
    {
        var now = new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);
        Directory.CreateDirectory(_temp.Path);
        var old = Path.Combine(_temp.Path, "old.json");
        var fresh = Path.Combine(_temp.Path, "fresh.json");
        await File.WriteAllTextAsync(old, "x", _ct);
        await File.WriteAllTextAsync(fresh, "x", _ct);
        File.SetLastWriteTimeUtc(old, now - TimeSpan.FromDays(2));
        File.SetLastWriteTimeUtc(fresh, now - TimeSpan.FromHours(1));

        ExportFiles.DeleteOlderThan(_temp.Path, TimeSpan.FromDays(1), now);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
    }

    [Fact]
    public void DeleteOlderThan_MissingDirectory_DoesNotThrow()
    {
        ExportFiles.DeleteOlderThan(Path.Combine(_temp.Path, "nope"), TimeSpan.FromDays(1), DateTime.UtcNow);
    }
}
