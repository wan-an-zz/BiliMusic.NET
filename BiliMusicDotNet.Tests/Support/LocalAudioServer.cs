using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BiliMusicDotNet.Tests.Support;

/// <summary>
/// 回环 HTTP 音频服务：支持 HEAD 与 Range，供真实 BASS 回归测试读取 WAV。
/// </summary>
internal sealed class LocalAudioServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly Dictionary<string, byte[]> _files;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;

    private LocalAudioServer(IEnumerable<(string Path, byte[] Data)> files)
    {
        _files = files.ToDictionary(
            file => file.Path.TrimStart('/'),
            file => file.Data,
            StringComparer.Ordinal);
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        BaseUrl = $"http://127.0.0.1:{port}/";
        _loop = AcceptLoopAsync();
    }

    /// <summary>服务根地址，以斜杠结尾。</summary>
    public string BaseUrl { get; }

    /// <summary>按路径取完整地址。</summary>
    /// <param name="path">以斜杠开头的相对路径。</param>
    /// <returns>完整 URL。</returns>
    public string Url(string path) => BaseUrl + path.TrimStart('/');

    /// <summary>启动服务并注册要提供的文件。</summary>
    /// <param name="files">路径与文件内容。</param>
    /// <returns>已启动的服务。</returns>
    public static LocalAudioServer Start(params (string Path, byte[] Data)[] files)
        => new(files);

    /// <inheritdoc />
    public void Dispose()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(client), CancellationToken.None);
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var header = await ReadHeadersAsync(stream, _cts.Token).ConfigureAwait(false);
                if (header is null)
                {
                    return;
                }

                var lines = header.Split("\r\n", StringSplitOptions.None);
                var requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (requestLine.Length < 2)
                {
                    await WriteResponseAsync(stream, 400, "Bad Request", 0, null, null, _cts.Token)
                        .ConfigureAwait(false);
                    return;
                }

                var method = requestLine[0];
                var path = Uri.UnescapeDataString(requestLine[1].Split('?')[0]).TrimStart('/');
                if (!_files.TryGetValue(path, out var data))
                {
                    await WriteResponseAsync(stream, 404, "Not Found", 0, null, null, _cts.Token)
                        .ConfigureAwait(false);
                    return;
                }

                if (method.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteResponseAsync(stream, 200, "OK", data.Length, null, null, _cts.Token)
                        .ConfigureAwait(false);
                    return;
                }

                if (!method.Equals("GET", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteResponseAsync(stream, 405, "Method Not Allowed", 0, null, null, _cts.Token)
                        .ConfigureAwait(false);
                    return;
                }

                var rangeLine = lines.FirstOrDefault(line =>
                    line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase));
                if (rangeLine is not null && TryParseRange(rangeLine, data.Length, out var start, out var end))
                {
                    var slice = new byte[end - start + 1];
                    Array.Copy(data, start, slice, 0, slice.Length);
                    await WriteResponseAsync(
                            stream,
                            206,
                            "Partial Content",
                            slice.Length,
                            $"bytes {start}-{end}/{data.Length}",
                            slice,
                            _cts.Token)
                        .ConfigureAwait(false);
                    return;
                }

                await WriteResponseAsync(stream, 200, "OK", data.Length, null, data, _cts.Token)
                    .ConfigureAwait(false);
            }
            catch (Exception) when (!_cts.IsCancellationRequested)
            {
                // 客户端提前断开时直接结束本次请求；测试断言会暴露真正的失败。
            }
        }
    }

    private static async Task<string?> ReadHeadersAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        var count = 0;
        while (count < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(count, 1), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }

            count++;
            if (count >= 4
                && buffer[count - 4] == '\r'
                && buffer[count - 3] == '\n'
                && buffer[count - 2] == '\r'
                && buffer[count - 1] == '\n')
            {
                return Encoding.ASCII.GetString(buffer, 0, count);
            }
        }

        return null;
    }

    private static bool TryParseRange(string line, int length, out int start, out int end)
    {
        start = 0;
        end = 0;
        var value = line[(line.IndexOf(':') + 1)..].Trim();
        if (!value.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var parts = value[6..].Split('-', 2);
        if (parts.Length != 2 || !int.TryParse(parts[0], out start))
        {
            return false;
        }

        end = parts[1].Length == 0 || !int.TryParse(parts[1], out end)
            ? length - 1
            : Math.Min(end, length - 1);
        return start >= 0 && start <= end && start < length;
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        int status,
        string reason,
        long contentLength,
        string? contentRange,
        byte[]? body,
        CancellationToken ct)
    {
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 ").Append(status).Append(' ').Append(reason).Append("\r\n");
        builder.Append("Content-Length: ").Append(contentLength).Append("\r\n");
        builder.Append("Accept-Ranges: bytes\r\n");
        builder.Append("Content-Type: audio/wav\r\n");
        if (contentRange is not null)
        {
            builder.Append("Content-Range: ").Append(contentRange).Append("\r\n");
        }

        builder.Append("Connection: close\r\n\r\n");
        await stream.WriteAsync(Encoding.ASCII.GetBytes(builder.ToString()), ct).ConfigureAwait(false);
        if (body is not null)
        {
            await stream.WriteAsync(body, ct).ConfigureAwait(false);
        }

        await stream.FlushAsync(ct).ConfigureAwait(false);
    }
}
