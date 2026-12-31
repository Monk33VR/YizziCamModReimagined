using System;
using UnityEngine;
using static YizziCamModV2.Comps.DecorMats;
using static YizziCamModV2.Comps.DecorMesh;

namespace YizziCamModV2.Comps
{
    /// <summary>
    /// The decor for each theme, in the camera model's own space: X is right as the player sees
    /// the screen, Y is up and Z points away from the player (the way the lens looks).
    /// Everything on the back stays under 0.13 deep, behind the lens at z 0.39.
    /// </summary>
    sealed class DecorThemes
    {
        // The wooden panel of the camera model.
        const float HW = 0.838f, T = 0.475f, B = -0.475f, FZ = 0.076f, BZ = 0.232f, CZ = 0.154f;

        readonly DecorMesh m = new DecorMesh();
        DecorThemes() { }

        public static DecorMesh Build(CamTheme theme, int year)
        {
            var d = new DecorThemes();
            switch (theme)
            {
                case CamTheme.Christmas:    d.Christmas(); break;
                case CamTheme.NewYear:      d.NewYear(year); break;
                case CamTheme.Winter:       d.Winter(); break;
                case CamTheme.Valentines:   d.Valentines(); break;
                case CamTheme.StPatricks:   d.StPatricks(); break;
                case CamTheme.Easter:       d.Easter(); break;
                case CamTheme.Spring:       d.Spring(); break;
                case CamTheme.Summer:       d.Summer(); break;
                case CamTheme.Halloween:    d.Halloween(); break;
                case CamTheme.Fall:         d.Fall(); break;
                case CamTheme.Thanksgiving: d.Thanksgiving(); break;
                case CamTheme.Owner:        d.Owner(); break;
            }
            return d.m;
        }

        /// <summary>
        /// The owner camera's body: the wooden panel's outline in hammered gold. Its small tilted
        /// faces each catch the reflection differently, like the game's golden cosmetics.
        /// </summary>
        public static DecorMesh GoldPanel()
        {
            var m = new DecorMesh();
            const int NX = 10, NY = 6;
            foreach (int side in new[] { -1, 1 })
            {
                var g = new Vector3[NX + 1, NY + 1];
                for (int x = 0; x <= NX; x++)
                for (int y = 0; y <= NY; y++)
                {
                    bool ex = x == 0 || x == NX, ey = y == 0 || y == NY;
                    float px = -HW + 2 * HW * x / NX + (ex ? 0f : m.R(-0.03f, 0.03f));
                    float py = B + (T - B) * y / NY + (ey ? 0f : m.R(-0.03f, 0.03f));
                    // Dents only go inwards, so buttons and text stay in front.
                    float dent = ex || ey ? 0f : m.R(0f, 0.022f);
                    g[x, y] = new Vector3(px, py, side < 0 ? FZ + dent : BZ - dent);
                }
                var o = new Vector3(0, 0, side);
                for (int x = 0; x < NX; x++)
                for (int y = 0; y < NY; y++)
                    if ((x + y) % 2 == 0) { m.Face(Gold, o, g[x, y], g[x + 1, y], g[x + 1, y + 1]); m.Face(Gold, o, g[x, y], g[x + 1, y + 1], g[x, y + 1]); }
                    else { m.Face(Gold, o, g[x, y], g[x + 1, y], g[x, y + 1]); m.Face(Gold, o, g[x + 1, y], g[x + 1, y + 1], g[x, y + 1]); }
            }
            foreach (int k in new[] { -1, 1 })
            {
                float y = k < 0 ? B : T, x = k * HW;
                m.Face(Gold, new Vector3(0, k, 0), new Vector3(-HW, y, FZ), new Vector3(HW, y, FZ), new Vector3(HW, y, BZ), new Vector3(-HW, y, BZ));
                m.Face(Gold, new Vector3(k, 0, 0), new Vector3(x, B, FZ), new Vector3(x, T, FZ), new Vector3(x, T, BZ), new Vector3(x, B, BZ));
            }
            return m;
        }

        /// <summary>
        /// A button of the owner tablet: a unit cube whose two faces along the given axis are
        /// hammered like the panel. Dents only go inwards, so the label stays in front.
        /// </summary>
        public static DecorMesh GoldButton(int axis)
        {
            var m = new DecorMesh();
            const int N = 4;
            Vector3 P(float d, float u, float v) => axis == 0 ? new Vector3(d, u, v) : axis == 1 ? new Vector3(u, d, v) : new Vector3(u, v, d);
            foreach (int side in new[] { -1, 1 })
            {
                var g = new Vector3[N + 1, N + 1];
                for (int x = 0; x <= N; x++)
                for (int y = 0; y <= N; y++)
                {
                    bool ex = x == 0 || x == N, ey = y == 0 || y == N;
                    g[x, y] = P(side * (0.5f - (ex || ey ? 0f : m.R(0f, 0.1f))),
                        (float)x / N - 0.5f + (ex ? 0f : m.R(-0.05f, 0.05f)), (float)y / N - 0.5f + (ey ? 0f : m.R(-0.05f, 0.05f)));
                }
                var o = P(side, 0, 0);
                for (int x = 0; x < N; x++)
                for (int y = 0; y < N; y++)
                    if ((x + y) % 2 == 0) { m.Face(Gold, o, g[x, y], g[x + 1, y], g[x + 1, y + 1]); m.Face(Gold, o, g[x, y], g[x + 1, y + 1], g[x, y + 1]); }
                    else { m.Face(Gold, o, g[x, y], g[x + 1, y], g[x, y + 1]); m.Face(Gold, o, g[x + 1, y], g[x + 1, y + 1], g[x, y + 1]); }
                const float H = 0.5f; float k = side * H;
                m.Face(Gold, P(0, side, 0), P(-H, k, -H), P(H, k, -H), P(H, k, H), P(-H, k, H));
                m.Face(Gold, P(0, 0, side), P(-H, -H, k), P(H, -H, k), P(H, H, k), P(-H, H, k));
            }
            return m;
        }

        // ── Placement ────────────────────────────────────────────────────────────

        static Fr Top(float x, float z = 0f) => Fr.World(x, T, CZ + z);

        /// <summary>On the back panel as someone behind the camera sees it: +u is their right, Z points at them.</summary>
        static Fr Back(float u, float y) => new Fr
        { O = new Vector3(-u, y, BZ), X = new Vector3(-1, 0, 0), Y = new Vector3(0, 1, 0), Z = new Vector3(0, 0, 1) };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ── Shared pieces ────────────────────────────────────────────────────────

        void Bow(Fr f, float s, int mat, bool tails = true)
        {
            foreach (int k in new[] { -1, 1 })
            {
                m.Shape(f.At(k * 0.27f * s, 0.06f * s, 0.05f * s).Rz(k * -72f), Oval(0.34f * s, 0.5f * s, 8, 0.0f), 0.09f * s, 0.09f * s, mat);
                if (tails)
                    m.Shape(f.At(k * 0.17f * s, -0.32f * s, 0f).Rz(k * 24f),
                        Poly(s, -.09f, .3f, .09f, .3f, .11f, -.26f, 0f, -.15f, -.11f, -.26f), 0.05f * s, 0f, mat);
            }
            m.Ball(f.At(0, 0.04f * s, 0.1f * s), 0.12f * s, 0.13f * s, 0.1f * s, mat, 6, 4);
        }

        void Gift(Fr f, float w, float h, float d, int paper, int ribbon)
        {
            m.Box(f.At(0, h * 0.42f, 0), w, h * 0.84f, d, paper);
            m.Box(f.At(0, h * 0.9f, 0), w * 1.09f, h * 0.2f, d * 1.09f, paper);
            float r = w * 0.17f;
            m.Box(f.At(0, h * 0.505f, 0), r, h * 1.03f, d * 1.13f, ribbon);
            m.Box(f.At(0, h * 0.505f, 0), w * 1.13f, h * 1.03f, r, ribbon);
            foreach (int k in new[] { -1, 1 })
                m.Shape(f.At(k * w * 0.2f, h + w * 0.13f, 0).Rz(k * -55f), Oval(w * 0.22f, w * 0.42f, 8), w * 0.13f, w * 0.05f, ribbon);
            m.Ball(f.At(0, h + w * 0.07f, 0), w * 0.1f, ribbon, 6, 4);
        }

        void CandyCane(Fr f, float s)
        {
            var p = Curve(17, t => t < 0.6f
                ? f.P(0, t / 0.6f * 0.7f * s, 0)
                : f.P((1f - (float)Math.Cos((t - 0.6f) / 0.4f * 3.3f)) * 0.14f * s, (0.7f + (float)Math.Sin((t - 0.6f) / 0.4f * 3.3f) * 0.16f) * s, 0));
            m.Tube(p, 0.052f * s, 0.052f * s, 7, RedShine, Snow);
        }

        void PineTuft(Vector3 at, Vector3 dir, float r, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Fr.Norm(dir * 0.75f + V(m.R(-1, 1), m.R(-1, 1), m.R(-1, 1)));
                m.Spike(at - d * (r * 0.15f), d, r * m.R(0.75f, 1.15f), r * 0.2f, m.Pick(Pine, Pine, PineDark));
            }
        }

        void SnowHeap(float x0, float x1, float h, float depth = 0.115f)
        {
            float x = x0;
            while (x < x1)
            {
                float r = m.R(0.055f, 0.1f);
                m.Ball(Top(x, m.R(-0.012f, 0.012f)), r * 1.15f, h * m.R(0.7f, 1.15f), depth * m.R(0.86f, 1f), Snow, 8, 4);
                x += r * 1.15f;
            }
        }

        void Icicle(float x, float y, float z, float len) =>
            m.Lathe(Fr.World(x, y, z), new[] { 0f, -len, len * 0.05f, -len * 0.62f, len * 0.105f, -len * 0.25f, len * 0.14f, 0.012f }, 5, 0f, Ice, IceDeep, Ice);

        /// <summary>A wire with bulbs hanging in swags between evenly spaced points.</summary>
        void Lights(float y, float z, int swags, float sag, int perSwag, float bulb, params int[] cols)
        {
            int ci = 0;
            for (int i = 0; i < swags; i++)
            {
                var a = V(-HW + 0.02f + (2 * HW - 0.04f) * i / swags, y, z);
                var b = V(-HW + 0.02f + (2 * HW - 0.04f) * (i + 1) / swags, y, z);
                m.Tube(Droop(a, b, sag, 7), 0.006f, 0.006f, 4, PineDark);
                for (int k = 0; k < perSwag; k++)
                {
                    float t = (k + 0.5f) / perSwag;
                    var p = a + (b - a) * t + V(0, -sag * 4f * t * (1 - t), 0);
                    var f = Fr.World(p.x, p.y, p.z).Rz(m.R(-14f, 14f));
                    m.Lathe(f, new[] { 0.011f, -bulb * 0.42f, 0.012f, 0.004f, 0f, 0.008f }, 6, 0f, PineDark);
                    m.Lathe(f, new[] { 0f, -bulb * 1.75f, bulb * 0.3f, -bulb * 1.45f, bulb * 0.46f, -bulb * 0.95f, bulb * 0.28f, -bulb * 0.4f }, 6, 0f, cols[ci++ % cols.Length]);
                }
            }
        }

        /// <summary>A cord with small shapes hanging from it along the bottom edge.</summary>
        void Bunting(int swags, int per, float sag, int cord, Action<Fr, int> item)
        {
            int n = 0;
            for (int i = 0; i < swags; i++)
            {
                var a = V(-HW + 0.02f + (2 * HW - 0.04f) * i / swags, B + 0.005f, CZ);
                var b = V(-HW + 0.02f + (2 * HW - 0.04f) * (i + 1) / swags, B + 0.005f, CZ);
                m.Tube(Droop(a, b, sag, 8), 0.007f, 0.007f, 4, cord);
                for (int k = 0; k < per; k++)
                {
                    float t = (k + 0.5f) / per;
                    var p = a + (b - a) * t + V(0, -sag * 4f * t * (1 - t), 0);
                    item(Fr.World(p.x, p.y, p.z).Rz((t - 0.5f) * 22f), n++);
                }
            }
        }

        void Flower(Fr f, int petals, float r, int petal, int centre, float point = 0f, int layers = 1)
        {
            for (int l = 0; l < layers; l++)
            for (int i = 0; i < petals; i++)
            {
                float k = 1f - l * 0.3f;
                var p = f.At(0, 0, l * r * 0.12f).Rz(i * 360f / petals + l * 180f / petals).Rx(-14f);
                m.Shape(p.At(0, r * 0.6f * k, 0), Oval(r * 2.6f / petals + r * 0.12f, r * 0.86f * k, 8, point), r * 0.05f, r * 0.06f, petal);
            }
            m.Ball(f.At(0, 0, r * 0.08f), r * 0.27f, r * 0.27f, r * 0.16f, centre, 8, 4);
        }

        void Stem(Vector3 a, Vector3 b, float bend, float r = 0.009f) =>
            m.Tube(Curve(6, t => a + (b - a) * t + V(bend * (float)Math.Sin(t * Math.PI), 0, 0)), r, r * 0.8f, 5, Grass);

        void Leaf(Fr f, float w, float h, int mat) => m.Shape(f.At(0, h * 0.5f, 0), Oval(w, h, 8, 0.75f), w * 0.06f, w * 0.12f, mat);

