using System;
using System.Threading;
using System.Threading.Tasks;

namespace BiliMusicDotNet.Abstracts;

/// <summary>本地文件读写：只接受相对路径，根目录固定为应用数据目录。</summary>
public interface ILocalStorage
{
    /// <summary>存储根目录；写文件仍应走本接口，绕开它会失去越界路径校验。</summary>
    string RootDirectory { get; }

    /// <summary>读取文本；文件不存在或读失败时返回 <see langword="null"/>。</summary>
    Task<string?> ReadTextAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>写入文本；先写临时文件再原子替换。</summary>
    Task WriteTextAsync(string relativePath, string content, CancellationToken cancellationToken = default);

    /// <summary>读取字节；文件不存在或读失败时返回 <see langword="null"/>。</summary>
    Task<byte[]?> ReadBytesAsync(string relativePath, CancellationToken cancellationToken = default);

    /// <summary>写入字节；先写临时文件再原子替换。</summary>
    Task WriteBytesAsync(string relativePath, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default);

    /// <summary>删除文件；文件不存在时视为成功。</summary>
    Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default);
}
