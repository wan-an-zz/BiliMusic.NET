using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Settings;
using Microsoft.Extensions.Logging;

namespace BiliMusicDotNet.Services.Settings;

/// <summary>
/// <see cref="ISettingsService"/> 的默认实现：强类型读写、构造时校验、即时原子落盘与旧文件迁移。
/// </summary>
/// <remarks>
/// 文件路径固定为 <c>%LOCALAPPDATA%\BiliMusicDotNet\Settings\settings.json</c>，版本 2 原地升级；
/// 服务不依赖任何业务服务，业务侧只订阅 <see cref="Changed"/>。
/// </remarks>
public sealed class SettingsService : ISettingsService
{
    private const string AppFolderName = "BiliMusicDotNet";
    private const string SettingsFolderName = "Settings";
    private const string SettingsFileName = "settings.json";
    private const string BackupFileName = "settings.v1.bak";
    private const int CurrentVersion = 2;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly ILogger<SettingsService> _logger;
    private readonly string _filePath;
    private readonly Dictionary<string, ISettingDefinition> _definitions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);
    private readonly List<JsonElement> _legacy = [];
    private readonly object _gate = new();
    private readonly IReadOnlyList<SettingSectionSnapshot> _sections;

    /// <summary>由容器创建。</summary>
    /// <param name="definitions">所有功能模块声明的设置定义。</param>
    /// <param name="sections">所有功能模块声明的分区。</param>
    /// <param name="logger">日志器。</param>
    public SettingsService(
        IEnumerable<ISettingDefinition> definitions,
        IEnumerable<SettingSectionDefinition> sections,
        ILogger<SettingsService> logger)
        : this(null, definitions, sections, logger)
    {
    }

    /// <summary>完整构造：显式指定应用数据根目录（测试用它避开真实用户目录）。</summary>
    /// <param name="baseDirectory">应用数据根目录；<see langword="null"/> 时用本地应用数据目录。</param>
    /// <param name="definitions">所有设置定义。</param>
    /// <param name="sections">所有分区。</param>
    /// <param name="logger">日志器。</param>
    public SettingsService(
        string? baseDirectory,
        IEnumerable<ISettingDefinition> definitions,
        IEnumerable<SettingSectionDefinition> sections,
        ILogger<SettingsService> logger)
    {
        if (baseDirectory is not null && string.IsNullOrWhiteSpace(baseDirectory))
        {
            throw new ArgumentException("应用数据根目录不能是空白字符串", nameof(baseDirectory));
        }

        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(sections);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _filePath = ResolveFilePath(baseDirectory ?? DefaultBaseDirectory());

        var sectionList = sections.ToList();
        var sectionByKey = new Dictionary<string, SettingSectionDefinition>(StringComparer.Ordinal);
        foreach (var section in sectionList)
        {
            if (!sectionByKey.TryAdd(section.Key, section))
            {
                throw new InvalidOperationException($"设置分区键重复：{section.Key}");
            }
        }

        var definitionList = definitions.ToList();
        foreach (var definition in definitionList)
        {
            if (!_definitions.TryAdd(definition.Key, definition))
            {
                throw new InvalidOperationException($"设置键重复：{definition.Key}");
            }

            if (!sectionByKey.ContainsKey(definition.SectionKey))
            {
                throw new InvalidOperationException($"设置 {definition.Key} 引用了未声明的分区：{definition.SectionKey}");
            }
        }

        _sections = BuildSections(sectionList, definitionList);
        ApplyDefaults();
        Load();
    }

    /// <inheritdoc />
    public IReadOnlyList<SettingSectionSnapshot> Sections => _sections;

    /// <inheritdoc />
    public event EventHandler<SettingChangedEventArgs>? Changed;

    /// <inheritdoc />
    public T Get<T>(SettingDefinition<T> definition) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(definition);

        // 滑杆的防抖写在定时器线程，读取仍可能在界面线程，取值要加锁。
        lock (_gate)
        {
            return _values.TryGetValue(definition.Key, out var value) && value is T typed
                ? typed
                : definition.DefaultValue;
        }
    }

    /// <inheritdoc />
    public void Set<T>(SettingDefinition<T> definition, T value) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(definition);

        var normalized = Normalize(definition, value);
        if (definition.Options.Count > 0
            && !definition.Options.Any(option => EqualityComparer<T>.Default.Equals(option.Value, normalized)))
        {
            _logger.LogWarning("设置 {Key} 的值不在候选项中，已忽略：{Value}", definition.Key, normalized);
            return;
        }

        object? old;
        lock (_gate)
        {
            _values.TryGetValue(definition.Key, out old);
            _values[definition.Key] = normalized;
        }

        // 先落盘再通知：订阅者抛异常时值已经持久化，不会出现"界面上变了、文件里没变"。
        Persist();
        Changed?.Invoke(this, new SettingChangedEventArgs(definition.Key, old, normalized));
    }

    /// <inheritdoc />
    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Persist();
        return Task.CompletedTask;
    }

    /// <summary>某个应用数据根目录下设置文件的完整路径。</summary>
    /// <param name="baseDirectory">应用数据根目录。</param>
    public static string ResolveFilePath(string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            throw new ArgumentException("应用数据根目录不能是空白字符串", nameof(baseDirectory));
        }

        return Path.Combine(baseDirectory, AppFolderName, SettingsFolderName, SettingsFileName);
    }

    private void ApplyDefaults()
    {
        foreach (var definition in _definitions.Values)
        {
            _values[definition.Key] = definition.DefaultValueObject;
        }
    }

    private void Load()
    {
        if (!File.Exists(_filePath))
        {
            _logger.LogInformation("设置文件不存在，使用默认值：{Path}", _filePath);
            return;
        }

        string json;
        try
        {
            json = File.ReadAllText(_filePath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "设置文件无法读取，使用默认值：{Path}", _filePath);
            return;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "设置文件格式错误，使用默认值：{Path}", _filePath);
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                _logger.LogWarning("设置文件根节点不是对象，使用默认值：{Path}", _filePath);
                return;
            }

            var version = root.TryGetProperty("version", out var versionElement)
                          && versionElement.TryGetInt32(out var parsed)
                ? parsed
                : 0;

            if (version >= CurrentVersion)
            {
                LoadCurrent(root);
            }
            else
            {
                MigrateLegacy(root);
            }
        }
    }

    private void LoadCurrent(JsonElement root)
    {
        if (root.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in values.EnumerateObject())
            {
                if (!_definitions.TryGetValue(property.Name, out var definition))
                {
                    _legacy.Add(JsonSerializer.SerializeToElement(
                        new Dictionary<string, JsonElement>
                        {
                            ["key"] = JsonSerializer.SerializeToElement(property.Name),
                            ["value"] = property.Value,
                        },
                        JsonOptions));
                    continue;
                }

                var converted = ConvertFromJson(definition, property.Value);
                if (converted is not null)
                {
                    _values[definition.Key] = converted;
                }
            }
        }

        if (root.TryGetProperty("legacy", out var legacy) && legacy.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in legacy.EnumerateArray())
            {
                _legacy.Add(entry.Clone());
            }
        }
    }

    private void MigrateLegacy(JsonElement root)
    {
        try
        {
            var backupPath = Path.Combine(Path.GetDirectoryName(_filePath)!, BackupFileName);
            File.Copy(_filePath, backupPath, overwrite: true);
            _logger.LogInformation("已备份旧设置文件：{Path}", backupPath);
        }
        catch (Exception ex)
        {
            // 没有备份就不做原地升级：宁可继续用旧文件，也不要把旧值覆盖掉。
            _logger.LogWarning(ex, "备份旧设置文件失败，本次不做迁移：{Path}", _filePath);
            return;
        }

        if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            // 目前没有已知的旧身份映射，全部原样进入 legacy。
            foreach (var entry in items.EnumerateArray())
            {
                _legacy.Add(entry.Clone());
            }
        }

        // 同一个文件原地升级为版本 2。
        Persist();
    }

    private object? ConvertFromJson(ISettingDefinition definition, JsonElement element)
    {
        object? value;
        try
        {
            value = element.Deserialize(definition.ValueType, JsonOptions);
        }
        catch (JsonException)
        {
            _logger.LogWarning("设置 {Key} 的值类型不匹配，保留默认值", definition.Key);
            return null;
        }

        if (value is null)
        {
            return null;
        }

        value = ClampObject(definition, value);

        if (definition.OptionViews.Count > 0
            && !definition.OptionViews.Any(option => Equals(option.Value, value)))
        {
            _logger.LogWarning("设置 {Key} 的值不在候选项中，保留默认值：{Value}", definition.Key, value);
            return null;
        }

        return value;
    }

    private void Persist()
    {
        lock (_gate)
        {
            try
            {
                var values = new Dictionary<string, JsonElement>(_values.Count, StringComparer.Ordinal);
                foreach (var pair in _values)
                {
                    values[pair.Key] = pair.Value is null
                        ? JsonSerializer.SerializeToElement<object?>(null)
                        : JsonSerializer.SerializeToElement(pair.Value, pair.Value.GetType(), JsonOptions);
                }

                var document = new SettingsDocumentV2
                {
                    Version = CurrentVersion,
                    Values = values,
                    Legacy = _legacy,
                };

                var directory = Path.GetDirectoryName(_filePath)!;
                var temporaryPath = _filePath + ".tmp";
                Directory.CreateDirectory(directory);
                var bytes = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
                File.WriteAllBytes(temporaryPath, bytes);
                File.Move(temporaryPath, _filePath, overwrite: true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "设置写入失败：{Path}", _filePath);
            }
        }
    }

    private static IReadOnlyList<SettingSectionSnapshot> BuildSections(
        List<SettingSectionDefinition> sections,
        List<ISettingDefinition> definitions)
        => sections
            .OrderBy(section => section.Order)
            .Select(section => new SettingSectionSnapshot(
                section,
                definitions
                    .Where(definition => string.Equals(definition.SectionKey, section.Key, StringComparison.Ordinal))
                    .OrderBy(definition => definition.Order)
                    .ThenBy(definition => definition.Key, StringComparer.Ordinal)
                    .ToArray()))
            .ToArray();

    private static T Normalize<T>(SettingDefinition<T> definition, T value) where T : notnull
    {
        var result = definition.Normalize is null ? value : definition.Normalize(value);
        return Clamp(definition, result);
    }

    private static T Clamp<T>(SettingDefinition<T> definition, T value) where T : notnull
    {
        var type = typeof(T);
        if (!IsNumeric(type))
        {
            return value;
        }

        var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (definition.Minimum is { } minimum)
        {
            number = Math.Max(minimum, number);
        }

        if (definition.Maximum is { } maximum)
        {
            number = Math.Min(maximum, number);
        }

        return (T)Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
    }

    private static object ClampObject(ISettingDefinition definition, object value)
    {
        var type = definition.ValueType;
        if (!IsNumeric(type))
        {
            return value;
        }

        var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (definition.Minimum is { } minimum)
        {
            number = Math.Max(minimum, number);
        }

        if (definition.Maximum is { } maximum)
        {
            number = Math.Min(maximum, number);
        }

        return Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
    }

    private static bool IsNumeric(Type type)
        => type == typeof(int)
           || type == typeof(double)
           || type == typeof(float)
           || type == typeof(long)
           || type == typeof(short)
           || type == typeof(decimal);

    private static string DefaultBaseDirectory()
    {
        var path = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return string.IsNullOrEmpty(path) ? Directory.GetCurrentDirectory() : path;
    }

    /// <summary>版本 2 的落盘结构。</summary>
    private sealed class SettingsDocumentV2
    {
        public int Version { get; set; } = CurrentVersion;

        public Dictionary<string, JsonElement> Values { get; set; } = new(StringComparer.Ordinal);

        public List<JsonElement> Legacy { get; set; } = [];
    }
}
