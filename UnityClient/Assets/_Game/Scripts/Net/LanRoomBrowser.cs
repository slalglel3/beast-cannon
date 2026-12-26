using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.Net
{
    /// <summary>
    /// Discovers BeastCannon.Server instances on LAN/Wi-Fi via UDP broadcast (port 47777),
    /// parses QR join URIs (beastcannon://join?host=...&port=...&room=...), and replays reconnect logs.
    /// </summary>
    public sealed class LanRoomBrowser : MonoBehaviour
    {
        [SerializeField] private int udpListenPort = 47777;
        [SerializeField] private float staleRoomTimeoutSec = 8f;

        public event Action<IReadOnlyList<RoomSummaryDto>> OnRoomsUpdated;

        private UdpClient _udp;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<RoomSummaryDto> _incoming = new ConcurrentQueue<RoomSummaryDto>();
        private readonly Dictionary<string, (RoomSummaryDto dto, float seenAt)> _rooms = new Dictionary<string, (RoomSummaryDto, float)>();
        private float _lastCleanupTime;

        public void StartListening()
        {
            StopListening();
            try
            {
                _cts = new CancellationTokenSource();
                _udp = new UdpClient(udpListenPort);
                _udp.EnableBroadcast = true;
                _ = Task.Run(() => ListenLoopAsync(_udp, _cts.Token));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanRoomBrowser] UDP bind skipped on port {udpListenPort}: {ex.Message}");
            }
        }

        public void StopListening()
        {
            try
            {
                _cts?.Cancel();
                _udp?.Close();
                _udp?.Dispose();
            }
            catch
            {
                // Ignore socket teardown noise
            }
            finally
            {
                _udp = null;
                _cts?.Dispose();
                _cts = null;
            }
        }

        /// <summary>
        /// Parses a QR URI such as: beastcannon://join?host=192.168.0.12&port=8090&room=ALPHA
        /// </summary>
        public static bool TryParseJoinUri(string uriText, out string wsUri, out string roomId)
        {
            wsUri = null;
            roomId = null;
            if (string.IsNullOrWhiteSpace(uriText)) return false;

            if (uriText.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) ||
                uriText.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
            {
                wsUri = uriText.Trim();
                roomId = "default";
                return true;
            }

            if (!Uri.TryCreate(uriText.Trim(), UriKind.Absolute, out var uri)) return false;
            string host = null;
            string port = "8090";
            string query = uri.Query.TrimStart('?');
            foreach (string pair in query.Split('&'))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                string k = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                string v = Uri.UnescapeDataString(kv[1]);
                if (k == "host" || k == "ip") host = v;
                else if (k == "port") port = v;
                else if (k == "room" || k == "id") roomId = v;
            }
            if (string.IsNullOrEmpty(host)) host = uri.Host;
            if (string.IsNullOrEmpty(host)) return false;
            wsUri = $"ws://{host}:{port}/ws";
            return true;
        }

        /// <summary>
        /// Deterministic reconnect helper: resets terrain renderer with seed hook and replays explosion log.
        /// </summary>
        public static void ReplayExplosions(Gameplay.TerrainChunkRenderer terrain, IReadOnlyList<ExplosionLogDto> log)
        {
            if (terrain == null || log == null) return;
            for (int i = 0; i < log.Count; i++)
            {
                terrain.ApplyExplosion(log[i]);
            }
        }

        private async Task ListenLoopAsync(UdpClient client, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    UdpReceiveResult packet = await client.ReceiveAsync();
                    string json = Encoding.UTF8.GetString(packet.Buffer);
                    var dto = JsonUtility.FromJson<RoomSummaryDto>(json);
                    if (dto != null && !string.IsNullOrEmpty(dto.roomId))
                    {
                        if (string.IsNullOrEmpty(dto.hostIp))
                        {
                            dto.hostIp = packet.RemoteEndPoint.Address.ToString();
                        }
                        _incoming.Enqueue(dto);
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch
                {
                    if (ct.IsCancellationRequested) return;
                }
            }
        }

        private void Update()
        {
            bool dirty = false;
            while (_incoming.TryDequeue(out var dto))
            {
                _rooms[dto.roomId] = (dto, Time.unscaledTime);
                dirty = true;
            }

            if (Time.unscaledTime - _lastCleanupTime > 1.5f)
            {
                _lastCleanupTime = Time.unscaledTime;
                var expired = new List<string>();
                foreach (var kvp in _rooms)
                {
                    if (Time.unscaledTime - kvp.Value.seenAt > staleRoomTimeoutSec)
                        expired.Add(kvp.Key);
                }
                for (int i = 0; i < expired.Count; i++)
                {
                    _rooms.Remove(expired[i]);
                    dirty = true;
                }
            }

            if (dirty)
            {
                var snapshot = new List<RoomSummaryDto>(_rooms.Count);
                foreach (var kvp in _rooms) snapshot.Add(kvp.Value.dto);
                OnRoomsUpdated?.Invoke(snapshot);
            }
        }

        private void OnDestroy() => StopListening();
    }
}