        void GrassStrip(float x0, float x1, int n, float h)
        {
            for (int i = 0; i < n; i++)
            {
                float x = x0 + (x1 - x0) * (i + m.R(0.1f, 0.9f)) / n;
                m.Spike(V(x, T - 0.004f, CZ + m.R(-0.07f, 0.07f)), V(m.R(-0.45f, 0.45f), 1, m.R(-0.4f, 0.4f)), h * m.R(0.6f, 1.2f), 0.012f, Grass);
            }
        }

        void PumpkinAt(Fr f, float r, int a, int b)
        {
            m.Lathe(f, new[] { 0f, 0.1f * r, 0.55f * r, 0f, 0.92f * r, 0.35f * r, 1f * r, 0.75f * r, 0.88f * r, 1.15f * r, 0.5f * r, 1.42f * r, 0.12f * r, 1.32f * r }, 20, 0.13f, a, a, b, a, b, a);
            var s = f.At(0, 1.3f * r, 0);
            m.Tube(new[] { s.P(0, 0, 0), s.P(0.02f * r, 0.2f * r, 0), s.P(0.14f * r, 0.38f * r, 0), s.P(0.32f * r, 0.42f * r, 0.02f * r) }, 0.14f * r, 0.08f * r, 6, Bark);
            m.Tube(Curve(10, t => s.P(-0.1f * r - t * 0.6f * r, 0.08f * r + (float)Math.Sin(t * 16f) * 0.09f * r, (float)Math.Cos(t * 16f) * 0.09f * r - t * 0.2f * r)), 0.025f * r, 0.015f * r, 4, LeafGreen);
            Leaf(s.At(0.05f * r, 0.05f * r, -0.1f * r).Rz(-70f).Rx(20f), 0.42f * r, 0.55f * r, LeafGreen);
        }

        void Mushroom(Fr f, float s)
        {
            m.Lathe(f, new[] { 0.16f * s, 0f, 0.12f * s, 0.25f * s, 0.13f * s, 0.5f * s }, 7, 0f, Cream);
            m.Lathe(f, new[] { 0.1f * s, 0.46f * s, 0.42f * s, 0.44f * s, 0.4f * s, 0.6f * s, 0.24f * s, 0.8f * s, 0f, 0.88f * s }, 9, 0f, Cream, Red, Red, Red);
            for (int i = 0; i < 5; i++)
            {
                double a = i * 1.257 + 0.3;
                m.Ball(f.At((float)Math.Cos(a) * 0.32f * s, 0.7f * s, (float)Math.Sin(a) * 0.32f * s), 0.06f * s, EyeWhite, 6, 3);
            }
        }

        void Acorn(Fr f, float s)
        {
            m.Lathe(f, new[] { 0f, -0.5f * s, 0.1f * s, -0.42f * s, 0.27f * s, -0.15f * s, 0.28f * s, 0.08f * s }, 8, 0f, LightWood);
            m.Lathe(f, new[] { 0.3f * s, 0.02f * s, 0.34f * s, 0.12f * s, 0.24f * s, 0.27f * s, 0f, 0.32f * s }, 8, 0f, Wicker);
            m.Box(f.At(0, 0.38f * s, 0), 0.06f * s, 0.16f * s, 0.06f * s, Bark);
        }

        void Balloon(Vector3 tie, Vector3 at, float r, int mat, bool heart)
        {
            m.Tube(Droop(tie, at - V(0, r * 1.1f, 0), 0.01f, 6), 0.0035f, 0.0035f, 4, Web);
            if (heart) m.Shape(Fr.World(at.x, at.y, at.z), Heart(r * 2.1f), r * 0.5f, r * 0.42f, mat);
            else m.Ball(Fr.World(at.x, at.y, at.z), r, r * 1.15f, r, mat, 10, 7);
            m.Spike(at - V(0, r * 1.22f, 0), V(0, 1, 0), r * 0.25f, r * 0.13f, mat);
        }

        void Coin(Fr f, float r)
        {
            m.Lathe(f, new[] { 0f, 0f, r, 0f, r, r * 0.3f, r * 0.8f, r * 0.3f, r * 0.74f, r * 0.22f, 0f, r * 0.22f }, 10, 0f, GoldDark, GoldDark, Gold, GoldDark, Gold);
        }

        void Egg(Fr f, float r, int a, int b)
        {
            m.Lathe(f, new[] { 0f, 0f, 0.55f * r, 0.12f * r, 0.92f * r, 0.55f * r, r, 0.95f * r, 0.9f * r, 1.45f * r, 0.62f * r, 1.95f * r, 0.3f * r, 2.25f * r, 0f, 2.35f * r }, 10, 0f, a, a, b, a, b, a, a);
        }

        void MapleLeaf(Fr f, float s, int mat) => m.Shape(f, Maple(s), s * 0.035f, s * 0.06f, mat);
        int AutumnLeaf() => m.Pick(LeafRed, LeafOrange, LeafGold, LeafBrown, LeafOrange, LeafRed);

        // ── Christmas ────────────────────────────────────────────────────────────

        void Christmas()
        {
            SnowHeap(-0.82f, -0.24f, 0.035f);
            SnowHeap(0.24f, 0.82f, 0.035f);

            // Santa hat, flopped over to one side.
            var h = Top(-0.55f).At(0, 0.03f, 0).Rz(6f);
            for (int i = 0; i < 13; i++)
            {
                double a = Math.PI * 2 * i / 13;
                m.Ball(h.At((float)Math.Cos(a) * 0.15f, 0.03f, (float)Math.Sin(a) * 0.125f), m.R(0.042f, 0.052f), Fur, 7, 4);
            }
            m.Tube(new[] { h.P(0, 0.02f, 0), h.P(0.005f, 0.11f, 0), h.P(-0.01f, 0.2f, 0), h.P(-0.05f, 0.28f, 0), h.P(-0.115f, 0.31f, 0), h.P(-0.18f, 0.27f, -0.005f), h.P(-0.215f, 0.2f, -0.01f) }, 0.15f, 0.022f, 12, RedFelt);
            for (int i = 0; i < 7; i++) m.Ball(h.At(-0.222f + m.R(-0.02f, 0.02f), 0.165f + m.R(-0.02f, 0.02f), -0.01f + m.R(-0.02f, 0.02f)), 0.036f, Fur, 6, 4);

            // Presents and candy canes.
            CandyCane(Top(0.27f, 0.02f).Rz(10f), 0.34f);
            Gift(Top(0.42f, -0.005f).Ry(12f), 0.17f, 0.15f, 0.15f, GiftGreen, RedShine);
            Gift(Top(0.655f, 0.01f).Ry(-8f), 0.22f, 0.12f, 0.17f, GiftRed, Gold);
            Gift(Top(0.65f, 0.0f).At(0, 0.128f, 0).Ry(18f), 0.125f, 0.095f, 0.12f, GiftBlue, Silver);
            CandyCane(Top(0.80f, 0.03f).Rz(-9f).Ry(180f), 0.3f);

            Lights(B + 0.01f, CZ, 4, 0.05f, 5, 0.042f, GlowRed, GlowGold, GlowGreen, GlowBlue);

            // Back: a wreath with a bow.
            var w = Back(0f, 0.02f);
            for (int i = 0; i < 40; i++)
            {
                double a = Math.PI * 2 * i / 40; float r = 0.27f + (i % 2) * 0.025f;
                var dir = V(-(float)Math.Cos(a + 0.7), (float)Math.Sin(a + 0.7), 0.35f);
                PineTuft(w.P((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, 0.022f), dir, 0.095f, 8);
            }
            int[] balls = { RedShine, Gold, BlueShine, RedShine, Gold, GreenShine, Silver };
            for (int i = 0; i < 7; i++)
            {
                double a = -0.75 + i * 0.77;
                var f = w.At((float)Math.Cos(a) * 0.285f, (float)Math.Sin(a) * 0.285f, 0.055f);
                m.Ball(f, 0.042f, balls[i], 9, 6);
                m.Box(f.At(0, 0.045f, 0), 0.018f, 0.014f, 0.018f, GoldDark);
                for (int k = 0; k < 3; k++)
                {
                    double b = a + 0.3 + k * 0.07;
                    m.Ball(w.At((float)Math.Cos(b) * (0.27f + (k % 2) * 0.03f), (float)Math.Sin(b) * (0.27f + (k % 2) * 0.03f), 0.075f), 0.016f, Berry, 6, 4);
                }
            }
            Bow(w.At(0, -0.25f, 0.075f), 0.24f, RedFelt);

            // A little tree and a stocking beside it.
            var t = Back(-0.6f, -0.40f);
            m.Box(t.At(0, 0.035f, 0.035f), 0.07f, 0.09f, 0.06f, Bark);
            for (int i = 0; i < 4; i++)
            {
                float r = 0.19f - i * 0.04f, y = 0.07f + i * 0.125f;
                m.Lathe(t.At(0, y, 0.045f).S(1, 1, 0.36f), new[] { 0.02f, 0.01f, r, 0f, r * 0.42f, 0.13f, 0.01f, 0.2f }, 14, 0.16f, PineDark, Pine, Pine);
                m.Lathe(t.At(0, y + 0.004f, 0.045f).S(1.03f, 1, 0.38f), new[] { r * 0.94f, 0.012f, r, 0.004f, r * 0.82f, 0.05f }, 14, 0.22f, Snow);
                for (int k = 0; k < 4 - i; k++)
                    m.Ball(t.At((k - (3 - i) * 0.5f) * 0.095f, y + 0.045f, 0.045f + r * 0.27f), 0.019f, m.Pick(RedShine, Gold, BlueShine), 7, 5);
            }
            m.Shape(t.At(0, 0.68f, 0.045f), Star(5, 0.07f, 0.03f), 0.014f, 0.018f, GoldGlit);

            var s = Back(0.6f, 0.12f);
            m.Shape(s.At(0.03f, -0.12f, 0.035f), Poly(1f, -.09f, .22f, .09f, .22f, .09f, .0f, .20f, -.07f, .225f, -.14f, .18f, -.2f, .04f, -.2f, -.06f, -.13f, -.09f, 0f), 0.05f, 0.02f, RedKnit);
            m.Shape(s.At(0.20f, -0.265f, 0.036f), Oval(0.1f, 0.12f, 8), 0.055f, 0.018f, GreenFelt);
            m.Shape(s.At(-0.03f, -0.17f, 0.036f).Rz(20f), Oval(0.075f, 0.12f, 8), 0.055f, 0.012f, GreenFelt);
            for (int i = 0; i < 6; i++) m.Ball(s.At(-0.07f + i * 0.04f, 0.115f, 0.04f), 0.036f, 0.04f, 0.036f, Fur, 7, 4);
            CandyCane(s.At(0.0f, 0.1f, 0.035f).Rz(-6f), 0.2f);
            m.Box(s.At(0.075f, 0.18f, 0.03f).Rz(-12f), 0.08f, 0.1f, 0.05f, GiftGreen);
            foreach (int k in new[] { -1, 1 }) m.Shape(Back(k * 0.36f, 0.36f).At(0, 0, 0.012f).Rz(k * 12f), Star(6, 0.05f, 0.018f), 0.012f, 0.012f, Ice);
        }

        // ── New Year ─────────────────────────────────────────────────────────────

        void NewYear(int year)
        {
            // Party hat with a tassel.
            var h = Top(-0.62f).Rz(9f);
            m.Lathe(h, new[] { 0.135f, 0f, 0.11f, 0.075f, 0.084f, 0.15f, 0.058f, 0.225f, 0.031f, 0.3f, 0.004f, 0.375f }, 14, 0f, PartyStr, Gold, PartyStr, Gold, PartyStr);
            for (int i = 0; i < 12; i++)
            {
                double a = Math.PI * 2 * i / 12;
                m.Ball(h.At((float)Math.Cos(a) * 0.135f, 0.008f, (float)Math.Sin(a) * 0.12f), 0.026f, m.Pick(GlowPink, GoldGlit), 6, 4);
            }
            for (int i = 0; i < 16; i++) m.Spike(h.P(0, 0.365f, 0), V(m.R(-1, 1), m.R(-0.1f, 1), m.R(-1, 1)), 0.075f, 0.009f, m.Pick(GlowPink, GlowGold, GlowBlue));

            // Disco ball.
            var d = Top(0.55f).At(0, 0.115f, 0);
            for (int r = 0; r < 7; r++)
            for (int s = 0; s < 12; s++)
            {
                double a0 = Math.PI * r / 7, a1 = Math.PI * (r + 1) / 7, b0 = Math.PI * 2 * s / 12, b1 = Math.PI * 2 * (s + 1) / 12;
                Vector3 C(double a, double b) => d.P((float)(Math.Sin(a) * Math.Cos(b)) * 0.095f, (float)Math.Cos(a) * 0.095f, (float)(Math.Sin(a) * Math.Sin(b)) * 0.095f);
                var mid = C((a0 + a1) / 2, (b0 + b1) / 2) - d.O;
                m.Face(m.Pick(Silver, Silver, Ice, GlowBlue, GlowPink, Silver, Lilac, EyeWhite), mid, C(a0, b0), C(a1, b0), C(a1, b1), C(a0, b1));
            }
            m.Lathe(Top(0.55f), new[] { 0.06f, 0f, 0.05f, 0.02f, 0.02f, 0.03f }, 10, 0f, Gold, GoldDark);

            // Confetti and curled streamers.
            for (int i = 0; i < 46; i++)
                m.Box(Fr.World(m.R(-0.82f, 0.82f), T + 0.005f, m.R(FZ, BZ)).Ry(m.R(0, 180)).Rx(m.R(-12, 12)), 0.026f, 0.006f, 0.014f, m.Pick(GlowPink, GlowGold, GlowBlue, GlowGreen, GlowRed, Lilac));
            foreach (float x in new[] { -0.8f, -0.46f, 0.24f, 0.8f })
            {
                int col = m.Pick(GlowPink, GlowBlue, GlowGold, GlowGreen);
                foreach (float z in new[] { BZ + 0.02f })
                    m.Tube(Curve(26, t => V(x + (float)Math.Cos(t * 26) * 0.022f, T + 0.012f - t * 0.24f, z + 0.012f + (float)Math.Sin(t * 26) * 0.02f)), 0.007f, 0.006f, 4, col);
            }
            int[] flags = { Purple, GoldGlit, GlowPink, GoldGlit, BlueShine, GoldGlit };
            Bunting(4, 6, 0.035f, Gold, (f, i) => m.Shape(f.At(0, -0.045f, 0), Poly(0.09f, -.42f, .48f, .42f, .48f, 0f, -.6f), 0.008f, 0.004f, flags[i % flags.Length]));

            // Back: the year in gold.
            var y = Back(0f, 0f);
            string txt = year.ToString();
            m.Text(y, txt, 0.055f, 0.03f, Black, 0.03f);
            m.Text(y.At(0, 0, 0.02f), txt, 0.055f, 0.045f, GoldGlit);
        }

        // ── Winter ───────────────────────────────────────────────────────────────

        void SnowyPine(Fr f, float s)
        {
            m.Lathe(f, new[] { 0.09f * s, 0f, 0.07f * s, 0.2f * s }, 6, 0f, Bark);
            for (int i = 0; i < 4; i++)
            {
                float r = (0.4f - i * 0.085f) * s, y = (0.14f + i * 0.21f) * s;
                m.Lathe(f.At(0, y, 0).Ry(i * 20f), new[] { 0.03f * s, 0.03f * s, r, 0f, r * 0.4f, 0.21f * s, 0f, 0.34f * s }, 12, 0.14f, PineDark, Pine, Snow);
                m.Lathe(f.At(0, y + 0.01f * s, 0).Ry(i * 20f), new[] { r * 0.98f, 0f, r * 0.78f, 0.075f * s, r * 0.5f, 0.17f * s }, 12, 0.3f, Snow);
            }
        }

        void Winter()
        {
            SnowHeap(-0.83f, 0.83f, 0.05f, 0.12f);
            for (int i = 0; i < 15; i++) m.Ball(Fr.World(-0.8f + i * 0.114f, T - 0.004f, FZ - 0.002f), 0.062f, m.R(0.018f, 0.032f), 0.03f, Snow, 8, 4);

            // Snowman.
            var s = Top(0.56f, -0.005f).At(0, 0.03f, 0);
            m.Ball(s.At(0, 0.085f, 0), 0.125f, 0.105f, 0.115f, Snow, 12, 7);
            m.Ball(s.At(0, 0.235f, 0), 0.09f, 0.08f, 0.085f, Snow, 12, 7);
            m.Ball(s.At(0, 0.35f, 0), 0.072f, 0.068f, 0.07f, Snow, 12, 7);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int k in new[] { -1, 1 }) m.Ball(s.At(k * 0.026f, 0.37f, side * 0.064f), 0.011f, Black, 6, 4);
                for (int k = 0; k < 5; k++) m.Ball(s.At((k - 2) * 0.014f, 0.327f + Math.Abs(k - 2) * 0.005f, side * 0.066f), 0.006f, Black, 5, 3);
                for (int k = 0; k < 3; k++) m.Ball(s.At(0, 0.2f + k * 0.034f, side * (0.084f - Math.Abs(k - 1) * 0.004f)), 0.011f, Black, 6, 4);
                m.Spike(s.P(0, 0.35f, side * 0.06f), V(0.12f, -0.05f, side), 0.085f, 0.015f, Orange);
            }
            for (int i = 0; i < 12; i++)
            {
                double a = Math.PI * 2 * i / 12;
                m.Ball(s.At((float)Math.Cos(a) * 0.066f, 0.293f, (float)Math.Sin(a) * 0.064f), 0.023f, RedKnit, 6, 4);
            }
            m.Shape(s.At(0.05f, 0.225f, -0.085f).Rz(12f), Poly(0.12f, -.2f, .5f, .2f, .5f, .22f, -.5f, -.22f, -.5f), 0.018f, 0f, RedKnit);
            m.Shape(s.At(-0.05f, 0.225f, 0.085f).Rz(-12f), Poly(0.12f, -.2f, .5f, .2f, .5f, .22f, -.5f, -.22f, -.5f), 0.018f, 0f, RedKnit);
            m.Lathe(s.At(0, 0.4f, 0).Rz(-7f), new[] { 0f, -0.004f, 0.098f, 0f, 0.098f, 0.012f, 0.062f, 0.014f, 0.061f, 0.04f, 0.068f, 0.115f, 0f, 0.118f }, 12, 0f, Felt, Felt, Felt, RedFelt, Felt, Felt);
            foreach (int k in new[] { -1, 1 })
            {
                m.Tube(new[] { s.P(k * 0.075f, 0.24f, 0), s.P(k * 0.14f, 0.28f, 0), s.P(k * 0.195f, 0.34f, 0.01f) }, 0.009f, 0.006f, 5, Bark);
                m.Tube(new[] { s.P(k * 0.15f, 0.29f, 0), s.P(k * 0.2f, 0.29f, 0.01f) }, 0.006f, 0.004f, 4, Bark);
            }

