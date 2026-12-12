using System.Collections.Generic;
using UnityEngine;

namespace AnimeMaze
{
    /// <summary>
    /// Circular ("theta") maze: concentric rings of cells carved with a recursive backtracker.
    /// Builds curved hedge walls, stone pillars with glowing orbs and the floor as combined meshes.
    /// Entry and exit are openings in the outer ring; the hub in the middle holds the Heart.
    /// </summary>
    public class ThetaMaze : MonoBehaviour
    {
        [Header("Layout")]
        public int rings = 8;
        public float cellWidth = 4f;
        public float hubRadius = 6f;
        public float wallHeight = 4f;
        public float wallThickness = 0.7f;
        [Tooltip("Degrees. 270 = south (-Z), 90 = north (+Z)")]
        public float entryAngle = 270f;
        public float exitAngle = 90f;

        [Header("Generation")]
        public int seed = 2026;
        [Tooltip("Generate a brand-new layout every time Play is pressed")]
        public bool newMazeEachPlay = true;

        [Header("Materials")]
        public Material hedgeMaterial;
        public Material pillarMaterial;
        public Material floorMaterial;
        public Material orbMaterial;

        [Header("Details inside the maze")]
        public Material[] flowerMaterials;
        public Material bushMaterial;
        public Material lanternStoneMaterial;
        public Material lanternLightMaterial;
        public Material sparkleMaterial;

        public float OuterRadius => hubRadius + rings * cellWidth;
        public float EntryGateAngle => GateAngle(entryAngle);
        public float ExitGateAngle => GateAngle(exitAngle);

        int[] counts;
        bool[][] openIn;
        bool[][] openCW;
        int entryCell, exitCell;

        void Awake()
        {
            if (Application.isPlaying && newMazeEachPlay)
            {
                seed = Random.Range(1, 1000000);
                Generate();
            }
        }

        public static Vector3 Dir(float angleDeg)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        float RadiusAt(int boundary) => hubRadius + boundary * cellWidth;

        float GateAngle(float desired)
        {
            BuildCounts();
            int n = counts[rings];
            return (CellAt(rings, desired) + 0.5f) * 360f / n;
        }

