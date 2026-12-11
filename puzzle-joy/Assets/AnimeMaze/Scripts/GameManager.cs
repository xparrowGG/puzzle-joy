using UnityEngine;
using UnityEngine.SceneManagement;

namespace AnimeMaze
{
    /// <summary>
    /// Game flow: Title -> enter through the Entry gate (it seals behind you) -> claim the Heart at the
    /// center -> the Exit gate's seal breaks -> escape through the Exit gate. Draws HUD, markers and screens.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Title, Playing, HasHeart, Won }

        public ThetaMaze maze;
        public PlayerController player;
        public Transform heart;
        public GameObject entryBarrier;
        public GameObject exitBarrier;
        public ParticleSystem winBurst;
        public float heartPickupRadius = 1.9f;

        public State CurrentState { get; private set; } = State.Title;

        float timer, toastTime, sealedCooldown;
        string toast = "";
        bool entrySealed;
        Floaty heartFloaty;

        Texture2D roundTex;
        GUIStyle panelStyle, titleStyle, textStyle, smallStyle, markerStyle;
        int styleHeight = -1;

        static readonly Color Pink = new Color(1f, 0.55f, 0.75f);
        static readonly Color Plum = new Color(0.25f, 0.1f, 0.3f);

        void Start()
        {
            if (entryBarrier) entryBarrier.SetActive(false);
            if (exitBarrier) exitBarrier.SetActive(true);
            if (heart) heartFloaty = heart.GetComponent<Floaty>();
            if (player) player.canMove = false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            sealedCooldown -= dt;
            toastTime -= dt;

            switch (CurrentState)
            {
                case State.Title:
                    if (GameInput.Confirm())
                    {
                        CurrentState = State.Playing;
                        player.canMove = true;
                        Toast("Step through the Torii gate and find the glowing Heart at the center!");
                    }
                    break;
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

            if (CurrentState != State.Title && GameInput.Restart())
            {
                var s = SceneManager.GetActiveScene();
                if (s.buildIndex >= 0) SceneManager.LoadScene(s.buildIndex); else SceneManager.LoadScene(s.name);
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

        static string FormatTime(float t) => string.Format("{0:00}:{1:00}", (int)(t / 60f), (int)(t % 60f));

        // ---------------------------------------------------------------- GUI
        void BuildStyles()
        {
            if (styleHeight == Screen.height && titleStyle != null) return;
            styleHeight = Screen.height;
            float s = Screen.height / 1080f;
            if (roundTex == null) roundTex = MakeRoundTex(64, 24);
            panelStyle = new GUIStyle { normal = { background = roundTex }, border = new RectOffset(26, 26, 26, 26) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(78 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28 * s), alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(21 * s), alignment = TextAnchor.MiddleLeft, wordWrap = true, richText = true };
            markerStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(40 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        static Texture2D MakeRoundTex(int size, int radius)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d);
                    float border = Mathf.Clamp01(d - (radius - 3f));
                    Color c = Color.Lerp(Color.white, new Color(1f, 0.8f, 0.9f), border);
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

        void OnGUI()
        {
            BuildStyles();
            float s = Screen.height / 1080f;
            float W = Screen.width, H = Screen.height;

            if (CurrentState == State.Title)
            {
                Panel(new Rect(0, 0, W, H), new Color(0.2f, 0.08f, 0.25f, 0.25f));
                Rect p = new Rect(W * 0.5f - 560 * s, H * 0.5f - 300 * s, 1120 * s, 600 * s);
                Panel(p, new Color(0.16f, 0.1f, 0.28f, 0.82f));
                Label(new Rect(p.x, p.y + 30 * s, p.width, 110 * s), "SAKURA HEART MAZE", titleStyle, Pink, 4 * s);
                Label(new Rect(p.x, p.y + 130 * s, p.width, 40 * s), "~ a puzzle through the blossom labyrinth ~", textStyle, new Color(1f, 0.9f, 0.95f), 0);
                Label(new Rect(p.x + 60 * s, p.y + 190 * s, p.width - 120 * s, 130 * s),
                    "Enter through the red <color=#ff6b6b>ENTRY</color> torii, find the glowing <color=#ff8fc0>Heart</color> hidden at the center, " +
                    "then escape through the white <color=#fff1a8>EXIT</color> gate. The entry seals once you step inside!", textStyle, Color.white, 2 * s);
                Label(new Rect(p.x + 60 * s, p.y + 330 * s, p.width - 120 * s, 150 * s),
                    "<b>WASD / Arrows</b> move    <b>Shift</b> run    <b>Space</b> jump\n<b>Q / E</b> or <b>Right-drag</b> rotate camera    <b>Scroll</b> zoom\n<b>M</b> map view    <b>R</b> brand-new maze",
                    textStyle, new Color(0.85f, 0.9f, 1f), 0);
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f);
                Label(new Rect(p.x, p.y + 500 * s, p.width, 60 * s), "Press ENTER or CLICK to begin", textStyle, new Color(1f, 0.85f, 0.4f, pulse), 2 * s);
                return;
            }

            DrawMarkers(s);

            // objective
            string obj = CurrentState == State.Playing ? "<color=#ff8fc0>♥</color>  Reach the Heart at the center of the maze"
                : CurrentState == State.HasHeart ? "<color=#fff1a8>★</color>  Escape through the EXIT gate!"
                : "<color=#fff1a8>★</color>  Maze cleared!";
            Panel(new Rect(24 * s, 24 * s, 660 * s, 70 * s), new Color(0.16f, 0.1f, 0.28f, 0.72f));
            Label(new Rect(50 * s, 24 * s, 630 * s, 70 * s), obj, smallStyle, Color.white, 2 * s);

            Panel(new Rect(W - 250 * s, 24 * s, 226 * s, 70 * s), new Color(0.16f, 0.1f, 0.28f, 0.72f));
            Label(new Rect(W - 250 * s, 24 * s, 226 * s, 70 * s), "TIME  " + FormatTime(timer), textStyle, Color.white, 2 * s);

            Label(new Rect(28 * s, H - 54 * s, 900 * s, 40 * s), "M  map view     Q/E  rotate     R  new maze", smallStyle, new Color(1, 1, 1, 0.8f), 2 * s);

            if (toastTime > 0f && !string.IsNullOrEmpty(toast))
            {
                float a = Mathf.Clamp01(toastTime);
                Rect tr = new Rect(W * 0.5f - 520 * s, 120 * s, 1040 * s, 74 * s);
                Panel(tr, new Color(1f, 0.55f, 0.75f, 0.85f * a));
                Label(tr, toast, textStyle, new Color(1, 1, 1, a), 2 * s);
            }

            if (CurrentState == State.Won)
            {
                Rect p = new Rect(W * 0.5f - 460 * s, H * 0.5f - 210 * s, 920 * s, 420 * s);
                Panel(p, new Color(0.16f, 0.1f, 0.28f, 0.85f));
                Label(new Rect(p.x, p.y + 30 * s, p.width, 110 * s), "MAZE CLEARED!", titleStyle, Pink, 4 * s);
                Label(new Rect(p.x, p.y + 150 * s, p.width, 50 * s), "The Sakura Heart is yours  <color=#ff8fc0>♥</color>", textStyle, Color.white, 2 * s);
                Label(new Rect(p.x, p.y + 210 * s, p.width, 50 * s), "Time:  <b>" + FormatTime(timer) + "</b>", textStyle, new Color(1f, 0.9f, 0.6f), 2 * s);
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f);
                Label(new Rect(p.x, p.y + 310 * s, p.width, 60 * s), "Press R for a brand-new maze", textStyle, new Color(1f, 0.85f, 0.4f, pulse), 2 * s);
            }
        }

        void DrawMarkers(float s)
        {
            var cam = Camera.main;
            if (!cam) return;
            if (CurrentState == State.Playing && heart) Marker(cam, heart.position + Vector3.up * 1.3f, "♥", Pink, s);
            if (CurrentState == State.HasHeart)
                Marker(cam, ThetaMaze.Dir(maze.ExitGateAngle) * (maze.OuterRadius + 2f) + Vector3.up * 6.2f, "EXIT", new Color(1f, 0.94f, 0.6f), s);
        }

        void Marker(Camera cam, Vector3 world, string text, Color c, float s)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return;
            float bob = Mathf.Sin(Time.time * 3f) * 6f * s;
            Rect r = new Rect(sp.x - 80 * s, Screen.height - sp.y - 30 * s + bob, 160 * s, 60 * s);
            Label(r, text, markerStyle, c, 3 * s);
        }
    }
}