            // Penguin.
            var p = Top(0.29f, -0.01f).At(0, 0.03f, 0);
            m.Ball(p.At(0, 0.085f, 0), 0.062f, 0.09f, 0.058f, Black, 10, 7);
            m.Ball(p.At(0, 0.078f, -0.018f), 0.046f, 0.074f, 0.048f, Snow, 10, 7);
            m.Ball(p.At(0, 0.185f, 0), 0.048f, 0.046f, 0.047f, Black, 10, 6);
            foreach (int k in new[] { -1, 1 })
            {
                m.Ball(p.At(k * 0.018f, 0.188f, -0.028f), 0.021f, 0.025f, 0.022f, Snow, 8, 5);
                m.Ball(p.At(k * 0.018f, 0.19f, -0.047f), 0.007f, Black, 6, 4);
                m.Ball(p.At(k * 0.028f, 0.0f, -0.025f), 0.026f, 0.012f, 0.036f, Orange, 6, 4);
                m.Ball(p.At(k * 0.064f, 0.092f, 0).Rz(k * 20f), 0.013f, 0.055f, 0.03f, Black, 6, 5);
            }
            m.Spike(p.P(0, 0.175f, -0.04f), V(0, -0.1f, -1), 0.035f, 0.013f, Orange);
            for (int i = 0; i < 10; i++) { double a = Math.PI * 2 * i / 10; m.Ball(p.At((float)Math.Cos(a) * 0.045f, 0.148f, (float)Math.Sin(a) * 0.044f), 0.016f, BlueKnit, 6, 4); }

            SnowyPine(Top(-0.62f, 0.01f).At(0, 0.025f, 0), 0.36f);
            SnowyPine(Top(-0.38f, -0.01f).At(0, 0.02f, 0), 0.24f);

            for (int i = 0; i < 26; i++)
            {
                float x = -0.81f + i * 0.0648f + m.R(-0.012f, 0.012f);
                Icicle(x, B + 0.004f, m.R(FZ + 0.03f, BZ - 0.03f), m.R(0.05f, 0.15f));
            }
            for (int i = 0; i < 17; i++) m.Ball(Fr.World(-0.8f + i * 0.1f, T - 0.004f, BZ + 0.002f), 0.066f, m.R(0.025f, 0.05f), 0.032f, Snow, 8, 4);

