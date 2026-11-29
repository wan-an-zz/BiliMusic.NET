using System.Collections.Generic;

namespace BiliMusicDotNet.ViewModels.Settings;

/// <summary>设置页的一个分区：标题与该分区下的编辑项。</summary>
/// <param name="Title">分区显示名。</param>
/// <param name="Editors">编辑项，已按定义顺序排序。</param>
public sealed record SettingSectionViewModel(
    string Title,
    IReadOnlyList<SettingEditorViewModel> Editors);
