using UnityEngine;
using UnityEngine.SceneManagement;

namespace AnimeMaze
{
    /// <summary>
    /// Game flow: Main menu -> enter through the Entry gate (it seals behind you) -> claim the Heart at the
    /// center -> the Exit gate's seal breaks -> escape through the Exit gate -> celebration.
    /// Draws the XPARROW main menu, HUD (restart/pause buttons), pause menu, markers and win screen.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Title, Playing, HasHeart, Won }

        public const string Brand = "XPARROW";
        public const string GameTitle = "LOST SENPAI";

        public ThetaMaze maze;
        public PlayerController player;
        public Transform heart;
        public GameObject entryBarrier;
        public GameObject exitBarrier;
        public ParticleSystem winBurst;
        public float heartPickupRadius = 1.9f;

        public State CurrentState { get; private set; } = State.Title;
        public bool Paused { get; private set; }

        /// <summary>Set before reloading the scene to skip the main menu (Restart / Play Again).</summary>
        static bool startImmediately;

        // TIP: reveals the next part of the route. 30 s cooldown, 60 s once the run passes 10 minutes.
        public const float TipCooldownShort = 30f, TipCooldownLong = 60f, TipSlowdownAfter = 600f;
        public const int TipPartCells = 10;
        /// <summary>Average clear time without tips, from 2000 simulated random mazes (blind explorer at ~6 m/s).</summary>
        public const float AverageClearTime = 343f;
        float tipCooldown, perfectTime;
        int tipsUsed;
        TipTrail tipTrail;
        public float TipCooldownLength => timer >= TipSlowdownAfter ? TipCooldownLong : TipCooldownShort;
        public float TipCooldownLeft => Mathf.Max(0f, tipCooldown);

        float timer, toastTime, sealedCooldown;
        string toast = "";
        bool entrySealed, showHowTo;
        Floaty heartFloaty;
        OrbitCamera cam;

        Texture2D panelTex, btnTex, btnHoverTex, btnAltTex, btnAltHoverTex;
        GUIStyle panelStyle, brandStyle, titleStyle, textStyle, smallStyle, markerStyle, buttonStyle, altButtonStyle, smallButtonStyle;
        int styleHeight = -1;

        static readonly Color Pink = new Color(1f, 0.55f, 0.75f);
        static readonly Color Gold = new Color(1f, 0.85f, 0.45f);
        static readonly Color Plum = new Color(0.25f, 0.1f, 0.3f);
        static readonly Color PanelCol = new Color(0.16f, 0.1f, 0.28f, 0.82f);

        void Start()
        {
            Time.timeScale = 1f;
            if (entryBarrier) entryBarrier.SetActive(false);
            if (exitBarrier) exitBarrier.SetActive(true);
            if (heart) heartFloaty = heart.GetComponent<Floaty>();
            if (player) player.canMove = false;
            if (Camera.main) cam = Camera.main.GetComponent<OrbitCamera>();

            if (maze && !maze.HasLayout) maze.GenerateLayout();
            tipTrail = new GameObject("Tip Trail").AddComponent<TipTrail>();
            if (maze) tipTrail.orbMaterial = maze.orbMaterial;
            if (maze && player)
            {
                var route = maze.FindPath(maze.EntryCell, maze.HubCell);
                var back = maze.FindPath(maze.HubCell, maze.ExitCell);
                if (route != null && back != null)
                    perfectTime = (ThetaMaze.PolylineLength(maze.PathPoints(route)) + ThetaMaze.PolylineLength(maze.PathPoints(back)) + 16f) / player.runSpeed;
            }

            if (startImmediately) { startImmediately = false; BeginPlay(); }
            else if (cam) cam.menuOrbit = true;
        }

        // ---------------------------------------------------------------- flow
        void BeginPlay()
        {
            CurrentState = State.Playing;
            showHowTo = false;
            player.canMove = true;
            if (cam) { cam.menuOrbit = false; cam.SnapBehindTarget(); }
            Toast("Step through the Torii gate and find the glowing Heart at the center!");
        }

