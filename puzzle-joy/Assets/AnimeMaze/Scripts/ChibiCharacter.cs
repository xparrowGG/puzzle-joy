using UnityEngine;

namespace AnimeMaze
{
    /// <summary>
    /// Builds a chibi anime girl (sailor uniform, twin tails, big eyes) from primitives and
    /// animates her procedurally: walk/run cycle, idle breathing, blinking, hair sway, jump pose, landing squash.
    /// </summary>
    public class ChibiCharacter : MonoBehaviour
    {
        [Header("Materials")]
        public Material skin, hair, cloth, skirt, accent, eye, eyeWhite, blush, shoe, sock;

        [Header("Rig (filled by Build)")]
        public Transform root, hips, torso, head, legL, legR, armL, armR, tailL, tailR, eyeL, eyeR, ahoge;

        [Header("Motion input (set by PlayerController)")]
        public float moveAmount;
        public bool grounded = true;
        public float verticalVelocity;

        float phase, speedSm, airBlend, blinkTimer = 2.5f, blinkT = -1f, landT = -1f, celebrateT = -1f;
        bool wasGrounded = true;

        public void Celebrate() { celebrateT = 0f; }

        // ---------------------------------------------------------------- build
        public void Build()
        {
            var old = transform.Find("Model");
            if (old) Kill(old.gameObject);

            var model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            root = Node("Root", model, Vector3.zero);
            hips = Node("Hips", root, new Vector3(0, 0.57f, 0));

            // legs
            legL = Node("LegL", hips, new Vector3(-0.11f, 0, 0));
            legR = Node("LegR", hips, new Vector3(0.11f, 0, 0));
            foreach (var leg in new[] { legL, legR })
            {
                Part(PrimitiveType.Capsule, leg, new Vector3(0, -0.14f, 0), new Vector3(0.145f, 0.14f, 0.145f), skin);
                Part(PrimitiveType.Capsule, leg, new Vector3(0, -0.32f, 0), new Vector3(0.155f, 0.15f, 0.155f), sock);
                Part(PrimitiveType.Sphere, leg, new Vector3(0, -0.5f, 0.04f), new Vector3(0.17f, 0.13f, 0.26f), shoe);
            }

            // pleated skirt
            var sk = new GameObject("Skirt");
            sk.transform.SetParent(hips, false);
            sk.transform.localPosition = new Vector3(0, -0.2f, 0);
            sk.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Cone(14, 0.36f, 0.19f, 0.34f, true, true, "ChibiSkirt");
            sk.AddComponent<MeshRenderer>().sharedMaterial = skirt;

            // torso
            torso = Node("Torso", hips, new Vector3(0, 0.1f, 0));
            Part(PrimitiveType.Capsule, torso, new Vector3(0, 0.2f, 0), new Vector3(0.3f, 0.2f, 0.25f), cloth);
            Part(PrimitiveType.Cube, torso, new Vector3(0, 0.36f, -0.09f), new Vector3(0.36f, 0.035f, 0.22f), skirt, new Vector3(-25, 0, 0));
            Part(PrimitiveType.Cube, torso, new Vector3(-0.07f, 0.33f, 0.1f), new Vector3(0.14f, 0.03f, 0.08f), skirt, new Vector3(0, 0, -35));
            Part(PrimitiveType.Cube, torso, new Vector3(0.07f, 0.33f, 0.1f), new Vector3(0.14f, 0.03f, 0.08f), skirt, new Vector3(0, 0, 35));
            Part(PrimitiveType.Sphere, torso, new Vector3(0, 0.3f, 0.135f), new Vector3(0.08f, 0.07f, 0.05f), accent);
            Part(PrimitiveType.Sphere, torso, new Vector3(-0.07f, 0.3f, 0.13f), new Vector3(0.12f, 0.07f, 0.05f), accent, new Vector3(0, 0, 20));
            Part(PrimitiveType.Sphere, torso, new Vector3(0.07f, 0.3f, 0.13f), new Vector3(0.12f, 0.07f, 0.05f), accent, new Vector3(0, 0, -20));
            Part(PrimitiveType.Cube, torso, new Vector3(-0.03f, 0.22f, 0.14f), new Vector3(0.045f, 0.13f, 0.02f), accent, new Vector3(0, 0, -8));
            Part(PrimitiveType.Cube, torso, new Vector3(0.03f, 0.22f, 0.14f), new Vector3(0.045f, 0.13f, 0.02f), accent, new Vector3(0, 0, 8));

            // arms
            armL = Node("ArmL", torso, new Vector3(-0.19f, 0.33f, 0));
            armR = Node("ArmR", torso, new Vector3(0.19f, 0.33f, 0));
            foreach (var arm in new[] { armL, armR })
            {
                Part(PrimitiveType.Sphere, arm, new Vector3(0, -0.04f, 0), Vector3.one * 0.17f, cloth);
                Part(PrimitiveType.Capsule, arm, new Vector3(0, -0.18f, 0), new Vector3(0.09f, 0.14f, 0.09f), skin);
                Part(PrimitiveType.Sphere, arm, new Vector3(0, -0.33f, 0), Vector3.one * 0.105f, skin);
            }

            // head
            head = Node("Head", torso, new Vector3(0, 0.4f, 0));
            Part(PrimitiveType.Capsule, head, new Vector3(0, 0.03f, 0), new Vector3(0.08f, 0.05f, 0.08f), skin);
            Part(PrimitiveType.Sphere, head, new Vector3(0, 0.3f, 0), Vector3.one * 0.62f, skin);
            Part(PrimitiveType.Sphere, head, new Vector3(0, 0.34f, -0.05f), new Vector3(0.68f, 0.68f, 0.66f), hair);
            Part(PrimitiveType.Sphere, head, new Vector3(0, 0.47f, 0.09f), new Vector3(0.63f, 0.28f, 0.48f), hair);
            Part(PrimitiveType.Capsule, head, new Vector3(-0.13f, 0.39f, 0.26f), new Vector3(0.09f, 0.08f, 0.06f), hair, new Vector3(-15, 0, 18));
            Part(PrimitiveType.Capsule, head, new Vector3(0.0f, 0.38f, 0.29f), new Vector3(0.09f, 0.085f, 0.06f), hair, new Vector3(-15, 0, 0));
            Part(PrimitiveType.Capsule, head, new Vector3(0.13f, 0.39f, 0.26f), new Vector3(0.09f, 0.08f, 0.06f), hair, new Vector3(-15, 0, -18));
            Part(PrimitiveType.Capsule, head, new Vector3(-0.265f, 0.18f, 0.1f), new Vector3(0.1f, 0.17f, 0.1f), hair, new Vector3(0, 0, -6));
            Part(PrimitiveType.Capsule, head, new Vector3(0.265f, 0.18f, 0.1f), new Vector3(0.1f, 0.17f, 0.1f), hair, new Vector3(0, 0, 6));

            ahoge = Node("Ahoge", head, new Vector3(0, 0.64f, 0.03f));
            Part(PrimitiveType.Capsule, ahoge, new Vector3(0, 0.06f, 0.03f), new Vector3(0.035f, 0.07f, 0.035f), hair, new Vector3(35, 0, 0));

            tailL = Node("TailL", head, new Vector3(-0.3f, 0.47f, -0.1f));
            tailR = Node("TailR", head, new Vector3(0.3f, 0.47f, -0.1f));
            for (int s = 0; s < 2; s++)
            {
                var tail = s == 0 ? tailL : tailR;
                float sg = s == 0 ? -1f : 1f;
                Part(PrimitiveType.Sphere, tail, Vector3.zero, Vector3.one * 0.1f, accent);
                Part(PrimitiveType.Capsule, tail, new Vector3(0.07f * sg, -0.27f, 0), new Vector3(0.19f, 0.29f, 0.17f), hair, new Vector3(0, 0, 14 * sg));
                Part(PrimitiveType.Capsule, tail, new Vector3(0.1f * sg, -0.56f, -0.02f), new Vector3(0.12f, 0.13f, 0.11f), hair, new Vector3(0, 0, -6 * sg));
            }

            // face
            eyeL = Node("EyeL", head, new Vector3(-0.112f, 0.245f, 0.28f));
            eyeR = Node("EyeR", head, new Vector3(0.112f, 0.245f, 0.28f));
            eyeL.localEulerAngles = new Vector3(0, -20, 0);
            eyeR.localEulerAngles = new Vector3(0, 20, 0);
            for (int s = 0; s < 2; s++)
            {
                var e = s == 0 ? eyeL : eyeR;
                float sg = s == 0 ? -1f : 1f;
                Part(PrimitiveType.Sphere, e, Vector3.zero, new Vector3(0.13f, 0.16f, 0.04f), eyeWhite);
                Part(PrimitiveType.Sphere, e, new Vector3(0, -0.006f, 0.01f), new Vector3(0.1f, 0.14f, 0.04f), eye);
                Part(PrimitiveType.Sphere, e, new Vector3(0.022f, 0.035f, 0.03f), Vector3.one * 0.04f, eyeWhite);
                Part(PrimitiveType.Sphere, e, new Vector3(-0.02f, -0.04f, 0.03f), Vector3.one * 0.02f, eyeWhite);
                Part(PrimitiveType.Sphere, e, new Vector3(0.008f * sg, 0.066f, 0.014f), new Vector3(0.15f, 0.028f, 0.03f), shoe, new Vector3(0, 0, -12 * sg));
            }
            Part(PrimitiveType.Sphere, head, new Vector3(-0.17f, 0.16f, 0.255f), new Vector3(0.08f, 0.035f, 0.03f), blush, new Vector3(0, -32, 0));
            Part(PrimitiveType.Sphere, head, new Vector3(0.17f, 0.16f, 0.255f), new Vector3(0.08f, 0.035f, 0.03f), blush, new Vector3(0, 32, 0));
            Part(PrimitiveType.Sphere, head, new Vector3(0, 0.12f, 0.3f), new Vector3(0.05f, 0.02f, 0.02f), shoe);
        }

