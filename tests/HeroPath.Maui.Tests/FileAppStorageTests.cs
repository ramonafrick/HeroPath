using HeroPath.Maui.Services;
using HeroPath.Shared.Application.Contracts;

namespace HeroPath.Maui.Tests;

public sealed class FileAppStorageTests : IDisposable
{
    private const int MaxLength = 1000;
    private readonly TempDirectory _temp = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private string StorageDirectory => Path.Combine(_temp.Path, "storage");

    private FileAppStorage Create() => new(StorageDirectory, MaxLength);

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task SetAsync_ThenGetAsync_ReturnsTheValue()
    {
        var storage = Create();
        var value = "[{\"name\":\"Käse-Weg " + (char)0xDF + "\"}]";

        Assert.True(await storage.SetAsync(StorageKeys.CustomLevels, value, _ct));

        Assert.Equal(value, await storage.GetAsync(StorageKeys.CustomLevels, _ct));
    }

    [Fact]
    public async Task SetAsync_Value_SurvivesANewInstanceOverTheSameDirectory()
    {
        await Create().SetAsync(StorageKeys.Language, "en", _ct);

        Assert.Equal("en", await Create().GetAsync(StorageKeys.Language, _ct));
    }

    [Fact]
    public async Task GetAsync_MissingKey_ReturnsNull()
    {
        Assert.Null(await Create().GetAsync(StorageKeys.Sound, _ct));
    }

    [Fact]
    public async Task GetAsync_BeforeAnyWrite_DoesNotCreateTheDirectory()
    {
        await Create().GetAsync(StorageKeys.Sound, _ct);

        Assert.False(Directory.Exists(StorageDirectory));
    }

    [Fact]
    public async Task SetAsync_ExistingKey_Overwrites()
    {
        var storage = Create();
        await storage.SetAsync(StorageKeys.Sound, "on", _ct);

        Assert.True(await storage.SetAsync(StorageKeys.Sound, "off", _ct));

        Assert.Equal("off", await storage.GetAsync(StorageKeys.Sound, _ct));
    }

    [Fact]
    public async Task SetAsync_EmptyValue_IsStoredAsEmpty()
    {
        var storage = Create();

        Assert.True(await storage.SetAsync(StorageKeys.Sound, string.Empty, _ct));

        Assert.Equal(string.Empty, await storage.GetAsync(StorageKeys.Sound, _ct));
    }

    [Fact]
    public async Task RemoveAsync_ExistingKey_RemovesIt()
    {
        var storage = Create();
        await storage.SetAsync(StorageKeys.Language, "en", _ct);

        Assert.True(await storage.RemoveAsync(StorageKeys.Language, _ct));

        Assert.Null(await storage.GetAsync(StorageKeys.Language, _ct));
    }

    [Fact]
    public async Task RemoveAsync_MissingKey_ReturnsTrue()
    {
        Assert.True(await Create().RemoveAsync(StorageKeys.Language, _ct));
    }

    [Fact]
    public async Task RemoveAsync_OneKey_KeepsTheOthers()
    {
        var storage = Create();
        await storage.SetAsync(StorageKeys.Language, "en", _ct);
        await storage.SetAsync(StorageKeys.Sound, "on", _ct);

        await storage.RemoveAsync(StorageKeys.Language, _ct);

        Assert.Equal("on", await storage.GetAsync(StorageKeys.Sound, _ct));
    }

    [Theory]
    [InlineData("..\\x")]
    [InlineData("../x")]
    [InlineData("../../heropath.language")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("/etc/passwd")]
    [InlineData("\\\\server\\share\\x")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("CON")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("language.txt")]
    [InlineData("HEROPATH.LANGUAGE")]
    [InlineData("heropath.language ")]
    [InlineData("heropath.language\0")]
    [InlineData("heropath.other")]
    public async Task UnknownKey_IsRejected_AndNothingIsWritten(string key)
    {
        var storage = Create();

        Assert.False(await storage.SetAsync(key, "x", _ct));
        Assert.Null(await storage.GetAsync(key, _ct));
        Assert.False(await storage.RemoveAsync(key, _ct));
        Assert.False(Directory.Exists(_temp.Path));
    }

    [Fact]
    public async Task NullKey_IsRejected()
    {
        var storage = Create();

        Assert.False(await storage.SetAsync(null!, "x", _ct));
        Assert.Null(await storage.GetAsync(null!, _ct));
        Assert.False(await storage.RemoveAsync(null!, _ct));
    }