        void SetPaused(bool p)
        {
            if (p && !Paused) pausedAt = Time.unscaledTime;
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
        }

        // ---------------------------------------------------------------- mouse capture
        float pausedAt = -10f;
        bool hadLock;

        /// <summary>
        /// Normal game controls: during play the mouse is captured (hidden + locked) so moving it turns the camera.
        /// Menus, pause, the win screen and phones get a free cursor. Esc (or the browser dropping the lock) pauses.
        /// </summary>
        void UpdateCursor()
        {
            bool wantLock = (CurrentState == State.Playing || CurrentState == State.HasHeart) && !Paused && !TouchControls.Active;
            if (wantLock)
            {
                if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked; // WebGL engages it on the next click
                Cursor.visible = false;
                if (MouseCaptured) hadLock = true;
                else if (hadLock) { hadLock = false; SetPaused(true); return; } // capture was taken away (Esc in the browser)
            }
            else
            {
                hadLock = false;
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int AnimeMaze_IsPointerLocked();
        /// <summary>True only when the browser has really captured the mouse.</summary>
        public static bool MouseCaptured => Cursor.lockState == CursorLockMode.Locked && AnimeMaze_IsPointerLocked() == 1;
#else
        public static bool MouseCaptured => Cursor.lockState == CursorLockMode.Locked;
#endif

        void Restart()
        {
            startImmediately = true;
            Reload();
        }

        void MainMenu()
        {
            startImmediately = false;
            Reload();
        }

        static void Reload()
        {
            Time.timeScale = 1f;
            var s = SceneManager.GetActiveScene();
            if (s.buildIndex >= 0) SceneManager.LoadScene(s.buildIndex); else SceneManager.LoadScene(s.name);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            sealedCooldown -= dt;
            toastTime -= dt;

            if (CurrentState == State.Title)
            {
                UpdateCursor();
                if (GameInput.Confirm()) BeginPlay();
                return;
            }

            // (ignore an Esc that arrives right after the lost mouse lock already paused us)
            if (CurrentState != State.Won && GameInput.Pause() && !(Paused && Time.unscaledTime - pausedAt < 0.35f)) SetPaused(!Paused);
            UpdateCursor();
            if (GameInput.Restart()) { Restart(); return; }
            if (Paused) return;

            if (CurrentState == State.Playing || CurrentState == State.HasHeart)
            {
                tipCooldown -= dt;
                if (GameInput.Tip()) UseTip();
            }

            switch (CurrentState)
            {
                case State.Playing:
                    timer += dt;
                    CheckEntrySeal();
                    CheckHeart();
                    CheckSealedExit();
                    break;
                case State.HasHeart:
                    timer += dt;
                    CheckEntrySeal();
                    FollowHeart(dt);
                    CheckExit();
                    break;
                case State.Won:
                    FollowHeart(dt);
                    break;
            }
        }

        Vector3 PlayerFlat
        {
            get { var p = player.transform.position; return new Vector3(p.x, 0, p.z); }
        }

        void Toast(string msg, float seconds = 4.5f) { toast = msg; toastTime = seconds; }

        void CheckEntrySeal()
        {
            if (entrySealed || PlayerFlat.magnitude > maze.OuterRadius - 1.2f) return;
            entrySealed = true;
            if (entryBarrier) entryBarrier.SetActive(true);
            Toast("The Entry gate sealed behind you! The only way out is the EXIT gate.");
        }

        void CheckHeart()
        {
            if (!heart) return;
            Vector3 hp = heart.position; hp.y = 0;
            if (Vector3.Distance(hp, PlayerFlat) > heartPickupRadius) return;
            CurrentState = State.HasHeart;
            if (heartFloaty) heartFloaty.enabled = false;
            if (exitBarrier) exitBarrier.SetActive(false);
            if (tipTrail) tipTrail.Hide();
            Toast("You claimed the Heart! The EXIT seal is broken - now escape the maze!", 5f);
        }

        void CheckSealedExit()
        {
            if (!exitBarrier || sealedCooldown > 0f) return;
            if (Vector3.Distance(player.transform.position, exitBarrier.transform.position) > 3.5f) return;
            sealedCooldown = 5f;
            Toast("A magic seal blocks the EXIT... bring the Heart from the center!");
        }

        void CheckExit()
        {
            Vector3 f = PlayerFlat;
            float ang = Mathf.Atan2(f.z, f.x) * Mathf.Rad2Deg;
            if (f.magnitude > maze.OuterRadius + 1.2f && Mathf.Abs(Mathf.DeltaAngle(ang, maze.ExitGateAngle)) < 20f) Win();
        }

        void UseTip()
        {
            if (!maze || !maze.HasLayout || !tipTrail) return;            if (tipCooldown > 0f)
            {
                Toast("Next tip in " + Mathf.CeilToInt(tipCooldown) + "s" + (timer >= TipSlowdownAfter ? "  (tips slow down after 10 minutes)" : ""), 2.5f);
                return;
            }

            bool toExit = CurrentState == State.HasHeart;
            Vector3 pos = player.transform.position;
            Vector3 flat = PlayerFlat - new Vector3(maze.transform.position.x, 0, maze.transform.position.z);
            bool outside = flat.magnitude > maze.OuterRadius - 0.3f;

            Vector2Int start = outside ? (toExit ? maze.ExitCell : maze.EntryCell) : maze.CellOf(pos);
            Vector2Int goal = toExit ? maze.ExitCell : maze.HubCell;
            var cells = maze.FindPath(start, goal);
            if (cells == null) return;

            int total = cells.Count - 1;
            if (cells.Count > TipPartCells + 1) cells.RemoveRange(TipPartCells + 1, cells.Count - TipPartCells - 1);
            var line = maze.PathPoints(cells);
            bool reachesGoal = cells[cells.Count - 1] == goal;
            if (toExit && reachesGoal)
                line.Add(maze.transform.position + ThetaMaze.Dir(maze.ExitGateAngle) * (maze.OuterRadius + 3f));
            if (outside && !toExit)
                line.Insert(0, maze.transform.position + ThetaMaze.Dir(maze.EntryGateAngle) * (maze.OuterRadius + 1.5f));
            line.Insert(0, new Vector3(pos.x, maze.transform.position.y, pos.z));
            tipTrail.Show(line);

            tipsUsed++;
            tipCooldown = TipCooldownLength;
            string what = toExit ? "EXIT gate" : "Heart";
            Toast(reachesGoal
                ? "TIP: follow the glowing orbs - the " + what + " is right ahead!"
                : "TIP: follow the glowing orbs (part of the way).  About " + total + " rooms to the " + what + ".", 5f);
        }

        void Win()
        {
            CurrentState = State.Won;
            player.canMove = false;
            if (winBurst) winBurst.Play();
            var chibi = player.GetComponent<ChibiCharacter>();
            if (chibi) chibi.Celebrate();
            toastTime = 0f;
        }

        void FollowHeart(float dt)
        {
            if (!heart) return;
            var pt = player.transform;
            Vector3 target = pt.position + Vector3.up * (2.35f + Mathf.Sin(Time.time * 2f) * 0.1f) + pt.right * 0.55f;
            heart.position = Vector3.Lerp(heart.position, target, 1f - Mathf.Exp(-7f * dt));
            heart.localScale = Vector3.Lerp(heart.localScale, Vector3.one * 0.55f, 1f - Mathf.Exp(-3f * dt));
            heart.Rotate(Vector3.up, 90f * dt, Space.World);
        }

        public static float UiScale => Mathf.Min(Screen.width / 1280f, Screen.height / 1080f);
        static string FormatTime(float t) => string.Format("{0:00}:{1:00}", (int)(t / 60f), (int)(t % 60f));

        // ---------------------------------------------------------------- GUI styles
        void BuildStyles()
        {
            int sizeKey = Screen.height * 100000 + Screen.width;
            if (styleHeight == sizeKey && titleStyle != null) return;
            styleHeight = sizeKey;
            float s = UiScale;
            if (panelTex == null)
            {
                panelTex = MakeRoundTex(64, 24, Color.white, new Color(1f, 0.8f, 0.9f));
                btnTex = MakeRoundTex(64, 26, new Color(1f, 0.5f, 0.72f), new Color(1f, 0.85f, 0.92f));
                btnHoverTex = MakeRoundTex(64, 26, new Color(1f, 0.66f, 0.82f), Color.white);
                btnAltTex = MakeRoundTex(64, 26, new Color(0.34f, 0.26f, 0.56f), new Color(0.7f, 0.62f, 0.95f));
                btnAltHoverTex = MakeRoundTex(64, 26, new Color(0.46f, 0.36f, 0.72f), new Color(0.9f, 0.84f, 1f));
            }
            var border = new RectOffset(26, 26, 26, 26);
            panelStyle = new GUIStyle { normal = { background = panelTex }, border = border };
            brandStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(34 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(80 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(21 * s), alignment = TextAnchor.MiddleLeft, wordWrap = true, richText = true };
            markerStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            buttonStyle = new GUIStyle
            {
                normal = { background = btnTex, textColor = Color.white },
                hover = { background = btnHoverTex, textColor = Color.white },
                active = { background = btnAltTex, textColor = Color.white },
                border = border,
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(34 * s),
                fontStyle = FontStyle.Bold
            };
            altButtonStyle = new GUIStyle(buttonStyle)
            {
                normal = { background = btnAltTex, textColor = Color.white },
                hover = { background = btnAltHoverTex, textColor = Color.white },
                active = { background = btnTex, textColor = Color.white },
                fontSize = Mathf.RoundToInt(28 * s)
            };
            smallButtonStyle = new GUIStyle(altButtonStyle) { fontSize = Mathf.RoundToInt(22 * s) };
        }

        static Texture2D MakeRoundTex(int size, int radius, Color fill, Color rim)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d);
                    float edge = Mathf.Clamp01(d - (radius - 3.5f));
                    Color c = Color.Lerp(fill, rim, edge);
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01((y - size * 0.55f) / size) * 0.25f); // soft top sheen
                    c.a = a;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        void Panel(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.Box(r, GUIContent.none, panelStyle);
            GUI.color = old;
        }

        static void Label(Rect r, string text, GUIStyle style, Color color, float shadow)
        {
            var sc = style.normal.textColor;
            if (shadow > 0f)
            {
                style.normal.textColor = new Color(Plum.r, Plum.g, Plum.b, color.a * 0.85f);
                GUI.Label(new Rect(r.x + shadow, r.y + shadow, r.width, r.height), text, style);
            }
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = sc;
        }

        bool Button(Rect r, string text, GUIStyle style)
        {
            // gentle hover pop
            if (r.Contains(Event.current.mousePosition)) r = new Rect(r.x - 4, r.y - 3, r.width + 8, r.height + 6);
            bool clicked = GUI.Button(r, text, style);
            // phones: react to a finger tap even if the browser doesn't emulate a mouse click
            if (!clicked && Event.current.type == EventType.Repaint && TouchControls.TapBegan(r)) clicked = true;
            return clicked;
        }

        // ---------------------------------------------------------------- GUI
        void OnGUI()
        {
            BuildStyles();
            float s = UiScale;

            if (CurrentState == State.Title) { DrawMainMenu(s); return; }

            DrawMarkers(s);
            DrawHud(s);
            if (toastTime > 0f && !string.IsNullOrEmpty(toast) && !Paused) DrawToast(s);
            if (Paused) DrawPause(s);
            if (CurrentState == State.Won) DrawWin(s);
        }

        void DrawBrandHeader(Rect p, float s)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.5f);
            Label(new Rect(p.x, p.y + 26 * s, p.width, 44 * s), "-  X P A R R O W  -", brandStyle, new Color(Gold.r, Gold.g, Gold.b, pulse), 3 * s);
            Label(new Rect(p.x, p.y + 70 * s, p.width, 110 * s), GameTitle, titleStyle, Pink, 5 * s);
            Label(new Rect(p.x, p.y + 172 * s, p.width, 40 * s), "~ a puzzle through the blossom labyrinth ~", textStyle, new Color(1f, 0.9f, 0.95f), 0);
        }

        void DrawMainMenu(float s)
        {
            float W = Screen.width, H = Screen.height;
            Panel(new Rect(0, 0, W, H), new Color(0.2f, 0.08f, 0.25f, 0.18f));

            if (showHowTo) { DrawHowTo(s); return; }

            Rect p = new Rect(W * 0.5f - 520 * s, H * 0.5f - 330 * s, 1040 * s, 660 * s);
            Panel(p, PanelCol);
            DrawBrandHeader(p, s);

            float bw = 420 * s, bh = 86 * s, bx = W * 0.5f - bw * 0.5f, by = p.y + 250 * s;
            if (Button(new Rect(bx, by, bw, bh), "►  PLAY", buttonStyle)) BeginPlay();
            if (Button(new Rect(bx, by + 110 * s, bw, 70 * s), "HOW TO PLAY", altButtonStyle)) showHowTo = true;
#if !UNITY_WEBGL
            if (Button(new Rect(bx, by + 200 * s, bw, 70 * s), "QUIT", altButtonStyle)) Application.Quit();
#endif
            Label(new Rect(p.x, p.yMax - 70 * s, p.width, 40 * s), "Press ENTER to start", smallStyleCentered(), new Color(1, 1, 1, 0.6f), 0);
        }

        GUIStyle smallStyleCentered()
        {
            var st = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter };
            return st;
        }

        void DrawHowTo(float s)
        {
            float W = Screen.width, H = Screen.height;
            Rect p = new Rect(W * 0.5f - 560 * s, H * 0.5f - 330 * s, 1120 * s, 660 * s);
            Panel(p, PanelCol);
            Label(new Rect(p.x, p.y + 30 * s, p.width, 80 * s), "HOW TO PLAY", titleStyle, Pink, 4 * s);
            Label(new Rect(p.x + 60 * s, p.y + 130 * s, p.width - 120 * s, 150 * s),
                "1.  Enter through the red <color=#ff6b6b>ENTRY</color> torii - it seals behind you!\n" +
                "2.  Find the glowing <color=#ff8fc0>Heart</color> at the center of the maze.\n" +
                "3.  Escape through the white <color=#fff1a8>EXIT</color> gate to win.", textStyle, Color.white, 2 * s);
            Label(new Rect(p.x + 40 * s, p.y + 290 * s, p.width - 80 * s, 240 * s),
                "<b>WASD / Arrows</b> move    <b>Shift</b> run    <b>Space</b> jump\n" +
                "<b>Mouse</b> look around (no clicking needed)    <b>Q / E</b> rotate    <b>Scroll</b> zoom\n" +
                "<b>M</b> map view    <b>Esc</b> pause    <b>R</b> restart with a new maze\n" +
                "<b>H</b> or <b>TIP</b> button: glowing orbs show the next part of the path (every 30 s, every 60 s after 10 min)\n" +
                "<b>Phone:</b> left joystick moves (push far to run), drag right side to look, JUMP / MAP buttons",
                textStyle, new Color(0.85f, 0.9f, 1f), 0);
            float bw = 360 * s;
            if (Button(new Rect(W * 0.5f - bw - 15 * s, p.yMax - 120 * s, bw, 80 * s), "►  PLAY", buttonStyle)) BeginPlay();
            if (Button(new Rect(W * 0.5f + 15 * s, p.yMax - 120 * s, bw, 80 * s), "BACK", altButtonStyle)) showHowTo = false;
        }

        void DrawHud(float s)
        {
            float W = Screen.width, H = Screen.height;
            string obj = CurrentState == State.Playing ? "<color=#ff8fc0>♥</color>  Reach the Heart at the center of the maze"
                : CurrentState == State.HasHeart ? "<color=#fff1a8>►</color>  Escape through the EXIT gate!"
                : "<color=#fff1a8>►</color>  Maze cleared!";
            Panel(new Rect(24 * s, 24 * s, 660 * s, 70 * s), new Color(0.16f, 0.1f, 0.28f, 0.72f));
            Label(new Rect(50 * s, 24 * s, 630 * s, 70 * s), obj, smallStyle, Color.white, 2 * s);

            Panel(new Rect(W - 250 * s, 24 * s, 226 * s, 70 * s), new Color(0.16f, 0.1f, 0.28f, 0.72f));
            Label(new Rect(W - 250 * s, 24 * s, 226 * s, 70 * s), "TIME  " + FormatTime(timer), textStyle, Color.white, 2 * s);

            if (CurrentState != State.Won && !Paused)
            {
                if (Button(new Rect(W - 300 * s, 108 * s, 130 * s, 54 * s), "PAUSE", smallButtonStyle)) SetPaused(true);
                if (Button(new Rect(W - 160 * s, 108 * s, 136 * s, 54 * s), "RESTART", smallButtonStyle)) Restart();

                bool ready = tipCooldown <= 0f;
                string tipLabel = ready ? "TIP  - show path" : "TIP  " + FormatTime(Mathf.Ceil(tipCooldown));
                Color oldCol = GUI.color;
                if (!ready) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                if (Button(new Rect(W - 300 * s, 172 * s, 276 * s, 54 * s), tipLabel, smallButtonStyle)) UseTip();
                GUI.color = oldCol;
                if (ready)
                {
                    float glow = 0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 4f);
                    Color c0 = GUI.color;
                    GUI.color = new Color(Pink.r, Pink.g, Pink.b, glow);
                    GUI.DrawTexture(new Rect(W - 290 * s, 229 * s, 256 * s, 3 * s), Texture2D.whiteTexture);
                    GUI.color = c0;
                }
            }

            if (!TouchControls.Active && !Paused && CurrentState != State.Won && !MouseCaptured)
            {
                Rect hr = new Rect(W * 0.5f - 330 * s, H - 128 * s, 660 * s, 50 * s);
                Panel(hr, new Color(0.16f, 0.1f, 0.28f, 0.7f));
                Label(hr, "Click the game to look around with the mouse", smallStyleCentered(), new Color(1f, 0.92f, 0.6f, 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f)), 2 * s);
            }
            if (!TouchControls.Active)
                Label(new Rect(28 * s, H - 54 * s, 1100 * s, 40 * s), "WASD  move     Mouse  look     M  map     H  tip     Esc  pause / free mouse     R  restart", smallStyle, new Color(1, 1, 1, 0.8f), 2 * s);
            Label(new Rect(W - 330 * s, H - 54 * s, 300 * s, 40 * s), "XPARROW", new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold }, new Color(Gold.r, Gold.g, Gold.b, 0.85f), 2 * s);
        }

        void DrawToast(float s)
        {
            float W = Screen.width;
            float a = Mathf.Clamp01(toastTime);
            Rect tr = new Rect(W * 0.5f - 520 * s, 120 * s, 1040 * s, 74 * s);
            Panel(tr, new Color(1f, 0.55f, 0.75f, 0.85f * a));
            Label(tr, toast, textStyle, new Color(1, 1, 1, a), 2 * s);
        }

        void DrawPause(float s)
        {
            float W = Screen.width, H = Screen.height;
            Panel(new Rect(0, 0, W, H), new Color(0.12f, 0.05f, 0.18f, 0.45f));
            Rect p = new Rect(W * 0.5f - 330 * s, H * 0.5f - 280 * s, 660 * s, 560 * s);
            Panel(p, PanelCol);
            Label(new Rect(p.x, p.y + 30 * s, p.width, 100 * s), "PAUSED", titleStyle, Pink, 4 * s);
            float bw = 420 * s, bx = W * 0.5f - bw * 0.5f, by = p.y + 160 * s;
            if (Button(new Rect(bx, by, bw, 86 * s), "►  RESUME", buttonStyle)) SetPaused(false);
            if (Button(new Rect(bx, by + 110 * s, bw, 72 * s), "RESTART  (new maze)", altButtonStyle)) Restart();
            if (Button(new Rect(bx, by + 206 * s, bw, 72 * s), "MAIN MENU", altButtonStyle)) MainMenu();
        }

        void DrawWin(float s)
        {
            float W = Screen.width, H = Screen.height;
            Rect p = new Rect(W * 0.5f - 470 * s, H * 0.5f - 250 * s, 940 * s, 500 * s);
            Panel(p, new Color(0.16f, 0.1f, 0.28f, 0.85f));
            Label(new Rect(p.x, p.y + 30 * s, p.width, 110 * s), "MAZE CLEARED!", titleStyle, Pink, 4 * s);
            Label(new Rect(p.x, p.y + 150 * s, p.width, 50 * s), "You found Senpai's Heart!  <color=#ff8fc0>♥</color>", textStyle, Color.white, 2 * s);
            Label(new Rect(p.x, p.y + 200 * s, p.width, 50 * s), "Your time:  <b>" + FormatTime(timer) + "</b>     Tips used:  <b>" + tipsUsed + "</b>", textStyle, new Color(1f, 0.9f, 0.6f), 2 * s);
            Label(new Rect(p.x, p.y + 250 * s, p.width, 44 * s),
                "Perfect route: " + FormatTime(perfectTime) + "     Average player: ~" + FormatTime(AverageClearTime) +
                (timer <= AverageClearTime ? "     <color=#ff8fc0>Faster than average!</color>" : ""),
                smallStyleCentered(), new Color(1f, 1f, 1f, 0.85f), 2 * s);
            float bw = 380 * s;
            if (Button(new Rect(W * 0.5f - bw - 15 * s, p.yMax - 140 * s, bw, 86 * s), "PLAY AGAIN", buttonStyle)) Restart();
            if (Button(new Rect(W * 0.5f + 15 * s, p.yMax - 140 * s, bw, 86 * s), "MAIN MENU", altButtonStyle)) MainMenu();
        }

        void DrawMarkers(float s)
        {
            var c = Camera.main;
            if (!c) return;
            if (CurrentState == State.Playing && heart) Marker(c, heart.position + Vector3.up * 1.3f, "♥", Pink, s);
            if (CurrentState == State.HasHeart)
                Marker(c, ThetaMaze.Dir(maze.ExitGateAngle) * (maze.OuterRadius + 2f) + Vector3.up * 6.2f, "EXIT", new Color(1f, 0.94f, 0.6f), s);
        }

        void Marker(Camera c, Vector3 world, string text, Color col, float s)
        {
            Vector3 sp = c.WorldToScreenPoint(world);
            if (sp.z <= 0f) return;
            float bob = Mathf.Sin(Time.unscaledTime * 3f) * 6f * s;
            Rect r = new Rect(sp.x - 80 * s, Screen.height - sp.y - 30 * s + bob, 160 * s, 60 * s);
            Label(r, text, markerStyle, col, 3 * s);
        }
    }
}
