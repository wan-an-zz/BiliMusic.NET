using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace BiliMusicDotNet.Abstracts;

/// <summary>封面加载：内存 LRU + 磁盘缓存，失败返回 <see langword="null"/>。</summary>
public interface ICoverImageService
{
    /// <summary>按地址取封面；取不到时返回 <see langword="null"/>。</summary>
    Task<Bitmap?> GetAsync(Uri? uri, CancellationToken cancellationToken = default);
}
