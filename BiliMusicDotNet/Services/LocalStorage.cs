using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="ILocalStorage"/> 的默认实现：根目录固定为 <c>%LOCALAPPDATA%\BiliMusicDotNet\Data</c>。
/// </summary>
/// <remarks>
/// 设置不走这里；只接受相对路径，越界路径直接抛 <see cref="ArgumentException"/>。
/// </remarks>
public sealed class LocalStorage : ILocalStorage
{
    private const string AppFolderName = "BiliMusicDotNet";
    private const string DataFolderName = "Data";

    /// <summary>由容器创建：根目录取操作系统约定的本地应用数据目录。</summary>
    public LocalStorage()
        : this(DefaultRootDirectory())
    {
    }

    /// <summary>完整构造：显式指定存储根目录（测试用它避开真实用户目录）。</summary>
    /// <param name="rootDirectory">存储根目录。</param>
    public LocalStorage(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            throw new ArgumentException("存储根目录不能是空白字符串", nameof(rootDirectory));
        }

        RootDirectory = Path.GetFullPath(rootDirectory);
    }

    /// <inheritdoc />
    public string RootDirectory { get; }

    /// <inheritdoc />
    public async Task<string?> ReadTextAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var bytes = await ReadBytesAsync(relativePath, cancellationToken).ConfigureAwait(false);
        return bytes is null ? null : Encoding.UTF8.GetString(bytes);
    }

    /// <inheritdoc />
    public Task WriteTextAsync(string relativePath, string content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        return WriteBytesAsync(relativePath, Encoding.UTF8.GetBytes(content), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<byte[]?> ReadBytesAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var path = Resolve(relativePath);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task WriteBytesAsync(string relativePath, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default)
    {
        var path = Resolve(relativePath);
        var directory = Path.GetDirectoryName(path)!;
        var temporaryPath = path + ".tmp";

        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(temporaryPath, content.ToArray(), cancellationToken).ConfigureAwait(false);
        File.Move(temporaryPath, path, overwrite: true);
    }

    /// <inheritdoc />
    public Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var path = Resolve(relativePath);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new ArgumentException("相对路径不能是空白字符串", nameof(relativePath));
        }

        if (Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException("只接受相对路径", nameof(relativePath));
        }

        if (relativePath.Split('/', '\\').Any(segment => segment == ".."))
        {
            throw new ArgumentException("相对路径不能包含 ..", nameof(relativePath));
        }

        var fullPath = Path.GetFullPath(Path.Combine(RootDirectory, relativePath));
        var prefix = RootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? RootDirectory
            : RootDirectory + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("相对路径越出了存储根目录", nameof(relativePath));
        }

        return fullPath;
    }

    private static string DefaultRootDirectory()
    {
        var path = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var baseDirectory = string.IsNullOrEmpty(path) ? Directory.GetCurrentDirectory() : path;
        return Path.Combine(baseDirectory, AppFolderName, DataFolderName);
    }
}
