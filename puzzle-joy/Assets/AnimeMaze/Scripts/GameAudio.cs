using UnityEngine;

namespace AnimeMaze
{
    /// <summary>
    /// All game audio, synthesized in code (no audio files): a soothing music-box + soft pad loop and
    /// gentle sound effects (footsteps, jump, gate seal, Heart, map peek, win, button clicks).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio I { get; private set; }

        const int Rate = 22050;
        public float musicVolume = 0.32f;
        public float sfxVolume = 0.6f;

        AudioSource music, sfx;
        AudioClip step, jump, seal, heartClip, mapOpen, mapReady, win, click, blocked;
        float duck = 1f, duckTarget = 1f;

        public static void Ensure()
        {
            if (I) return;
            new GameObject("Game Audio").AddComponent<GameAudio>();
        }

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject); // music keeps playing through restarts
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.playOnAwake = false; music.spatialBlend = 0f; music.volume = musicVolume;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0f;

            music.clip = MakeMusic();
            step = MakeStep(); jump = MakeJump(); seal = MakeSeal(); heartClip = MakeHeart();
            mapOpen = MakeMapOpen(); mapReady = MakeDing(); win = MakeWin(); click = MakeClick(); blocked = MakeBlocked();
            music.Play();
        }

        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * 0.5f);
            music.volume = musicVolume * duck;
        }

        // ------------------------------------------------------------ public API
        static void Play(AudioClip c, float vol, float pitch = 1f)
        {
            if (!I || !c) return;
            I.sfx.pitch = pitch;
            I.sfx.PlayOneShot(c, vol * I.sfxVolume);
        }
        public static void Step() => Play(I ? I.step : null, 0.35f, Random.Range(0.88f, 1.12f));
        public static void Jump() => Play(I ? I.jump : null, 0.45f);
        public static void Seal() => Play(I ? I.seal : null, 0.9f);
        public static void Heart() => Play(I ? I.heartClip : null, 0.8f);
        public static void MapOpen() => Play(I ? I.mapOpen : null, 0.55f);
        public static void MapReady() => Play(I ? I.mapReady : null, 0.6f);
        public static void Click() => Play(I ? I.click : null, 0.5f);
        public static void Blocked() => Play(I ? I.blocked : null, 0.6f);
        public static void Win()
        {
            if (!I) return;
            I.StartCoroutine(I.WinDuck());
            Play(I.win, 0.9f);
        }
        System.Collections.IEnumerator WinDuck()
        {
            duckTarget = 0.25f;
            yield return new WaitForSecondsRealtime(4f);
            duckTarget = 1f;
        }

        // ------------------------------------------------------------ synthesis helpers
        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        static AudioClip Clip(string name, float[] d)
        {
            float peak = 0f;
            foreach (float v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0.98f) for (int i = 0; i < d.Length; i++) d[i] *= 0.98f / peak;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>Music-box / koto-like pluck: sine + soft overtones with an exponential decay.</summary>
        static void Pluck(float[] d, float t0, float f, float amp, float decay, float len)
        {
            int s0 = (int)(t0 * Rate), n = (int)(len * Rate);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 400f);
                float w = 2f * Mathf.PI * f * t;
                d[s0 + i] += amp * env * (Mathf.Sin(w) + 0.25f * Mathf.Sin(2f * w) * Mathf.Exp(-t * 3f) + 0.08f * Mathf.Sin(3f * w) * Mathf.Exp(-t * 6f));
            }
        }

        /// <summary>Warm, slow-swelling pad note (detuned sines).</summary>
        static void Pad(float[] d, float t0, float f, float amp, float len)
        {
            int s0 = (int)(t0 * Rate), n = (int)(len * Rate);
            float atk = len * 0.35f, rel = len * 0.4f;
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Min(1f, t / atk) * Mathf.Min(1f, (len - t) / rel);
                env = env * env * (3f - 2f * env);
                float w = 2f * Mathf.PI * f * t;
                d[s0 + i] += amp * env * (Mathf.Sin(w) + 0.6f * Mathf.Sin(w * 1.003f) + 0.15f * Mathf.Sin(w * 2.002f));
            }
        }

        // ------------------------------------------------------------ music
        /// <summary>
        /// ~44 s soothing loop at 64 BPM in F major: IV-V-iii-vi style progression, soft pad chords,
        /// a slow bass, a gentle broken-chord music box and a sparse pentatonic melody. No drums.
        /// </summary>
        static AudioClip MakeMusic()
        {
            const float bpm = 64f;
            float beat = 60f / bpm, bar = beat * 4f;
            // chords as MIDI roots + triad (F major key): Bb, C, Am, Dm, Bb, C, F, F
            int[][] chords =
            {
                new[] { 58, 62, 65 }, new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 62, 65, 69 },
                new[] { 58, 62, 65 }, new[] { 60, 64, 67 }, new[] { 53, 57, 60 }, new[] { 53, 57, 60 },
            };
            int[] penta = { 65, 67, 69, 72, 74, 77, 79, 81 }; // F major pentatonic, upper register
            int bars = chords.Length * 2;
            float len = bars * bar;
            var d = new float[(int)(len * Rate) + Rate];
            var rng = new System.Random(77);
            int melIdx = 3;

            for (int b = 0; b < bars; b++)
            {
                int[] ch = chords[b % chords.Length];
                float t0 = b * bar;
                // pad (whole bar, overlapping a little)
                foreach (int m in ch) Pad(d, t0, Hz(m - 12), 0.05f, bar * 1.15f);
                // soft bass on beats 1 and 3
                Pluck(d, t0, Hz(ch[0] - 24), 0.16f, 1.6f, beat * 2f);
                Pluck(d, t0 + beat * 2f, Hz(ch[0] - 24 + 7), 0.09f, 1.8f, beat * 2f);
                // broken-chord music box in eighths
                int[] arp = { ch[0], ch[1], ch[2], ch[1] + 12, ch[2], ch[1], ch[0] + 12, ch[2] };
                for (int k = 0; k < 8; k++)
                    Pluck(d, t0 + k * beat * 0.5f, Hz(arp[k] + 12), 0.045f, 3.2f, beat * 2.5f);
                // sparse melody: 2-4 notes per bar, stepping gently through the pentatonic scale
                if (b % chords.Length < chords.Length - 1 || b < bars - 1)
                {
                    int notes = 2 + rng.Next(3);
                    float[] slots = { 0f, 1f, 1.5f, 2f, 3f };
                    float last = -1f;
                    for (int k = 0; k < notes; k++)
                    {
                        float slot = slots[Mathf.Min(slots.Length - 1, k * 5 / notes + rng.Next(2))];
                        if (slot <= last) continue;
                        last = slot;
                        melIdx = Mathf.Clamp(melIdx + rng.Next(-2, 3), 0, penta.Length - 1);
                        Pluck(d, t0 + slot * beat, Hz(penta[melIdx]), 0.11f, 2.2f, beat * 3f);
                    }
                }
            }
            // simple echo for space
            int delay = (int)(beat * 0.75f * Rate);
            for (int i = delay; i < d.Length; i++) d[i] += d[i - delay] * 0.28f;
            // wrap the tail into the start so the loop is seamless
            int loopN = (int)(len * Rate);
            var outD = new float[loopN];
            for (int i = 0; i < d.Length; i++) outD[i % loopN] += d[i];
            for (int i = 0; i < loopN; i++) outD[i] *= 0.9f;
            return Clip("Music", outD);
        }

        // ------------------------------------------------------------ sfx
        static AudioClip MakeStep()
        {
            var d = new float[(int)(0.09f * Rate)];
            var r = new System.Random(3); float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float n = (float)(r.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.18f; // soft grass thud
                d[i] = (lp * 1.6f + 0.35f * Mathf.Sin(2f * Mathf.PI * 120f * t)) * Mathf.Exp(-t * 45f);
            }
            return Clip("Step", d);
        }

        static AudioClip MakeJump()
        {
            var d = new float[(int)(0.2f * Rate)];
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float f = Mathf.Lerp(380f, 820f, t / 0.2f);
                ph += 2f * Mathf.PI * f / Rate;
                d[i] = 0.5f * Mathf.Sin(ph) * Mathf.Exp(-t * 14f) * Mathf.Min(1f, t * 300f);
            }
            return Clip("Jump", d);
        }

        static AudioClip MakeSeal()
        {
            var d = new float[(int)(2.2f * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = 0.55f * Mathf.Sin(2f * Mathf.PI * 73f * t) * Mathf.Exp(-t * 2.2f) * Mathf.Min(1f, t * 60f);
            }
            int[] down = { 84, 79, 76, 72 };
            for (int k = 0; k < down.Length; k++) Pluck(d, 0.05f + k * 0.12f, Hz(down[k]), 0.2f, 4f, 1.4f);
            return Clip("Seal", d);
        }

        static AudioClip MakeHeart()
        {
            var d = new float[(int)(2.4f * Rate)];
            int[] up = { 77, 81, 84, 89, 93 };
            for (int k = 0; k < up.Length; k++) Pluck(d, k * 0.09f, Hz(up[k]), 0.3f, 3f, 1.8f);
            foreach (int m in new[] { 65, 69, 72 }) Pad(d, 0.1f, Hz(m), 0.08f, 2.2f);
            return Clip("Heart", d);
        }

        static AudioClip MakeMapOpen()
        {
            var d = new float[(int)(1.1f * Rate)];
            var r = new System.Random(9); float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float n = (float)(r.NextDouble() * 2 - 1);
                lp += (n - lp) * Mathf.Lerp(0.02f, 0.25f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.9f)));
                d[i] = lp * 0.9f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.9f));
            }
            Pluck(d, 0.25f, Hz(84), 0.22f, 3f, 0.8f);
            Pluck(d, 0.38f, Hz(91), 0.18f, 3f, 0.7f);
            return Clip("MapOpen", d);
        }

        static AudioClip MakeDing()
        {
            var d = new float[(int)(1.3f * Rate)];
            Pluck(d, 0f, Hz(81), 0.35f, 3.5f, 1.1f);
            Pluck(d, 0.14f, Hz(88), 0.3f, 3.5f, 1.1f);
            return Clip("MapReady", d);
        }

        static AudioClip MakeWin()
        {
            var d = new float[(int)(4.2f * Rate)];
            int[] tune = { 65, 69, 72, 77, 76, 77, 81 };
            float[] at = { 0f, 0.16f, 0.32f, 0.48f, 0.8f, 0.96f, 1.2f };
            for (int k = 0; k < tune.Length; k++) Pluck(d, at[k], Hz(tune[k] + 12), 0.28f, k == tune.Length - 1 ? 1.2f : 3f, 2.5f);
            foreach (int m in new[] { 53, 57, 60, 65 }) Pad(d, 1.1f, Hz(m), 0.08f, 3f);
            return Clip("Win", d);
        }

        static AudioClip MakeClick()
        {
            var d = new float[(int)(0.12f * Rate)];
            Pluck(d, 0f, Hz(88), 0.35f, 30f, 0.12f);
            return Clip("Click", d);
        }

        static AudioClip MakeBlocked()
        {
            var d = new float[(int)(0.5f * Rate)];
            Pluck(d, 0f, Hz(64), 0.3f, 7f, 0.5f);
            Pluck(d, 0.13f, Hz(60), 0.3f, 7f, 0.4f);
            return Clip("Blocked", d);
        }
    }
}
