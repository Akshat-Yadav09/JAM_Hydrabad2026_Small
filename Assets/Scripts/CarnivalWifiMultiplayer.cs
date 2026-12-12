using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Local Wi-Fi (LAN) Shared-Map Multiplayer Manager for Carnival.
/// Features Room Codes, LAN auto-discovery (UDP 47777), shared deterministic map seed,
/// 20Hz real-time player position/rotation/level sync, and live score/timer sync (UDP 47778).
/// </summary>
public class CarnivalWifiMultiplayer : MonoBehaviour
{
    public static CarnivalWifiMultiplayer Instance { get; private set; }

    public const int DiscoveryPort = 47777;
    public const int GamePort = 47778;

    public enum NetRole { Offline, Host, Client }

    public class PlayerEntry
    {
        public string Id;
        public string Name;
        public int Score;
        public int Combo;
        public int Smashed;
        public Vector3 Position;
        public float RotationY;
        public int CarLevel = 1;
        public bool HasPosition;
        public float LastSeenTime;
        public IPEndPoint EndPoint;
    }

    public class DiscoveredRoom
    {
        public string RoomCode;
        public string HostName;
        public string HostIp;
        public int PlayerCount;
        public int MatchDuration;
        public bool MatchRunning;
        public float LastSeenTime;
    }

    public NetRole Role { get; private set; } = NetRole.Offline;
    public bool IsConnected => Role != NetRole.Offline;
    public bool IsHost => Role == NetRole.Host;
    public bool IsMatchRunning { get; private set; }
    public bool IsMatchFinished { get; private set; }

    public string LocalPlayerId { get; private set; }
    public string LocalPlayerName { get; set; } = "Player";
    public string LocalIpAddress { get; private set; } = "127.0.0.1";
    public string CurrentRoomCode { get; private set; } = "";
    public string ConnectedHostIp { get; private set; } = "";
    public string StatusMessage { get; private set; } = "Ready for Local Wi-Fi";

    public int SharedMapSeed { get; private set; } = 2026;
    public int SelectedMatchDuration { get; set; } = 120;
    public float MatchTimeRemaining { get; private set; }

    public List<PlayerEntry> Leaderboard { get; private set; } = new List<PlayerEntry>();
    public List<DiscoveredRoom> DiscoveredRooms { get; private set; } = new List<DiscoveredRoom>();
    public Dictionary<string, PlayerEntry> RemotePlayers { get; private set; } = new Dictionary<string, PlayerEntry>();

    private readonly Dictionary<string, PlayerEntry> _hostPlayers = new Dictionary<string, PlayerEntry>();
    private readonly Dictionary<string, DiscoveredRoom> _roomMap = new Dictionary<string, DiscoveredRoom>();
    private readonly ConcurrentQueue<(string msg, IPEndPoint sender)> _incomingGame = new ConcurrentQueue<(string, IPEndPoint)>();
    private readonly ConcurrentQueue<(string msg, IPEndPoint sender)> _incomingDiscovery = new ConcurrentQueue<(string, IPEndPoint)>();

    private UdpClient _discoveryUdp;
    private UdpClient _gameUdp;
    private Thread _discoveryThread;
    private Thread _gameThread;
    private volatile bool _running;

    private IPEndPoint _hostEndPoint;
    private float _nextBroadcastTime;
    private float _nextStateSyncTime;
    private float _nextPosSyncTime;
    private float _nextClientScorePingTime;

    private string _pendingJoinRoomCode = "";
    private float _pendingJoinTimeout;
    private float _nextFindRetryTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInit()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("CarnivalWifiMultiplayer");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CarnivalWifiMultiplayer>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        LocalPlayerId = Guid.NewGuid().ToString("N").Substring(0, 8);
        LocalPlayerName = PlayerPrefs.GetString("Carnival_PlayerName", "Racer_" + LocalPlayerId.Substring(0, 4).ToUpper());
        LocalIpAddress = DetectLocalWifiIp();