    [Fact]
    public async Task SetAsync_ValueAtTheLimit_IsStored_AndOneMoreIsRefused()
    {
        var storage = Create();

        Assert.True(await storage.SetAsync(StorageKeys.CustomLevels, new string('a', MaxLength), _ct));
        Assert.False(await storage.SetAsync(StorageKeys.CustomLevels, new string('b', MaxLength + 1), _ct));

        Assert.Equal(new string('a', MaxLength), await storage.GetAsync(StorageKeys.CustomLevels, _ct));
    }

    [Fact]
    public async Task GetAsync_FileLongerThanTheLimit_ReturnsNull()
    {
        Directory.CreateDirectory(StorageDirectory);
        await File.WriteAllTextAsync(Path.Combine(StorageDirectory, "levels.json"), new string('x', MaxLength + 1), _ct);

        Assert.Null(await Create().GetAsync(StorageKeys.CustomLevels, _ct));
    }

    [Fact]
    public async Task Storage_DirectoryCannotBeCreated_WritesReturnFalse_AndReadsReturnNull()
    {
        Directory.CreateDirectory(_temp.Path);
        var blocker = Path.Combine(_temp.Path, "blocker");
        await File.WriteAllTextAsync(blocker, "a file where the folder should be", _ct);
        var storage = new FileAppStorage(Path.Combine(blocker, "storage"), MaxLength);

        Assert.False(await storage.SetAsync(StorageKeys.Language, "en", _ct));
        Assert.Null(await storage.GetAsync(StorageKeys.Language, _ct));
        Assert.True(await storage.RemoveAsync(StorageKeys.Language, _ct));
    }

    [Fact]
    public async Task SetAsync_TargetIsLockedByAnotherProcess_ReturnsFalse_AndKeepsTheOldValue()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var storage = Create();
        await storage.SetAsync(StorageKeys.Language, "en", _ct);

        await using (new FileStream(Path.Combine(StorageDirectory, "language.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.False(await storage.SetAsync(StorageKeys.Language, "de-CH", _ct));
        }

        Assert.Equal("en", await storage.GetAsync(StorageKeys.Language, _ct));
        Assert.Empty(Directory.EnumerateFiles(StorageDirectory, "*.tmp"));
    }

    [Fact]
    public async Task SetAsync_Concurrent_NeverCorruptsTheValue()
    {
        var storage = Create();
        var values = Enumerable.Range(0, 40).Select(i => new string((char)('a' + (i % 26)), 500 + i)).ToList();

        await Task.WhenAll(values.Select(value => storage.SetAsync(StorageKeys.CustomLevels, value, _ct).AsTask()));
        var result = await storage.GetAsync(StorageKeys.CustomLevels, _ct);

        Assert.Contains(result, values);
        Assert.Empty(Directory.EnumerateFiles(StorageDirectory, "*.tmp"));
    }

    [Fact]
    public async Task SetAsync_ConcurrentWithReads_ReadsAlwaysSeeACompleteValue()
    {
        var storage = Create();
        var valueA = new string('a', 900);
        var valueB = new string('b', 900);
        await storage.SetAsync(StorageKeys.CustomLevels, valueA, _ct);

        var writes = Task.WhenAll(Enumerable.Range(0, 30).Select(i => storage.SetAsync(StorageKeys.CustomLevels, i % 2 == 0 ? valueA : valueB, _ct).AsTask()));
        var reads = Task.WhenAll(Enumerable.Range(0, 30).Select(_ => storage.GetAsync(StorageKeys.CustomLevels, _ct).AsTask()));
        await writes;

        Assert.All(await reads, read => Assert.True(read == valueA || read == valueB));
    }

    [Fact]
    public async Task SetAsync_StaleTemporaryFile_IsCleanedOnTheFirstWrite()
    {
        Directory.CreateDirectory(StorageDirectory);
        var stale = Path.Combine(StorageDirectory, "language.txt.deadbeef.tmp");
        await File.WriteAllTextAsync(stale, "half", _ct);

        await Create().SetAsync(StorageKeys.Language, "en", _ct);

        Assert.False(File.Exists(stale));
    }

    [Fact]
    public async Task Operations_WithACancelledToken_Throw_AndStoreNothing()
    {
        var storage = Create();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await storage.GetAsync(StorageKeys.Language, cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await storage.SetAsync(StorageKeys.Language, "en", cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await storage.RemoveAsync(StorageKeys.Language, cancelled.Token));

        Assert.Null(await storage.GetAsync(StorageKeys.Language, _ct));
    }
}
