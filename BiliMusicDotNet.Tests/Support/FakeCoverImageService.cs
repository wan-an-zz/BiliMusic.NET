using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>可配置的封面服务：默认返回 null，记录请求过的地址。</summary>
internal sealed class FakeCoverImageService : ICoverImageService
{
    /// <summary>返回的位图；默认 <see langword="null"/>。</summary>
    public Bitmap? Result { get; set; }

    /// <summary>按顺序记录请求过的地址。</summary>
    public System.Collections.Generic.List<Uri> Requests { get; } = [];

    /// <inheritdoc />
    public Task<Bitmap?> GetAsync(Uri? uri, CancellationToken cancellationToken = default)
    {
        if (uri is not null)
        {
            Requests.Add(uri);
        }

        return Task.FromResult(Result);
    }
}
