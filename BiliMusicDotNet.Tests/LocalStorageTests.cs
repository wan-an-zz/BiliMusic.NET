using System.IO;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.Tests.Support;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 本地存储：文本与字节往返、覆盖写、删除、越界路径拒绝与临时文件清理。
/// </summary>
public sealed class LocalStorageTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task 文本写入后可读回()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);

        await storage.WriteTextAsync("a/b.txt", "你好", Ct);

        Assert.Equal("你好", await storage.ReadTextAsync("a/b.txt", Ct));
    }

    [Fact]
    public async Task 覆盖写替换旧内容()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);

        await storage.WriteTextAsync("a.txt", "first", Ct);
        await storage.WriteTextAsync("a.txt", "second", Ct);

        Assert.Equal("second", await storage.ReadTextAsync("a.txt", Ct));
    }

    [Fact]
    public async Task 读不到时返回null()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);

        Assert.Null(await storage.ReadTextAsync("missing.txt", Ct));
        Assert.Null(await storage.ReadBytesAsync("missing.bin", Ct));
    }

    [Fact]
    public async Task 字节往返()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);
        byte[] content = [1, 2, 3, 4];

        await storage.WriteBytesAsync("bin/cover.png", content, Ct);

        Assert.Equal(content, await storage.ReadBytesAsync("bin/cover.png", Ct));
    }

    [Fact]
    public async Task 删除后读不到()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);
        await storage.WriteTextAsync("a.txt", "x", Ct);

        await storage.DeleteAsync("a.txt", Ct);

        Assert.Null(await storage.ReadTextAsync("a.txt", Ct));
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("a/../../escape.txt")]
    public async Task 拒绝包含上级目录的相对路径(string path)
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);

        await Assert.ThrowsAsync<ArgumentException>(() => storage.WriteTextAsync(path, "x", Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => storage.ReadBytesAsync(path, Ct));
    }

    [Fact]
    public async Task 拒绝绝对路径()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);
        var absolute = Path.Combine(directory.Path, "x.txt");

        await Assert.ThrowsAsync<ArgumentException>(() => storage.WriteTextAsync(absolute, "x", Ct));
    }

    [Fact]
    public async Task 写入后不留下临时文件()
    {
        using var directory = new TempDirectory();
        var storage = new LocalStorage(directory.Path);

        await storage.WriteTextAsync("a.txt", "x", Ct);

        Assert.False(File.Exists(Path.Combine(directory.Path, "a.txt.tmp")));
    }

    [Fact]
    public void 默认根目录指向Data目录()
    {
        var storage = new LocalStorage();

        Assert.EndsWith(Path.Combine("BiliMusicDotNet", "Data"), storage.RootDirectory);
    }
}
