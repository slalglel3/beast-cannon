using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace BeastCannon.Server;

/// <summary>
/// Represents an active RFC 6455 WebSocket client session backed by a pooled TcpClient stream.
/// Sends are serialized per connection to satisfy System.Net.WebSockets concurrency requirements.
/// </summary>
public sealed class ClientConnection : IAsyncDisposable
{
    private readonly TcpClient _tcp;
    private readonly Stream _stream;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private int _disposed;

    public string ConnectionId { get; } = Guid.NewGuid().ToString("N")[..12];
    public WebSocket Socket { get; }
    public string RemoteEndpoint { get; }
    public string? RoomId { get; set; }
    public string? PlayerId { get; set; }
    public string? ReconnectToken { get; set; }
    public DateTime ConnectedUtc { get; } = DateTime.UtcNow;

    public bool IsOpen => _disposed == 0 && Socket.State == WebSocketState.Open;

    public ClientConnection(TcpClient tcp, Stream stream, WebSocket socket, string remoteEndpoint)
    {
        _tcp = tcp;
        _stream = stream;
        Socket = socket;
        RemoteEndpoint = remoteEndpoint;
    }

    public async Task SendTextAsync(byte[] utf8Json, CancellationToken ct = default)
    {
        if (!IsOpen) return;
        await _sendLock.WaitAsync(ct);
        try
        {
            if (!IsOpen) return;
            await Socket.SendAsync(utf8Json, WebSocketMessageType.Text, endOfMessage: true, ct);
        }
        catch
        {
            // Caller handles disconnect cleanup via receive loop termination.
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task CloseSafeAsync(WebSocketCloseStatus status = WebSocketCloseStatus.NormalClosure, string? reason = null)
    {
        if (_disposed != 0) return;
        try
        {
            if (Socket.State == WebSocketState.Open || Socket.State == WebSocketState.CloseReceived)
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                await Socket.CloseAsync(status, reason ?? "Closing", cts.Token);
            }
        }
        catch
        {
            // Best-effort close handshake.
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return ValueTask.CompletedTask;

        try { Socket.Dispose(); } catch { }
        try { _stream.Dispose(); } catch { }
        try { _tcp.Dispose(); } catch { }
        _sendLock.Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Ultra-lightweight TcpListener-based HTTP + RFC 6455 WebSocket host.
/// Avoids HttpListener URL ACL / platform quirks and ASP.NET Core overhead.
/// Endpoints:
///   GET /health  -> 200 JSON health status
///   GET /rooms   -> 200 JSON room summary list
///   GET /ws      -> RFC 6455 WebSocket upgrade
/// </summary>
public sealed class WebSocketHost : IAsyncDisposable
{
    private const string WebSocketGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
    private const int MaxHttpHeaderBytes = 16 * 1024;
    private const int MaxWsMessageBytes = 512 * 1024;

    private readonly ServerConfig _config;
    private readonly Func<string> _healthJsonProvider;
    private readonly Func<string> _roomsJsonProvider;
    private readonly Func<ClientConnection, CancellationToken, Task> _onWebSocketConnected;
    private readonly Func<ClientConnection, string, CancellationToken, Task> _onMessage;
    private readonly Func<ClientConnection, Task> _onDisconnected;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private readonly List<Task> _activeClientTasks = new();
    private readonly object _tasksLock = new();

    public int BoundPort { get; private set; }

    public WebSocketHost(
        ServerConfig config,
        Func<string> healthJsonProvider,
        Func<string> roomsJsonProvider,
        Func<ClientConnection, CancellationToken, Task> onWebSocketConnected,
        Func<ClientConnection, string, CancellationToken, Task> onMessage,
        Func<ClientConnection, Task> onDisconnected)
    {
        _config = config;
        _healthJsonProvider = healthJsonProvider;
        _roomsJsonProvider = roomsJsonProvider;
        _onWebSocketConnected = onWebSocketConnected;
        _onMessage = onMessage;
        _onDisconnected = onDisconnected;
    }

    public void Start()
    {
        var ip = IPAddress.TryParse(_config.BindAddress, out var parsed) ? parsed : IPAddress.Any;
        _listener = new TcpListener(ip, _config.Port);
        _listener.Start(backlog: 64);
        BoundPort = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _cts = new CancellationTokenSource();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_listener, _cts.Token));
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await listener.AcceptTcpClientAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                continue;
            }

            tcp.NoDelay = true;
            var clientTask = Task.Run(() => HandleTcpClientAsync(tcp, ct));
            lock (_tasksLock)
            {
                _activeClientTasks.RemoveAll(t => t.IsCompleted);
                _activeClientTasks.Add(clientTask);
            }
        }
    }

