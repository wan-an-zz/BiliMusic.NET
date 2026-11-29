using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Abstracts;

/// <summary>详情页右侧面板的种类。</summary>
public enum MusicDetailPanelKind
{
    /// <summary>歌词面板。</summary>
    Lyrics,
}

/// <summary>详情页的面板插槽：播放控制不认识歌词，通过它注入面板。</summary>
public interface IMusicDetailPanel
{
    /// <summary>面板种类。</summary>
    MusicDetailPanelKind Kind { get; }

    /// <summary>面板视图模型。</summary>
    ViewModelBase ViewModel { get; }
}