            // Back: crystal snowflakes.
            void Flake(Fr f, float r, bool big)
            {
                for (int i = 0; i < 6; i++)
                {
                    var g = f.Rz(i * 60f);
                    m.Shape(g.At(0, r * 0.52f, 0), Poly(r, 0f, .48f, .05f, .3f, .045f, -.5f, -.045f, -.5f, -.05f, .3f), r * 0.05f, r * 0.05f, i % 2 == 0 ? Ice : IceDeep, Ice);
                    foreach (int k in new[] { -1, 1 })
                    {
                        m.Shape(g.At(0, r * 0.5f, 0).Rz(k * -52f).At(0, r * 0.15f, 0), Poly(r, 0f, .17f, .034f, .08f, .03f, -.15f, -.03f, -.15f, -.034f, .08f), r * 0.045f, r * 0.035f, Snow, Ice);
                        if (big) m.Shape(g.At(0, r * 0.76f, 0).Rz(k * -52f).At(0, r * 0.1f, 0), Poly(r, 0f, .12f, .028f, .05f, .024f, -.1f, -.024f, -.1f, -.028f, .05f), r * 0.04f, r * 0.03f, Snow, Ice);
                    }
                    if (big) m.Ball(g.At(0, r * 1.02f, 0), r * 0.05f, Ice, 6, 4);
                }
                m.Shape(f, Star(6, r * 0.24f, r * 0.15f), r * 0.07f, r * 0.08f, Ice, IceDeep);
            }
            Flake(Back(0f, -0.03f).At(0, 0, 0.022f), 0.33f, true);
            Flake(Back(-0.55f, 0.16f).At(0, 0, 0.012f).Rz(14f), 0.16f, false);
            Flake(Back(0.55f, 0.18f).At(0, 0, 0.012f).Rz(-9f), 0.14f, false);
            Flake(Back(-0.68f, -0.24f).At(0, 0, 0.01f).Rz(25f), 0.09f, false);
            Flake(Back(0.68f, -0.13f).At(0, 0, 0.01f).Rz(5f), 0.08f, false);
        }

        // ── Valentine's ──────────────────────────────────────────────────────────

        void Rose(Fr f, float r, int mat)
        {
            m.Ball(f.At(0, r * 0.35f, 0), r * 0.32f, r * 0.42f, r * 0.32f, Berry, 7, 5);
            for (int l = 0; l < 3; l++)
            for (int i = 0; i < 3 + l; i++)
            {
                var p = f.Ry(i * 360f / (3 + l) + l * 37f).At(0, r * 0.02f, r * (0.12f + l * 0.12f)).Rx(12f + l * 19f);
                m.Shape(p.At(0, r * 0.42f, 0), Oval(r * (0.72f + l * 0.12f), r * 0.92f, 8), r * 0.05f, r * 0.05f, l == 1 ? Red : mat);
            }
            for (int i = 0; i < 5; i++) Leaf(f.Ry(i * 72f).At(0, -r * 0.06f, r * 0.1f).Rx(100f), r * 0.24f, r * 0.55f, LeafGreen);
        }

        void Valentines()
        {
            // Teddy bear holding a heart.
            var b = Top(-0.56f, 0.0f);
            m.Ball(b.At(0, 0.095f, 0), 0.105f, 0.1f, 0.088f, BearFur, 12, 7);
            m.Ball(b.At(0, 0.09f, -0.03f), 0.07f, 0.072f, 0.068f, BearLight, 10, 6);
            m.Ball(b.At(0, 0.25f, -0.005f), 0.092f, 0.082f, 0.08f, BearFur, 12, 7);
            m.Ball(b.At(0, 0.23f, -0.068f), 0.042f, 0.032f, 0.032f, BearLight, 8, 5);
            m.Ball(b.At(0, 0.242f, -0.098f), 0.015f, 0.011f, 0.01f, Black, 6, 4);
            foreach (int k in new[] { -1, 1 })
            {
                m.Ball(b.At(k * 0.068f, 0.32f, 0.005f), 0.034f, 0.034f, 0.02f, BearFur, 8, 5);
                m.Ball(b.At(k * 0.068f, 0.32f, -0.01f), 0.02f, 0.02f, 0.012f, BearLight, 8, 4);
                m.Ball(b.At(k * 0.032f, 0.268f, -0.073f), 0.01f, Black, 6, 4);
                m.Ball(b.At(k * 0.082f, 0.03f, -0.055f), 0.04f, 0.04f, 0.055f, BearFur, 8, 5);
                m.Ball(b.At(k * 0.084f, 0.032f, -0.1f), 0.025f, 0.025f, 0.014f, BearLight, 8, 4);
                m.Ball(b.At(k * 0.09f, 0.135f, -0.055f).Rz(k * 38f).Rx(-20f), 0.03f, 0.062f, 0.03f, BearFur, 8, 5);
            }
            m.Shape(b.At(0, 0.115f, -0.115f), Heart(0.145f), 0.03f, 0.024f, HeartGlit);
            Bow(b.At(0, 0.178f, -0.075f), 0.075f, PinkDots, false);

            Balloon(V(-0.33f, T, CZ), V(-0.29f, T + 0.36f, CZ + 0.02f), 0.072f, HeartGlit, true);
            Balloon(V(-0.33f, T, CZ), V(-0.4f, T + 0.3f, CZ + 0.05f), 0.058f, Pink, true);

            // Roses in a vase.
            var v = Top(0.62f);
            m.Lathe(v, new[] { 0.055f, 0f, 0.085f, 0.05f, 0.08f, 0.1f, 0.048f, 0.14f, 0.066f, 0.17f, 0.05f, 0.165f, 0f, 0.13f }, 12, 0f, PinkSoft, PinkDots, PinkSoft, PinkSoft, PinkSoft, Pine);
            float[,] rs = { { 0f, .34f, 0f, .07f }, { -.09f, .28f, .02f, .062f }, { .095f, .285f, .01f, .062f }, { -.035f, .25f, -.065f, .055f }, { .05f, .245f, .07f, .055f } };
            for (int i = 0; i < 5; i++)
            {
                var a = v.P(0, 0.15f, 0); var e = v.P(rs[i, 0], rs[i, 1], rs[i, 2]);
                Stem(a, e, 0.006f, 0.007f);
                Rose(Fr.Along(e, e - v.P(0, 0.0f, 0)), rs[i, 3], i == 3 ? Pink : RedFelt);
            }
            for (int i = 0; i < 6; i++) Leaf(v.At(0, 0.16f, 0).Ry(i * 60f).Rx(48f), 0.05f, 0.12f, LeafGreen);

            // Open box of chocolates.
            var c = Top(0.36f, -0.005f);
            m.Shape(c.At(0, 0.022f, 0).Rx(90f), Heart(0.2f), 0.044f, 0f, Red, Red);
            foreach (var q in new[] { V(0, 0, .035f), V(-.05f, 0, -.03f), V(.05f, 0, -.03f), V(0, 0, -.02f), V(-.03f, 0, .015f), V(.035f, 0, .015f) })
            {
                m.Lathe(c.At(q.x, 0.044f, -q.z), new[] { 0.021f, 0f, 0.019f, 0.016f, 0.01f, 0.024f, 0f, 0.025f }, 8, 0f, Choc);
                m.Ball(c.At(q.x, 0.07f, -q.z), 0.007f, m.Pick(PinkSoft, Gold), 5, 3);
            }

            int[] cs = { RedShine, Pink, HeartGlit, PinkSoft };
            Bunting(4, 5, 0.04f, PinkSoft, (f, i) => m.Shape(f.At(0, -0.045f, 0), Heart(0.078f), 0.012f, 0.01f, cs[i % 4]));

            // Back: a big lace heart with an arrow through it.
            var h = Back(0f, 0.0f);
            for (int i = 0; i < 40; i++)
            {
                var hp = Heart(0.72f);
                float t = i / 40f * hp.Length; int k = (int)t; var q = hp[k] + (hp[(k + 1) % hp.Length] - hp[k]) * (t - k);
                m.Ball(h.At(q.x, q.y, 0.012f), 0.033f, 0.033f, 0.014f, i % 2 == 0 ? EyeWhite : PinkSoft, 7, 4);
            }
            m.Shape(h.At(0, 0, 0.018f), Heart(0.72f), 0.028f, 0f, PinkDots, Pink, false);
            m.Shape(h.At(0, 0.012f, 0.04f), Heart(0.56f), 0.03f, 0.052f, HeartGlit, Berry, false);
            var ar = h.At(0, 0.02f, 0.03f).Rz(-24f);
            foreach (int k in new[] { -1, 1 })
                m.Tube(new[] { ar.P(k * 0.2f, 0, 0.01f), ar.P(k * 0.33f, 0, 0.0f), ar.P(k * 0.48f, 0, 0.0f) }, 0.011f, 0.011f, 6, Gold);
            m.Shape(ar.At(0.53f, 0, 0).Rz(-90f), Poly(0.12f, 0f, .55f, .42f, -.35f, 0f, -.15f, -.42f, -.35f), 0.02f, 0.012f, Gold);
            for (int i = 0; i < 3; i++)
                foreach (int k in new[] { -1, 1 })
                    m.Shape(ar.At(-0.42f - i * 0.035f, k * 0.03f, 0).Rz(k * 52f), Poly(0.09f, -.5f, .16f, .5f, .16f, .5f, -.16f, -.5f, -.16f), 0.01f, 0.004f, i % 2 == 0 ? PinkSoft : Red);
            float[,] hs = { { -.62f, .27f, .13f, 12f }, { .63f, .3f, .11f, -14f }, { -.7f, -.02f, .08f, -10f }, { .62f, -.26f, .14f, 10f }, { -.52f, -.33f, .1f, 18f }, { .74f, .06f, .07f, 8f } };
            for (int i = 0; i < 6; i++) m.Shape(Back(hs[i, 0], hs[i, 1]).At(0, 0, 0.016f).Rz(hs[i, 3]), Heart(hs[i, 2]), 0.02f, 0.02f, cs[i % 4]);
        }

        // ── St. Patrick's ────────────────────────────────────────────────────────

        void CloverAt(Fr f, float s, int leaves)
        {
            m.Tube(Curve(5, t => f.P(0.1f * s * t * t, -0.75f * s * t, 0)), 0.035f * s, 0.045f * s, 5, GreenFelt);
            for (int i = 0; i < leaves; i++)
                m.Shape(f.Rz(i * 360f / leaves + (leaves == 4 ? 45f : 0f)).At(0, 0.3f * s, 0), Heart(0.58f * s), 0.05f * s, 0.05f * s, Clover);
        }

        void StPatricks()
        {
            GrassStrip(-0.82f, -0.2f, 42, 0.05f);
            GrassStrip(0.2f, 0.82f, 42, 0.05f);

            // Leprechaun hat.
            var h = Top(-0.56f).At(0, 0.015f, 0).Rz(6f);
            m.Lathe(h, new[] { 0f, 0f, 0.17f, 0.012f, 0.2f, 0.035f, 0.185f, 0.042f, 0.125f, 0.024f }, 16, 0f, GreenFelt);
            m.Lathe(h, new[] { 0.118f, 0.02f, 0.121f, 0.075f, 0.13f, 0.24f, 0.118f, 0.255f, 0f, 0.262f }, 16, 0f, Felt, GreenFelt, GreenFelt, GreenFelt);
            foreach (int k in new[] { -1, 1 })
            {
                var q = h.At(0, 0.048f, k * 0.122f);
                m.Box(q.At(0, 0.027f, 0), 0.08f, 0.013f, 0.016f, Gold); m.Box(q.At(0, -0.027f, 0), 0.08f, 0.013f, 0.016f, Gold);
                m.Box(q.At(-0.034f, 0, 0), 0.013f, 0.06f, 0.016f, Gold); m.Box(q.At(0.034f, 0, 0), 0.013f, 0.06f, 0.016f, Gold);
            }
            CloverAt(h.At(0.095f, 0.165f, -0.11f).Rz(-20f), 0.12f, 3);
            CloverAt(h.At(-0.095f, 0.165f, 0.11f).Rz(20f), 0.12f, 3);

            // Pot of gold.
            var p = Top(0.58f);
            m.Lathe(p, new[] { 0.06f, 0.02f, 0.115f, 0.05f, 0.14f, 0.11f, 0.12f, 0.17f, 0.135f, 0.178f, 0.135f, 0.2f, 0.11f, 0.2f, 0.1f, 0.165f, 0f, 0.165f }, 14, 0f, Black, Felt, Black, Black, Stone, Black, Black, Gold);
            for (int i = 0; i < 3; i++) { double a = i * 2.09 + 0.5; m.Ball(p.At((float)Math.Cos(a) * 0.07f, 0.02f, (float)Math.Sin(a) * 0.07f), 0.022f, Black, 6, 4); }
            foreach (int k in new[] { -1, 1 }) m.Tube(Curve(8, t => p.P(k * (0.128f + (float)Math.Sin(t * Math.PI) * 0.045f), 0.17f - t * 0.075f, 0)), 0.008f, 0.008f, 5, Stone);
            for (int i = 0; i < 34; i++)
            {
                double a = m.R(0, 6.28f); float r = m.R(0, 0.085f);
                Coin(p.At((float)Math.Cos(a) * r, 0.18f + (0.085f - r) * 0.75f, (float)Math.Sin(a) * r).Rz(m.R(-32, 32)).Rx(m.R(-32, 32)), 0.03f);
            }
            for (int i = 0; i < 9; i++) Coin(Fr.World(m.R(0.3f, 0.82f), T + 0.006f + (i % 3) * 0.004f, m.R(FZ + 0.03f, BZ - 0.03f)).Rz(m.R(-14, 14)), 0.028f);
            CloverAt(Top(0.3f, 0.01f).At(0, 0.135f, 0).Rz(8f), 0.15f, 3);
            CloverAt(Top(-0.27f, 0.02f).At(0, 0.12f, 0).Rz(-8f), 0.14f, 3);
            CloverAt(Top(0.79f, 0.02f).At(0, 0.105f, 0).Rz(-10f), 0.12f, 3);

            Bunting(4, 5, 0.04f, Gold, (f, i) => { if (i % 2 == 0) CloverAt(f.At(0, -0.045f, 0), 0.085f, 3); else Coin(f.At(0, -0.04f, 0).Rx(90f), 0.028f); });

            // Back: a rainbow between clouds, over a lucky clover.
            int[] bands = { GlowRed, Orange, GlowGold, GlowGreen, GlowBlue, Purple };
            var o = Back(0f, -0.3f);
            for (int b = 0; b < 6; b++)
            {
                float r0 = 0.64f - b * 0.042f, r1 = r0 - 0.042f, z = 0.022f + b * 0.004f;
                for (int i = 0; i < 24; i++)
                {
                    double a = Math.PI * i / 24, e = Math.PI * (i + 1) / 24;
                    Vector3 Q(double x, float r, float d) => o.P((float)Math.Cos(x) * r, (float)Math.Sin(x) * r * 1.08f, d);
                    m.Face(bands[b], o.Z, Q(a, r0, z), Q(e, r0, z), Q(e, r1, z), Q(a, r1, z));
                    if (b == 0) m.Face(bands[b], Q((a + e) / 2, 1, 0) - o.O, Q(a, r0, z), Q(e, r0, z), Q(e, r0, 0), Q(a, r0, 0));
                    if (b == 5) m.Face(bands[b], o.O - Q((a + e) / 2, 1, 0), Q(a, r1, z), Q(e, r1, z), Q(e, r1, 0), Q(a, r1, 0));
                }
            }
            foreach (int k in new[] { -1, 1 })
            {
                float[,] cl = { { 0f, 0f, .095f }, { -.09f, -.015f, .07f }, { .09f, -.015f, .07f }, { -.04f, .05f, .07f }, { .05f, .045f, .065f }, { .15f, -.03f, .045f }, { -.15f, -.03f, .045f } };
                for (int i = 0; i < 7; i++) m.Ball(Back(k * 0.54f + cl[i, 0], -0.33f + cl[i, 1]).At(0, 0, 0.03f), cl[i, 2], cl[i, 2] * 0.85f, 0.06f, Snow, 9, 6);
            }
            CloverAt(Back(0f, -0.1f).At(0, 0, 0.035f), 0.36f, 4);
            for (int i = 0; i < 7; i++) Coin(Back(-0.2f + i * 0.066f, -0.42f + (i % 2) * 0.03f).At(0, 0, 0.012f).Rx(78f), 0.034f);
        }

        // ── Easter ───────────────────────────────────────────────────────────────

        void Easter()
        {
            GrassStrip(-0.83f, -0.18f, 60, 0.075f);
            GrassStrip(0.18f, 0.83f, 60, 0.075f);

            // Painted eggs in the grass.
            Egg(Top(-0.6f, 0.005f).Rz(5f), 0.085f, EggStr, Pink);
            Egg(Top(-0.75f, -0.015f).Rz(12f), 0.05f, EggZig, Lilac);

            // Basket of eggs.
            var c = Top(0.58f);
            m.Lathe(c, new[] { 0.1f, 0f, 0.122f, 0.055f, 0.136f, 0.11f, 0.147f, 0.112f, 0.147f, 0.134f, 0.125f, 0.134f, 0.115f, 0.1f, 0f, 0.1f }, 16, 0.05f, Wicker, Wicker, LightWood, LightWood, LightWood, Wicker, Grass);
            m.Tube(Curve(14, t => c.P((float)Math.Cos(t * Math.PI) * 0.137f, 0.12f + (float)Math.Sin(t * Math.PI) * 0.2f, 0)), 0.013f, 0.013f, 6, Wicker, LightWood);
            Egg(c.At(-0.065f, 0.085f, -0.03f).Rz(14f), 0.046f, EggZig, Yellow);
            Egg(c.At(0.06f, 0.09f, -0.035f).Rz(-12f), 0.046f, EggDots, Pink);
            Egg(c.At(0.0f, 0.1f, 0.045f), 0.046f, EggStr, Lilac);
            Egg(c.At(0.0f, 0.095f, -0.06f).Rx(-8f), 0.042f, Lilac, EggDots);
            for (int i = 0; i < 18; i++) m.Spike(c.P(m.R(-0.1f, 0.1f), 0.1f, m.R(-0.1f, 0.1f)), V(m.R(-1, 1), 1.2f, m.R(-1, 1)), 0.05f, 0.008f, Grass);
            Bow(c.At(0.0f, 0.32f, -0.02f), 0.1f, PinkDots);

            // Chick hatching, and loose eggs.
            var k0 = Top(0.31f, -0.01f);
            m.Lathe(k0, new[] { 0f, 0f, 0.035f, 0.01f, 0.056f, 0.045f, 0.058f, 0.07f }, 10, 0f, EggZig, EggStr, EggZig);
            for (int i = 0; i < 10; i++) { double a = Math.PI * 2 * i / 10; m.Spike(k0.P((float)Math.Cos(a) * 0.054f, 0.066f, (float)Math.Sin(a) * 0.054f), V(0, 1, 0), 0.026f, 0.017f, EggStr); }
            m.Ball(k0.At(0, 0.1f, 0), 0.047f, Yellow, 10, 6);
            m.Spike(k0.P(0, 0.1f, -0.042f), V(0, -0.1f, -1), 0.026f, 0.011f, Orange);
            foreach (int k in new[] { -1, 1 }) { m.Ball(k0.At(k * 0.018f, 0.112f, -0.041f), 0.007f, Black, 6, 4); m.Ball(k0.At(k * 0.05f, 0.09f, 0).Rz(k * 40f), 0.012f, 0.026f, 0.022f, Yellow, 6, 4); }
            for (int i = 0; i < 3; i++) m.Spike(k0.P((i - 1) * 0.008f, 0.142f, 0), V((i - 1) * 0.5f, 1, 0), 0.024f, 0.005f, Orange);
            Egg(Top(-0.37f, -0.02f).Rz(10f), 0.047f, EggDots, Orange);
            Egg(Top(-0.27f, 0.03f).Rz(-14f), 0.04f, Mint, EggStr);
            Egg(Top(0.79f, 0.0f).Rz(-9f), 0.038f, EggZig, Pink);

            int[] es = { EggDots, EggZig, EggStr };
            Bunting(4, 5, 0.04f, Mint, (f, i) => m.Shape(f.At(0, -0.052f, 0), Oval(0.062f, 0.085f, 10, 0.25f), 0.014f, 0.012f, i % 2 == 0 ? es[(i / 2) % 3] : m.Pick(Pink, Lilac, Yellow)));

            // Back: one giant painted egg between flowers.
            var g = Back(0f, -0.02f);
            float W(float y) { float n = (y + 0.02f) / 0.4f; return 0.31f * (float)Math.Sqrt(Math.Max(0f, 1f - n * n)) * (1f - 0.16f * n); }
            int[] row = { Pink, EggDots, EggZig, Lilac, EggStr, EggDots, Mint, EggZig, Pink };
            for (int r = 0; r < 18; r++)
            {
                float y0 = -0.42f + r * 0.0445f, y1 = y0 + 0.0445f;
                const int N = 12;
                for (int i = 0; i < N; i++)
                {
                    double a = Math.PI * i / N, e = Math.PI * (i + 1) / N;
                    Vector3 Q(double t, float y) => g.P((float)Math.Cos(t) * W(y), y, (float)Math.Sin(t) * W(y) * 0.33f);
                    var mid = Q((a + e) / 2, (y0 + y1) / 2);
                    m.Face(row[r / 2], mid - g.P(0, (y0 + y1) * 0.3f, -0.1f), Q(a, y0), Q(e, y0), Q(e, y1), Q(a, y1));
                }
            }
            foreach (int k in new[] { -1, 1 })
            {
                Flower(Back(k * 0.5f, 0.17f).At(0, 0, 0.02f), 6, 0.13f, k < 0 ? Pink : Lilac, Yellow, 0f, 2);
                Flower(Back(k * 0.69f, -0.06f).At(0, 0, 0.018f).Rz(20f), 5, 0.09f, k < 0 ? Yellow : EyeWhite, Orange);
                m.Shape(Back(k * 0.47f, -0.24f).At(0, 0, 0.025f).Rz(k * -16f), Oval(0.15f, 0.2f, 12, 0.25f), 0.025f, 0.035f, k < 0 ? EggStr : EggDots, Mint, false);
                m.Shape(Back(k * 0.65f, -0.29f).At(0, 0, 0.025f).Rz(k * 14f), Oval(0.12f, 0.165f, 12, 0.25f), 0.025f, 0.03f, k < 0 ? EggDots : EggZig, Pink, false);
            }
            for (int i = 0; i < 70; i++) m.Spike(V(m.R(-0.82f, 0.82f), B + 0.005f, BZ + m.R(0.005f, 0.06f)), V(m.R(-0.35f, 0.35f), 1, m.R(-0.05f, 0.3f)), m.R(0.06f, 0.15f), 0.013f, Grass);
        }

        // ── Spring ───────────────────────────────────────────────────────────────

        void Tulip(float x, float z, float h, int mat, float lean)
        {
            var a = V(x, T, CZ + z); var e = V(x + lean, T + h, CZ + z);
            Stem(a, e, lean * 0.4f);
            var f = Fr.Along(e, V(lean * 0.8f, h, 0));
            m.Lathe(f, new[] { 0f, -0.005f, 0.03f, 0.006f, 0.042f, 0.035f, 0.036f, 0.066f }, 6, 0f, mat);
            for (int i = 0; i < 6; i++) m.Shape(f.Ry(i * 60f).At(0, 0.05f, 0.034f - (i % 2) * 0.006f).Rx(-7f), Oval(0.045f, 0.09f, 8, 0.65f), 0.006f, 0.006f, mat);
            foreach (int k in new[] { -1, 1 }) Leaf(Fr.World(a.x, a.y, a.z).Ry(k * 25f).Rz(k * -22f), 0.034f, h * 0.75f, LeafGreen);
        }

        void Daisy(float x, float z, float h, float r, int petal, int centre, float lean, int petals = 10)
        {
            var a = V(x, T, CZ + z); var e = V(x + lean, T + h, CZ + z);
            Stem(a, e, lean * 0.4f);
            Flower(Fr.World(e.x, e.y, e.z - 0.008f).Rx(14f).S(1, 1, -1), petals, r, petal, centre);
            Flower(Fr.World(e.x, e.y, e.z + 0.008f).Rx(-14f), petals, r, petal, centre);
            Leaf(Fr.World(x, T + h * 0.3f, CZ + z).Rz(-55f), 0.03f, 0.075f, LeafGreen);
            Leaf(Fr.World(x, T + h * 0.45f, CZ + z).Rz(55f), 0.03f, 0.07f, LeafGreen);
        }

        void Butterfly(Fr f, float s, int a, int b)
        {
            m.Ball(f, 0.028f * s, 0.16f * s, 0.028f * s, Black, 6, 5);
            m.Ball(f.At(0, 0.17f * s, 0), 0.036f * s, Black, 6, 4);
            foreach (int k in new[] { -1, 1 })
            {
                var w = f.S(k, 1, 1).Ry(-24f);
                m.Shape(w.At(0.2f * s, 0.13f * s, 0).Rz(-52f), Oval(0.3f * s, 0.42f * s, 10, -0.2f), 0.012f * s, 0.012f * s, Black);
                m.Shape(w.At(0.205f * s, 0.135f * s, 0).Rz(-52f), Oval(0.22f * s, 0.33f * s, 10, -0.2f), 0.03f * s, 0.018f * s, a);
                m.Ball(w.At(0.27f * s, 0.18f * s, 0.012f * s), 0.035f * s, 0.035f * s, 0.024f * s, b, 7, 4);
                m.Shape(w.At(0.15f * s, -0.12f * s, 0).Rz(-128f), Oval(0.23f * s, 0.3f * s, 10), 0.012f * s, 0.012f * s, Black);
                m.Shape(w.At(0.152f * s, -0.12f * s, 0).Rz(-128f), Oval(0.16f * s, 0.23f * s, 10), 0.03f * s, 0.018f * s, b);
                m.Tube(new[] { f.P(k * 0.01f * s, 0.19f * s, 0), f.P(k * 0.05f * s, 0.27f * s, 0.01f * s), f.P(k * 0.1f * s, 0.3f * s, 0.01f * s) }, 0.007f * s, 0.006f * s, 4, Black);
            }
        }

        void Bee(Fr f, float s)
        {
            m.Lathe(f.Rz(90f), new[] { 0f, -0.2f * s, 0.09f * s, -0.14f * s, 0.12f * s, -0.05f * s, 0.12f * s, 0.04f * s, 0.09f * s, 0.12f * s, 0f, 0.18f * s }, 8, 0f, Black, Yellow, Black, Yellow, Black);
            foreach (int k in new[] { -1, 1 }) m.Shape(f.At(0, 0.15f * s, k * 0.03f * s).Rz(k * 25f), Oval(0.12f * s, 0.2f * s, 8), 0.012f * s, 0.005f * s, Ice);
        }

        void Spring()
        {
            GrassStrip(-0.83f, -0.18f, 58, 0.06f);
            GrassStrip(0.18f, 0.83f, 58, 0.06f);
            Tulip(-0.76f, 0.0f, 0.17f, Red, -0.02f);
            Daisy(-0.63f, 0.02f, 0.27f, 0.078f, EyeWhite, Yellow, 0.01f);
            Tulip(-0.52f, -0.02f, 0.2f, Pink, 0.015f);
            Daisy(-0.41f, 0.015f, 0.17f, 0.06f, Lilac, Yellow, -0.01f, 8);
            Tulip(-0.3f, 0.0f, 0.15f, Yellow, 0.02f);
            Tulip(0.27f, 0.01f, 0.16f, Purple, -0.015f);
            Daisy(0.39f, -0.01f, 0.2f, 0.065f, Pink, Yellow, 0.01f, 8);
            Daisy(0.55f, 0.02f, 0.31f, 0.105f, Yellow, Choc, -0.01f, 14);
            Tulip(0.67f, -0.015f, 0.18f, Orange, 0.01f);
            Daisy(0.77f, 0.01f, 0.2f, 0.06f, EyeWhite, Orange, 0.02f);
            Mushroom(Top(-0.2f, -0.02f), 0.09f);
            Bee(Fr.World(-0.24f, T + 0.24f, CZ - 0.02f).Rz(-12f), 0.2f);
            Butterfly(Fr.World(0.27f, T + 0.29f, CZ).Rz(-20f).S(1, 1, -1), 0.2f, Blue, Ice);

            // Vines hanging under the camera.
            for (int i = 0; i < 9; i++)
            {
                float x = -0.77f + i * 0.1925f, l = i % 2 == 0 ? 0.17f : 0.11f;
                m.Tube(Curve(8, t => V(x + (float)Math.Sin(t * 5 + i) * 0.016f, B + 0.01f - t * l, CZ)), 0.007f, 0.004f, 4, Grass);
                for (int k = 0; k < 5; k++)
                    Leaf(Fr.World(x + (float)Math.Sin(k / 5f * 5 + i) * 0.016f, B - k / 5f * l, CZ).Rz(k % 2 == 0 ? 115f : -115f).Rx(m.R(-20, 20)), 0.032f, 0.052f, LeafGreen);
                Flower(Fr.World(x + (float)Math.Sin(5 + i) * 0.016f, B - l, CZ - 0.006f).S(1, 1, -1), 5, 0.036f, i % 2 == 0 ? Pink : EyeWhite, Yellow);
                Flower(Fr.World(x + (float)Math.Sin(5 + i) * 0.016f, B - l, CZ + 0.006f), 5, 0.036f, i % 2 == 0 ? Pink : EyeWhite, Yellow);
            }

            // Back: a blossom branch, butterflies and big flowers.
            void Branch(Vector3[] p, float r0, float r1) => m.Tube(p, r0, r1, 6, Bark);
            var o = Back(0f, 0f).At(0, 0, 0.024f);
            var main = Curve(12, t => o.P(-0.82f + t * 1.35f, -0.36f + t * 0.62f + (float)Math.Sin(t * 5) * 0.05f, 0));
            Branch(main, 0.03f, 0.01f);
            Branch(new[] { main[4], o.P(-0.33f, 0.12f, 0.01f), o.P(-0.36f, 0.28f, 0.005f) }, 0.016f, 0.007f);
            Branch(new[] { main[7], o.P(0.14f, -0.12f, 0.01f), o.P(0.3f, -0.2f, 0.005f) }, 0.014f, 0.006f);
            Branch(new[] { main[9], o.P(0.24f, 0.3f, 0.005f) }, 0.011f, 0.006f);
            float[,] bl = { { -.62f, -.16f, .06f }, { -.46f, -.2f, .05f }, { -.36f, .3f, .068f }, { -.29f, .15f, .055f }, { -.42f, .2f, .045f }, { -.16f, .06f, .06f }, { -.05f, .0f, .05f }, { .08f, .05f, .065f }, { .32f, -.21f, .065f }, { .22f, -.12f, .05f }, { .25f, .33f, .06f }, { .2f, .2f, .05f }, { .4f, .2f, .062f }, { .52f, .27f, .068f }, { .57f, .17f, .05f }, { -.75f, -.26f, .055f } };
            for (int i = 0; i < 16; i++) Flower(Back(bl[i, 0], bl[i, 1]).At(0, 0, 0.05f + (i % 3) * 0.006f).Rz(i * 31f), 5, bl[i, 2], i % 3 == 0 ? PinkSoft : Pink, Yellow);
            for (int i = 0; i < 12; i++) { var q = main[i + 1]; Leaf(Fr.World(q.x, q.y, q.z + 0.012f).S(-1, 1, 1).Rz(i % 2 == 0 ? 60f : -100f), 0.04f, 0.085f, LeafGreen); }
            Butterfly(Back(-0.62f, 0.23f).At(0, 0, 0.045f).Rz(18f), 0.42f, Orange, Yellow);
            Butterfly(Back(0.62f, -0.17f).At(0, 0, 0.045f).Rz(-16f), 0.46f, Blue, Lilac);
            Bee(Back(-0.03f, 0.32f).At(0, 0, 0.05f).Rz(10f), 0.24f);
            for (int i = 0; i < 60; i++) m.Spike(V(m.R(-0.82f, 0.82f), B + 0.005f, BZ + m.R(0.005f, 0.05f)), V(m.R(-0.35f, 0.35f), 1, m.R(-0.05f, 0.3f)), m.R(0.05f, 0.11f), 0.012f, Grass);
        }

        // ── Summer ───────────────────────────────────────────────────────────────

        void Summer()
        {
            foreach (int k in new[] { -1, 1 })
                for (int i = 0; i < 9; i++) m.Ball(Top(k * (0.24f + i * 0.069f), m.R(-0.01f, 0.01f)), 0.075f, m.R(0.02f, 0.04f), 0.105f, Sand, 9, 4);

            // Palm tree.
            var p = Top(0.63f, 0.01f);
            var trunk = Curve(9, t => p.P(-0.09f * t * t, 0.01f + 0.36f * t, 0));
            for (int i = 0; i < 9; i++)
            {
                var f = Fr.Along(trunk[i], trunk[i + 1] - trunk[i]);
                float r = 0.034f - i * 0.0018f;
                m.Lathe(f, new[] { r * 0.82f, 0f, r * 1.12f, 0.04f, r * 0.8f, 0.043f }, 8, 0f, i % 2 == 0 ? LightWood : Bark, Bark);
            }
            var c = trunk[9];
            for (int i = 0; i < 9; i++)
            {
                double a = Math.PI * 2 * i / 9 + 0.2; var d = V((float)Math.Cos(a), 0, (float)Math.Sin(a)); float l = i % 2 == 0 ? 0.21f : 0.17f;
                Vector3 S(float t) => c + d * (l * t) + V(0, 0.055f * (float)Math.Sin(t * 2.2f) - 0.115f * t * t * t, 0);
                var side = Vector3.Cross(d, V(0, 1, 0));
                for (int k = 0; k < 6; k++)
                {
                    float t0 = k / 6f, t1 = (k + 1) / 6f, w0 = 0.036f * (float)Math.Sin(0.35f + t0 * 2.75f), w1 = k == 5 ? 0.001f : 0.05f * (float)Math.Sin(0.35f + t1 * 2.75f);
                    foreach (int q in new[] { -1, 1 })
                    {
                        var e0 = S(t0) + side * (q * w0) - V(0, w0 * 0.5f, 0); var e1 = S(t1) + side * (q * w1) - V(0, w1 * 0.6f, 0);
                        int g = k % 2 == 0 ? Grass : Pine;
                        m.Face(g, V(0, 1, 0), S(t0), e0, e1, S(t1)); m.Face(Pine, V(0, -1, 0), S(t0), e0, e1, S(t1));
                    }
                }
            }
            for (int i = 0; i < 3; i++) { double a = i * 2.1; m.Ball(Fr.World(c.x + (float)Math.Cos(a) * 0.03f, c.y - 0.022f, c.z + (float)Math.Sin(a) * 0.03f), 0.025f, Choc, 8, 5); }

            // Beach ball.
            var bb = Top(-0.55f).At(0, 0.115f, 0).Rz(24f).Rx(18f);
            int[] gore = { Red, EyeWhite, Yellow, EyeWhite, Blue, EyeWhite };
            for (int s = 0; s < 12; s++)
            for (int r = 0; r < 8; r++)
            {
                double a0 = Math.PI * r / 8, a1 = Math.PI * (r + 1) / 8, b0 = Math.PI * 2 * s / 12, b1 = Math.PI * 2 * (s + 1) / 12;
                Vector3 C(double a, double b) => bb.P((float)(Math.Sin(a) * Math.Cos(b)) * 0.095f, (float)Math.Cos(a) * 0.095f, (float)(Math.Sin(a) * Math.Sin(b)) * 0.095f);
                m.Face(gore[s / 2], C((a0 + a1) / 2, (b0 + b1) / 2) - bb.O, C(a0, b0), C(a1, b0), C(a1, b1), C(a0, b1));
            }
            m.Ball(bb.At(0, 0.092f, 0), 0.02f, 0.01f, 0.02f, EyeWhite, 8, 4);

            // Drink, starfish and shell.
            var dr = Top(0.36f, 0.0f).At(0, 0.02f, 0);
            m.Lathe(dr, new[] { 0.035f, 0f, 0.05f, 0.12f, 0.05f, 0.124f, 0.044f, 0.124f, 0.042f, 0.105f, 0f, 0.105f }, 10, 0f, Orange, EyeWhite, EyeWhite, Ice, GlowGold);
            m.Tube(new[] { dr.P(0.01f, 0.06f, 0), dr.P(0.03f, 0.15f, 0), dr.P(0.04f, 0.185f, 0), dr.P(0.075f, 0.2f, 0) }, 0.0065f, 0.0065f, 6, Red, EyeWhite);
            m.Shape(dr.At(-0.045f, 0.13f, 0), Oval(0.07f, 0.07f, 12), 0.01f, 0.002f, Yellow, Orange);
            m.Tube(new[] { dr.P(-0.01f, 0.09f, 0.02f), dr.P(-0.025f, 0.2f, 0.03f) }, 0.003f, 0.003f, 4, LightWood);
            m.Lathe(dr.At(-0.025f, 0.195f, 0.03f).Rz(12f), new[] { 0.058f, 0f, 0.03f, 0.022f, 0f, 0.03f }, 8, 0.05f, GlowPink, Yellow);
            m.Lathe(dr.At(-0.025f, 0.195f, 0.03f).Rz(12f), new[] { 0f, 0.022f, 0.058f, 0f }, 8, 0.05f, Pink);
            m.Shape(Top(0.77f, -0.05f).At(0, 0.045f, 0).Rx(60f), Star(5, 0.05f, 0.022f), 0.014f, 0.016f, Orange);

            // Back: the sun over the sea.
            var u = Back(0f, 0.05f);
            for (int i = 0; i < 16; i++)
            {
                var g = u.Rz(i * 22.5f);
                m.Shape(g.At(0, i % 2 == 0 ? 0.29f : 0.27f, 0.016f), Poly(1f, 0f, i % 2 == 0 ? .1f : .065f, .045f, -.06f, -.045f, -.06f), 0.022f, 0.012f, i % 2 == 0 ? Orange : GlowGold);
            }
            m.Ball(u.At(0, 0, 0.012f), 0.215f, 0.215f, 0.075f, GlowGold, 20, 8);

            for (int l = 0; l < 3; l++)
            {
                int mat = l == 0 ? BlueShine : l == 1 ? Blue : Wave; float yb = -0.24f - l * 0.055f, z = 0.022f + l * 0.018f;
                for (int i = 0; i < 28; i++)
                {
                    float x0 = -0.83f + i * 1.66f / 28, x1 = x0 + 1.66f / 28;
                    float H(float x) => yb + (float)Math.Sin(x * 15f + l * 1.9f) * 0.024f;
                    var q = Back(0, 0);
                    m.Face(mat, q.Z, q.P(x0, B, z), q.P(x1, B, z), q.P(x1, H(x1), z), q.P(x0, H(x0), z));
                    m.Face(EyeWhite, q.Y, q.P(x0, H(x0), 0), q.P(x1, H(x1), 0), q.P(x1, H(x1), z), q.P(x0, H(x0), z));
                    m.Face(EyeWhite, q.Z, q.P(x0, H(x0) - 0.012f, z + 0.001f), q.P(x1, H(x1) - 0.012f, z + 0.001f), q.P(x1, H(x1), z + 0.001f), q.P(x0, H(x0), z + 0.001f));
                }
            }

            int[] cs = { Red, Yellow, Blue, Orange };
            Bunting(4, 5, 0.04f, EyeWhite, (f, i) =>
            {
                if (i % 2 == 0) m.Shape(f.At(0, -0.045f, 0), Star(5, 0.042f, 0.019f), 0.012f, 0.012f, Orange);
                else m.Lathe(f.At(0, -0.075f, 0).S(1, 1, 0.4f), new[] { 0f, 0f, 0.026f, 0.01f, 0.036f, 0.045f, 0.012f, 0.066f }, 12, 0.2f, PinkSoft, Pink, PinkSoft);
            });
        }

        // ── Halloween ────────────────────────────────────────────────────────────

        void Bat(Fr f, float s)
        {
            m.Ball(f, 0.07f * s, 0.1f * s, 0.06f * s, Black, 8, 5);
            m.Ball(f.At(0, 0.11f * s, 0.01f * s), 0.06f * s, Black, 8, 5);
            foreach (int k in new[] { -1, 1 })
            {
                m.Spike(f.P(k * 0.035f * s, 0.145f * s, 0), f.Y + f.X * (k * 0.3f), 0.075f * s, 0.024f * s, Black);
                m.Ball(f.At(k * 0.024f * s, 0.12f * s, 0.062f * s), 0.013f * s, GlowRed, 5, 3);
                m.Ball(f.At(k * 0.024f * s, 0.12f * s, -0.052f * s), 0.013f * s, GlowRed, 5, 3);
                m.Shape(f.S(k, 1, 1).Ry(-14f).At(0.24f * s, 0.02f * s, 0), Poly(s, -.2f, .05f, -.05f, .13f, .1f, .17f, .27f, .1f, .24f, -.04f, .13f, -.02f, .08f, -.13f, -.03f, -.05f, -.1f, -.15f, -.2f, -.06f), 0.014f * s, 0.01f * s, PurpleFelt, Black);
            }
        }

        void JackFace(Fr f, float s)
        {
            foreach (int k in new[] { -1, 1 })
                m.Shape(f.At(k * 0.3f * s, 0.22f * s, 0), Poly(s, -.17f, -.12f, .17f, -.12f, -k * .05f, .2f), 0.05f * s, 0f, GlowFace, Orange);
            m.Shape(f.At(0, 0.02f * s, 0), Poly(s, -.07f, -.05f, .07f, -.05f, 0f, .09f), 0.05f * s, 0f, GlowFace, Orange);
            // A jagged grin, one tooth-shaped piece at a time.
            for (int i = 0; i < 8; i++)
            {
                float x0 = -0.46f + i * 0.115f, x1 = x0 + 0.115f;
                float U(float x) => -0.13f - 0.12f * (1f - x * x * 3.6f); float D(float x) => -0.13f - 0.31f * (1f - x * x * 4.4f);
                bool tooth = i == 2 || i == 5;
                m.Shape(f.At((x0 + x1) * 0.5f * s, 0, 0), Poly(s, -.0575f, D(x0), .0575f, D(x1), .0575f, tooth ? D(x1) * .55f + U(x1) * .45f : U(x1), -.0575f, tooth ? D(x0) * .55f + U(x0) * .45f : U(x0)), 0.05f * s, 0f, GlowFace, Orange);
            }
        }

        void Web3(Fr f, float r, float a0, float a1, int rays)
        {
            Vector3 Q(float a, float k) => f.P((float)Math.Cos(a * Math.PI / 180) * r * k, (float)Math.Sin(a * Math.PI / 180) * r * k, 0);
            for (int i = 0; i <= rays; i++)
            {
                float a = a0 + (a1 - a0) * i / rays;
                m.Tube(new[] { f.O, Q(a, 1f) }, 0.0055f, 0.004f, 4, Web);
                if (i == rays) break;
                float b = a0 + (a1 - a0) * (i + 1) / rays;
                for (int k = 1; k <= 4; k++)
                    m.Tube(new[] { Q(a, k * 0.23f), Q((a + b) / 2, k * 0.23f * 0.87f), Q(b, k * 0.23f) }, 0.004f, 0.004f, 4, Web);
            }
        }

        void Spider(Fr f, float s)
        {
            m.Ball(f, 0.1f * s, 0.12f * s, 0.09f * s, Black, 9, 6);
            m.Ball(f.At(0, -0.14f * s, 0.01f * s), 0.06f * s, Black, 8, 5);
            m.Shape(f.At(0, 0.01f * s, 0.088f * s), Poly(0.07f * s, -.4f, .5f, .4f, .5f, -.4f, -.5f, .4f, -.5f), 0.01f * s, 0f, GlowRed);
            foreach (int k in new[] { -1, 1 })
            {
                m.Ball(f.At(k * 0.025f * s, -0.165f * s, 0.055f * s), 0.013f * s, GlowGreen, 5, 3);
                for (int i = 0; i < 4; i++)
                {
                    float a = 0.13f - i * 0.085f;
                    m.Tube(new[] { f.P(k * 0.05f * s, -0.07f * s, 0), f.P(k * 0.19f * s, a * s + 0.05f * s, 0.06f * s), f.P(k * 0.28f * s, (a * 1.7f - 0.09f) * s, -0.01f * s) }, 0.013f * s, 0.007f * s, 4, Black);
                }
            }
        }

        void Halloween()
        {
            // Jack-o'-lantern, lit from inside and grinning both ways.
            var j = Top(-0.57f, 0.0f);
            PumpkinAt(j, 0.15f, Pumpkin, PumpkinHi);
            JackFace(j.At(0, 0.108f, -0.146f).S(-1, 1, -1), 0.17f);
            JackFace(j.At(0, 0.108f, 0.146f), 0.17f);

            // Ghost.
            var g = Top(0.33f, 0.0f).At(0, 0.03f, 0);
            m.Lathe(g, new[] { 0.082f, 0f, 0.07f, 0.055f, 0.064f, 0.12f, 0.056f, 0.17f, 0.034f, 0.207f, 0f, 0.22f }, 14, 0.16f, Snow, Snow, Snow, EyeWhite, EyeWhite);
            foreach (int z in new[] { -1, 1 })
            {
                foreach (int k in new[] { -1, 1 }) m.Ball(g.At(k * 0.022f, 0.153f, z * 0.052f), 0.0125f, 0.019f, 0.01f, Black, 7, 5);
                m.Ball(g.At(0, 0.112f, z * 0.06f), 0.0135f, 0.02f, 0.009f, Black, 7, 5);
            }
            foreach (int k in new[] { -1, 1 }) m.Ball(g.At(k * 0.078f, 0.11f, -0.018f).Rz(k * -48f), 0.018f, 0.04f, 0.02f, Snow, 7, 5);

            // Gravestone and a witch hat.
            var t = Top(0.57f, 0.015f).Rz(-4f);
            m.Shape(t.At(0, 0.105f, 0), Poly(0.21f, -.42f, -.5f, .42f, -.5f, .42f, .2f, .34f, .42f, .18f, .56f, 0f, .6f, -.18f, .56f, -.34f, .42f, -.42f, .2f), 0.055f, 0f, Stone);
            m.Box(t.At(0, 0.008f, 0), 0.22f, 0.03f, 0.1f, Stone);
            m.Text(t.At(0, 0.13f, -0.026f).S(1, 1, -1), "RIP", 0.0085f, 0.008f, Black);
            m.Text(t.At(0, 0.13f, 0.026f).S(-1, 1, 1), "RIP", 0.0085f, 0.008f, Black);
            for (int i = 0; i < 16; i++) m.Spike(V(0.57f + m.R(-0.13f, 0.13f), T, CZ + m.R(-0.07f, 0.07f)), V(m.R(-0.4f, 0.4f), 1, m.R(-0.4f, 0.4f)), 0.045f, 0.009f, PineDark);
            var h = Top(0.76f, -0.01f).Rz(-7f);
            m.Lathe(h, new[] { 0f, 0f, 0.1f, 0.0f, 0.105f, 0.01f, 0.058f, 0.018f }, 14, 0f, PurpleFelt, PurpleFelt, PurpleFelt);
            m.Lathe(h, new[] { 0.057f, 0.016f, 0.053f, 0.045f }, 12, 0f, Orange);
            m.Tube(new[] { h.P(0, 0.04f, 0), h.P(0.0f, 0.1f, 0), h.P(0.012f, 0.15f, 0), h.P(0.045f, 0.19f, 0), h.P(0.075f, 0.185f, 0) }, 0.054f, 0.006f, 10, PurpleFelt);
            m.Box(h.At(0, 0.031f, -0.057f), 0.034f, 0.032f, 0.01f, Gold); m.Box(h.At(0, 0.031f, -0.06f), 0.018f, 0.016f, 0.01f, PurpleFelt);

            // Candles.
            foreach (var q in new[] { V(-0.34f, 0.09f, -0.02f), V(-0.29f, 0.055f, 0.035f), V(-0.79f, 0.07f, 0.0f) })
            {
                var c = Top(q.x, q.z);
                m.Lathe(c, new[] { 0.03f, 0f, 0.022f, 0.01f, 0.021f, q.y, 0.012f, q.y + 0.004f, 0f, q.y - 0.004f }, 9, 0f, Cream);
                for (int i = 0; i < 4; i++) { double a = i * 1.7; m.Ball(c.At((float)Math.Cos(a) * 0.021f, q.y - 0.012f, (float)Math.Sin(a) * 0.021f), 0.007f, 0.018f, 0.007f, Cream, 5, 4); }
                m.Lathe(c.At(0, q.y + 0.006f, 0), new[] { 0f, 0f, 0.0115f, 0.014f, 0.006f, 0.032f, 0f, 0.048f }, 7, 0f, GlowRed, GlowFace, GlowGold);
            }

            // Slime dripping off the bottom.
            for (int i = 0; i < 22; i++)
            {
                float x = -0.79f + i * 0.0752f, l = m.R(0.025f, 0.14f), r = m.R(0.018f, 0.027f);
                m.Lathe(Fr.World(x, B, CZ), new[] { 0f, -l - r, r * 0.72f, -l - r * 0.6f, r * 0.85f, -l, r * 0.5f, -l * 0.6f, r * 0.8f, -0.012f, r * 1.7f, 0.004f }, 7, 0f, Slime);
            }
            m.Box(Fr.World(0, B - 0.004f, CZ), 2 * HW, 0.02f, BZ - FZ + 0.012f, Slime);

            // Back: bats over the moon, webs in the corners.
            var o = Back(0f, 0.05f);
            m.Ball(o.At(0, 0, 0.004f), 0.29f, 0.29f, 0.042f, Moon, 24, 8);
            foreach (var q in new[] { V(.12f, .12f, .045f), V(-.13f, .06f, .035f), V(.04f, -.15f, .05f), V(-.09f, .19f, .025f), V(.19f, -.05f, .03f), V(-.17f, -.1f, .028f) })
                m.Ball(o.At(q.x, q.y, 0.036f - (q.x * q.x + q.y * q.y) * 0.22f), q.z, q.z, 0.007f, Cream, 9, 4);
            Bat(o.At(0.02f, 0.03f, 0.062f).Rz(-6f), 0.62f);
            Bat(o.At(-0.24f, 0.24f, 0.05f).Rz(14f), 0.3f);
            Bat(o.At(0.27f, 0.21f, 0.05f).Rz(-16f), 0.26f);
            Web3(Back(-0.82f, 0.46f).At(0, 0, 0.012f), 0.5f, -90f, 0f, 5);
            Web3(Back(0.82f, 0.46f).At(0, 0, 0.012f), 0.42f, -180f, -90f, 5);
            m.Tube(new[] { Back(-0.6f, 0.26f).P(0, 0, 0.012f), Back(-0.6f, 0.0f).P(0, 0, 0.03f) }, 0.004f, 0.004f, 4, Web);
            Spider(Back(-0.6f, -0.05f).At(0, 0, 0.045f), 0.42f);
            Spider(Back(0.66f, 0.26f).At(0, 0, 0.035f).Rz(35f), 0.24f);
            var p1 = Back(-0.42f, -0.46f).At(0, 0, 0.03f).S(1, 1, 0.55f);
            PumpkinAt(p1, 0.115f, Pumpkin, PumpkinHi); JackFace(p1.At(0, 0.083f, 0.112f), 0.13f);
            var p2 = Back(0.46f, -0.46f).At(0, 0, 0.03f).S(1, 1, 0.5f);
            PumpkinAt(p2, 0.14f, Pumpkin, PumpkinHi); JackFace(p2.At(0, 0.1f, 0.136f), 0.16f);
            PumpkinAt(Back(0.7f, -0.46f).At(0, 0, 0.03f).S(1, 1, 0.55f), 0.09f, Cream, PumpkinHi);
        }

        // ── Fall ─────────────────────────────────────────────────────────────────

        void LeafPile(float x0, float x1, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float x = x0 + (x1 - x0) * (i + 0.5f) / n;
                MapleLeaf(Fr.World(x, T + 0.012f + (i % 3) * 0.014f, CZ + m.R(-0.07f, 0.07f)).Ry(m.R(0, 360)).Rx(m.R(55, 105)), m.R(0.085f, 0.13f), AutumnLeaf());
            }
        }

        void LeafBunting() => Bunting(4, 6, 0.035f, Wicker, (f, i) =>
        {
            if (i % 3 == 1) Acorn(f.At(0, -0.045f, 0), 0.075f);
            else MapleLeaf(f.At(0, -0.055f, 0).Ry(m.R(-25, 25)), 0.105f, AutumnLeaf());
        });

        void Fall()
        {
            LeafPile(-0.8f, -0.22f, 20);
            LeafPile(0.22f, 0.8f, 20);
            PumpkinAt(Top(-0.6f, 0.0f).At(0, 0.012f, 0), 0.135f, Pumpkin, PumpkinHi);
            PumpkinAt(Top(-0.38f, -0.01f).At(0, 0.012f, 0), 0.085f, Cream, Cream);
            Mushroom(Top(-0.235f, 0.0f).At(0, 0.01f, 0), 0.13f);
            Mushroom(Top(-0.775f, -0.03f).At(0, 0.01f, 0), 0.11f);

            Acorn(Top(0.29f, -0.02f).At(0, 0.06f, 0).Rz(18f), 0.12f);
            Acorn(Top(0.23f, 0.03f).At(0, 0.05f, 0).Rz(-28f), 0.1f);
            Mushroom(Top(0.77f, 0.0f).At(0, 0.01f, 0), 0.16f);
            LeafBunting();

            // Back: an autumn wreath with a plaid bow.
            var w = Back(0f, 0.03f);
            for (int i = 0; i < 24; i++) { double a = Math.PI * 2 * i / 24; m.Tube(new[] { w.P((float)Math.Cos(a) * 0.25f, (float)Math.Sin(a) * 0.25f, 0.015f), w.P((float)Math.Cos(a + 0.34) * 0.29f, (float)Math.Sin(a + 0.34) * 0.29f, 0.03f) }, 0.012f, 0.007f, 5, Bark); }
            for (int i = 0; i < 46; i++)
            {
                double a = Math.PI * 2 * i / 46 + m.R(-0.05f, 0.05f); float r = 0.275f + ((i * 7) % 3 - 1) * 0.052f;
                MapleLeaf(w.At((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, 0.03f + (i % 4) * 0.009f).Rz((float)(a * 180 / Math.PI) - 90f + m.R(-40, 40)).Rx(m.R(-20, 20)).Ry(m.R(-20, 20)), m.R(0.12f, 0.17f), AutumnLeaf());
            }
            for (int i = 0; i < 9; i++)
            {
                double a = 0.2 + i * 0.698; var f = w.At((float)Math.Cos(a) * 0.275f, (float)Math.Sin(a) * 0.275f, 0.078f);
                if (i % 3 == 0) Acorn(f.Rz(i * 40f), 0.1f);
                else if (i % 3 == 1) for (int k = 0; k < 4; k++) m.Ball(f.At(m.R(-0.03f, 0.03f), m.R(-0.03f, 0.03f), m.R(-0.005f, 0.01f)), 0.0165f, Berry, 7, 4);
                else PumpkinAt(f.At(0, -0.03f, -0.005f), 0.038f, Pumpkin, PumpkinHi);
            }
            Bow(w.At(0, -0.27f, 0.078f), 0.27f, Plaid);
            float[,] fl = { { -.66f, .3f, .17f }, { -.55f, .02f, .12f }, { -.72f, -.17f, .15f }, { .64f, .28f, .15f }, { .56f, -.02f, .13f }, { .72f, -.22f, .17f }, { .48f, -.35f, .11f }, { -.5f, -.35f, .12f } };
            for (int i = 0; i < 8; i++) MapleLeaf(Back(fl[i, 0], fl[i, 1]).At(0, 0, 0.022f).Rz(i * 47f).Ry(m.R(-14, 14)), fl[i, 2], AutumnLeaf());
        }

        // ── Thanksgiving ─────────────────────────────────────────────────────────

        void Turkey(Fr f, float s, bool hat)
        {
            int[] outer = { FeathRed, FeathOrng, FeathGold, FeathBrwn };
            for (int i = 0; i < 11; i++) Feather(f.At(0, 0.1f * s, -0.075f * s).Rz(-85f + i * 17f), 0.13f * s, 0.43f * s, outer[i % 4], s);
            for (int i = 0; i < 9; i++) Feather(f.At(0, 0.1f * s, -0.045f * s).Rz(-76f + i * 19f), 0.105f * s, 0.32f * s, outer[(i + 2) % 4], s);
            m.Ball(f.At(0, 0.12f * s, 0), 0.155f * s, 0.15f * s, 0.12f * s, Choc, 12, 7);
            m.Ball(f.At(0, 0.1f * s, 0.045f * s), 0.11f * s, 0.11f * s, 0.095f * s, BearFur, 10, 6);
            m.Ball(f.At(0, 0.29f * s, 0.05f * s), 0.075f * s, 0.085f * s, 0.07f * s, BearFur, 10, 6);
            m.Spike(f.P(0, 0.28f * s, 0.105f * s), f.Z - f.Y * 0.25f, 0.07f * s, 0.026f * s, Yellow);
            m.Ball(f.At(0.018f * s, 0.235f * s, 0.122f * s), 0.018f * s, 0.042f * s, 0.016f * s, Red, 6, 5);
            foreach (int k in new[] { -1, 1 })
            {
                m.Ball(f.At(k * 0.032f * s, 0.315f * s, 0.106f * s), 0.022f * s, 0.024f * s, 0.014f * s, EyeWhite, 7, 5);
                m.Ball(f.At(k * 0.03f * s, 0.313f * s, 0.12f * s), 0.011f * s, Black, 6, 4);
                Feather(f.At(k * 0.12f * s, 0.19f * s, 0.03f * s).Rz(k * -152f), 0.1f * s, 0.2f * s, FeathBrwn, s);
                for (int t = -1; t < 2; t++) m.Tube(new[] { f.P(k * 0.055f * s, 0.0f, 0.03f * s), f.P((k * 0.055f + t * 0.028f) * s, -0.012f * s, 0.095f * s) }, 0.012f * s, 0.008f * s, 5, Orange);
            }
            if (!hat) return;
            var h = f.At(0, 0.36f * s, 0.045f * s).Rz(-6f);
            m.Lathe(h, new[] { 0f, 0f, 0.105f * s, 0f, 0.105f * s, 0.014f * s, 0.066f * s, 0.016f * s, 0.066f * s, 0.045f * s, 0.055f * s, 0.12f * s, 0f, 0.122f * s }, 12, 0f, Felt, Felt, Felt, Cream, Felt, Felt);
            m.Box(h.At(0, 0.031f * s, 0.066f * s), 0.04f * s, 0.034f * s, 0.012f * s, Gold); m.Box(h.At(0, 0.031f * s, 0.07f * s), 0.02f * s, 0.016f * s, 0.012f * s, Felt);
        }

        void Feather(Fr f, float w, float h, int mat, float s) =>
            m.Shape(f.At(0, h * 0.55f, 0), Poly(1f, 0f, h * .5f, w * .3f, h * .43f, w * .48f, h * .26f, w * .42f, 0f, w * .2f, -h * .4f, 0f, -h * .5f, -w * .2f, -h * .4f, -w * .42f, 0f, -w * .48f, h * .26f, -w * .3f, h * .43f), 0.012f * s, 0.01f * s, mat);

        void RoastTurkey(Fr f)
        {
            // Serving plate with salad and cranberries.
            m.Lathe(f.S(1, 1, 0.62f), new[] { 0.12f, 0f, 0.2f, 0.014f, 0.215f, 0.024f, 0.19f, 0.022f, 0f, 0.012f }, 18, 0f, Silver, Silver, EyeWhite, Silver);
            for (int i = 0; i < 16; i++)
            {
                double a = Math.PI * 2 * i / 16; float c = (float)Math.Cos(a), e = (float)Math.Sin(a);
                Leaf(f.At(c * 0.12f, 0.018f, e * 0.068f).Ry(90f - i * 22.5f).Rx(62f), 0.05f, 0.075f, i % 2 == 0 ? LeafGreen : Clover);
                if (i % 2 == 0) m.Ball(f.At(c * 0.165f, 0.034f, e * 0.098f), 0.016f, Berry, 7, 4);
            }
            // The bird, legs in the air.
            m.Ball(f.At(-0.015f, 0.095f, 0), 0.125f, 0.08f, 0.082f, Roast, 14, 8);
            m.Ball(f.At(-0.055f, 0.125f, 0), 0.075f, 0.058f, 0.066f, RoastHi, 12, 7);
            foreach (int k in new[] { -1, 1 })
            {
                m.Ball(f.At(0.075f, 0.105f, k * 0.058f).Rz(-52f), 0.038f, 0.07f, 0.034f, RoastHi, 10, 7);
                m.Tube(new[] { f.P(0.12f, 0.14f, k * 0.056f), f.P(0.165f, 0.175f, k * 0.05f) }, 0.013f, 0.011f, 6, Cream);
                foreach (int j in new[] { -1, 1 }) m.Ball(f.At(0.17f + j * 0.008f, 0.18f - j * 0.01f, k * 0.05f), 0.015f, EyeWhite, 6, 4);
                m.Ball(f.At(-0.04f, 0.085f, k * 0.08f).Rz(68f), 0.024f, 0.058f, 0.02f, Roast, 8, 5);
            }
        }

        void PumpkinPie(Fr f)
        {
            f = f.S(1, 1, 0.72f);
            m.Lathe(f, new[] { 0.11f, 0f, 0.15f, 0.05f, 0.158f, 0.054f, 0.14f, 0.062f }, 20, 0f, Silver, Silver, Crust);
            m.Lathe(f, new[] { 0.145f, 0.054f, 0.08f, 0.062f, 0f, 0.064f }, 20, 0f, PieFill);
            for (int i = 0; i < 20; i++) { double a = Math.PI * 2 * i / 20; m.Ball(f.At((float)Math.Cos(a) * 0.146f, 0.06f, (float)Math.Sin(a) * 0.146f), 0.024f, 0.017f, 0.024f, Crust, 6, 4); }
            // Whipped cream with a pastry leaf.
            m.Lathe(f.At(0, 0.06f, 0), new[] { 0.055f, 0f, 0.06f, 0.014f, 0.036f, 0.026f, 0.04f, 0.036f, 0.016f, 0.05f, 0f, 0.068f }, 10, 0.12f, Snow);
            for (int i = 0; i < 5; i++) { double a = Math.PI * 2 * i / 5 + 0.3; m.Ball(f.At((float)Math.Cos(a) * 0.1f, 0.068f, (float)Math.Sin(a) * 0.1f), 0.02f, 0.014f, 0.02f, Snow, 7, 4); }
            MapleLeaf(f.At(0.035f, 0.115f, 0).Rz(-24f), 0.08f, LeafOrange);
        }

        void Thanksgiving()
        {
            LeafPile(-0.8f, -0.22f, 16);
            LeafPile(0.22f, 0.8f, 16);
            RoastTurkey(Top(-0.54f).At(0, 0.02f, 0));
            PumpkinPie(Top(0.57f).At(0, 0.02f, 0));
            PumpkinAt(Top(0.32f, 0.01f).At(0, 0.012f, 0), 0.07f, Pumpkin, PumpkinHi);
            LeafBunting();

            // Back: a big turkey.
            Turkey(Back(0f, -0.24f).At(0, 0, 0.055f).S(1.22f, 1.22f, 0.4f), 1f, true);
            foreach (int k in new[] { -1, 1 })
            {
                PumpkinAt(Back(k * 0.4f, -0.46f).At(0, 0, 0.035f).S(1, 1, 0.6f), 0.085f, k < 0 ? Pumpkin : Cream, PumpkinHi);
                MapleLeaf(Back(k * 0.74f, 0.33f).At(0, 0, 0.02f).Rz(k * 25f), 0.13f, AutumnLeaf());
                MapleLeaf(Back(k * 0.77f, -0.38f).At(0, 0, 0.02f).Rz(k * -65f), 0.12f, AutumnLeaf());
            }
        }

        // ── Owner ────────────────────────────────────────────────────────────────

        void Gem(Fr f, float r, int a, int b)
        {
            m.Lathe(f, new[] { 0f, -r * 1.15f, r, 0f, r * 0.92f, r * 0.14f, r * 0.55f, r * 0.42f, 0f, r * 0.42f }, 8, 0f, a, b, b, a);
        }

        void Crown(Fr f, float s)
        {
            m.Lathe(f, new[] { 0.19f * s, 0.05f * s, 0.2f * s, 0.07f * s, 0.2f * s, 0.15f * s, 0.21f * s, 0.16f * s, 0.21f * s, 0.18f * s, 0.18f * s, 0.18f * s }, 16, 0f, GoldDark, Gold, GoldDark, Gold, GoldDark);
            m.Ball(f.At(0, 0.15f * s, 0), 0.17f * s, 0.15f * s, 0.17f * s, RedFelt, 12, 7);
            for (int i = 0; i < 8; i++)
            {
                var g = f.Ry(i * 45f);
                if (i % 2 == 0)
                {
                    m.Shape(g.At(0, 0.26f * s, 0.2f * s).Rx(6f), Poly(0.17f * s, -.5f, -.5f, .5f, -.5f, .22f, -.1f, .34f, .2f, 0f, .62f, -.34f, .2f, -.22f, -.1f), 0.025f * s, 0.012f * s, Gold, GoldDark);
                    m.Ball(g.At(0, 0.38f * s, 0.212f * s), 0.028f * s, Silver, 8, 5);
                    m.Tube(Curve(6, t => g.P(0, 0.22f * s + (float)Math.Sin(t * 1.57) * 0.2f * s, (0.19f - 0.19f * t * t) * s)), 0.02f * s, 0.016f * s, 5, Gold);
                }
                m.Ball(g.At(0, 0.11f * s, 0.205f * s), 0.026f * s, 0.03f * s, 0.018f * s, i % 2 == 0 ? RedShine : BlueShine, 8, 5);
            }
            m.Ball(f.At(0, 0.44f * s, 0), 0.042f * s, Gold, 9, 6);
            m.Box(f.At(0, 0.52f * s, 0), 0.026f * s, 0.1f * s, 0.026f * s, Gold); m.Box(f.At(0, 0.53f * s, 0), 0.075f * s, 0.026f * s, 0.026f * s, Gold);
        }

        void Owner()
        {
            Crown(Top(-0.55f).At(0, -0.032f, 0), 0.62f);

            // Diamond on a stand, coin stacks around it.
            var d = Top(0.55f);
            m.Lathe(d, new[] { 0.085f, 0f, 0.085f, 0.02f, 0.03f, 0.03f, 0.022f, 0.065f, 0.05f, 0.085f, 0f, 0.085f }, 12, 0f, GoldDark, Gold, GoldDark, Gold, Gold);
            Gem(d.At(0, 0.19f, 0), 0.105f, Ice, IceDeep);
            for (int i = 0; i < 8; i++) { double a = i * 0.785; m.Spike(d.P((float)Math.Cos(a) * 0.05f, 0.08f, (float)Math.Sin(a) * 0.05f), V((float)Math.Cos(a) * 0.8f, 1, (float)Math.Sin(a) * 0.8f), 0.06f, 0.008f, Gold); }
            foreach (var q in new[] { V(.36f, 6, 0f), V(.43f, 3, -.045f), V(.7f, 5, -.01f), V(.77f, 2, .03f), V(.29f, 2, .03f) })
                for (int i = 0; i < (int)q.y; i++) Coin(Top(q.x + m.R(-0.004f, 0.004f), q.z).At(0, i * 0.0105f, 0), 0.034f);
            foreach (var q in new[] { V(-.32f, .035f, -.02f), V(-.26f, .026f, .03f), V(-.77f, .03f, 0f) }) Gem(Top(q.x, q.z).At(0, q.y * 0.9f, 0).Rz(28f), q.y, m.Pick(RedShine, BlueShine, GreenShine), m.Pick(RedShine, Lilac, Ice));

            // Chain with pendants.
            for (int i = 0; i < 4; i++)
            {
                var a = V(-HW + 0.03f + i * 0.404f, B, CZ); var b = V(-HW + 0.03f + (i + 1) * 0.404f, B, CZ);
                var c = Droop(a, b, 0.06f, 14);
                for (int k = 0; k < 14; k++) m.Ball(Fr.Along((c[k] + c[k + 1]) * 0.5f, c[k + 1] - c[k]), k % 2 == 0 ? 0.012f : 0.007f, 0.019f, k % 2 == 0 ? 0.007f : 0.012f, k % 2 == 0 ? Gold : GoldDark, 6, 4);
                // A ring through the lowest link holds each gem by its gold cap.
                var h = Fr.World((a.x + b.x) / 2, B - 0.069f, CZ);
                m.Tube(Curve(12, t => h.P(0, (float)Math.Cos(t * Math.PI * 2) * 0.013f, (float)Math.Sin(t * Math.PI * 2) * 0.013f)), 0.0035f, 0.0035f, 5, Gold);
                m.Ball(h.At(0, -0.0145f, 0), 0.017f, 0.007f, 0.017f, Gold, 8, 4);
                Gem(h.At(0, -0.031f, 0), 0.034f, i % 2 == 0 ? RedShine : BlueShine, i % 2 == 0 ? RedShine : Ice);
            }

            // Back: OWNER plaque.
            var o = Back(0f, 0f);
            m.Box(o.At(0, 0, 0.012f), 1.06f, 0.36f, 0.024f, Black);
            m.Box(o.At(0, 0, 0.018f), 1.0f, 0.3f, 0.028f, GoldGlit);
            foreach (int k in new[] { -1, 1 })
            {
                m.Box(o.At(0, k * 0.165f, 0.022f), 1.09f, 0.034f, 0.044f, Gold); m.Box(o.At(k * 0.53f, 0, 0.022f), 0.034f, 0.36f, 0.044f, Gold);
                foreach (int j in new[] { -1, 1 }) Gem(o.At(k * 0.53f, j * 0.165f, 0.045f).Rx(90f), 0.036f, RedShine, RedShine);
            }
            m.Text(o.At(0, 0, 0.03f), "OWNER", 0.0315f, 0.034f, Black);
        }
    }
}
