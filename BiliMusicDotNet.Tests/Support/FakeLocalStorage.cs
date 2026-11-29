using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>内存版 <see cref="ILocalStorage"/>：记录读写调用，供"封面写入经 WriteBytesAsync"这类断言使用。</summary>
internal sealed class FakeLocalStorage : ILocalStorage
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);

    /// <summary>按顺序记录被读取的相对路径。</summary>
    public List<string> ReadBytesCalls { get; } = [];

    /// <summary>按顺序记录被写入的相对路径。</summary>
    public List<string> WriteBytesCalls { get; } = [];

    /// <inheritdoc />
    public string RootDirectory => "/fake-storage";

    /// <summary>预置一个文件。</summary>
    public void Seed(string relativePath, byte[] content) => _files[relativePath] = content;

    /// <summary>判断文件是否存在。</summary>
    public bool Contains(string relativePath) => _files.ContainsKey(relativePath);

    /// <inheritdoc />
    public Task<string?> ReadTextAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var bytes = _files.TryGetValue(relativePath, out var content) ? content : null;
        return Task.FromResult(bytes is null ? null : Encoding.UTF8.GetString(bytes));
    }

    /// <inheritdoc />
    public Task WriteTextAsync(string relativePath, string content, CancellationToken cancellationToken = default)
        => WriteBytesAsync(relativePath, Encoding.UTF8.GetBytes(content), cancellationToken);

    /// <inheritdoc />
    public Task<byte[]?> ReadBytesAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        ReadBytesCalls.Add(relativePath);
        return Task.FromResult(_files.TryGetValue(relativePath, out var content) ? content : null);
    }

    /// <inheritdoc />
    public Task WriteBytesAsync(string relativePath, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default)
    {
        WriteBytesCalls.Add(relativePath);
        _files[relativePath] = content.ToArray();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        _files.Remove(relativePath);
        return Task.CompletedTask;
    }
}
