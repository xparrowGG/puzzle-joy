using System.Collections.Generic;
using UnityEngine;

namespace AnimeMaze
{
    /// <summary>
    /// Shows one stretch of the route as a line of glowing petal-orbs that pop in one after another,
    /// bob gently and fade away after a while. Used by the TIP feature.
    /// </summary>
    public class TipTrail : MonoBehaviour
    {
        public Material orbMaterial;
        public float spacing = 1.5f;
        public float lifetime = 18f;
        public float height = 0.8f;

        readonly List<Transform> orbs = new List<Transform>();
        readonly List<Vector3> spots = new List<Vector3>();
        Transform goal;
        float age = 999f;

        public bool Showing => age < lifetime;

        Material trailMat;
        static Mesh orbMesh;

        Material TrailMaterial()
        {
            if (trailMat || !orbMaterial) return trailMat ? trailMat : orbMaterial;
            trailMat = new Material(orbMaterial) { name = "Tip Trail Orb" };
            // saturated hot-pink with strong glow so it stands out on the pale path tiles
            if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", new Color(1f, 0.32f, 0.62f));
            if (trailMat.HasProperty("_ShadeColor")) trailMat.SetColor("_ShadeColor", new Color(0.9f, 0.2f, 0.5f));
            if (trailMat.HasProperty("_EmissionColor")) trailMat.SetColor("_EmissionColor", new Color(1f, 0.25f, 0.6f) * 1.8f);
            if (trailMat.HasProperty("_RimColor")) trailMat.SetColor("_RimColor", Color.white);
            if (trailMat.HasProperty("_OutlineWidth")) trailMat.SetFloat("_OutlineWidth", 0f);
            return trailMat;
        }

        Transform MakeOrb(float size)
        {
            // own sphere mesh (CreatePrimitive would try to add a SphereCollider, which WebGL strips)
            if (!orbMesh) { var mb = new MeshBuilder(); mb.AddSphere(Vector3.zero, 0.5f, 16, 10); orbMesh = mb.ToMesh("TipOrb"); }
            var go = new GameObject("Tip Orb");
            go.AddComponent<MeshFilter>().sharedMesh = orbMesh;
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = TrailMaterial();
            if (mat) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>Lay orbs along a world-space polyline.</summary>
        public void Show(List<Vector3> line)
        {
            spots.Clear();
            if (line == null || line.Count < 2) return;
            float carry = spacing * 0.6f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector3 a = line[i - 1], b = line[i];
                float seg = Vector3.Distance(a, b);
                while (carry <= seg) { spots.Add(Vector3.Lerp(a, b, carry / seg)); carry += spacing; }
                carry -= seg;
            }
            spots.Add(line[line.Count - 1]);

            while (orbs.Count < spots.Count) orbs.Add(MakeOrb(0.62f));
            if (!goal) goal = MakeOrb(1.3f);
            for (int i = 0; i < orbs.Count; i++) orbs[i].gameObject.SetActive(false);
            age = 0f;
        }

        public void Hide()
        {
            age = 999f;
            foreach (var o in orbs) o.gameObject.SetActive(false);
            if (goal) goal.gameObject.SetActive(false);
        }

        void Update()
        {
            if (age >= lifetime) return;
            age += Time.deltaTime;
            if (age >= lifetime) { Hide(); return; }

            float fade = Mathf.Clamp01((lifetime - age) / 2f);
            for (int i = 0; i < spots.Count; i++)
            {
                float appear = Mathf.Clamp01((age - i * 0.05f) * 4f); // pop in one after another
                bool on = appear > 0f && fade > 0f;
                orbs[i].gameObject.SetActive(on);
                if (!on) continue;
                float wave = Mathf.Sin(Time.time * 4f - i * 0.45f);
                orbs[i].position = spots[i] + Vector3.up * (height + wave * 0.12f);
                orbs[i].localScale = Vector3.one * 0.62f * appear * fade * (1f + wave * 0.15f);
            }

            bool goalOn = spots.Count > 0 && age > spots.Count * 0.05f;
            goal.gameObject.SetActive(goalOn);
            if (goalOn)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.18f;
                goal.position = spots[spots.Count - 1] + Vector3.up * (height + 0.9f + Mathf.Sin(Time.time * 2.5f) * 0.2f);
                goal.localScale = Vector3.one * 1.3f * pulse * fade;
            }
        }
    }
}