        Transform Node(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(type);
            Kill(g.GetComponent<Collider>());
            g.name = type.ToString();
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.transform.localEulerAngles = euler;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g.transform;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- animate
        void Update()
        {
            if (root == null || !Application.isPlaying) return;
            float dt = Time.deltaTime, t = Time.time;

            speedSm = Mathf.Lerp(speedSm, Mathf.Clamp01(moveAmount), 1f - Mathf.Exp(-10f * dt));
            airBlend = Mathf.MoveTowards(airBlend, grounded ? 0f : 1f, dt * 6f);
            if (grounded && !wasGrounded) landT = 0f;
            wasGrounded = grounded;

            if (speedSm > 0.02f) phase += dt * Mathf.Lerp(7f, 13f, speedSm);
            float s = Mathf.Sin(phase), sw = speedSm * (1f - airBlend);

            // legs & arms swing
            float legA = 48f * sw, armA = 42f * sw;
            float jumpLegL = -35f * airBlend, jumpLegR = 25f * airBlend;
            legL.localRotation = Quaternion.Euler(s * legA + jumpLegL, 0, 0);
            legR.localRotation = Quaternion.Euler(-s * legA + jumpLegR, 0, 0);

            float armRaise = Mathf.Lerp(10f, 140f, airBlend);
            float cheer = 0f;
            if (celebrateT >= 0f) { celebrateT += dt; cheer = Mathf.Abs(Mathf.Sin(celebrateT * 7f)); armRaise = Mathf.Lerp(armRaise, 150f, 0.9f); }
            armL.localRotation = Quaternion.Euler(-s * armA, 0, -armRaise - cheer * 20f);
            armR.localRotation = Quaternion.Euler(s * armA, 0, armRaise + cheer * 20f);

            // body bob, lean, breathing
            float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.07f * sw;
            float breathe = Mathf.Sin(t * 2.2f) * 0.012f;
            float hop = celebrateT >= 0f ? Mathf.Abs(Mathf.Sin(celebrateT * 7f)) * 0.25f : 0f;
            root.localPosition = new Vector3(0, bob + hop, 0);
            torso.localRotation = Quaternion.Euler(10f * sw + 6f * airBlend, Mathf.Sin(phase) * 6f * sw, 0);
            head.localRotation = Quaternion.Euler(-6f * sw + Mathf.Sin(t * 1.3f) * 2f, Mathf.Sin(t * 0.7f) * 4f * (1f - sw), Mathf.Sin(t * 1.1f) * 3f);
            torso.localScale = new Vector3(1f, 1f + breathe, 1f);

            // landing squash
            float squash = 0f;
            if (landT >= 0f) { landT += dt; squash = Mathf.Sin(Mathf.Clamp01(landT / 0.18f) * Mathf.PI) * 0.12f; if (landT > 0.18f) landT = -1f; }
            root.localScale = new Vector3(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f);

            // hair sway: drag behind when running, float up when falling
            float drag = 30f * speedSm + Mathf.Clamp(-verticalVelocity, 0f, 10f) * 3f;
            float sway = Mathf.Sin(t * 3f) * 5f + Mathf.Sin(phase * 2f) * 7f * sw;
            tailL.localRotation = Quaternion.Euler(drag, 0, -8f + sway);
            tailR.localRotation = Quaternion.Euler(drag, 0, 8f - sway);
            ahoge.localRotation = Quaternion.Euler(Mathf.Sin(t * 5f) * 10f - 20f * speedSm, 0, Mathf.Sin(t * 3.3f) * 8f);

            // blink
            blinkTimer -= dt;
            if (blinkTimer <= 0f) { blinkT = 0f; blinkTimer = Random.Range(2.2f, 4.5f); }
            float eyeY = 1f;
            if (blinkT >= 0f) { blinkT += dt; eyeY = Mathf.Lerp(1f, 0.1f, Mathf.Sin(Mathf.Clamp01(blinkT / 0.14f) * Mathf.PI)); if (blinkT > 0.14f) blinkT = -1f; }
            if (celebrateT >= 0f) eyeY = 0.35f; // happy ^^ eyes
            eyeL.localScale = new Vector3(1f, eyeY, 1f);
            eyeR.localScale = new Vector3(1f, eyeY, 1f);
        }
    }
}
