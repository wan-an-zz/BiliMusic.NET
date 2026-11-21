namespace BiliMusicDotNet.Tools.MusicProbe;

/// <summary>探针退出码，供程序与测试共用。</summary>
internal static class ProbeExitCodes
{
    /// <summary>全部断言通过。</summary>
    public const int Success = 0;

    /// <summary>至少一条断言失败。</summary>
    public const int AssertionFailed = 1;

    /// <summary>原生库、网络、声卡或取消等基础设施失败。</summary>
    public const int Infrastructure = 2;

    /// <summary>命令行参数错误。</summary>
    public const int Usage = 64;

    /// <summary>按断言结果给出退出码。</summary>
    /// <param name="passed">通过数。</param>
    /// <param name="total">总数。</param>
    /// <returns>全部通过为 0，否则为 1。</returns>
    public static int FromChecks(int passed, int total)
        => total > 0 && passed == total ? Success : AssertionFailed;
}
