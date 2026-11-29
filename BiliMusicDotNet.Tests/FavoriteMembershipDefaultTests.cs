using BiliMusicDotNet.Services;

namespace BiliMusicDotNet.Tests;

/// <summary>
/// 收藏夹成员判定的默认实现：永远 false，并尊重取消令牌。
/// </summary>
public sealed class FavoriteMembershipDefaultTests
{
    [Fact]
    public async Task 默认实现恒为false()
    {
        var service = new AlwaysFalseFavoriteMembershipService();

        Assert.False(await service.IsInImportedFoldersAsync("BV1", TestContext.Current.CancellationToken));
        Assert.False(await service.IsInImportedFoldersAsync("BV2", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task 取消令牌能中止()
    {
        var service = new AlwaysFalseFavoriteMembershipService();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.IsInImportedFoldersAsync("BV1", cancellation.Token));
    }
}
