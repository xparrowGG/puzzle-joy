using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace AnimeMaze
{
    /// <summary>
    /// On-screen controls for phones/tablets: floating joystick (left half), camera drag (right half),
    /// JUMP and MAP buttons. Appears automatically on mobile or once the screen is touched.
    /// Feeds its values into GameInput.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public static Vector2 Move { get; private set; }
        public static Vector2 Look { get; private set; }
        public static bool JumpPressed { get; private set; }
        public static bool MapPressed { get; private set; }
        public static bool Active { get; private set; }

        public float joystickRadius = 120f;   // in 1080p reference pixels
        public float lookSensitivity = 0.22f;

        GameManager gm;
        int joyId = -1, lookId = -1;
        Vector2 joyOrigin, joyPos, lastLook;
        float jumpFlash, mapFlash;
        Texture2D circleTex, ringTex;

        float S => GameManager.UiScale;
        Vector2 DefaultJoy => new Vector2(230f * S, 230f * S);
        Vector2 JumpCenter => new Vector2(Screen.width - 190f * S, 200f * S);
        Vector2 MapCenter => new Vector2(Screen.width - 380f * S, 140f * S);
        float JumpRadius => 95f * S;
        float MapRadius => 62f * S;

        void Awake()
        {
            Active = Application.isMobilePlatform;
            if (Application.isMobilePlatform)
            {
                // lighter rendering on phones: keep the same pipeline asset, just draw shadows less far
                if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                    urp.shadowDistance = Mathf.Min(urp.shadowDistance, 40f);
            }
        }

        void Start() { gm = FindFirstObjectByType<GameManager>(); }

        bool Playing => gm != null && !gm.Paused &&
                        (gm.CurrentState == GameManager.State.Playing || gm.CurrentState == GameManager.State.HasHeart);

        void Update()
        {
            Move = Vector2.zero; Look = Vector2.zero; JumpPressed = false; MapPressed = false;
            jumpFlash -= Time.unscaledDeltaTime; mapFlash -= Time.unscaledDeltaTime;
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts == null) return;

            foreach (TouchControl t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                Vector2 pos = t.position.ReadValue();
                if (t.press.wasPressedThisFrame)
                {
                    Active = true;
                    if (!Playing) continue;
                    if (Vector2.Distance(pos, JumpCenter) < JumpRadius * 1.15f) { JumpPressed = true; jumpFlash = 0.15f; continue; }
                    if (Vector2.Distance(pos, MapCenter) < MapRadius * 1.15f) { MapPressed = true; mapFlash = 0.15f; continue; }
                    if (pos.y > Screen.height - 240f * S) continue; // HUD strip (objective / pause / restart)
                    if (pos.x < Screen.width * 0.45f && joyId < 0) { joyId = id; joyOrigin = pos; joyPos = pos; }
                    else if (lookId < 0) { lookId = id; lastLook = pos; }
                }
                else if (t.press.isPressed)
                {
                    if (id == joyId) joyPos = pos;
                    if (id == lookId) { Look += (pos - lastLook) * lookSensitivity / Mathf.Max(0.5f, S); lastLook = pos; }
                }
                else if (t.press.wasReleasedThisFrame)
                {
                    if (id == joyId) joyId = -1;
                    if (id == lookId) lookId = -1;
                }
            }
            if (!Playing) { joyId = -1; lookId = -1; return; }
            if (joyId >= 0) Move = Vector2.ClampMagnitude((joyPos - joyOrigin) / (joystickRadius * S), 1f);
#endif
        }

        /// <summary>True during the frame a touch began inside a GUI-space rect (for menu buttons).</summary>
        public static bool TapBegan(Rect guiRect)
        {
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts == null) return false;
            foreach (TouchControl t in ts.touches)
            {
                if (!t.press.wasPressedThisFrame) continue;
                Vector2 p = t.position.ReadValue();
                if (guiRect.Contains(new Vector2(p.x, Screen.height - p.y))) return true;
            }
#endif
            return false;
        }

        // ---------------------------------------------------------------- drawing
        static Texture2D MakeCircle(int size, bool ring)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);
                    if (ring) a *= Mathf.Clamp01((d - (r - 6f)) + 1f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }

        void Circle(Vector2 screenCenter, float radius, Color c, Texture2D tex)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(screenCenter.x - radius, Screen.height - screenCenter.y - radius, radius * 2f, radius * 2f), tex);
            GUI.color = old;
        }

        void OnGUI()
        {
            if (!Active || !Playing) return;
            if (circleTex == null) { circleTex = MakeCircle(128, false); ringTex = MakeCircle(128, true); }
            GUI.depth = 10;
            float s = S;

            // joystick
            Vector2 baseC = joyId >= 0 ? joyOrigin : DefaultJoy;
            Vector2 knob = joyId >= 0 ? baseC + Vector2.ClampMagnitude(joyPos - joyOrigin, joystickRadius * s) : baseC;
            Circle(baseC, joystickRadius * s, new Color(0.16f, 0.1f, 0.28f, 0.35f), circleTex);
            Circle(baseC, joystickRadius * s, new Color(1f, 0.7f, 0.85f, 0.75f), ringTex);
            Circle(knob, 55f * s, new Color(1f, 0.55f, 0.75f, joyId >= 0 ? 0.95f : 0.7f), circleTex);

            // buttons
            var label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(30 * s) };
            label.normal.textColor = Color.white;
            Circle(JumpCenter, JumpRadius, new Color(1f, 0.5f, 0.72f, jumpFlash > 0 ? 1f : 0.75f), circleTex);
            Circle(JumpCenter, JumpRadius, new Color(1f, 0.9f, 0.95f, 0.9f), ringTex);
            GUI.Label(new Rect(JumpCenter.x - JumpRadius, Screen.height - JumpCenter.y - JumpRadius, JumpRadius * 2, JumpRadius * 2), "JUMP", label);

            label.fontSize = Mathf.RoundToInt(24 * s);
            Circle(MapCenter, MapRadius, new Color(0.4f, 0.3f, 0.65f, mapFlash > 0 ? 1f : 0.75f), circleTex);
            Circle(MapCenter, MapRadius, new Color(0.85f, 0.8f, 1f, 0.9f), ringTex);
            string mapText = gm.MapShowing || gm.MapCooldownLeft <= 0f ? "MAP" : Mathf.CeilToInt(gm.MapCooldownLeft) + "s";
            GUI.Label(new Rect(MapCenter.x - MapRadius, Screen.height - MapCenter.y - MapRadius, MapRadius * 2, MapRadius * 2), mapText, label);
        }
    }
}
