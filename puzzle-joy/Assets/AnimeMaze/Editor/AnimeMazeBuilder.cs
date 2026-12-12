using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AnimeMaze.EditorTools
{
    /// <summary>Menu: Anime Maze > Build Scene. Generates textures, materials and the full playable scene.</summary>
    public static class AnimeMazeBuilder
    {
        const string Root = "Assets/AnimeMaze";
        const string TexDir = Root + "/Textures";
        const string MatDir = Root + "/Materials";
        const string MeshDir = Root + "/Meshes";
        const string SetDir = Root + "/Settings";
        const string ScenePath = Root + "/Scenes/AnimeMaze.unity";

        static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();
        static System.Random rng;
        static Mesh coneSmooth, cone4;

        static float R01() => (float)rng.NextDouble();
        static float Rand(float a, float b) => a + (b - a) * R01();

        [MenuItem("Anime Maze/Build Scene")]
        public static void BuildScene()
        {
            rng = new System.Random(7);
            EnsureFolders();
            var tex = GenerateTextures();
            CreateMaterials(tex);
            CreateMeshes();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = SetupLighting();

            var maze = BuildMaze();
            float R = maze.OuterRadius;
            var world = new GameObject("World").transform;
            BuildGround(world, R);
            BuildHub(world, maze);
            var heart = BuildHeart();
            BuildGate(world, maze, maze.EntryGateAngle, false, out var entryBarrier);
            BuildGate(world, maze, maze.ExitGateAngle, true, out var exitBarrier);
            BuildApproach(world, maze.EntryGateAngle, R);
            BuildApproach(world, maze.ExitGateAngle, R);
            BuildScenery(world, maze);
            BuildPetals(world);

            var player = BuildPlayer(maze, out var winBurst);
            var cam = BuildCamera(player);

            var gmGO = new GameObject("Game Manager");
            var gm = gmGO.AddComponent<GameManager>();
            gmGO.AddComponent<TouchControls>();
            gm.maze = maze;
            gm.player = player;
            gm.heart = heart;
            gm.entryBarrier = entryBarrier;
            gm.exitBarrier = exitBarrier;
            gm.winBurst = winBurst;

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) { urp.shadowDistance = 85f; EditorUtility.SetDirty(urp); }

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player.gameObject;
            Debug.Log("[AnimeMaze] Scene built: " + ScenePath);
        }

        // ================================================================ folders
        static void EnsureFolders()
        {
            foreach (var d in new[] { TexDir, MatDir, MeshDir, SetDir, Root + "/Scenes" })
                if (!AssetDatabase.IsValidFolder(d))
                {
                    var parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
                }
        }

        // ================================================================ textures
        static uint HashU(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
        static float Hash(int x, int y, int seed) => (HashU(x, y, seed) & 0xffffff) / 16777215f;
        static int Mod(int a, int m) => ((a % m) + m) % m;

        static float VNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int X0 = Mod(x0, period), X1 = Mod(x0 + 1, period), Y0 = Mod(y0, period), Y1 = Mod(y0 + 1, period);
            float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float s = 0, a = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                s += a * VNoise(u * period, v * period, period, seed + o * 31);
                norm += a; a *= 0.5f; period *= 2;
            }
            return s / norm;
        }

        class Canvas
        {
            public readonly int size;
            public readonly Color[] px;
            public Canvas(int s) { size = s; px = new Color[s * s]; }
            public void Blend(int x, int y, Color c, float a)
            {
                x = Mod(x, size); y = Mod(y, size);
                int i = y * size + x;
                px[i] = Color.Lerp(px[i], c, Mathf.Clamp01(a));
            }
            public void Disc(float cx, float cy, float r, System.Func<float, float, float, Color> shade)
            {
                int r0 = Mathf.CeilToInt(r + 1);
                for (int dy = -r0; dy <= r0; dy++)
                    for (int dx = -r0; dx <= r0; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                        if (d > 1.05f) continue;
                        float a = Mathf.Clamp01((1.05f - d) * 10f);
                        Blend(Mathf.RoundToInt(cx) + dx, Mathf.RoundToInt(cy) + dy, shade(d, dx / r, dy / r), a);
                    }
            }
        }

        static Dictionary<string, Texture2D> GenerateTextures()
        {
            var t = new Dictionary<string, Texture2D>();
            t["grass"] = Save(Grass(), "T_Grass", false);
            t["hedge"] = Save(Hedge(), "T_Hedge", false);
            t["stone"] = Save(Stone(), "T_Stone", false);
            t["path"] = Save(PathTiles(), "T_PathTiles", false);
            t["petal"] = Save(Petal(), "T_Petal", true);
            t["sparkle"] = Save(Sparkle(), "T_Sparkle", true);
            return t;
        }

        static Texture2D Save(Canvas c, string name, bool alpha)
        {
            var tex = new Texture2D(c.size, c.size, TextureFormat.RGBA32, false);
            tex.SetPixels(c.px);
            tex.Apply();
            string p = TexDir + "/" + name + ".png";
            File.WriteAllBytes(p, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            imp.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.alphaIsTransparency = alpha;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static Canvas Grass()
        {
            int S = 512; var c = new Canvas(S);
            Color dark = new Color(0.36f, 0.64f, 0.3f), light = new Color(0.52f, 0.8f, 0.38f), pale = new Color(0.66f, 0.88f, 0.45f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float n = Fbm(u, v, 4, 4, 11);
                    float n2 = Fbm(u, v, 8, 3, 23);
                    Color col = Color.Lerp(dark, light, Mathf.SmoothStep(0.3f, 0.7f, n));
                    col = Color.Lerp(col, pale, Mathf.SmoothStep(0.62f, 0.68f, n2) * 0.35f);
                    c.px[y * S + x] = col;
                }
            for (int k = 0; k < 4200; k++)
            {
                int x = rng.Next(S), y = rng.Next(S), len = rng.Next(4, 10);
                bool lighter = R01() > 0.45f;
                Color sc = lighter ? new Color(0.64f, 0.9f, 0.46f) : new Color(0.28f, 0.52f, 0.26f);
                float slant = Rand(-0.4f, 0.4f);
                for (int i = 0; i < len; i++) c.Blend(x + Mathf.RoundToInt(slant * i), y + i, sc, 0.45f * (1f - (float)i / len));
            }
            return c;
        }

        static Canvas Hedge()
        {
            int S = 512; var c = new Canvas(S);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = Fbm((float)x / S, (float)y / S, 4, 3, 5);
                    c.px[y * S + x] = Color.Lerp(new Color(0.16f, 0.38f, 0.24f), new Color(0.24f, 0.5f, 0.3f), n);
                }
            Color[] tops = { new Color(0.42f, 0.74f, 0.42f), new Color(0.36f, 0.68f, 0.4f), new Color(0.5f, 0.8f, 0.46f) };
            for (int k = 0; k < 1500; k++)
            {
                float cx = rng.Next(S), cy = rng.Next(S), r = Rand(5f, 12f);
                Color top = tops[rng.Next(tops.Length)];
                Color mid = Color.Lerp(top, new Color(0.22f, 0.46f, 0.3f), 0.45f);
                c.Disc(cx, cy, r, (d, dx, dy) =>
                {
                    Color col = Color.Lerp(top, mid, Mathf.SmoothStep(-0.2f, 0.4f, -dy));
                    return d > 0.82f ? Color.Lerp(col, new Color(0.14f, 0.32f, 0.22f), 0.55f) : col;
                });
            }
            for (int k = 0; k < 110; k++)
            {
                float cx = rng.Next(S), cy = rng.Next(S);
                Color pc = R01() > 0.5f ? new Color(1f, 0.74f, 0.86f) : new Color(1f, 0.97f, 0.98f);
                for (int p = 0; p < 5; p++)
                {
                    float a = p * Mathf.PI * 2f / 5f;
                    c.Disc(cx + Mathf.Cos(a) * 3.2f, cy + Mathf.Sin(a) * 3.2f, 2.6f, (d, dx, dy) => pc);
                }
                c.Disc(cx, cy, 1.6f, (d, dx, dy) => new Color(1f, 0.85f, 0.35f));
            }
            return c;
        }

        static Canvas Stone()
        {
            int S = 512; var c = new Canvas(S);
            int rows = 4, perRow = 2; int bh = S / rows, bw = S / perRow;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    int row = y / bh;
                    int xo = Mod(x + (row % 2) * bw / 2, S);
                    int col = xo / bw;
                    float tint = (Hash(col, row, 77) - 0.5f) * 0.06f;
                    float n = Fbm(u, v, 6, 4, 9);
                    Color baseC = new Color(0.95f + tint, 0.91f + tint, 0.85f + tint) * (0.93f + 0.1f * n);
                    int ly = y % bh, lx = xo % bw;
                    bool grout = ly < 4 || lx < 4;
                    if (grout) baseC = new Color(0.78f, 0.72f, 0.72f);
                    else if (ly > bh - 6) baseC *= 1.04f;
                    baseC.a = 1;
                    c.px[y * S + x] = baseC;
                }
            return c;
        }

        static Canvas PathTiles()
        {
            int S = 512; var c = new Canvas(S);
            int n = 4, ts = S / n; float rad = 16f, grout = 5f;
            Color[] tones = { new Color(0.96f, 0.89f, 0.8f), new Color(0.93f, 0.85f, 0.82f), new Color(0.92f, 0.88f, 0.78f), new Color(0.97f, 0.92f, 0.86f) };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int tx = x / ts, ty = y / ts;
                    float lx = x % ts + 0.5f, ly = y % ts + 0.5f;
                    float inner = ts * 0.5f - grout - rad;
                    float qx = Mathf.Max(Mathf.Abs(lx - ts * 0.5f) - inner, 0), qy = Mathf.Max(Mathf.Abs(ly - ts * 0.5f) - inner, 0);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - rad;
                    Color tone = tones[(int)(Hash(tx, ty, 3) * tones.Length) % tones.Length];
                    float nn = Fbm((float)x / S, (float)y / S, 8, 3, 41);
                    Color tile = tone * (0.94f + 0.09f * nn);
                    float edge = Mathf.Clamp01(-d / 6f);
                    tile = Color.Lerp(tile * 0.95f, tile, edge);
                    Color g = new Color(0.6f, 0.68f, 0.52f);
                    Color col = Color.Lerp(g, tile, Mathf.Clamp01(-d));
                    col.a = 1;
                    c.px[y * S + x] = col;
                }
            return c;
        }

        static Canvas Petal()
        {
            int S = 64; var c = new Canvas(S);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float px = (x + 0.5f) / S * 2 - 1, py = (y + 0.5f) / S * 2 - 1;
                    float e = (px * px) / (0.5f * 0.5f) + ((py + 0.05f) * (py + 0.05f)) / (0.9f * 0.9f);
                    float a = Mathf.Clamp01((1f - e) * 6f);
                    if (py > 0.55f && Mathf.Abs(px) < (py - 0.55f) * 0.8f) a = 0;
                    Color col = Color.Lerp(new Color(1f, 0.8f, 0.88f), Color.white, Mathf.Clamp01(1f - e));
                    col.a = a;
                    c.px[y * S + x] = col;
                }
            return c;
        }

        static Canvas Sparkle()
        {
            int S = 64; var c = new Canvas(S);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float px = (x + 0.5f) / S * 2 - 1, py = (y + 0.5f) / S * 2 - 1;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float glow = Mathf.Exp(-r * r * 9f);
                    float star = Mathf.Exp(-Mathf.Abs(px) * 22f) * Mathf.Exp(-Mathf.Abs(py) * 3f) + Mathf.Exp(-Mathf.Abs(py) * 22f) * Mathf.Exp(-Mathf.Abs(px) * 3f);
                    float a = Mathf.Clamp01(glow + star * 0.8f);
                    c.px[y * S + x] = new Color(1, 1, 1, a);
                }
            return c;
        }

        // ================================================================ materials
        static Material Mat(string name, string shader)
        {
            string p = MatDir + "/" + name + ".mat";
            var sh = Shader.Find(shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;
            M[name] = m;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Toon(string name, Color col, Color shade, Texture tex = null, float triScale = 0f, float outline = 0.015f,
            Color? outlineCol = null, float rim = 0.3f, Color? emission = null, float spec = 0f, float threshold = 0.05f)
        {
            var m = Mat(name, "AnimeMaze/Toon");
            m.SetColor("_BaseColor", col);
            m.SetColor("_ShadeColor", shade);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Triplanar", triScale > 0 ? 1 : 0);
            m.SetFloat("_TriScale", triScale > 0 ? triScale : 0.25f);
            m.SetFloat("_OutlineWidth", outline);
            m.SetColor("_OutlineColor", outlineCol ?? new Color(0.2f, 0.12f, 0.25f));
            m.SetFloat("_RimStrength", rim);
            m.SetColor("_EmissionColor", emission ?? Color.black);
            m.SetFloat("_SpecStrength", spec);
            m.SetFloat("_ShadeThreshold", threshold);
            m.enableInstancing = true;
            return m;
        }

        static void CreateMaterials(Dictionary<string, Texture2D> t)
        {
            Color coolShade = new Color(0.66f, 0.68f, 0.88f);
            Toon("Hedge", Color.white, new Color(0.6f, 0.68f, 0.86f), t["hedge"], 0.22f, 0.02f, new Color(0.08f, 0.2f, 0.14f), 0.25f);
            Toon("Pillar", Color.white, new Color(0.72f, 0.7f, 0.88f), t["stone"], 0.35f, 0.012f, new Color(0.32f, 0.22f, 0.28f), 0.2f);
            Toon("PathFloor", Color.white, coolShade, t["path"], 0.28f, 0f);
            Toon("Plaza", new Color(1f, 0.86f, 0.9f), coolShade, t["path"], 0.5f, 0f);
            Toon("Grass", new Color(0.86f, 0.93f, 0.84f),new Color(0.66f, 0.74f, 0.88f), t["grass"], 0.09f, 0f, null, 0.1f);
            Toon("Hill", new Color(0.92f, 1f, 0.92f), new Color(0.66f, 0.74f, 0.9f), t["grass"], 0.03f, 0f, null, 0.15f);
            Toon("Orb", new Color(1f, 0.72f, 0.85f), Color.white, null, 0, 0f, null, 0f, new Color(0.9f, 0.35f, 0.6f), 0, -1f);
            Toon("ToriiRed", new Color(0.93f, 0.25f, 0.2f), new Color(0.72f, 0.55f, 0.78f), null, 0, 0.02f, new Color(0.25f, 0.04f, 0.08f), 0.3f, null, 0.2f);
            Toon("ToriiBlack", new Color(0.2f, 0.15f, 0.22f), new Color(0.7f, 0.7f, 0.85f), null, 0, 0.02f, new Color(0.05f, 0.03f, 0.06f), 0.35f);
            Toon("ToriiWhite", new Color(0.99f, 0.97f, 0.94f), new Color(0.72f, 0.74f, 0.92f), null, 0, 0.02f, new Color(0.3f, 0.25f, 0.35f), 0.3f);
            Toon("Gold", new Color(1f, 0.8f, 0.36f), new Color(0.8f, 0.6f, 0.65f), null, 0, 0.02f, new Color(0.35f, 0.2f, 0.08f), 0.5f, new Color(0.15f, 0.1f, 0.02f), 0.7f);
            Toon("Trunk", new Color(0.46f, 0.31f, 0.3f), new Color(0.66f, 0.56f, 0.78f), null, 0, 0.022f, new Color(0.18f, 0.08f, 0.1f), 0.2f);
            Toon("Blossom", new Color(1f, 0.72f, 0.83f), new Color(0.86f, 0.64f, 0.88f), null, 0, 0.03f, new Color(0.45f, 0.18f, 0.35f), 0.45f, new Color(0.05f, 0.01f, 0.03f));
            Toon("Blossom2", new Color(1f, 0.86f, 0.92f), new Color(0.88f, 0.7f, 0.9f), null, 0, 0.03f, new Color(0.45f, 0.18f, 0.35f), 0.45f, new Color(0.05f, 0.02f, 0.04f));
            Toon("Mountain", new Color(0.52f, 0.62f, 0.92f), new Color(0.72f, 0.72f, 0.92f), null, 0, 0f, null, 0f);
            Toon("Snow", Color.white, new Color(0.76f, 0.8f, 0.96f), null, 0, 0f, null, 0f);
            Toon("Cloud", Color.white, new Color(0.84f, 0.85f, 0.98f), null, 0, 0f, null, 0.5f, new Color(0.08f, 0.08f, 0.1f), 0, -0.1f);
            Toon("LanternStone", new Color(0.86f, 0.84f, 0.82f), new Color(0.7f, 0.7f, 0.86f), t["stone"], 0.8f, 0.015f, new Color(0.25f, 0.2f, 0.25f), 0.2f);
            Toon("LanternLight", new Color(1f, 0.78f, 0.45f), Color.white, null, 0, 0f, null, 0f, new Color(1.6f, 0.85f, 0.25f), 0, -1f);
            Toon("Heart", new Color(1f, 0.32f, 0.55f), new Color(0.85f, 0.6f, 0.85f), null, 0, 0.02f, new Color(0.45f, 0.03f, 0.18f), 0.8f, new Color(1.1f, 0.18f, 0.45f), 0.9f);
            Toon("Bush", Color.white, new Color(0.6f, 0.68f, 0.86f), t["hedge"], 0.35f, 0.02f, new Color(0.08f, 0.2f, 0.14f), 0.25f);
            Toon("FlowerPink", new Color(1f, 0.62f, 0.78f), new Color(0.9f, 0.7f, 0.9f), null, 0, 0f, null, 0.3f);
            Toon("FlowerWhite", Color.white, new Color(0.8f, 0.82f, 0.95f), null, 0, 0f, null, 0.3f);
            Toon("FlowerYellow", new Color(1f, 0.88f, 0.42f), new Color(0.9f, 0.75f, 0.75f), null, 0, 0f, null, 0.3f);

            // character
            Toon("C_Skin", new Color(1f, 0.89f, 0.82f), new Color(0.98f, 0.77f, 0.8f), null, 0, 0.012f, new Color(0.5f, 0.28f, 0.28f), 0.25f, null, 0, -0.1f);
            Toon("C_Hair", new Color(0.6f, 0.5f, 0.95f), new Color(0.66f, 0.62f, 0.9f), null, 0, 0.012f, new Color(0.14f, 0.08f, 0.3f), 0.45f, null, 0.7f);
            Toon("C_Cloth", new Color(0.99f, 0.99f, 1f), new Color(0.72f, 0.74f, 0.93f), null, 0, 0.012f, new Color(0.25f, 0.22f, 0.4f), 0.25f);
            Toon("C_Skirt", new Color(0.2f, 0.27f, 0.58f), new Color(0.62f, 0.62f, 0.88f), null, 0, 0.012f, new Color(0.06f, 0.06f, 0.18f), 0.35f);
            Toon("C_Accent", new Color(0.96f, 0.26f, 0.36f), new Color(0.75f, 0.55f, 0.75f), null, 0, 0.01f, new Color(0.35f, 0.04f, 0.1f), 0.3f);
            Toon("C_Eye", new Color(0.4f, 0.22f, 0.72f), Color.white, null, 0, 0f, null, 0f, new Color(0.08f, 0.04f, 0.16f), 0, -1f);
            Toon("C_EyeWhite", Color.white, Color.white, null, 0, 0f, null, 0f, new Color(0.15f, 0.15f, 0.15f), 0, -1f);
            Toon("C_Blush", new Color(1f, 0.62f, 0.72f), Color.white, null, 0, 0f, null, 0f, new Color(0.1f, 0.03f, 0.05f), 0, -1f);
            Toon("C_Shoe", new Color(0.32f, 0.2f, 0.22f), new Color(0.7f, 0.65f, 0.85f), null, 0, 0.01f, new Color(0.1f, 0.05f, 0.06f), 0.3f, null, 0.5f);
            Toon("C_Sock", Color.white, new Color(0.74f, 0.76f, 0.94f), null, 0, 0.01f, new Color(0.25f, 0.22f, 0.4f), 0.2f);

            var barrier = Mat("Barrier", "AnimeMaze/Glow");
            barrier.SetColor("_Color", new Color(1f, 0.42f, 0.75f)); barrier.SetFloat("_Intensity", 1.3f);
            barrier.SetFloat("_StripeFreq", 5f); barrier.SetFloat("_FadeTop", 0.5f);
            var beam = Mat("HeartBeam", "AnimeMaze/Glow");
            beam.SetColor("_Color", new Color(1f, 0.55f, 0.8f)); beam.SetFloat("_Intensity", 0.35f);
            beam.SetFloat("_StripeFreq", 3f); beam.SetFloat("_StripeSpeed", 0.6f); beam.SetFloat("_FadeTop", 1f);

            var petal = Mat("Petal", "AnimeMaze/Particle");
            petal.SetTexture("_BaseMap", t["petal"]); petal.SetFloat("_Emission", 1.1f);
            var sparkle = Mat("Sparkle", "AnimeMaze/Particle");
            sparkle.SetTexture("_BaseMap", t["sparkle"]); sparkle.SetFloat("_Emission", 2.2f);

            var sky = Mat("Sky", "AnimeMaze/Sky");
            sky.SetColor("_HorizonColor", new Color(0.86f, 0.89f, 1f));
            AssetDatabase.SaveAssets();
        }

        static void CreateMeshes()
        {
            coneSmooth = SaveMesh(MeshUtil.Cone(32, 1f, 0f, 1f, false, false, "ConeSmooth"), "ConeSmooth");
            cone4 = SaveMesh(MeshUtil.Cone(4, 1f, 0f, 1f, true, true, "Roof4"), "Roof4");
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            string p = MeshDir + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        // ================================================================ lighting
        static Light SetupLighting()
        {
            var sunGO = new GameObject("Sun");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.88f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sunGO.transform.rotation = Quaternion.Euler(48f, -40f, 0f);

            var sky = M["Sky"];
            sky.SetVector("_SunDirection", -sunGO.transform.forward);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.82f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.9f, 0.85f, 0.92f);
            RenderSettings.ambientGroundColor = new Color(0.55f, 0.62f, 0.52f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.89f, 1f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 380f;

            string p = SetDir + "/AnimeVolume.asset";
            AssetDatabase.DeleteAsset(p);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, p);
            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(0.85f); bloom.scatter.Override(0.65f); bloom.tint.Override(new Color(1f, 0.9f, 0.96f));
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(16f); ca.contrast.Override(6f); ca.postExposure.Override(0.1f);
            var vig = prof.Add<Vignette>(true); vig.intensity.Override(0.2f); vig.color.Override(new Color(0.3f, 0.1f, 0.3f)); vig.smoothness.Override(0.5f);
            foreach (var comp in prof.components) AssetDatabase.AddObjectToAsset(comp, prof);
            EditorUtility.SetDirty(prof);

            var vgo = new GameObject("Global Volume");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = prof;
            return sun;
        }

        // ================================================================ helpers
        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, string mat,
            Vector3 euler = default, bool keepCollider = false, string name = null)
        {
            var g = GameObject.CreatePrimitive(type);
            if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name ?? type.ToString();
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = M[mat];
            return g;
        }

        static GameObject MeshObj(string name, Transform parent, Mesh mesh, string mat, Vector3 localPos, Vector3 scale, Vector3 euler = default)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = M[mat];
            return g;
        }

        static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static bool NearGate(float angDeg, float entry, float exit, float tol)
        {
            return Mathf.Abs(Mathf.DeltaAngle(angDeg, entry)) < tol || Mathf.Abs(Mathf.DeltaAngle(angDeg, exit)) < tol;
        }

        // ================================================================ maze & ground
        static ThetaMaze BuildMaze()
        {
            var go = new GameObject("Sakura Maze");
            var maze = go.AddComponent<ThetaMaze>();
            maze.hedgeMaterial = M["Hedge"];
            maze.pillarMaterial = M["Pillar"];
            maze.floorMaterial = M["PathFloor"];
            maze.orbMaterial = M["Orb"];
            maze.flowerMaterials = new[] { M["FlowerPink"], M["FlowerWhite"], M["FlowerYellow"] };
            maze.bushMaterial = M["Bush"];
            maze.lanternStoneMaterial = M["LanternStone"];
            maze.lanternLightMaterial = M["LanternLight"];
            maze.sparkleMaterial = M["Sparkle"];
            maze.Generate();
            return maze;
        }

        static void BuildGround(Transform world, float R)
        {
            var mb = new MeshBuilder();
            mb.AddDisc(Vector3.zero, 420f, 96);
            var mesh = SaveMesh(mb.ToMesh("Ground"), "Ground");
            var g = MeshObj("Grass Ground", world, mesh, "Grass", new Vector3(0, -0.02f, 0), Vector3.one);
            var box = g.AddComponent<BoxCollider>();
            box.center = new Vector3(0, -0.5f, 0);
            box.size = new Vector3(840, 1, 840);
            g.isStatic = true;
        }

        static void Lantern(Transform parent, Vector3 pos, float yaw, float scale = 1f)
        {
            var l = Group("Stone Lantern", parent);
            l.position = pos;
            l.rotation = Quaternion.Euler(0, yaw, 0);
            l.localScale = Vector3.one * scale;
            Prim(PrimitiveType.Cube, l, new Vector3(0, 0.12f, 0), new Vector3(0.6f, 0.24f, 0.6f), "LanternStone", default, true);
            Prim(PrimitiveType.Cylinder, l, new Vector3(0, 0.6f, 0), new Vector3(0.24f, 0.38f, 0.24f), "LanternStone");
            Prim(PrimitiveType.Cube, l, new Vector3(0, 1.02f, 0), new Vector3(0.52f, 0.08f, 0.52f), "LanternStone");
            Prim(PrimitiveType.Cube, l, new Vector3(0, 1.24f, 0), new Vector3(0.36f, 0.36f, 0.36f), "LanternLight");
            MeshObj("Roof", l, cone4, "LanternStone", new Vector3(0, 1.42f, 0), new Vector3(0.6f, 0.38f, 0.6f), new Vector3(0, 45, 0));
            Prim(PrimitiveType.Sphere, l, new Vector3(0, 1.86f, 0), Vector3.one * 0.14f, "LanternStone");
        }

        static void BuildHub(Transform world, ThetaMaze maze)
        {
            var hub = Group("Heart Shrine", world);
            float hr = maze.hubRadius - maze.wallThickness * 0.5f;
            Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0.02f, 0), new Vector3(hr * 2f, 0.02f, hr * 2f), "Pillar");
            Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0.035f, 0), new Vector3(hr * 2f - 1.2f, 0.02f, hr * 2f - 1.2f), "Plaza");
            Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.45f, 1.6f), "Pillar", default, true, "Pedestal");
            Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0.93f, 0), new Vector3(1.9f, 0.05f, 1.9f), "Gold");
            var beam = Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 26f, 0), new Vector3(1.5f, 26f, 1.5f), "HeartBeam", default, false, "Light Beam");
            beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                Lantern(hub, ThetaMaze.Dir(a) * 3.1f, -a + 90f, 0.8f);
            }
        }

        static Transform BuildHeart()
        {
            var h = new GameObject("Sakura Heart").transform;
            h.position = new Vector3(0, 2.25f, 0);
            var f = h.gameObject.AddComponent<Floaty>();
            f.bobHeight = 0.22f; f.spinSpeed = 70f;
            Prim(PrimitiveType.Sphere, h, new Vector3(-0.2f, 0.12f, 0), new Vector3(0.58f, 0.58f, 0.42f), "Heart");
            Prim(PrimitiveType.Sphere, h, new Vector3(0.2f, 0.12f, 0), new Vector3(0.58f, 0.58f, 0.42f), "Heart");
            Prim(PrimitiveType.Cube, h, new Vector3(0, -0.12f, 0), new Vector3(0.58f, 0.58f, 0.36f), "Heart", new Vector3(0, 0, 45));

            var ps = new GameObject("Heart Sparkles").AddComponent<ParticleSystem>();
            ps.transform.SetParent(h, false);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.85f), Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 16f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.8f;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = M["Sparkle"];
            return h;
        }

        static void BuildGate(Transform world, ThetaMaze maze, float angle, bool isExit, out GameObject barrier)
        {
            float R = maze.OuterRadius;
            Vector3 d = ThetaMaze.Dir(angle);
            var g = Group(isExit ? "Exit Gate" : "Entry Gate", world);
            g.position = d * (R + 2.2f);
            g.rotation = Quaternion.LookRotation(d);
            string post = isExit ? "ToriiWhite" : "ToriiRed";
            string beam = isExit ? "Gold" : "ToriiBlack";

            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cylinder, g, new Vector3(2.4f * s, 2.2f, 0), new Vector3(0.55f, 2.2f, 0.55f), post, default, true);
                Prim(PrimitiveType.Cube, g, new Vector3(2.4f * s, 0.18f, 0), new Vector3(0.85f, 0.36f, 0.85f), beam);
                Prim(PrimitiveType.Cube, g, new Vector3(3.55f * s, 4.66f, 0), new Vector3(1.3f, 0.32f, 0.78f), beam, new Vector3(0, 0, 9f * s));
            }
            Prim(PrimitiveType.Cube, g, new Vector3(0, 4.55f, 0), new Vector3(6.0f, 0.34f, 0.78f), beam);
            Prim(PrimitiveType.Cube, g, new Vector3(0, 4.25f, 0), new Vector3(6.0f, 0.3f, 0.55f), post);
            Prim(PrimitiveType.Cube, g, new Vector3(0, 3.5f, 0), new Vector3(5.6f, 0.26f, 0.36f), post);
            Prim(PrimitiveType.Cube, g, new Vector3(0, 3.88f, 0), new Vector3(0.26f, 0.64f, 0.3f), post);
            Prim(PrimitiveType.Cube, g, new Vector3(0, 3.88f, 0), new Vector3(1.9f, 0.56f, 0.32f), beam);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var textMat = Mat("SignText", "AnimeMaze/Text");
            textMat.SetTexture("_MainTex", font.material.mainTexture);
            for (int side = 0; side < 2; side++)
            {
                var tgo = new GameObject("Sign");
                tgo.transform.SetParent(g, false);
                tgo.transform.localPosition = new Vector3(0, 3.88f, side == 0 ? 0.18f : -0.18f);
                tgo.transform.localEulerAngles = new Vector3(0, side == 0 ? 180f : 0f, 0);
                var tm = tgo.AddComponent<TextMesh>();
                tm.text = isExit ? "EXIT" : "ENTRY";
                tm.font = font;
                tm.fontSize = 64;
                tm.characterSize = 0.065f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontStyle = FontStyle.Bold;
                tm.color = isExit ? new Color(0.45f, 0.25f, 0.1f) : new Color(1f, 0.85f, 0.5f);
                tgo.GetComponent<MeshRenderer>().sharedMaterial = textMat;
            }

            Lantern(g, g.TransformPoint(new Vector3(-3.6f, 0, 1.2f)), angle, 1f);
            Lantern(g, g.TransformPoint(new Vector3(3.6f, 0, 1.2f)), angle, 1f);

            barrier = Prim(PrimitiveType.Cube, world, d * R + Vector3.up * 1.7f, new Vector3(4.4f, 3.4f, 0.12f), "Barrier",
                new Vector3(0, Quaternion.LookRotation(d).eulerAngles.y, 0), true, isExit ? "Exit Seal" : "Entry Seal");
            barrier.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildApproach(Transform world, float angle, float R)
        {
            var path = Group("Stepping Stones", world);
            Vector3 d = ThetaMaze.Dir(angle);
            Vector3 tg = new Vector3(-d.z, 0, d.x);
            for (float r = R + 0.8f; r < R + 14f; r += 1.25f)
            {
                Vector3 p = d * r + tg * Rand(-0.35f, 0.35f) + Vector3.up * 0.01f;
                Prim(PrimitiveType.Cylinder, path, p, new Vector3(Rand(1.1f, 1.4f), 0.03f, Rand(0.9f, 1.15f)), "Pillar", new Vector3(0, Rand(0, 180), 0));
            }
            Lantern(world, d * (R + 8f) + tg * 2.4f, angle);
            Lantern(world, d * (R + 8f) - tg * 2.4f, angle);
            Lantern(world, d * (R + 12.5f) + tg * 2.4f, angle);
            Lantern(world, d * (R + 12.5f) - tg * 2.4f, angle);
        }

        // ================================================================ scenery
        static void Tree(Transform parent, Vector3 pos, float scale)
        {
            var t = Group("Sakura Tree", parent);
            t.position = pos;
            t.rotation = Quaternion.Euler(0, Rand(0, 360), 0);
            t.localScale = Vector3.one * scale;
            Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.6f, 0), new Vector3(0.55f, 1.6f, 0.55f), "Trunk", new Vector3(0, 0, Rand(-5, 5)), true);
            Prim(PrimitiveType.Cylinder, t, new Vector3(0.6f, 3.3f, 0), new Vector3(0.26f, 1.1f, 0.26f), "Trunk", new Vector3(0, 0, -40));
            Prim(PrimitiveType.Cylinder, t, new Vector3(-0.55f, 3.4f, 0.2f), new Vector3(0.24f, 1.0f, 0.24f), "Trunk", new Vector3(10, 0, 38));
            Prim(PrimitiveType.Sphere, t, new Vector3(0, 4.9f, 0), Vector3.one * Rand(3.0f, 3.6f), "Blossom");
            int n = rng.Next(6, 9);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + Rand(-0.3f, 0.3f);
                float r = Rand(1.4f, 2.1f);
                Vector3 p = new Vector3(Mathf.Cos(a) * r, Rand(3.9f, 5.4f), Mathf.Sin(a) * r);
                Prim(PrimitiveType.Sphere, t, p, Vector3.one * Rand(1.8f, 2.6f), i % 2 == 0 ? "Blossom2" : "Blossom");
            }
        }

        static void BuildScenery(Transform world, ThetaMaze maze)
        {
            float R = maze.OuterRadius;
            float ea = maze.EntryGateAngle, xa = maze.ExitGateAngle;

            var trees = Group("Sakura Trees", world);
            int placed = 0, guard = 0;
            var pts = new List<Vector3>();
            while (placed < 46 && guard++ < 2000)
            {
                float ang = Rand(0, 360);
                float r = placed < 30 ? Rand(R + 6f, R + 22f) : Rand(R + 26f, R + 55f);
                if (NearGate(ang, ea, xa, 16f)) continue;
                Vector3 p = ThetaMaze.Dir(ang) * r;
                bool ok = true;
                foreach (var q in pts) if (Vector3.Distance(p, q) < 7f) { ok = false; break; }
                if (!ok) continue;
                pts.Add(p);
                Tree(trees, p, placed < 30 ? Rand(0.9f, 1.25f) : Rand(1.2f, 1.7f));
                placed++;
            }

            var bushes = Group("Bushes", world);
            for (int i = 0; i < 40; i++)
            {
                float ang = Rand(0, 360);
                if (NearGate(ang, ea, xa, 8f)) continue;
                Vector3 p = ThetaMaze.Dir(ang) * Rand(R + 3.5f, R + 30f);
                var b = Group("Bush", bushes);
                b.position = p;
                int k = rng.Next(2, 4);
                for (int j = 0; j < k; j++)
                    Prim(PrimitiveType.Sphere, b, new Vector3(Rand(-0.8f, 0.8f), Rand(0.3f, 0.6f), Rand(-0.8f, 0.8f)), new Vector3(1, 0.8f, 1) * Rand(1.1f, 1.7f), "Bush");
            }

            // flowers combined into three meshes
            var pink = new MeshBuilder(); var white = new MeshBuilder(); var yellow = new MeshBuilder();
            for (int i = 0; i < 170; i++)
            {
                float ang = Rand(0, 360);
                Vector3 c = ThetaMaze.Dir(ang) * Rand(R + 2.5f, R + 48f);
                if (NearGate(ang, ea, xa, 4f)) continue;
                int k = rng.Next(4, 9);
                var mb = i % 3 == 0 ? pink : i % 3 == 1 ? white : yellow;
                for (int j = 0; j < k; j++)
                    mb.AddSphere(c + new Vector3(Rand(-0.9f, 0.9f), Rand(0.12f, 0.22f), Rand(-0.9f, 0.9f)), Rand(0.1f, 0.16f), 6, 4);
            }
            var fl = Group("Flowers", world);
            MeshObj("Pink Flowers", fl, SaveMesh(pink.ToMesh("FlowersPink"), "FlowersPink"), "FlowerPink", Vector3.zero, Vector3.one);
            MeshObj("White Flowers", fl, SaveMesh(white.ToMesh("FlowersWhite"), "FlowersWhite"), "FlowerWhite", Vector3.zero, Vector3.one);
            MeshObj("Yellow Flowers", fl, SaveMesh(yellow.ToMesh("FlowersYellow"), "FlowersYellow"), "FlowerYellow", Vector3.zero, Vector3.one);

            var hills = Group("Hills", world);
            for (int i = 0; i < 16; i++)
            {
                float ang = i * 22.5f + Rand(-6, 6);
                var h = Prim(PrimitiveType.Sphere, hills, ThetaMaze.Dir(ang) * Rand(95f, 150f) + Vector3.down * 3f,
                    new Vector3(Rand(50, 80), Rand(12, 24), Rand(50, 80)), "Hill", new Vector3(0, Rand(0, 180), 0));
                h.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var mountains = Group("Mountains", world);
            for (int i = 0; i < 20; i++)
            {
                float ang = i * 18f + Rand(-7, 7);
                float H = Rand(60, 130), Rb = Rand(55, 90);
                Vector3 p = ThetaMaze.Dir(ang) * Rand(230f, 320f) + Vector3.down * 2f;
                var m = MeshObj("Mountain", mountains, coneSmooth, "Mountain", p, new Vector3(Rb, H, Rb));
                m.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var s = MeshObj("Snowcap", mountains, coneSmooth, "Snow", p + Vector3.up * H * 0.68f, new Vector3(Rb * 0.34f, H * 0.33f, Rb * 0.34f));
                s.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var clouds = Group("Clouds", world);
            for (int i = 0; i < 12; i++)
            {
                var c = Group("Cloud", clouds);
                c.position = ThetaMaze.Dir(Rand(0, 360)) * Rand(70f, 220f) + Vector3.up * Rand(50f, 85f);
                c.gameObject.AddComponent<Drift>().degreesPerSecond = Rand(0.3f, 0.8f);
                int k = rng.Next(5, 8);
                for (int j = 0; j < k; j++)
                {
                    float sz = Rand(8f, 15f);
                    var s = Prim(PrimitiveType.Sphere, c, new Vector3(Rand(-14f, 14f), Rand(-1f, 3f), Rand(-6f, 6f)), new Vector3(sz, sz * 0.7f, sz), "Cloud");
                    s.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static void BuildPetals(Transform world)
        {
            var go = new GameObject("Sakura Petals");
            go.transform.SetParent(world, false);
            go.transform.position = Vector3.up * 22f;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 16f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.84f), new Color(1f, 0.93f, 0.96f));
            main.gravityModifier = 0.02f;
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 170f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(110f, 2f, 110f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.1f, -0.6f);
            vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.25f; noise.scrollSpeed = 0.2f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = M["Petal"];
            r.renderMode = ParticleSystemRenderMode.Billboard;
        }

        // ================================================================ player & camera
        static PlayerController BuildPlayer(ThetaMaze maze, out ParticleSystem winBurst)
        {
            float a = maze.EntryGateAngle;
            Vector3 d = ThetaMaze.Dir(a);
            var p = new GameObject("Player");
            p.tag = "Player";
            p.transform.position = d * (maze.OuterRadius + 10f);
            p.transform.rotation = Quaternion.LookRotation(-d);

            var cc = p.AddComponent<CharacterController>();
            cc.height = 1.7f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.87f, 0);
            cc.slopeLimit = 50f; cc.stepOffset = 0.35f; cc.skinWidth = 0.04f;

            var chibi = p.AddComponent<ChibiCharacter>();
            chibi.skin = M["C_Skin"]; chibi.hair = M["C_Hair"]; chibi.cloth = M["C_Cloth"]; chibi.skirt = M["C_Skirt"];
            chibi.accent = M["C_Accent"]; chibi.eye = M["C_Eye"]; chibi.eyeWhite = M["C_EyeWhite"]; chibi.blush = M["C_Blush"];
            chibi.shoe = M["C_Shoe"]; chibi.sock = M["C_Sock"];
            chibi.Build();

            var pc = p.AddComponent<PlayerController>();
            pc.boundaryRadius = maze.OuterRadius + 24f;

            var ps = new GameObject("Win Burst").AddComponent<ParticleSystem>();
            ps.transform.SetParent(p.transform, false);
            ps.transform.localPosition = Vector3.up * 1.2f;
            ps.transform.localEulerAngles = new Vector3(-90, 0, 0);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.8f), new Color(1f, 0.95f, 0.6f));
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 160), new ParticleSystem.Burst(0.4f, 120) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.3f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = M["Sparkle"];
            winBurst = ps;
            return pc;
        }

        static OrbitCamera BuildCamera(PlayerController player)
        {
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 800f;
            camGO.AddComponent<AudioListener>();
            var data = camGO.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var orbit = camGO.AddComponent<OrbitCamera>();
            orbit.target = player.transform;
            orbit.SnapBehindTarget();
            player.cameraTransform = camGO.transform;
            return orbit;
        }
    }
}
