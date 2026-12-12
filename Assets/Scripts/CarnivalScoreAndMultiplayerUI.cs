using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Carnival-styled Score HUD, Floating Damage Popups, Live Local Wi-Fi Leaderboard,
/// Match Timer, Wi-Fi Lobby Modal, and Match Winner Podium.
/// Uses cached GUIStyles & textures for zero GC lag.
/// </summary>
public class CarnivalScoreAndMultiplayerUI : MonoBehaviour
{
    private static CarnivalScoreAndMultiplayerUI _instance;

    private bool _showLobby;
    private string _nameInput = "";
    private string _roomCodeInput = "";
    private float _displayedScore;

    // Cached styles & textures (allocated once)
    private bool _stylesReady;
    private Texture2D _texPanelBg;
    private Texture2D _texCrimson;
    private Texture2D _texGold;
    private Texture2D _texDark;
    private GUIStyle _boxStyle;
    private GUIStyle _headerStyle;
    private GUIStyle _scoreStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _goldLabelStyle;
    private GUIStyle _popupStyle;
    private GUIStyle _btnCrimsonStyle;
    private GUIStyle _btnGoldStyle;
    private GUIStyle _inputStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("CarnivalScoreAndMultiplayerUI");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CarnivalScoreAndMultiplayerUI>();
    }

    private void Start()
    {
        if (CarnivalWifiMultiplayer.Instance != null)
        {
            _nameInput = CarnivalWifiMultiplayer.Instance.LocalPlayerName;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.M))
        {
            _showLobby = !_showLobby;
        }

        if (CarnivalScoreManager.Instance != null)
        {
            _displayedScore = Mathf.MoveTowards(_displayedScore, CarnivalScoreManager.Instance.CurrentScore,
                Mathf.Max(500f, Mathf.Abs(CarnivalScoreManager.Instance.CurrentScore - _displayedScore) * 6f) * Time.unscaledDeltaTime);
        }
    }

    private void EnsureStyles()
    {
        if (_stylesReady) return;
        _stylesReady = true;

        _texPanelBg = MakeTex(new Color(0.14f, 0.06f, 0.24f, 0.90f));
        _texCrimson = MakeTex(new Color(0.84f, 0.14f, 0.28f, 0.96f));
        _texGold = MakeTex(new Color(0.98f, 0.76f, 0.18f, 0.98f));
        _texDark = MakeTex(new Color(0.08f, 0.03f, 0.15f, 0.94f));

        _boxStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = _texPanelBg, textColor = Color.white },
            padding = new RectOffset(14, 14, 10, 10)
        };

        _headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(1f, 0.84f, 0.28f) }
        };

        _scoreStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(1f, 0.96f, 0.86f) }
        };

        _labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.96f, 0.93f, 1f) }
        };

        _goldLabelStyle = new GUIStyle(_labelStyle)
        {
            normal = { textColor = new Color(1f, 0.84f, 0.28f) }
        };

        _popupStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(1f, 0.86f, 0.22f) }
        };

        _btnCrimsonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { background = _texCrimson, textColor = Color.white },
            hover = { background = _texGold, textColor = new Color(0.16f, 0.05f, 0.24f) },
            active = { background = _texGold, textColor = new Color(0.16f, 0.05f, 0.24f) }
        };

        _btnGoldStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { background = _texGold, textColor = new Color(0.16f, 0.05f, 0.24f) },
            hover = { background = _texCrimson, textColor = Color.white },
            active = { background = _texCrimson, textColor = Color.white }
        };

        _inputStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 15,
            normal = { background = _texDark, textColor = Color.white },
            focused = { background = _texDark, textColor = new Color(1f, 0.86f, 0.28f) },
            padding = new RectOffset(8, 8, 6, 6)
        };
    }

    private static Texture2D MakeTex(Color col)
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, col);
        tex.Apply();
        return tex;
    }

    private void OnGUI()
    {
        EnsureStyles();
        int sceneIdx = SceneManager.GetActiveScene().buildIndex;
        var scoreMgr = CarnivalScoreManager.Instance;
        var net = CarnivalWifiMultiplayer.Instance;

        // 1. Gameplay Top-Left Score Card + Live Wi-Fi Leaderboard
        if (sceneIdx == 1 && scoreMgr != null)
        {
            Matrix4x4 unscaled = GUI.matrix;
            FitToCardArt();
            DrawGameplayScoreHud(scoreMgr, net);
            GUI.matrix = unscaled;
        }
        // 2. Title Screen / End Screen Wi-Fi Multiplayer Button (Top-Left)
        else if (net != null)
        {
            string btnText = net.IsConnected
                ? $"WI-FI LOBBY ({net.Leaderboard.Count} Players)"
                : "LOCAL WI-FI MULTIPLAYER";
            if (GUI.Button(new Rect(20, 20, 250, 44), btnText, _btnGoldStyle))
            {
                _showLobby = !_showLobby;
            }
        }

        // 3. Wi-Fi Lobby Modal
        if (_showLobby && net != null)
        {
            DrawWifiLobbyModal(net);
        }

        // 4. Wi-Fi Match Winner Podium Overlay
        if (net != null && net.IsConnected && net.IsMatchFinished)
        {
            DrawMatchWinnerPodium(net);
        }
    }

    // The card art is a UI Image with the name below. The canvas resizes it with the window, so the text is fitted
    // inside it wherever it is. Without one, the text is drawn at its own fixed size.
    private const string CardArtName = "background for the counter";
    private const float CardFill = 1f; // how much of the image the text may take up
    private RectTransform _cardArt;
    private int _cardArtScene;
    private readonly Vector3[] _cardCorners = new Vector3[4];

    private void FitToCardArt()
    {
        // Searched once per loaded scene: GameObject.Find is too slow to repeat with the city loaded
        int scene = SceneManager.GetActiveScene().handle;
        if (scene != _cardArtScene)
        {
            _cardArtScene = scene;
            GameObject art = GameObject.Find(CardArtName);
            if (art == null) art = GameObject.Find(CardArtName + " "); // the object's name ends in a space
            _cardArt = art != null ? art.transform as RectTransform : null;
        }
        if (_cardArt == null) return;

        _cardArt.GetWorldCorners(_cardCorners); // screen pixels for an overlay canvas, y upwards
        Vector3 bottomLeft = _cardCorners[0], topRight = _cardCorners[2];
        float width = topRight.x - bottomLeft.x, height = topRight.y - bottomLeft.y;

        var card = new Rect(18f, 18f, 275f, 118f); // the area the score text is laid out in
        float scale = Mathf.Min(width / card.width, height / card.height) * CardFill;
        Vector2 centre = new Vector2(bottomLeft.x + width * 0.5f, Screen.height - (bottomLeft.y + height * 0.5f));
        Vector2 offset = centre - card.center * scale;
        GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
    }

    private void DrawGameplayScoreHud(CarnivalScoreManager scoreMgr, CarnivalWifiMultiplayer net)
    {
        // Score card at Top-Left (HUD gauges are at Bottom-Right!). No box behind it: its background is art in the scene

        GUI.Label(new Rect(32, 24, 160, 24), "CARNIVAL SCORE", _goldLabelStyle);
        if (GUI.Button(new Rect(195, 24, 88, 26), "WI-FI (M)", _btnCrimsonStyle))
        {
            _showLobby = !_showLobby;
        }

        GUI.Label(new Rect(32, 48, 240, 38), Mathf.RoundToInt(_displayedScore).ToString("N0"), _scoreStyle);

        string sub = $"SMASHED: {scoreMgr.ObjectsSmashed}   |   BEST: {scoreMgr.HighScore:N0}";
        GUI.Label(new Rect(32, 88, 250, 22), sub, _labelStyle);

        if (scoreMgr.ComboMultiplier > 1)
        {
            Rect comboRect = new Rect(32, 110, 140, 24);
            GUI.Label(comboRect, $"COMBO x{scoreMgr.ComboMultiplier}!", _goldLabelStyle);
        }

        // Floating damage score popup
        float age = Time.unscaledTime - scoreMgr.LastEventTimestamp;
        if (age >= 0f && age < 1.6f && scoreMgr.LastEventPoints > 0)
        {
            float yLift = age * 28f;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - (age / 1.6f)));
            GUI.Label(new Rect(24, 146 - yLift, 380, 32), $"+{scoreMgr.LastEventPoints:N0}  {scoreMgr.LastEventLabel}", _popupStyle);
            GUI.color = prev;
        }

        // Live Wi-Fi Match Timer & Leaderboard
        if (net != null && net.IsConnected)
        {
            int rows = Mathf.Clamp(net.Leaderboard.Count, 1, 6);
            Rect lbRect = new Rect(18, 152, 275, 62 + rows * 24);
            GUI.Box(lbRect, "", _boxStyle);

            int mins = Mathf.FloorToInt(net.MatchTimeRemaining / 60f);
            int secs = Mathf.FloorToInt(net.MatchTimeRemaining % 60f);
            string timerText = net.IsMatchRunning
                ? $"WI-FI SHOWDOWN  {mins:00}:{secs:00}"
                : (net.IsMatchFinished ? "SHOWDOWN COMPLETE!" : "WI-FI LOBBY READY");
            GUI.Label(new Rect(32, 160, 250, 24), timerText, _headerStyle);

            for (int i = 0; i < rows && i < net.Leaderboard.Count; i++)
            {
                var p = net.Leaderboard[i];
                bool isMe = p.Id == net.LocalPlayerId;
                string line = $"#{i + 1}  {(isMe ? p.Name + " (YOU)" : p.Name)}";
                GUI.Label(new Rect(32, 190 + i * 24, 165, 22), line, isMe ? _goldLabelStyle : _labelStyle);
                GUI.Label(new Rect(198, 190 + i * 24, 85, 22), p.Score.ToString("N0"), isMe ? _goldLabelStyle : _labelStyle);
            }
        }
    }

    private void DrawWifiLobbyModal(CarnivalWifiMultiplayer net)
    {
        float w = 520f;
        float h = 470f;
        Rect win = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.Box(win, "", _boxStyle);

        float x = win.x + 20f;
        float y = win.y + 16f;

        GUI.Label(new Rect(x, y, 360, 28), "CARNIVAL LOCAL WI-FI MULTIPLAYER", _headerStyle);
        if (GUI.Button(new Rect(win.xMax - 90, y, 70, 28), "CLOSE", _btnCrimsonStyle))
        {
            _showLobby = false;
        }
        y += 38f;

        GUI.Label(new Rect(x, y, 480, 22), $"Your Local Wi-Fi IP: {net.LocalIpAddress}   |   Status: {net.StatusMessage}", _goldLabelStyle);
        y += 30f;

        // Player Name Row
        GUI.Label(new Rect(x, y + 4, 110, 24), "Your Name:", _labelStyle);
        _nameInput = GUI.TextField(new Rect(x + 110, y, 220, 30), _nameInput, 14, _inputStyle);
        if (GUI.Button(new Rect(x + 340, y, 130, 30), "SAVE NAME", _btnCrimsonStyle))
        {
            net.SavePlayerName(_nameInput);
        }
        y += 44f;

        if (!net.IsConnected)
        {
            // Host Section
            GUI.Label(new Rect(x, y, 160, 24), "Match Duration:", _labelStyle);
            int[] durs = { 60, 120, 180 };
            for (int i = 0; i < durs.Length; i++)
            {
                bool sel = net.SelectedMatchDuration == durs[i];
                if (GUI.Button(new Rect(x + 150 + i * 78, y - 2, 70, 28), $"{durs[i]}s", sel ? _btnGoldStyle : _btnCrimsonStyle))
                {
                    net.SelectedMatchDuration = durs[i];
                }
            }
            y += 36f;

            if (GUI.Button(new Rect(x, y, 470, 38), "HOST LOCAL WI-FI MATCH", _btnGoldStyle))
            {
                net.SavePlayerName(_nameInput);
                net.HostWifiRoom();
            }
            y += 50f;

            // Join by Room Code Row
            GUI.Label(new Rect(x, y + 4, 110, 24), "Room Code:", _labelStyle);
            _roomCodeInput = GUI.TextField(new Rect(x + 110, y, 180, 30), _roomCodeInput, 8, _inputStyle);
            if (GUI.Button(new Rect(x + 300, y, 170, 30), "JOIN BY ROOM", _btnGoldStyle))
            {
                net.SavePlayerName(_nameInput);
                net.JoinByRoomCode(_roomCodeInput);
            }
            y += 44f;

            // Discovered LAN Rooms
            GUI.Label(new Rect(x, y, 470, 24), "LIVE WI-FI ROOMS ON YOUR NETWORK:", _goldLabelStyle);
            y += 28f;

            if (net.DiscoveredRooms.Count == 0)
            {
                GUI.Label(new Rect(x, y, 470, 24), "Searching local Wi-Fi... (Create a Room on another device)", _labelStyle);
            }
            else
            {
                for (int i = 0; i < Mathf.Min(4, net.DiscoveredRooms.Count); i++)
                {
                    var room = net.DiscoveredRooms[i];
                    GUI.Label(new Rect(x, y + 4, 345, 24), $"ROOM #{room.RoomCode}  |  {room.HostName} ({room.PlayerCount}p, {room.MatchDuration}s)", _labelStyle);
                    if (GUI.Button(new Rect(x + 360, y, 110, 28), "JOIN", _btnGoldStyle))
                    {
                        net.SavePlayerName(_nameInput);
                        net.JoinWifiRoom(room.HostIp, room.RoomCode);
                    }
                    y += 34f;
                }
            }
        }
        else
        {
            // Connected Room View
            GUI.Label(new Rect(x, y, 470, 28),
                net.IsHost ? $"ROOM CODE: #{net.CurrentRoomCode}   (Share with Wi-Fi Friends!)" : $"JOINED ROOM: #{net.CurrentRoomCode}",
                _headerStyle);
            y += 36f;

            GUI.Label(new Rect(x, y, 470, 24), $"CONNECTED PLAYERS ({net.Leaderboard.Count}):", _labelStyle);
            y += 26f;

            for (int i = 0; i < Mathf.Min(6, net.Leaderboard.Count); i++)
            {
                var p = net.Leaderboard[i];
                GUI.Label(new Rect(x + 10, y, 450, 24), $"#{i + 1}  {p.Name}   —   Score: {p.Score:N0}   (Smashed: {p.Smashed})", _labelStyle);
                y += 24f;
            }

            float btnY = win.yMax - 56f;
            if (net.IsHost)
            {
                if (GUI.Button(new Rect(x, btnY, 270, 40), net.IsMatchRunning ? "RESTART MATCH" : "START WI-FI MATCH!", _btnGoldStyle))
                {
                    _showLobby = false;
                    net.StartWifiMatch();
                }
                if (GUI.Button(new Rect(x + 285, btnY, 185, 40), "CLOSE ROOM", _btnCrimsonStyle))
                {
                    net.LeaveRoom();
                }
            }
            else
            {
                GUI.Label(new Rect(x, btnY - 26, 470, 24), "Waiting for Host to start the match...", _goldLabelStyle);
                if (GUI.Button(new Rect(x, btnY, 470, 40), "LEAVE WI-FI ROOM", _btnCrimsonStyle))
                {
                    net.LeaveRoom();
                }
            }
        }
    }

    private void DrawMatchWinnerPodium(CarnivalWifiMultiplayer net)
    {
        float w = 460f;
        float h = 340f;
        Rect win = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.Box(win, "", _boxStyle);

        float x = win.x + 24f;
        float y = win.y + 20f;

        GUI.Label(new Rect(x, y, 412, 32), "CARNIVAL WI-FI SHOWDOWN RESULTS!", _headerStyle);
        y += 42f;

        if (net.Leaderboard.Count > 0)
        {
            var winner = net.Leaderboard[0];
            GUI.Label(new Rect(x, y, 412, 36), $"WINNER: {winner.Name} ({winner.Score:N0} PTS)", _scoreStyle);
            y += 46f;
        }

        for (int i = 0; i < Mathf.Min(5, net.Leaderboard.Count); i++)
        {
            var p = net.Leaderboard[i];
            GUI.Label(new Rect(x, y, 412, 24), $"#{i + 1}  {p.Name}  —  {p.Score:N0} pts  ({p.Smashed} smashed)", i == 0 ? _goldLabelStyle : _labelStyle);
            y += 26f;
        }

        float btnY = win.yMax - 54f;
        if (net.IsHost)
        {
            if (GUI.Button(new Rect(x, btnY, 220, 38), "PLAY AGAIN", _btnGoldStyle))
            {
                net.StartWifiMatch();
            }
            if (GUI.Button(new Rect(x + 234, btnY, 178, 38), "LEAVE ROOM", _btnCrimsonStyle))
            {
                net.LeaveRoom();
            }
        }
        else
        {
            if (GUI.Button(new Rect(x, btnY, 412, 38), "LEAVE WI-FI ROOM", _btnCrimsonStyle))
            {
                net.LeaveRoom();
            }
        }
    }
}
