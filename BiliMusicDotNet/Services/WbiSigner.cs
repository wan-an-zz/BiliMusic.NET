using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BiliMusicDotNet.Abstracts;

namespace BiliMusicDotNet.Services;

/// <summary>
/// <see cref="IWbiSigner"/> 的默认实现：按 B 站 WBI 规则把参数重排、编码并附加 <c>w_rid</c>。
/// </summary>
public sealed class WbiSigner : IWbiSigner
{
    private static readonly int[] MixinKeyEncTab =
    [
        46, 47, 18, 2, 53, 8, 23, 32, 15, 50, 10, 31, 58, 3, 45, 35,
        27, 43, 5, 49, 33, 9, 42, 19, 29, 28, 14, 39, 12, 38, 41, 13,
        37, 48, 7, 16, 24, 55, 40, 61, 26, 17, 0, 1, 60, 51, 30, 4,
        22, 25, 54, 21, 56, 59, 6, 63, 57, 62, 11, 36, 20, 34, 44, 52,
    ];

    /// <inheritdoc />
    public string BuildSignedQuery(
        IReadOnlyDictionary<string, string?> parameters,
        string imgKey,
        string subKey,
        long timestampSeconds)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentException.ThrowIfNullOrWhiteSpace(imgKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);

        var mixinKey = BuildMixinKey(imgKey, subKey);

        var query = new Dictionary<string, string?>(parameters)
        {
            ["wts"] = timestampSeconds.ToString(CultureInfo.InvariantCulture),
        };

        var builder = new StringBuilder();
        foreach (var key in query.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (builder.Length > 0)
            {
                builder.Append('&');
            }

            builder.Append(Uri.EscapeDataString(key));
            builder.Append('=');
            builder.Append(EscapeValue(query[key]));
        }

        var raw = builder.ToString();
        return raw + "&w_rid=" + Md5(raw + mixinKey);
    }

    private static string BuildMixinKey(string imgKey, string subKey)
    {
        var raw = imgKey + subKey;
        var chars = new char[32];
        for (var i = 0; i < 32; i++)
        {
            chars[i] = raw[MixinKeyEncTab[i]];
        }

        return new string(chars);
    }

    private static string EscapeValue(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var filtered = value
            .Where(c => c is not '!' and not '\'' and not '(' and not ')' and not '*')
            .ToArray();
        return Uri.EscapeDataString(new string(filtered));
    }

    private static string Md5(string input)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