        int CellAt(int r, float angleDeg)
        {
            int n = counts[r];
            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(angleDeg, 360f) / 360f * n), 0, n - 1);
        }

        [ContextMenu("Generate")]
        public void Generate()
        {
            ClearGenerated();
            var rng = new System.Random(seed);
            BuildCounts();
            Carve(rng);
            BuildGeometry();
        }

        void ClearGenerated()
        {
            var old = transform.Find("Generated");
            if (old == null) return;
            if (Application.isPlaying) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            else DestroyImmediate(old.gameObject);
        }

        void BuildCounts()
        {
            counts = new int[rings + 1];
            counts[0] = 1;
            for (int r = 1; r <= rings; r++)
            {
                float mid = hubRadius + (r - 0.5f) * cellWidth;
                float cells = 2f * Mathf.PI * mid / cellWidth;
                if (r == 1) counts[r] = Mathf.Max(4, Mathf.RoundToInt(cells / 4f) * 4);
                else counts[r] = counts[r - 1] * Mathf.Max(1, Mathf.RoundToInt(cells / counts[r - 1]));
            }
        }

        int Ratio(int r) => counts[r] / counts[r - 1];

        void Carve(System.Random rng)
        {
            openIn = new bool[rings + 1][];
            openCW = new bool[rings + 1][];
            var visited = new bool[rings + 1][];
            for (int r = 1; r <= rings; r++)
            {
                openIn[r] = new bool[counts[r]];
                openCW[r] = new bool[counts[r]];
                visited[r] = new bool[counts[r]];
            }

            var stack = new Stack<Vector2Int>();
            var start = new Vector2Int(rings, rng.Next(counts[rings]));
            visited[start.x][start.y] = true;
            stack.Push(start);
            var options = new List<Vector2Int>(8);

            while (stack.Count > 0)
            {
                var c = stack.Peek();
                int r = c.x, i = c.y, n = counts[r];
                options.Clear();
                TryAdd(options, visited, r, (i + 1) % n);
                TryAdd(options, visited, r, (i - 1 + n) % n);
                if (r >= 2) TryAdd(options, visited, r - 1, i / Ratio(r));
                if (r < rings)
                {
                    int k = Ratio(r + 1);
                    for (int j = 0; j < k; j++) TryAdd(options, visited, r + 1, i * k + j);
                }
                if (options.Count == 0) { stack.Pop(); continue; }
                var nx = options[rng.Next(options.Count)];
                Link(c, nx);
                visited[nx.x][nx.y] = true;
                stack.Push(nx);
            }

            // single doorway into the central hub
            openIn[1][rng.Next(counts[1])] = true;
            entryCell = CellAt(rings, entryAngle);
            exitCell = CellAt(rings, exitAngle);
        }

        // ---------------------------------------------------------------- path finding (tips + stats)

        /// <summary>Carve the layout for the current seed without building any geometry.</summary>
        public void GenerateLayout()
        {
            BuildCounts();
            Carve(new System.Random(seed));
        }

        public bool HasLayout => openIn != null;
        public Vector2Int HubCell => new Vector2Int(0, 0);
        public Vector2Int EntryCell => new Vector2Int(rings, entryCell);
        public Vector2Int ExitCell => new Vector2Int(rings, exitCell);

        /// <summary>Maze cell containing a world position (ring 0 = central hub; clamped to the outer ring).</summary>
        public Vector2Int CellOf(Vector3 world)
        {
            Vector3 p = world - transform.position;
            float d = new Vector2(p.x, p.z).magnitude;
            if (d < hubRadius) return HubCell;
            int r = Mathf.Clamp(Mathf.FloorToInt((d - hubRadius) / cellWidth) + 1, 1, rings);
            return new Vector2Int(r, CellAt(r, Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg));
        }

        float CellAngle(Vector2Int c) => (c.y + 0.5f) * Mathf.PI * 2f / counts[c.x];

        public Vector3 CellCenter(Vector2Int c)
        {
            if (c.x == 0) return transform.position;
            float a = CellAngle(c);
            return transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (hubRadius + (c.x - 0.5f) * cellWidth);
        }

        public void Neighbors(Vector2Int c, List<Vector2Int> list)
        {
            list.Clear();
            if (c.x == 0)
            {
                for (int i = 0; i < counts[1]; i++) if (openIn[1][i]) list.Add(new Vector2Int(1, i));
                return;
            }
            int r = c.x, idx = c.y, n = counts[r];
            if (openCW[r][idx]) list.Add(new Vector2Int(r, (idx + 1) % n));
            int prev = (idx - 1 + n) % n;
            if (openCW[r][prev]) list.Add(new Vector2Int(r, prev));
            if (openIn[r][idx]) list.Add(r == 1 ? HubCell : new Vector2Int(r - 1, idx / Ratio(r)));
            if (r < rings)
            {
                int k = Ratio(r + 1);
                for (int j = 0; j < k; j++) if (openIn[r + 1][idx * k + j]) list.Add(new Vector2Int(r + 1, idx * k + j));
            }
        }

        /// <summary>Shortest cell route between two cells (inclusive), or null.</summary>
        public List<Vector2Int> FindPath(Vector2Int from, Vector2Int to)
        {
            if (!HasLayout) return null;
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var q = new Queue<Vector2Int>();
            var nb = new List<Vector2Int>(6);
            prev[from] = from; q.Enqueue(from);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c == to) break;
                Neighbors(c, nb);
                foreach (var x in nb) if (!prev.ContainsKey(x)) { prev[x] = c; q.Enqueue(x); }
            }
            if (!prev.ContainsKey(to)) return null;
            var path = new List<Vector2Int> { to };
            while (path[path.Count - 1] != from) path.Add(prev[path[path.Count - 1]]);
            path.Reverse();
            return path;
        }

        /// <summary>World-space walking line through a cell route (bends through the doorways, follows ring arcs).</summary>
        public List<Vector3> PathPoints(List<Vector2Int> cells)
        {
            var pts = new List<Vector3>();
            if (cells == null || cells.Count == 0) return pts;
            pts.Add(CellCenter(cells[0]));
            for (int s = 1; s < cells.Count; s++)
            {
                Vector2Int a = cells[s - 1], b = cells[s];
                if (a.x == b.x && a.x > 0)
                {
                    float r = hubRadius + (a.x - 0.5f) * cellWidth;
                    float a0 = CellAngle(a), da = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, CellAngle(b) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    for (int k = 1; k < 4; k++)
                    {
                        float t = a0 + da * k / 4f;
                        pts.Add(transform.position + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * r);
                    }
                }
                else
                {
                    Vector2Int outer = a.x > b.x ? a : b;
                    float t = CellAngle(outer);
                    pts.Add(transform.position + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * RadiusAt(outer.x - 1));
                }
                pts.Add(CellCenter(b));
            }
            return pts;
        }

        public static float PolylineLength(List<Vector3> pts)
        {
            float len = 0f;
            for (int i = 1; i < pts.Count; i++) len += Vector3.Distance(pts[i - 1], pts[i]);
            return len;
        }

        /// <summary>Stats helper: metres walked by a blind explorer (random depth-first search with backtracking).</summary>
        public float ExplorerDistance(Vector2Int from, Vector2Int to, System.Random rng)
        {
            var seen = new HashSet<Vector2Int> { from };
            var stack = new Stack<Vector2Int>();
            stack.Push(from);
            var nb = new List<Vector2Int>(6);
            var pair = new List<Vector2Int>(2) { from, from };
            float dist = 0f;
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                if (c == to) break;
                Neighbors(c, nb);
                nb.RemoveAll(seen.Contains);
                if (nb.Count == 0)
                {
                    stack.Pop();
                    if (stack.Count > 0) { pair[0] = c; pair[1] = stack.Peek(); dist += PolylineLength(PathPoints(pair)); }
                    continue;
                }
                var nx = nb[rng.Next(nb.Count)];
                seen.Add(nx);
                pair[0] = c; pair[1] = nx; dist += PolylineLength(PathPoints(pair));
                stack.Push(nx);
            }
            return dist;
        }

        static void TryAdd(List<Vector2Int> list, bool[][] visited, int r, int i)
        {
            if (!visited[r][i]) list.Add(new Vector2Int(r, i));
        }

        void Link(Vector2Int a, Vector2Int b)
        {
            if (a.x == b.x)
            {
                int n = counts[a.x];
                if ((a.y + 1) % n == b.y) openCW[a.x][a.y] = true;
                else openCW[a.x][b.y] = true;
            }
            else if (b.x > a.x) openIn[b.x][b.y] = true;
            else openIn[a.x][a.y] = true;
        }

        static long Key(int boundary, int idx) => (long)boundary * 1000000L + idx;

        void BuildGeometry()
        {
            var root = new GameObject("Generated").transform;
            root.SetParent(transform, false);

            var walls = new MeshBuilder();
            var pillars = new MeshBuilder();
            var posts = new HashSet<long>();
            int fine = counts[rings];

            for (int r = 1; r <= rings; r++)
            {
                int n = counts[r];
                int f = fine / n;
                float step = Mathf.PI * 2f / n;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * step, a1 = (i + 1) * step;
                    int i0 = (i * f) % fine, i1 = ((i + 1) * f) % fine;
                    if (!openIn[r][i])
                    {
                        AddArc(walls, RadiusAt(r - 1), a0, a1);
                        posts.Add(Key(r - 1, i0)); posts.Add(Key(r - 1, i1));
                    }
                    if (!openCW[r][i])
                    {
                        AddRadial(walls, a1, RadiusAt(r - 1), RadiusAt(r));
                        posts.Add(Key(r - 1, i1)); posts.Add(Key(r, i1));
                    }
                    if (r == rings && i != entryCell && i != exitCell)
                    {
                        AddArc(walls, RadiusAt(r), a0, a1);
                        posts.Add(Key(r, i0)); posts.Add(Key(r, i1));
                    }
                }
            }

            float h = wallHeight;
            var orbs = new MeshBuilder();
            foreach (var key in posts)
            {
                int b = (int)(key / 1000000L);
                int idx = (int)(key % 1000000L);
                float ang = idx * Mathf.PI * 2f / fine;
                Vector3 p = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * RadiusAt(b);
                pillars.AddPrism(p, 0.5f, 0f, h + 0.2f, 8, ang);
                pillars.AddPrism(p, 0.66f, h + 0.2f, h + 0.42f, 8, ang);
                pillars.AddPrism(p, 0.3f, h + 0.42f, h + 0.56f, 8, ang);
                bool orb = b == rings || b == 0 || idx % Mathf.Max(1, fine / 8) == 0;
                if (orb) orbs.AddSphere(p + Vector3.up * (h + 0.82f), 0.22f, 10, 6);
            }

            var floor = new MeshBuilder();
            floor.AddDisc(Vector3.up * 0.01f, OuterRadius + 1.4f, 160);

            MakePart(root, "Hedge Walls", walls.ToMesh("MazeWalls"), hedgeMaterial, true, true);
            MakePart(root, "Stone Pillars", pillars.ToMesh("MazePillars"), pillarMaterial, true, true);
            MakePart(root, "Path Floor", floor.ToMesh("MazeFloor"), floorMaterial, true, false);
            if (orbs.VertexCount > 0) MakePart(root, "Glow Orbs", orbs.ToMesh("MazeOrbs"), orbMaterial, false, false);
            BuildDetails(root);
        }

        /// <summary>
        /// Small touches inside the corridors: flower clumps and little bushes along the hedge bases, fallen petals
        /// on the path, glowing stone lanterns in some dead ends, and fireflies drifting over the maze.
        /// </summary>
        void BuildDetails(Transform root)
        {
            var rng = new System.Random(seed * 31 + 7);
            float Rf(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            int nf = flowerMaterials != null ? flowerMaterials.Length : 0;
            var flowers = new MeshBuilder[Mathf.Max(1, nf)];
            for (int k = 0; k < flowers.Length; k++) flowers[k] = new MeshBuilder();
            var bushes = new MeshBuilder();
            var petals = new MeshBuilder();
            var lStone = new MeshBuilder();
            var lLight = new MeshBuilder();
            var nb = new List<Vector2Int>();
            float half = wallThickness * 0.5f;

            void Clump(Vector3 p, Vector3 along)
            {
                if (bushMaterial && rng.NextDouble() < 0.6)
                    bushes.AddSphere(p + Vector3.up * 0.18f, Rf(0.28f, 0.42f), 8, 5);
                var fb = flowers[rng.Next(flowers.Length)];
                int count = rng.Next(4, 9);
                for (int k = 0; k < count; k++)
                {
                    Vector3 q = p + along * Rf(-0.7f, 0.7f) + Vector3.Cross(Vector3.up, along) * Rf(-0.15f, 0.15f);
                    fb.AddSphere(q + Vector3.up * Rf(0.28f, 0.5f), Rf(0.08f, 0.14f), 6, 4);
                }
            }

            for (int r = 1; r <= rings; r++)
            {
                int n = counts[r];
                float step = Mathf.PI * 2f / n;
                float r0 = RadiusAt(r - 1), r1 = RadiusAt(r);
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * step, a1 = (i + 1) * step, am = (a0 + a1) * 0.5f;
                    Vector3 dm = new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am));
                    Vector3 tg = new Vector3(-Mathf.Sin(am), 0, Mathf.Cos(am));

                    // flowers at the inner hedge and at the clockwise hedge of this room
                    if (!openIn[r][i] && rng.NextDouble() < 0.4)
                    {
                        float a = Rf(a0 + 0.15f * step, a1 - 0.15f * step);
                        Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        Clump(d * (r0 + half + 0.35f), new Vector3(-d.z, 0, d.x));
                    }
                    if (!openCW[r][i] && rng.NextDouble() < 0.3)
                    {
                        Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                        Vector3 t1 = new Vector3(-d1.z, 0, d1.x);
                        Clump(d1 * Rf(r0 + 1f, r1 - 1f) - t1 * (half + 0.35f), d1);
                    }

                    // fallen petals on the path
                    if (nf > 0)
                    {
                        int pc = rng.Next(1, 5);
                        for (int k = 0; k < pc; k++)
                        {
                            float a = Rf(a0, a1), rr = Rf(r0 + half + 0.3f, r1 - half - 0.3f);
                            petals.AddDisc(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rr + Vector3.up * 0.03f, Rf(0.06f, 0.11f), 5);
                        }
                    }

                    // a little stone lantern glowing in some dead ends
                    nb.Clear();
                    Neighbors(new Vector2Int(r, i), nb);
                    if (r >= 2 && nb.Count == 1 && lanternStoneMaterial && rng.NextDouble() < 0.45)
                    {
                        Vector3 c = CellCenter(new Vector2Int(r, i));
                        Vector3 toOpen = (CellCenter(nb[0]) - c); toOpen.y = 0; toOpen.Normalize();
                        Vector3 p = c - toOpen * 0.9f; p.y = 0;
                        float rot = Rf(0f, Mathf.PI);
                        lStone.AddPrism(p, 0.34f, 0f, 0.16f, 4, rot);
                        lStone.AddPrism(p, 0.12f, 0.16f, 0.72f, 6, rot);
                        lStone.AddPrism(p, 0.3f, 0.72f, 0.8f, 4, rot);
                        lLight.AddPrism(p, 0.19f, 0.8f, 1.08f, 4, rot);
                        lStone.AddCone(p + Vector3.up * 1.08f, 4, 0.4f, 0.04f, 0.32f, true, true);
                        var col = new GameObject("Lantern Collider").AddComponent<BoxCollider>();
                        col.transform.SetParent(root, false);
                        col.transform.position = transform.TransformPoint(p + Vector3.up * 0.55f);
                        col.size = new Vector3(0.6f, 1.1f, 0.6f);
                    }
                }
            }

            for (int k = 0; k < nf; k++)
                if (flowers[k].VertexCount > 0) MakePart(root, "Hedge Flowers " + k, flowers[k].ToMesh("MazeFlowers" + k), flowerMaterials[k], false, false);
            if (bushes.VertexCount > 0) MakePart(root, "Hedge Bushes", bushes.ToMesh("MazeBushes"), bushMaterial, false, false);
            if (petals.VertexCount > 0) MakePart(root, "Fallen Petals", petals.ToMesh("MazePetals"), flowerMaterials[0], false, false);
            if (lStone.VertexCount > 0) MakePart(root, "Dead-end Lanterns", lStone.ToMesh("MazeLanterns"), lanternStoneMaterial, false, true);
            if (lLight.VertexCount > 0) MakePart(root, "Dead-end Lantern Lights", lLight.ToMesh("MazeLanternLights"), lanternLightMaterial ? lanternLightMaterial : orbMaterial, false, false);

            if (sparkleMaterial && Application.isPlaying) BuildFireflies(root);
        }

        void BuildFireflies(Transform root)
        {
            var go = new GameObject("Fireflies");
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * 1.6f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.65f, 0.85f));
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var em = ps.emission; em.rateOverTime = 45f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(OuterRadius * 1.9f, 1.8f, OuterRadius * 1.9f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.35f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = sparkleMaterial;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        static void MakePart(Transform parent, string name, Mesh mesh, Material mat, bool collider, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        void AddArc(MeshBuilder mb, float R, float a0, float a1)
        {
            float t = wallThickness * 0.5f;
            Vector3 up = Vector3.up * wallHeight;
            int seg = Mathf.Max(2, Mathf.CeilToInt(R * (a1 - a0) / 0.75f));
            for (int s = 0; s < seg; s++)
            {
                float b0 = Mathf.Lerp(a0, a1, (float)s / seg), b1 = Mathf.Lerp(a0, a1, (float)(s + 1) / seg);
                Vector3 d0 = new Vector3(Mathf.Cos(b0), 0, Mathf.Sin(b0));
                Vector3 d1 = new Vector3(Mathf.Cos(b1), 0, Mathf.Sin(b1));
                Vector3 o0 = d0 * (R + t), o1 = d1 * (R + t), i0 = d0 * (R - t), i1 = d1 * (R - t);
                mb.Quad(o0, o1, o1 + up, o0 + up, d0, d1, d1, d0, d0 + d1);
                mb.Quad(i0, i1, i1 + up, i0 + up, -d0, -d1, -d1, -d0, -(d0 + d1));
                mb.Quad(i0 + up, i1 + up, o1 + up, o0 + up, Vector3.up);
            }
        }

        void AddRadial(MeshBuilder mb, float ang, float r0, float r1)
        {
            Vector3 d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            Vector3 tg = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang));
            Vector3 ht = tg * (wallThickness * 0.5f);
            Vector3 up = Vector3.up * wallHeight;
            Vector3 a = d * r0 - ht, b = d * r1 - ht, c = d * r1 + ht, e = d * r0 + ht;
            mb.Quad(a, b, b + up, a + up, -tg);
            mb.Quad(e, c, c + up, e + up, tg);
            mb.Quad(a + up, b + up, c + up, e + up, Vector3.up);
            mb.Quad(b, c, c + up, b + up, d);
            mb.Quad(a, e, e + up, a + up, -d);
        }
    }
}