    private async Task HandleTcpClientAsync(TcpClient tcp, CancellationToken ct)
    {
        string remote = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";
        NetworkStream? stream = null;
        try
        {
            stream = tcp.GetStream();
            var request = await ReadHttpRequestAsync(stream, ct);
            if (request == null)
            {
                tcp.Dispose();
                return;
            }

            string path = request.Path.Split('?', 2)[0];

            // WebSocket upgrade check
            if (string.Equals(path, "/ws", StringComparison.OrdinalIgnoreCase) &&
                request.Headers.TryGetValue("upgrade", out var upgrade) &&
                string.Equals(upgrade, "websocket", StringComparison.OrdinalIgnoreCase) &&
                request.Headers.TryGetValue("sec-websocket-key", out var wsKey))
            {
                await HandleWebSocketSessionAsync(tcp, stream, remote, wsKey, ct);
                return;
            }

            if (string.Equals(request.Method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                await WriteHttpResponseAsync(stream, 204, "No Content", "text/plain", ReadOnlyMemory<byte>.Empty, ct);
                tcp.Dispose();
                return;
            }

            if (string.Equals(path, "/health", StringComparison.OrdinalIgnoreCase))
            {
                byte[] body = Encoding.UTF8.GetBytes(_healthJsonProvider());
                await WriteHttpResponseAsync(stream, 200, "OK", "application/json; charset=utf-8", body, ct);
                tcp.Dispose();
                return;
            }

            if (string.Equals(path, "/rooms", StringComparison.OrdinalIgnoreCase))
            {
                byte[] body = Encoding.UTF8.GetBytes(_roomsJsonProvider());
                await WriteHttpResponseAsync(stream, 200, "OK", "application/json; charset=utf-8", body, ct);
                tcp.Dispose();
                return;
            }

            if (path == "/" || string.Equals(path, "/status", StringComparison.OrdinalIgnoreCase))
            {
                byte[] body = Encoding.UTF8.GetBytes(_healthJsonProvider());
                await WriteHttpResponseAsync(stream, 200, "OK", "application/json; charset=utf-8", body, ct);
                tcp.Dispose();
                return;
            }

            byte[] notFound = Encoding.UTF8.GetBytes("{\"error\":\"not_found\"}");
            await WriteHttpResponseAsync(stream, 404, "Not Found", "application/json; charset=utf-8", notFound, ct);
            tcp.Dispose();
        }
        catch
        {
            try { stream?.Dispose(); } catch { }
            try { tcp.Dispose(); } catch { }
        }
    }

    private async Task HandleWebSocketSessionAsync(TcpClient tcp, NetworkStream stream, string remote, string wsKey, CancellationToken ct)
    {
        string acceptKey = ComputeWebSocketAcceptKey(wsKey.Trim());
        string response =
            "HTTP/1.1 101 Switching Protocols\r\n" +
            "Upgrade: websocket\r\n" +
            "Connection: Upgrade\r\n" +
            $"Sec-WebSocket-Accept: {acceptKey}\r\n" +
            "\r\n";

        byte[] headerBytes = Encoding.ASCII.GetBytes(response);
        await stream.WriteAsync(headerBytes, ct);
        await stream.FlushAsync(ct);

        using var ws = WebSocket.CreateFromStream(
            stream,
            isServer: true,
            subProtocol: null,
            keepAliveInterval: TimeSpan.FromSeconds(20));

        await using var conn = new ClientConnection(tcp, stream, ws, remote);
        try
        {
            await _onWebSocketConnected(conn, ct);

            byte[] buffer = new byte[8192];
            using var messageStream = new MemoryStream();

            while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                messageStream.SetLength(0);
                WebSocketReceiveResult result;
                do
                {
                    result = await ws.ReceiveAsync(buffer, ct);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await conn.CloseSafeAsync(WebSocketCloseStatus.NormalClosure, "Bye");
                        return;
                    }

                    if (messageStream.Length + result.Count > MaxWsMessageBytes)
                    {
                        await conn.CloseSafeAsync(WebSocketCloseStatus.MessageTooBig, "Payload too large");
                        return;
                    }

                    messageStream.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text && messageStream.Length > 0)
                {
                    string json = Encoding.UTF8.GetString(messageStream.GetBuffer(), 0, (int)messageStream.Length);
                    await _onMessage(conn, json, ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
            await conn.CloseSafeAsync(WebSocketCloseStatus.EndpointUnavailable, "Server shutting down");
        }
        catch (WebSocketException)
        {
            // Abrupt client disconnect.
        }
        catch (IOException)
        {
            // Socket dropped.
        }
        finally
        {
            await _onDisconnected(conn);
        }
    }

    private static string ComputeWebSocketAcceptKey(string secWebSocketKey)
    {
        byte[] raw = Encoding.ASCII.GetBytes(secWebSocketKey + WebSocketGuid);
        byte[] hash = SHA1.HashData(raw);
        return Convert.ToBase64String(hash);
    }

    private sealed record HttpRequestHeader(string Method, string Path, Dictionary<string, string> Headers);

    private static async Task<HttpRequestHeader?> ReadHttpRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        using var headerTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        headerTimeout.CancelAfter(TimeSpan.FromSeconds(5));

        var buf = new byte[MaxHttpHeaderBytes];
        int total = 0;
        int headerEnd = -1;

        while (total < buf.Length)
        {
            int read = await stream.ReadAsync(buf.AsMemory(total, buf.Length - total), headerTimeout.Token);
            if (read <= 0)
                return null;
            total += read;

            headerEnd = IndexOfHeaderTerminator(buf, total);
            if (headerEnd >= 0)
                break;
        }

        if (headerEnd < 0)
            return null;

        string headerText = Encoding.ASCII.GetString(buf, 0, headerEnd);
        string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return null;

        string[] requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (requestLine.Length < 2)
            return null;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon <= 0) continue;
            string key = lines[i][..colon].Trim();
            string value = lines[i][(colon + 1)..].Trim();
            headers[key] = value;
        }

