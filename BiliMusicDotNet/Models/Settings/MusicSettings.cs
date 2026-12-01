using BiliMusicDotNet.Models.Music;

namespace BiliMusicDotNet.Models.Settings;

/// <summary>音乐播放分区的设置定义；注册在 <c>PlaybackUiModule</c>，设置页据此生成编辑项。</summary>
public static class MusicSettings
{
    /// <summary>音乐播放分区。</summary>
    public static readonly SettingSectionDefinition Section = new("music", "音乐播放", 20);

    /// <summary>默认音量：只在启动时应用一次，播放中调整不回写。</summary>
    public static readonly SettingDefinition<double> DefaultVolume = new()
    {
        Key = "music.defaultVolume",
        SectionKey = Section.Key,
        Title = "默认音量",
        Description = "每次启动时使用；播放中在控制岛或详情页调整不会保存",
        DefaultValue = 0.8,
        Minimum = 0,
        Maximum = 1,
        Step = 0.05,
        Order = 0,
    };

    /// <summary>循环模式。</summary>
    public static readonly SettingDefinition<PlaybackMode> Mode = new()
    {
        Key = "music.mode",
        SectionKey = Section.Key,
        Title = "循环模式",
        DefaultValue = PlaybackMode.Sequential,
        Options =
        [
            new(PlaybackMode.Sequential, "顺序播放"),
            new(PlaybackMode.RepeatAll, "列表循环"),
            new(PlaybackMode.RepeatOne, "单曲循环"),
        ],
        Order = 1,
    };

    /// <summary>随机播放开关。</summary>
    public static readonly SettingDefinition<bool> Shuffle = new()
    {
        Key = "music.shuffle",
        SectionKey = Section.Key,
        Title = "随机播放",
        DefaultValue = false,
        Order = 2,
    };

    /// <summary>播放历史条数：随机播放时"上一首"能回退多少条。</summary>
    public static readonly SettingDefinition<int> HistoryLimit = new()
    {
        Key = "music.historyLimit",
        SectionKey = Section.Key,
        Title = "播放历史条数",
        Description = "随机播放时「上一首」能回退多少条；0 表示不记录",
        DefaultValue = 50,
        Minimum = 0,
        Maximum = 500,
        Step = 10,
        NumberEditor = SettingNumberEditor.Numeric,
        Order = 3,
    };
}
