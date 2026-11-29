using System.Collections.Generic;
using System.Text.Json;

namespace BiliMusicDotNet.Models.Settings;

/// <summary>
/// 版本 1 的 <c>settings.json</c> 结构，仅供迁移读取，不在运行期公开。
/// </summary>
internal sealed class LegacySettingsDocument
{
    public int Version { get; set; } = 1;

    public List<LegacySettingsEntry> Items { get; set; } = [];
}

/// <summary>版本 1 的一条记录：身份由类型与名称组成。</summary>
internal sealed class LegacySettingsEntry
{
    public string? Type { get; set; }

    public string? Name { get; set; }

    public JsonElement Value { get; set; }
}
