using System;
using System.IO;
using System.Text;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>生成测试用的短 PCM WAV。</summary>
internal static class ShortAudio
{
    /// <summary>生成单声道 16 位 PCM WAV。</summary>
    /// <param name="duration">时长。</param>
    /// <param name="sampleRate">采样率。</param>
    /// <returns>完整 WAV 字节。</returns>
    public static byte[] Wav(TimeSpan duration, int sampleRate = 8000)
    {
        var samples = (int)(sampleRate * duration.TotalSeconds);
        var dataLength = samples * 2;
        using var stream = new MemoryStream(44 + dataLength);
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataLength);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataLength);
        for (var i = 0; i < samples; i++)
        {
            writer.Write((short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * 8000));
        }

        writer.Flush();
        return stream.ToArray();
    }
}
