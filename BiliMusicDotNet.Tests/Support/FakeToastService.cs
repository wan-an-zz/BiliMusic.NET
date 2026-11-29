using System.Collections.Generic;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>记录被弹出的提示，不触碰任何 UI 库。</summary>
internal sealed class FakeToastService : IToastService
{
    /// <summary>按顺序记录弹出的提示。</summary>
    public List<(string Message, ToastKind Kind)> Shown { get; } = [];

    /// <inheritdoc />
    public void Show(string message, ToastKind kind = ToastKind.Info) => Shown.Add((message, kind));
}
