using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace BeastCannon.UnityClient.Net
{
    /// <summary>
    /// Lightweight WebSocket client wrapping System.Net.WebSockets.ClientWebSocket.
    /// Guarantees main-thread event dispatch, clean cancellation/disposal, and reconnect token support.
    /// </summary>
    public sealed class WebSocketClient : MonoBehaviour
    {
        public event Action OnConnected;
        public event Action<string> OnDisconnected;
        public event Action<string> OnTextMessage;

        public bool IsConnected => _socket != null && _socket.State == WebSocketState.Open;

        private ClientWebSocket _socket;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);

        private string _lastUri;
        private string _reconnectToken;

        public async void Connect(string wsUri, string reconnectToken = null)
        {
            await DisconnectAsync();

            _lastUri = wsUri;
            _reconnectToken = reconnectToken;
            _cts = new CancellationTokenSource();
            _socket = new ClientWebSocket();

            try
            {
                await _socket.ConnectAsync(new Uri(wsUri), _cts.Token);
                Enqueue(() => OnConnected?.Invoke());

                if (!string.IsNullOrEmpty(_reconnectToken))
                {
                    string resumeJson = $"{{\"type\":\"reconnect\",\"token\":\"{_reconnectToken}\"}}";
                    await SendTextAsync(resumeJson);
                }

                _ = Task.Run(() => ReceiveLoopAsync(_socket, _cts.Token));
            }
            catch (Exception ex)
            {
                Enqueue(() => OnDisconnected?.Invoke(ex.Message));
            }
        }

        public async Task SendTextAsync(string json)
        {
            if (_socket == null || _socket.State != WebSocketState.Open || _cts == null) return;
            byte[] bytes = Encoding.UTF8.GetBytes(json);

            await _sendLock.WaitAsync();
            try
            {
                if (_socket != null && _socket.State == WebSocketState.Open)
                {
                    await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
                }
            }
            catch (Exception ex)
            {
                Enqueue(() => OnDisconnected?.Invoke(ex.Message));
            }
            finally
            {
                _sendLock.Release();
            }
        }

        public async void Disconnect() => await DisconnectAsync();

        public async Task DisconnectAsync()
        {
            try
            {
                _cts?.Cancel();
                if (_socket != null)
                {
                    if (_socket.State == WebSocketState.Open || _socket.State == WebSocketState.CloseReceived)
                    {
                        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client_exit", CancellationToken.None);
                    }
                    _socket.Dispose();
                }
            }
            catch
            {
                // Best-effort clean shutdown
            }
            finally
            {
                _socket = null;
                _cts?.Dispose();
                _cts = null;
            }
        }

        public void TryReconnect()
        {
            if (!string.IsNullOrEmpty(_lastUri))
            {
                Connect(_lastUri, _reconnectToken);
            }
        }

        private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken ct)
        {
            byte[] buffer = new byte[8192];
            using (var ms = new MemoryStream())
            {
                try
                {
                    while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
                    {
                        ms.SetLength(0);
                        WebSocketReceiveResult result;
                        do
                        {
                            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                Enqueue(() => OnDisconnected?.Invoke("server_closed"));
                                return;
                            }
                            ms.Write(buffer, 0, result.Count);
                        } while (!result.EndOfMessage);

                        if (result.MessageType == WebSocketMessageType.Text)
                        {
                            string msg = Encoding.UTF8.GetString(ms.ToArray());
                            Enqueue(() => OnTextMessage?.Invoke(msg));
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Expected on shutdown
                }
                catch (Exception ex)
                {
                    Enqueue(() => OnDisconnected?.Invoke(ex.Message));
                }
            }
        }

        private void Enqueue(Action action) => _mainThreadQueue.Enqueue(action);

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out var action))
            {
                action?.Invoke();
            }
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _socket?.Dispose();
            _cts?.Dispose();
            _sendLock.Dispose();
        }
    }
}