        return new HttpRequestHeader(requestLine[0], requestLine[1], headers);
    }

    private static int IndexOfHeaderTerminator(byte[] buf, int length)
    {
        for (int i = 0; i <= length - 4; i++)
        {
            if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                return i;
        }
        return -1;
    }

    private static async Task WriteHttpResponseAsync(
        NetworkStream stream,
        int statusCode,
        string reason,
        string contentType,
        ReadOnlyMemory<byte> body,
        CancellationToken ct)
    {
        string header =
            $"HTTP/1.1 {statusCode} {reason}\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {body.Length}\r\n" +
            "Access-Control-Allow-Origin: *\r\n" +
            "Access-Control-Allow-Methods: GET, OPTIONS\r\n" +
            "Access-Control-Allow-Headers: Content-Type\r\n" +
            "Connection: close\r\n" +
            "\r\n";

        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        await stream.WriteAsync(headerBytes, ct);
        if (!body.IsEmpty)
            await stream.WriteAsync(body, ct);
        await stream.FlushAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            try { _listener?.Stop(); } catch { }

            if (_acceptLoop != null)
            {
                try { await _acceptLoop; } catch { }
            }

            Task[] pending;
            lock (_tasksLock)
            {
                pending = _activeClientTasks.ToArray();
            }

            if (pending.Length > 0)
            {
                try
                {
                    await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(3));
                }
                catch { }
            }

            _cts.Dispose();
            _cts = null;
            _listener = null;
        }
    }
}