        StartDiscoveryListener();
    }

    private bool _scoreSubscribed;

    private void Start()
    {
        EnsureScoreSubscription();
    }

    private void EnsureScoreSubscription()
    {
        if (!_scoreSubscribed && CarnivalScoreManager.Instance != null)
        {
            CarnivalScoreManager.Instance.OnScoreChanged += HandleLocalScoreChanged;
            _scoreSubscribed = true;
        }
    }

    private void OnDestroy()
    {
        if (CarnivalScoreManager.Instance != null)
        {
            CarnivalScoreManager.Instance.OnScoreChanged -= HandleLocalScoreChanged;
        }
        ShutdownAllSockets();
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit()
    {
        ShutdownAllSockets();
    }

    private void HandleLocalScoreChanged(int totalScore, int delta, int combo, string label)
    {
        int smashed = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.ObjectsSmashed : 0;
        if (Role == NetRole.Host)
        {
            UpdateHostPlayerScore(LocalPlayerId, LocalPlayerName, totalScore, combo, smashed, null, forceReset: totalScore == 0);
            BroadcastLeaderboardToClients();
        }
        else if (Role == NetRole.Client)
        {
            // Optimistically update local player's row in Leaderboard immediately so UI never lags
            SyncLocalEntryInClientLeaderboard(totalScore, combo, smashed);
            SendScoreToHost();
        }
    }

    private void SyncLocalEntryInClientLeaderboard(int score, int combo, int smashed)
    {
        var me = Leaderboard.FirstOrDefault(p => p.Id == LocalPlayerId);
        if (me != null)
        {
            me.Score = score;
            me.Combo = combo;
            me.Smashed = smashed;
            Leaderboard = Leaderboard.OrderByDescending(p => p.Score).ToList();
        }
    }

    // =========================================================================
    // PUBLIC LOBBY ACTIONS
    // =========================================================================

    public void SavePlayerName(string newName)
    {
        string clean = Sanitize(newName);
        if (string.IsNullOrEmpty(clean)) clean = "Racer";
        if (clean.Length > 14) clean = clean.Substring(0, 14);
        LocalPlayerName = clean;
        PlayerPrefs.SetString("Carnival_PlayerName", LocalPlayerName);

        if (Role == NetRole.Host && _hostPlayers.ContainsKey(LocalPlayerId))
        {
            _hostPlayers[LocalPlayerId].Name = LocalPlayerName;
            RebuildHostLeaderboard();
        }
    }

    public void HostWifiRoom()
    {
        LeaveRoom();
        LocalIpAddress = DetectLocalWifiIp();
        if (!OpenGameSocket(GamePort))
        {
            StatusMessage = "Port 47778 busy — close other host first.";
            return;
        }

        Role = NetRole.Host;
        CurrentRoomCode = UnityEngine.Random.Range(1000, 9999).ToString();
        SharedMapSeed = UnityEngine.Random.Range(10000, 99999);
        ConnectedHostIp = LocalIpAddress;
        IsMatchRunning = false;
        IsMatchFinished = false;
        MatchTimeRemaining = SelectedMatchDuration;

        _hostPlayers.Clear();
        RemotePlayers.Clear();
        int score = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.CurrentScore : 0;
        int smashed = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.ObjectsSmashed : 0;
        UpdateHostPlayerScore(LocalPlayerId, LocalPlayerName, score, 1, smashed, null);

        SendDiscoveryBeacon();
        StatusMessage = $"Hosting Room #{CurrentRoomCode}";
    }

    public void JoinByRoomCode(string roomCode)
    {
        string code = Sanitize(roomCode).ToUpperInvariant();
        if (string.IsNullOrEmpty(code))
        {
            StatusMessage = "Enter a Room Code first!";
            return;
        }

        var match = DiscoveredRooms.FirstOrDefault(r => string.Equals(r.RoomCode, code, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            _pendingJoinRoomCode = "";
            JoinWifiRoom(match.HostIp, match.RoomCode);
            return;
        }

        _pendingJoinRoomCode = code;
        _pendingJoinTimeout = Time.unscaledTime + 5.0f;
        _nextFindRetryTime = 0f;
        StatusMessage = $"Searching Wi-Fi for Room #{code}...";
    }

    public void JoinWifiRoom(string hostIp, string roomCode = "")
    {
        hostIp = (hostIp ?? "").Trim();
        if (!IPAddress.TryParse(hostIp, out IPAddress parsed))
        {
            StatusMessage = "Invalid IP address!";
            return;
        }

        LeaveRoom();
        if (!OpenGameSocket(0))
        {
            StatusMessage = "Failed to open UDP socket.";
            return;
        }

        Role = NetRole.Client;
        CurrentRoomCode = string.IsNullOrEmpty(roomCode) ? "LAN" : roomCode;
        ConnectedHostIp = hostIp;
        _hostEndPoint = new IPEndPoint(parsed, GamePort);
        IsMatchRunning = false;
        IsMatchFinished = false;
        Leaderboard.Clear();
        RemotePlayers.Clear();

        SendRawGame($"JOIN|{LocalPlayerId}|{Sanitize(LocalPlayerName)}", _hostEndPoint);
        StatusMessage = $"Joined Room #{CurrentRoomCode}";
    }

    public void StartWifiMatch()
    {
        if (Role != NetRole.Host) return;

        SharedMapSeed = UnityEngine.Random.Range(10000, 99999);
        IsMatchRunning = true;
        IsMatchFinished = false;
        MatchTimeRemaining = SelectedMatchDuration;

        if (CarnivalScoreManager.Instance != null)
            CarnivalScoreManager.Instance.ResetScore();

        foreach (var p in _hostPlayers.Values)
        {
            p.Score = 0;
            p.Combo = 1;
            p.Smashed = 0;
        }
        RebuildHostLeaderboard();

        string startMsg = $"START|{SelectedMatchDuration}|{SharedMapSeed}";
        foreach (var p in _hostPlayers.Values)
        {
            if (p.EndPoint != null) SendRawGame(startMsg, p.EndPoint);
        }

        BroadcastLeaderboardToClients();
        StatusMessage = $"Room #{CurrentRoomCode} — Match Live!";

        // Reload gameplay so everyone starts together on the exact same SharedMapSeed!
        SceneManager.LoadScene(1);
    }

    public void LeaveRoom()
    {
        _pendingJoinRoomCode = "";
        if (Role == NetRole.Client && _hostEndPoint != null)
        {
            SendRawGame($"LEAVE|{LocalPlayerId}", _hostEndPoint);
        }

        CloseGameSocket();
        Role = NetRole.Offline;
        IsMatchRunning = false;
        IsMatchFinished = false;
        CurrentRoomCode = "";
        ConnectedHostIp = "";
        _hostEndPoint = null;
        _hostPlayers.Clear();
        Leaderboard.Clear();
        RemotePlayers.Clear();
        StatusMessage = "Ready for Local Wi-Fi";
    }

    // =========================================================================
    // UPDATE LOOP (MAIN THREAD)
    // =========================================================================

    private void Update()
    {
        EnsureScoreSubscription();
        float now = Time.unscaledTime;

        // 1. Drain Discovery packets
        while (_incomingDiscovery.TryDequeue(out var item))
        {
            ProcessDiscoveryMessage(item.msg, item.sender, now);
        }

        if (!string.IsNullOrEmpty(_pendingJoinRoomCode) && Role == NetRole.Offline)
        {
            if (now >= _pendingJoinTimeout)
            {
                StatusMessage = $"Room #{_pendingJoinRoomCode} not found on Wi-Fi.";
                _pendingJoinRoomCode = "";
            }
            else if (now >= _nextFindRetryTime)
            {
                _nextFindRetryTime = now + 0.6f;
                SendFindRoomQuery(_pendingJoinRoomCode);
            }
        }

        var staleRooms = _roomMap.Where(kv => now - kv.Value.LastSeenTime > 4.0f).Select(kv => kv.Key).ToList();
        if (staleRooms.Count > 0)
        {
            foreach (var k in staleRooms) _roomMap.Remove(k);
            DiscoveredRooms = _roomMap.Values.OrderBy(r => r.RoomCode).ToList();
        }

        // 2. Drain Game packets
        while (_incomingGame.TryDequeue(out var item))
        {
            ProcessGameMessage(item.msg, item.sender, now);
        }

        // 3. 20Hz Local Player Position Sync
        if (IsConnected && now >= _nextPosSyncTime)
        {
            _nextPosSyncTime = now + 0.05f;
            SyncLocalPosition();
        }

        // 4. Host periodic tasks
        if (Role == NetRole.Host)
        {
            if (IsMatchRunning)
            {
                MatchTimeRemaining -= Time.deltaTime;
                if (MatchTimeRemaining <= 0f)
                {
                    MatchTimeRemaining = 0f;
                    IsMatchRunning = false;
                    IsMatchFinished = true;
                    StatusMessage = $"Room #{CurrentRoomCode} — Finished!";
                    BroadcastLeaderboardToClients();
                }
            }

            if (now >= _nextBroadcastTime)
            {
                _nextBroadcastTime = now + 1.0f;
                SendDiscoveryBeacon();
            }

            if (now >= _nextStateSyncTime)
            {
                _nextStateSyncTime = now + 0.25f;
                PruneTimedOutClients(now);
                BroadcastLeaderboardToClients();
            }
        }
        // 5. Client periodic tasks
        else if (Role == NetRole.Client)
        {
            if (IsMatchRunning && MatchTimeRemaining > 0f)
            {
                MatchTimeRemaining = Mathf.Max(0f, MatchTimeRemaining - Time.deltaTime);
            }

            if (now >= _nextClientScorePingTime)
            {
                _nextClientScorePingTime = now + 0.15f;
                SendScoreToHost();
            }
        }
    }

    private void SyncLocalPosition()
    {
        if (CarnivalGameManager.Instance == null) return;
        var vehicle = CarnivalGameManager.Instance.GetActiveVehicle();
        if (vehicle == null) return;

        Vector3 pos = vehicle.transform.position;
        float rotY = vehicle.transform.eulerAngles.y;
        int lvl = CarnivalGameManager.Instance.CurrentPlayerLevel;

        if (Role == NetRole.Host)
        {
            if (_hostPlayers.TryGetValue(LocalPlayerId, out var me))
            {
                me.Position = pos;
                me.RotationY = rotY;
                me.CarLevel = lvl;
                me.HasPosition = true;
            }
            BroadcastPositionsToClients();
        }
        else if (Role == NetRole.Client && _hostEndPoint != null)
        {
            string msg = string.Format(CultureInfo.InvariantCulture,
                "POS|{0}|{1:F2}|{2:F2}|{3:F2}|{4:F1}|{5}",
                LocalPlayerId, pos.x, pos.y, pos.z, rotY, lvl);
            SendRawGame(msg, _hostEndPoint);
        }
    }

    // =========================================================================
    // PACKET PROCESSING
    // =========================================================================

    private void ProcessDiscoveryMessage(string msg, IPEndPoint sender, float now)
    {
        string[] parts = msg.Split('|');
        if (parts.Length == 0) return;

        if (parts[0] == "FIND_ROOM" && parts.Length >= 2 && Role == NetRole.Host)
        {
            if (string.Equals(parts[1], CurrentRoomCode, StringComparison.OrdinalIgnoreCase))
            {
                SendDiscoveryBeacon();
            }
            return;
        }

        if (parts[0] != "CARNIVAL_ROOM" || parts.Length < 7) return;

        string roomCode = parts[1];
        string hostName = parts[2];
        string ip = parts[3];
        if (Role == NetRole.Host && ip == LocalIpAddress && roomCode == CurrentRoomCode) return;

        int.TryParse(parts[4], out int count);
        int.TryParse(parts[5], out int dur);
        bool running = parts[6] == "1";

        _roomMap[roomCode + "@" + ip] = new DiscoveredRoom
        {
            RoomCode = roomCode,
            HostName = hostName,
            HostIp = ip,
            PlayerCount = Mathf.Max(1, count),
            MatchDuration = dur > 0 ? dur : 120,
            MatchRunning = running,
            LastSeenTime = now
        };
        DiscoveredRooms = _roomMap.Values.OrderBy(r => r.RoomCode).ToList();

        if (!string.IsNullOrEmpty(_pendingJoinRoomCode) &&
            Role == NetRole.Offline &&
            string.Equals(roomCode, _pendingJoinRoomCode, StringComparison.OrdinalIgnoreCase))
        {
            _pendingJoinRoomCode = "";
            JoinWifiRoom(ip, roomCode);
        }
    }

    private void ProcessGameMessage(string msg, IPEndPoint sender, float now)
    {
        string[] parts = msg.Split('|');
        if (parts.Length == 0) return;

        if (Role == NetRole.Host)
        {
            if (parts[0] == "JOIN" && parts.Length >= 3)
            {
                UpdateHostPlayerScore(parts[1], parts[2], 0, 1, 0, sender);
                BroadcastLeaderboardToClients();
            }
            else if (parts[0] == "SCORE" && parts.Length >= 6)
            {
                int.TryParse(parts[3], out int score);
                int.TryParse(parts[4], out int combo);
                int.TryParse(parts[5], out int smashed);
                bool changed = UpdateHostPlayerScore(parts[1], parts[2], score, combo, smashed, sender);
                if (changed) BroadcastLeaderboardToClients();
            }
            else if (parts[0] == "POS" && parts.Length >= 7)
            {
                string pid = parts[1];
                if (_hostPlayers.TryGetValue(pid, out var p))
                {
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float px);
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float py);
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float pz);
                    float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float ry);
                    int.TryParse(parts[6], out int lvl);
                    p.Position = new Vector3(px, py, pz);
                    p.RotationY = ry;
                    p.CarLevel = Mathf.Clamp(lvl, 1, 5);
                    p.HasPosition = true;
                    p.LastSeenTime = now;
                    p.EndPoint = sender;
                    if (pid != LocalPlayerId) RemotePlayers[pid] = p;
                }
            }
            else if (parts[0] == "LEAVE" && parts.Length >= 2)
            {
                _hostPlayers.Remove(parts[1]);
                RemotePlayers.Remove(parts[1]);
                RebuildHostLeaderboard();
                BroadcastLeaderboardToClients();
            }
        }
        else if (Role == NetRole.Client)
        {
            if (parts[0] == "START" && parts.Length >= 3)
            {
                int.TryParse(parts[1], out int dur);
                int.TryParse(parts[2], out int seed);
                SelectedMatchDuration = dur > 0 ? dur : 120;
                SharedMapSeed = seed > 0 ? seed : 2026;
                MatchTimeRemaining = SelectedMatchDuration;
                IsMatchRunning = true;
                IsMatchFinished = false;
                if (CarnivalScoreManager.Instance != null)
                    CarnivalScoreManager.Instance.ResetScore();
                StatusMessage = $"Room #{CurrentRoomCode} — Match Started!";
                SceneManager.LoadScene(1);
            }
            else if (parts[0] == "POSES" && parts.Length >= 2)
            {
                var seen = new HashSet<string>();
                if (!string.IsNullOrEmpty(parts[1]))
                {
                    foreach (string row in parts[1].Split(';'))
                    {
                        string[] f = row.Split('~');
                        if (f.Length < 7) continue;
                        string pid = f[0];
                        if (pid == LocalPlayerId) continue;
                        seen.Add(pid);
                        float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float px);
                        float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float py);
                        float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float pz);
                        float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float ry);
                        int.TryParse(f[6], out int lvl);

                        if (!RemotePlayers.TryGetValue(pid, out var rp))
                        {
                            rp = new PlayerEntry { Id = pid };
                            RemotePlayers[pid] = rp;
                        }
                        rp.Name = f[1];
                        rp.Position = new Vector3(px, py, pz);
                        rp.RotationY = ry;
                        rp.CarLevel = Mathf.Clamp(lvl, 1, 5);
                        rp.HasPosition = true;
                        rp.LastSeenTime = now;
                    }
                }
                var gone = RemotePlayers.Keys.Where(k => !seen.Contains(k)).ToList();
                foreach (var k in gone) RemotePlayers.Remove(k);
            }
            else if (parts[0] == "STATE" && parts.Length >= 4)
            {
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float rem);
                MatchTimeRemaining = rem;
                IsMatchRunning = parts[2] == "1";
                IsMatchFinished = parts[3] == "1";

                var list = new List<PlayerEntry>();
                if (parts.Length >= 5 && !string.IsNullOrEmpty(parts[4]))
                {
                    foreach (string row in parts[4].Split(';'))
                    {
                        string[] f = row.Split('~');
                        if (f.Length < 5) continue;
                        int.TryParse(f[2], out int sc);
                        int.TryParse(f[3], out int cb);
                        int.TryParse(f[4], out int sm);
                        // Keep local player's own score authoritative & monotonic against stale in-flight STATE packets
                        if (f[0] == LocalPlayerId && CarnivalScoreManager.Instance != null)
                        {
                            int localSc = CarnivalScoreManager.Instance.CurrentScore;
                            if (localSc > sc)
                            {
                                sc = localSc;
                                sm = CarnivalScoreManager.Instance.ObjectsSmashed;
                                cb = CarnivalScoreManager.Instance.ComboMultiplier;
                            }
                        }
                        list.Add(new PlayerEntry { Id = f[0], Name = f[1], Score = sc, Combo = cb, Smashed = sm });
                        if (f[0] != LocalPlayerId && RemotePlayers.TryGetValue(f[0], out var rp))
                        {
                            rp.Score = sc;
                            rp.Name = f[1];
                        }
                    }
                }
                Leaderboard = list.OrderByDescending(p => p.Score).ToList();
            }
        }
    }

    private bool UpdateHostPlayerScore(string id, string name, int score, int combo, int smashed, IPEndPoint ep, bool forceReset = false)
    {
        if (!_hostPlayers.TryGetValue(id, out var entry))
        {
            entry = new PlayerEntry { Id = id, Name = name };
            _hostPlayers[id] = entry;
        }
        int prevScore = entry.Score;
        entry.Name = name;
        // Prevent out-of-order UDP packets from rolling a player's score backwards during a match
        if (forceReset || !IsMatchRunning || score >= entry.Score)
        {
            entry.Score = score;
            entry.Combo = combo;
            entry.Smashed = Mathf.Max(forceReset ? 0 : entry.Smashed, smashed);
        }
        entry.LastSeenTime = Time.unscaledTime;
        if (ep != null) entry.EndPoint = ep;
        if (id != LocalPlayerId) RemotePlayers[id] = entry;

        RebuildHostLeaderboard();
        return entry.Score != prevScore;
    }

    private void RebuildHostLeaderboard()
    {
        Leaderboard = _hostPlayers.Values.OrderByDescending(p => p.Score).ToList();
    }

    private void PruneTimedOutClients(float now)
    {
        var expired = _hostPlayers.Where(kv => kv.Key != LocalPlayerId && (now - kv.Value.LastSeenTime) > 8.0f)
            .Select(kv => kv.Key).ToList();
        if (expired.Count > 0)
        {
            foreach (var k in expired)
            {
                _hostPlayers.Remove(k);
                RemotePlayers.Remove(k);
            }
            RebuildHostLeaderboard();
        }
    }

    private void BroadcastPositionsToClients()
    {
        if (Role != NetRole.Host || _gameUdp == null || _hostPlayers.Count <= 1) return;

        var sb = new StringBuilder("POSES|");
        bool first = true;
        foreach (var p in _hostPlayers.Values)
        {
            if (!p.HasPosition) continue;
            if (!first) sb.Append(';');
            first = false;
            sb.Append(p.Id).Append('~').Append(Sanitize(p.Name)).Append('~')
              .Append(p.Position.x.ToString("F2", CultureInfo.InvariantCulture)).Append('~')
              .Append(p.Position.y.ToString("F2", CultureInfo.InvariantCulture)).Append('~')
              .Append(p.Position.z.ToString("F2", CultureInfo.InvariantCulture)).Append('~')
              .Append(p.RotationY.ToString("F1", CultureInfo.InvariantCulture)).Append('~')
              .Append(p.CarLevel);
        }

        string payload = sb.ToString();
        foreach (var p in _hostPlayers.Values)
        {
            if (p.EndPoint != null) SendRawGame(payload, p.EndPoint);
        }
    }

    private void BroadcastLeaderboardToClients()
    {
        if (Role != NetRole.Host || _gameUdp == null) return;

        var sb = new StringBuilder();
        sb.Append("STATE|");
        sb.Append(MatchTimeRemaining.ToString("F1", CultureInfo.InvariantCulture));
        sb.Append('|').Append(IsMatchRunning ? '1' : '0');
        sb.Append('|').Append(IsMatchFinished ? '1' : '0');
        sb.Append('|');

        for (int i = 0; i < Leaderboard.Count; i++)
        {
            var p = Leaderboard[i];
            if (i > 0) sb.Append(';');
            sb.Append(p.Id).Append('~').Append(Sanitize(p.Name)).Append('~')
              .Append(p.Score).Append('~').Append(p.Combo).Append('~').Append(p.Smashed);
        }

        string payload = sb.ToString();
        foreach (var p in _hostPlayers.Values)
        {
            if (p.EndPoint != null) SendRawGame(payload, p.EndPoint);
        }
    }

    private void SendScoreToHost()
    {
        if (Role != NetRole.Client || _hostEndPoint == null) return;
        int score = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.CurrentScore : 0;
        int combo = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.ComboMultiplier : 1;
        int smashed = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.ObjectsSmashed : 0;
        SendRawGame($"SCORE|{LocalPlayerId}|{Sanitize(LocalPlayerName)}|{score}|{combo}|{smashed}", _hostEndPoint);
    }

    private void SendDiscoveryBeacon()
    {
        SendBroadcast($"CARNIVAL_ROOM|{CurrentRoomCode}|{Sanitize(LocalPlayerName)}|{LocalIpAddress}|{_hostPlayers.Count}|{SelectedMatchDuration}|{(IsMatchRunning ? 1 : 0)}");
    }

    private void SendFindRoomQuery(string roomCode)
    {
        SendBroadcast($"FIND_ROOM|{Sanitize(roomCode)}");
    }

    private static void SendBroadcast(string msg)
    {
        try
        {
            byte[] data = Encoding.UTF8.GetBytes(msg);
            using (UdpClient bc = new UdpClient())
            {
                bc.EnableBroadcast = true;
                bc.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
            }
        }
        catch { }
    }

    // =========================================================================
    // SOCKETS & THREADS
    // =========================================================================

    private void StartDiscoveryListener()
    {
        try
        {
            _running = true;
            _discoveryUdp = new UdpClient();
            _discoveryUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _discoveryUdp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            _discoveryUdp.EnableBroadcast = true;

            _discoveryThread = new Thread(() =>
            {
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                while (_running)
                {
                    try
                    {
                        byte[] bytes = _discoveryUdp.Receive(ref remote);
                        string msg = Encoding.UTF8.GetString(bytes);
                        _incomingDiscovery.Enqueue((msg, new IPEndPoint(remote.Address, remote.Port)));
                    }
                    catch { if (!_running) break; }
                }
            }) { IsBackground = true };
            _discoveryThread.Start();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[CarnivalWifi] Discovery listener warning: {ex.Message}");
        }
    }

    private bool OpenGameSocket(int port)
    {
        try
        {
            CloseGameSocket();
            _gameUdp = new UdpClient();
            _gameUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _gameUdp.Client.Bind(new IPEndPoint(IPAddress.Any, port));

            _gameThread = new Thread(() =>
            {
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                while (_gameUdp != null)
                {
                    try
                    {
                        byte[] bytes = _gameUdp.Receive(ref remote);
                        string msg = Encoding.UTF8.GetString(bytes);
                        _incomingGame.Enqueue((msg, new IPEndPoint(remote.Address, remote.Port)));
                    }
                    catch { break; }
                }
            }) { IsBackground = true };
            _gameThread.Start();
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[CarnivalWifi] Game socket error: {ex.Message}");
            return false;
        }
    }

    private void SendRawGame(string msg, IPEndPoint target)
    {
        if (_gameUdp == null || target == null) return;
        try
        {
            byte[] data = Encoding.UTF8.GetBytes(msg);
            _gameUdp.Send(data, data.Length, target);
        }
        catch { }
    }

    private void CloseGameSocket()
    {
        try { _gameUdp?.Close(); } catch { }
        _gameUdp = null;
    }

    private void ShutdownAllSockets()
    {
        _running = false;
        CloseGameSocket();
        try { _discoveryUdp?.Close(); } catch { }
        _discoveryUdp = null;
    }

    private static string Sanitize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("|", "").Replace("~", "").Replace(";", "").Trim();
    }

    private static string DetectLocalWifiIp()
    {
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        string s = ip.Address.ToString();
                        if (s.StartsWith("192.168.") || s.StartsWith("10.") || s.StartsWith("172."))
                            return s;
                    }
                }
            }
        }
        catch { }
        return "127.0.0.1";
    }
}
