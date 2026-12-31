using System;
using System.Collections.Generic;
using UnityEngine;

namespace YizziCamModV2.Comps
{
    /// <summary>
    /// The decor's texture sheet: one 16x16 pixel tile per material and brightness level.
    /// The tablet's shader (Unlit/Texture) has no colour or lighting, so both are painted in.
    /// </summary>
    static class DecorMats
    {
        public enum Pat { Speckle, Grain, Knit, Fur, Metal, Glitter, Dots, Stripes, Plaid, Weave, Feather, Leaf, Zigzag, Ribs }

        struct Def { public Color A, B; public Pat P; public float Amt; public bool Glow; }

        public const int Tile = 16, Shades = 8, Cols = 2;
        static readonly List<Def> Defs = new List<Def>();

        static Color Rgb(int c) => new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f, 1f);

        static int D(int a, int b, Pat p, float amt = 0.1f, bool glow = false)
        {
            Defs.Add(new Def { A = Rgb(a), B = Rgb(b), P = p, Amt = amt, Glow = glow });
            return Defs.Count - 1;
        }

        // Whites and neutrals
        public static readonly int Snow      = D(0xEEF4FC, 0xFFFFFF, Pat.Speckle, 0.05f);
        public static readonly int Fur       = D(0xF1EDE6, 0xD3CCC4, Pat.Fur, 0.10f);
        public static readonly int Black     = D(0x24222A, 0x3A3844, Pat.Speckle, 0.12f);
        public static readonly int Felt      = D(0x2B2932, 0x403D4B, Pat.Weave, 0.10f);
        public static readonly int Stone     = D(0x8B8D96, 0x6A6C76, Pat.Speckle, 0.14f);
        public static readonly int Silver    = D(0xB4BCC8, 0xF4F8FF, Pat.Metal, 0.05f);
        public static readonly int Gold      = D(0xEBA91D, 0xFFE98A, Pat.Metal, 0.06f);
        public static readonly int GoldDark  = D(0xB0730F, 0xD99A22, Pat.Speckle, 0.10f);
        public static readonly int GoldGlit  = D(0xEDB02A, 0xFFF3B0, Pat.Glitter, 0.12f);
        // Woods and earth
        public static readonly int Bark      = D(0x6B4526, 0x4A2E18, Pat.Grain, 0.12f);
        public static readonly int LightWood = D(0xA8743F, 0x86572C, Pat.Grain, 0.10f);
        public static readonly int Wicker    = D(0xC08A4A, 0x8A5C2B, Pat.Weave, 0.10f);
        public static readonly int Sand      = D(0xEBD093, 0xCDAA66, Pat.Speckle, 0.10f);
        public static readonly int Ginger    = D(0xB56A2C, 0x9A5421, Pat.Speckle, 0.10f);
        public static readonly int BearFur   = D(0xA36A3C, 0x7F4E29, Pat.Fur, 0.12f);
        public static readonly int BearLight = D(0xDDB483, 0xC39763, Pat.Fur, 0.08f);
        public static readonly int Choc      = D(0x5A3320, 0x43241A, Pat.Speckle, 0.10f);
        // Reds and pinks
        public static readonly int RedFelt   = D(0xCC2229, 0xA3161F, Pat.Weave, 0.08f);
        public static readonly int Red       = D(0xDB2A30, 0xF2585A, Pat.Speckle, 0.08f);
        public static readonly int RedShine  = D(0xD6242C, 0xFF9C98, Pat.Metal, 0.05f);
        public static readonly int RedKnit   = D(0xD02A30, 0xF6EDE2, Pat.Knit, 0.08f);
        public static readonly int Berry     = D(0xB3151F, 0xF06A66, Pat.Speckle, 0.08f);
        public static readonly int Pink      = D(0xF58DB4, 0xFFC0D6, Pat.Speckle, 0.07f);
        public static readonly int PinkSoft  = D(0xFBC3D6, 0xFFE4EE, Pat.Speckle, 0.05f);
        public static readonly int PinkDots  = D(0xEF6D9C, 0xFFE9F1, Pat.Dots, 0.05f);
        public static readonly int HeartGlit = D(0xDE1F3C, 0xFF7C8C, Pat.Glitter, 0.10f);
        // Oranges and yellows
        public static readonly int Pumpkin   = D(0xEC7B1A, 0xCC5C0C, Pat.Grain, 0.08f);
        public static readonly int PumpkinHi = D(0xF6952F, 0xE2741A, Pat.Grain, 0.07f);
        public static readonly int Cream     = D(0xF0E2BE, 0xD6C290, Pat.Grain, 0.06f);
        public static readonly int Orange    = D(0xF58A20, 0xFFB14F, Pat.Speckle, 0.08f);
        public static readonly int Yellow    = D(0xFAD22E, 0xFFEE8C, Pat.Speckle, 0.07f);
        public static readonly int Corn      = D(0xF5C834, 0xC98F14, Pat.Weave, 0.08f);
        public static readonly int Wheat     = D(0xDDAE4C, 0xB6852B, Pat.Grain, 0.10f);
        // Greens
        public static readonly int Pine      = D(0x1F7038, 0x3C9A52, Pat.Speckle, 0.14f);
        public static readonly int PineDark  = D(0x15522A, 0x267A3E, Pat.Speckle, 0.14f);
        public static readonly int LeafGreen = D(0x3F9E3C, 0x86CF5F, Pat.Leaf, 0.08f);
        public static readonly int Grass     = D(0x5DBB45, 0x86DB5C, Pat.Speckle, 0.12f);
        public static readonly int Clover    = D(0x249A44, 0x69CF76, Pat.Leaf, 0.07f);
        public static readonly int GreenFelt = D(0x1D8A3E, 0x156A2E, Pat.Weave, 0.08f);
        public static readonly int GreenShine= D(0x1F9A46, 0xA2F0B0, Pat.Metal, 0.05f);
        public static readonly int Bottle    = D(0x1B5434, 0x6FC292, Pat.Metal, 0.05f);
        // Blues and purples
        public static readonly int Ice       = D(0xA9DBF7, 0xECFAFF, Pat.Metal, 0.05f);
        public static readonly int IceDeep   = D(0x6DB9EA, 0xB5E3FA, Pat.Speckle, 0.07f);
        public static readonly int Blue      = D(0x2F7FDD, 0x74B4F8, Pat.Speckle, 0.08f);
        public static readonly int BlueShine = D(0x2470D2, 0xABD6FF, Pat.Metal, 0.05f);
        public static readonly int BlueKnit  = D(0x2C6CC4, 0xE8F1FB, Pat.Knit, 0.08f);
        public static readonly int Wave      = D(0x2598D4, 0x7FD6F2, Pat.Zigzag, 0.05f);
        public static readonly int Purple    = D(0x7C3FB4, 0xA76CDB, Pat.Speckle, 0.09f);
        public static readonly int PurpleFelt= D(0x54308A, 0x3E2169, Pat.Weave, 0.09f);
        public static readonly int Lilac     = D(0xBFA0F0, 0xE2D2FF, Pat.Speckle, 0.06f);
        public static readonly int Mint      = D(0x7FE0B4, 0xC4F6DD, Pat.Speckle, 0.06f);
        // Patterned
        public static readonly int GiftRed   = D(0xC9252E, 0xF7EEDF, Pat.Dots, 0.05f);
        public static readonly int GiftGreen = D(0x1E7F43, 0xEFD27A, Pat.Stripes, 0.05f);
        public static readonly int GiftBlue  = D(0x2A62BE, 0xF1F6FF, Pat.Zigzag, 0.05f);
        public static readonly int PartyStr  = D(0x6B35B8, 0xFFD34A, Pat.Stripes, 0.05f);
        public static readonly int Plaid     = D(0xA6322A, 0xF0C04E, Pat.Plaid, 0.06f);
        public static readonly int EggZig    = D(0x74C4F2, 0xFFF6D8, Pat.Zigzag, 0.04f);
        public static readonly int EggDots   = D(0xFFD95C, 0xF2749E, Pat.Dots, 0.04f);
        public static readonly int EggStr    = D(0x8EE0A8, 0xFFFFFF, Pat.Stripes, 0.04f);
        // Autumn leaves and feathers
        public static readonly int LeafRed   = D(0xC8361C, 0xF0803C, Pat.Leaf, 0.08f);
        public static readonly int LeafOrange= D(0xE8811C, 0xFFC457, Pat.Leaf, 0.08f);
        public static readonly int LeafGold  = D(0xE9B62A, 0xA9761A, Pat.Leaf, 0.08f);
        public static readonly int LeafBrown = D(0x93562A, 0xC98B4C, Pat.Leaf, 0.08f);
        public static readonly int FeathRed  = D(0xB5301F, 0xF3D9A6, Pat.Feather, 0.07f);
        public static readonly int FeathOrng = D(0xE07C20, 0xFFE2A0, Pat.Feather, 0.07f);
        public static readonly int FeathGold = D(0xE6B22E, 0x7A4419, Pat.Feather, 0.07f);
        public static readonly int FeathBrwn = D(0x74431F, 0xE8C48A, Pat.Feather, 0.07f);
        // Food
        public static readonly int Roast     = D(0x9C4E1C, 0xC4742C, Pat.Speckle, 0.10f);
        public static readonly int RoastHi   = D(0xB9641F, 0xE59A48, Pat.Speckle, 0.10f);
        public static readonly int Crust     = D(0xDDA45C, 0xB97B38, Pat.Speckle, 0.10f);
        public static readonly int PieFill   = D(0xCF6A1C, 0xB4530F, Pat.Speckle, 0.08f);
        // Lights: always full brightness
        public static readonly int GlowRed   = D(0xFF3B3B, 0xFFB0A0, Pat.Glitter, 0.04f, true);
        public static readonly int GlowGreen = D(0x4BEB5B, 0xC6FFC0, Pat.Glitter, 0.04f, true);
        public static readonly int GlowBlue  = D(0x4AA8FF, 0xC8E8FF, Pat.Glitter, 0.04f, true);
        public static readonly int GlowGold  = D(0xFFC933, 0xFFF4B8, Pat.Glitter, 0.04f, true);
        public static readonly int GlowPink  = D(0xFF6FC0, 0xFFD0EA, Pat.Glitter, 0.04f, true);
        public static readonly int GlowFace  = D(0xFFB21E, 0xFFEE82, Pat.Speckle, 0.06f, true);
        public static readonly int Moon      = D(0xF4E9B4, 0xD5C586, Pat.Speckle, 0.06f, true);
        public static readonly int Slime     = D(0x62D936, 0xC2FF8A, Pat.Speckle, 0.08f, true);
        public static readonly int Web       = D(0xE6E6F2, 0xC4C4D8, Pat.Speckle, 0.05f, true);
        public static readonly int EyeWhite  = D(0xFFFFFF, 0xF0F0F0, Pat.Speckle, 0.02f, true);

        public static bool Full(int m) => Defs[m].P == Pat.Leaf || Defs[m].P == Pat.Feather;

        static int Rows => (Defs.Count + Cols - 1) / Cols;
        public static int Width => Cols * Shades * Tile;
        public static int Height
        {
            get { int h = 64; while (h < Rows * Tile) h *= 2; return h; }
        }

        /// <summary>UV rectangle (x, y, size, size) of a material at a brightness level.</summary>
        public static void TileRect(int m, int shade, out float x, out float y, out float w, out float h)
        {
            w = (float)Tile / Width; h = (float)Tile / Height;
            x = ((m % Cols) * Shades + shade) * w;
            y = (m / Cols) * h;
        }

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        public static Color32[] Paint()
        {
            int w = Width, h = Height;
            var px = new Color32[w * h];
            for (int m = 0; m < Defs.Count; m++)
            {
                var d = Defs[m];
                for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    Sample(d, m, x, y, out float mix, out float bright);
                    float r = d.A.r + (d.B.r - d.A.r) * mix, g = d.A.g + (d.B.g - d.A.g) * mix, b = d.A.b + (d.B.b - d.A.b) * mix;
                    for (int s = 0; s < Shades; s++)
                    {
                        float k = d.Glow ? 1f : s / (Shades - 1f);
                        float mul = bright * (d.Glow ? 1f : 0.46f + 0.62f * k);
                        // Shadows lean blue, like the game's own painted shading.
                        float cr = 0.86f + 0.14f * k, cg = 0.89f + 0.11f * k, cb = 1.10f - 0.10f * k;
                        int ox = ((m % Cols) * Shades + s) * Tile + x, oy = (m / Cols) * Tile + y;
                        px[oy * w + ox] = new Color32(B(r * mul * cr), B(g * mul * cg), B(b * mul * cb), 255);
                    }
                }
            }
            return px;
        }

        // Colours for the camera's own wood and banana handles: { dark, light } per theme, -1 = leave as is.
        // The wood stays dark enough for the yellow screen text (the owner model's text is black).
        static readonly int[,] Ramps =
        {
            //  wood dark, wood light, handle dark, handle light
            { -1, -1, -1, -1 },                             // None
            { 0x2B1412, 0x9A4A38, 0x0E3A1A, 0x3FAF4E },     // Christmas
            { 0x0E1030, 0x4A4E9C, 0x2A1A5E, 0xE9C04A },     // NewYear
            { 0x1D3248, 0x5F8CAF, 0x2F5C7E, 0xBFE6FA },     // Winter
            { 0x3E1226, 0xA8446C, 0x6E1636, 0xF287AE },     // Valentines
            { 0x2C2412, 0x7D7038, 0x0C3B1C, 0x3FB557 },     // StPatricks
            { 0x33264C, 0x8369AE, 0x6A4A94, 0xF3B9D8 },     // Easter
            { 0x263318, 0x6F8A4A, -1, -1 },                 // Spring
            { 0x12384F, 0x3B8AA2, -1, -1 },                 // Summer
            { 0x1A1024, 0x56407A, 0x2C1746, 0xF08A24 },     // Halloween
            { 0x2A160C, 0x74482A, 0x4A2410, 0xD9782A },     // Fall
            { 0x30190E, 0x80502A, 0x43230F, 0xC9853A },     // Thanksgiving
            { 0x9A650C, 0xFFE27A, 0x8A5A0A, 0xFFD95A },     // Owner
        };

        public static bool Recolours(int theme, bool wood) => Ramps[theme, wood ? 0 : 2] >= 0;

        /// <summary>The theme's version of one pixel of the camera's own texture.</summary>
        public static Color32 Recolour(int theme, bool wood, Color32 c)
        {
            if (!Recolours(theme, wood)) return c;
            Color a = Rgb(Ramps[theme, wood ? 0 : 2]), b = Rgb(Ramps[theme, wood ? 1 : 3]);
            float lum = (0.35f * c.r + 0.5f * c.g + 0.15f * c.b) / 255f;
            float t = Math.Max(0f, Math.Min(1f, wood ? lum * 1.9f - 0.08f : lum * 2.05f - 0.2f)), keep = wood ? 0.2f : 0.06f;
            float M(float x, float y, byte o) => (x + (y - x) * t) * (1f - keep) + o / 255f * keep;
            return new Color32(B(M(a.r, b.r, c.r)), B(M(a.g, b.g, c.g)), B(M(a.b, b.b, c.b)), c.a);
        }

        static byte B(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v * 255f + 0.5f)));

        static void Sample(Def d, int m, int x, int y, out float mix, out float bright)
        {
            float n = Hash(x, y, m), n2 = Hash(x / 2, y / 2, m + 77);
            mix = 0f;
            bright = 1f + (n - 0.5f) * 2f * d.Amt * 0.6f + (n2 - 0.5f) * 2f * d.Amt * 0.7f;
            float cx = Math.Abs(x - 7.5f);
            switch (d.P)
            {
                case Pat.Speckle: mix = n2 > 0.72f ? 0.65f : n > 0.88f ? 0.8f : 0f; break;
                case Pat.Grain:
                    mix = Hash(x, y / 5, m + 5) > 0.62f ? 0.7f : 0f;
                    if (Hash(x, 0, m + 9) > 0.8f) mix = 0.9f;
                    break;
                case Pat.Knit:
                    int k = x % 4, v = k < 2 ? k : 3 - k;
                    int row = (y + v) % 4;
                    if (row == 0) bright *= 0.78f;
                    mix = ((y + v) / 4) % 2 == 0 ? 0.9f : 0f;
                    break;
                case Pat.Fur: mix = Hash(x, y / 3, m + 3) > 0.62f ? 0.7f : 0f; break;
                case Pat.Metal:
                    int dg = (x + y) % 16;
                    mix = dg == 5 || dg == 6 ? 0.95f : dg == 4 || dg == 7 ? 0.5f : dg == 11 ? 0.45f : 0f;
                    break;
                case Pat.Glitter:
                    mix = n > 0.78f ? 1f : n > 0.6f ? 0.4f : 0f;
                    if (n < 0.18f) bright *= d.Glow ? 0.95f : 0.8f;
                    break;
                case Pat.Dots:
                    float dx = (x + (y / 8 % 2) * 4) % 8 - 3.5f, dy = y % 8 - 3.5f;
                    mix = dx * dx + dy * dy < 4.6f ? 1f : 0f;
                    break;
                case Pat.Stripes: mix = (x + y) / 4 % 2 == 0 ? 1f : 0f; break;
                case Pat.Plaid:
                    if (x % 8 < 3) bright *= 0.72f;
                    if (y % 8 < 3) bright *= 0.72f;
                    if (x % 8 == 5 || y % 8 == 5) mix = 0.85f;
                    break;
                case Pat.Weave: mix = (x / 2 + y / 2) % 2 == 0 ? 0.6f : 0f; break;
                case Pat.Feather:
                    if ((int)(cx + y) % 4 == 0) bright *= 0.82f;
                    if (y >= 12) mix = 0.95f; else if (y == 11 || y == 9) mix = 0.45f;
                    if (cx < 1f) mix = Math.Max(mix, 0.55f);
                    break;
                case Pat.Leaf:
                    if (cx < 1f) mix = 0.85f;
                    else if ((y - (int)cx + 16) % 5 == 0) mix = 0.5f;
                    break;
                case Pat.Zigzag: mix = (y + Math.Abs(x % 8 - 4)) % 8 < 3 ? 1f : 0f; break;
                case Pat.Ribs: if (y % 4 == 0) bright *= 0.75f; break;
            }
        }
    }

    /// <summary>A position with its own right/up/forward directions; every move returns a new one.</summary>
    struct Fr
    {
        public Vector3 O, X, Y, Z;

        public static Fr World(float x, float y, float z) => new Fr
        { O = new Vector3(x, y, z), X = new Vector3(1, 0, 0), Y = new Vector3(0, 1, 0), Z = new Vector3(0, 0, 1) };

        /// <summary>A frame at `o` whose up axis is `up`.</summary>
        public static Fr Along(Vector3 o, Vector3 up)
        {
            up = Norm(up);
            var side = Math.Abs(up.y) > 0.9f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0);
            var z = Norm(Vector3.Cross(side, up));
            return new Fr { O = o, X = Vector3.Cross(up, z), Y = up, Z = z };
        }

        internal static Vector3 Norm(Vector3 v)
        {
            float m = (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
            return m > 1e-7f ? v * (1f / m) : new Vector3(0, 1, 0);
        }

        public Vector3 P(float a, float b, float c) => O + X * a + Y * b + Z * c;
        public Fr At(float a, float b, float c) { var f = this; f.O = P(a, b, c); return f; }
        public Fr S(float k) { var f = this; f.X = X * k; f.Y = Y * k; f.Z = Z * k; return f; }
        public Fr S(float a, float b, float c) { var f = this; f.X = X * a; f.Y = Y * b; f.Z = Z * c; return f; }
        static void SC(float deg, out float s, out float c)
        { double r = deg * Math.PI / 180.0; s = (float)Math.Sin(r); c = (float)Math.Cos(r); }
        public Fr Rx(float d) { SC(d, out var s, out var c); var f = this; f.Y = Y * c + Z * s; f.Z = Z * c - Y * s; return f; }
        public Fr Ry(float d) { SC(d, out var s, out var c); var f = this; f.Z = Z * c + X * s; f.X = X * c - Z * s; return f; }
        public Fr Rz(float d) { SC(d, out var s, out var c); var f = this; f.X = X * c + Y * s; f.Y = Y * c - X * s; return f; }
    }

    /// <summary>Collects flat-shaded, textured low-poly shapes into one mesh (one draw call).</summary>
    sealed class DecorMesh
    {
        public readonly List<Vector3> Verts = new List<Vector3>(16384);
        public readonly List<Vector2> Uvs = new List<Vector2>(16384);
        public readonly List<int> Tris = new List<int>(16384);
        public readonly System.Random Rng = new System.Random(20261222);

        const float Texel = 0.0105f;   // size of one texture pixel on the model
        const float Pi2 = (float)(Math.PI * 2);

        public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
        public int Pick(params int[] m) => m[Rng.Next(m.Length)];

        static int Shade(Vector3 n)
        {
            float l = 0.56f + 0.34f * n.y + 0.14f * Math.Abs(n.z) - 0.07f * n.x;
            int s = (int)((l - 0.2f) / 0.72f * (DecorMats.Shades - 1) + 0.5f);
            return Math.Max(0, Math.Min(DecorMats.Shades - 1, s));
        }

        /// <summary>A flat face (3 or 4 corners) turned towards `outward`.</summary>
        public void Face(int mat, Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null, Vector2[] uv = null)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f && d.HasValue) n = Vector3.Cross(c - a, d.Value - a);
            if (n.sqrMagnitude < 1e-14f) return;
            n = Fr.Norm(n);
            bool flip = Vector3.Dot(n, outward) < 0f;
            if (flip) n = n * -1f;

            int count = d.HasValue ? 4 : 3;
            var p = count == 4 ? new[] { a, b, c, d.Value } : new[] { a, b, c };
            var t = new Vector2[count];
            if (uv != null) for (int i = 0; i < count; i++) t[i] = uv[i];
            else
            {
                // Lay the texture flat on the face, upright, at a constant pixel size.
                var up = Math.Abs(n.y) > 0.95f ? new Vector3(0, 0, 1) : new Vector3(0, 1, 0);
                var ux = Fr.Norm(Vector3.Cross(up, n));
                var uy = Vector3.Cross(n, ux);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int i = 0; i < count; i++)
                {
                    t[i] = new Vector2(Vector3.Dot(p[i], ux), Vector3.Dot(p[i], uy)) * (1f / (Texel * DecorMats.Tile));
                    x0 = Math.Min(x0, t[i].x); x1 = Math.Max(x1, t[i].x);
                    y0 = Math.Min(y0, t[i].y); y1 = Math.Max(y1, t[i].y);
                }
                float w = Math.Max(x1 - x0, 1e-5f), h = Math.Max(y1 - y0, 1e-5f);
                float sx = Math.Min(1f, 1f / w), sy = Math.Min(1f, 1f / h);
                float ox = R(0f, 1f) * Math.Max(0f, 1f - w), oy = R(0f, 1f) * Math.Max(0f, 1f - h);
                for (int i = 0; i < count; i++)
                    t[i] = new Vector2((t[i].x - x0) * sx + ox, (t[i].y - y0) * sy + oy);
            }

            DecorMats.TileRect(mat, Shade(n), out float rx, out float ry, out float rw, out float rh);
            int first = Verts.Count;
            for (int i = 0; i < count; i++)
            {
                Verts.Add(p[i]);
                float u = Math.Max(0.02f, Math.Min(0.98f, t[i].x)), v = Math.Max(0.02f, Math.Min(0.98f, t[i].y));
                Uvs.Add(new Vector2(rx + u * rw, ry + v * rh));
            }
            Tri(first, first + 1, first + 2, flip);
            if (count == 4) Tri(first, first + 2, first + 3, flip);
        }

        void Tri(int a, int b, int c, bool flip)
        {
            Tris.Add(a); Tris.Add(flip ? c : b); Tris.Add(flip ? b : c);
        }

        // ── Shapes ───────────────────────────────────────────────────────────────

        /// <summary>A box centred on the frame. `taper` scales the top.</summary>
        public void Box(Fr f, float w, float h, float d, int mat, float taper = 1f)
        {
            w *= 0.5f; h *= 0.5f; d *= 0.5f;
            Vector3 C(int i)
            {
                bool top = (i & 2) != 0; float k = top ? taper : 1f;
                return f.P(((i & 1) != 0 ? w : -w) * k, top ? h : -h, ((i & 4) != 0 ? d : -d) * k);
            }
            void Q(int a, int b, int c, int e)
            {
                var m = (C(a) + C(b) + C(c) + C(e)) * 0.25f - f.O;
                Face(mat, m, C(a), C(b), C(c), C(e));
            }
            Q(0, 1, 3, 2); Q(4, 5, 7, 6); Q(0, 4, 6, 2); Q(1, 5, 7, 3); Q(2, 3, 7, 6); Q(0, 1, 5, 4);
        }

        /// <summary>Spins (radius, height) pairs around the frame's up axis. `rib` pinches every other side.</summary>
        public void Lathe(Fr f, float[] prof, int sides, float rib, params int[] mats)
        {
            int rings = prof.Length / 2;
            Vector3 C(int r, int s)
            {
                float a = Pi2 * s / sides, rad = prof[r * 2] * (s % 2 == 0 ? 1f : 1f - rib);
                return f.P((float)Math.Cos(a) * rad, prof[r * 2 + 1], (float)Math.Sin(a) * rad);
            }
            for (int r = 0; r + 1 < rings; r++)
            {
                float mid = (prof[r * 2 + 1] + prof[r * 2 + 3]) * 0.5f;
                float dr = prof[r * 2] - prof[r * 2 + 2], dy = prof[r * 2 + 3] - prof[r * 2 + 1];
                int mat = mats[r % mats.Length];
                for (int s = 0; s < sides; s++)
                {
                    float a = Pi2 * (s + 0.5f) / sides;
                    // Outward follows the profile's slope, so flat rims and lids face the right way.
                    var o = f.X * ((float)Math.Cos(a) * dy) + f.Z * ((float)Math.Sin(a) * dy) + f.Y * dr;
                    Face(mat, o, C(r, s), C(r + 1, s), C(r + 1, s + 1), C(r, s + 1));
                }
            }
        }

        public void Ball(Fr f, float rx, float ry, float rz, int mat, int sides = 8, int rings = 5, float rib = 0f)
        {
            var prof = new float[(rings + 1) * 2];
            for (int i = 0; i <= rings; i++)
            {
                double a = Math.PI * i / rings;
                prof[i * 2] = (float)Math.Sin(a);
                prof[i * 2 + 1] = -(float)Math.Cos(a);
            }
            Lathe(f.S(rx, ry, rz), prof, sides, rib, mat);
        }

        public void Ball(Fr f, float r, int mat, int sides = 8, int rings = 5) => Ball(f, r, r, r, mat, sides, rings);

        /// <summary>A tube through points; the radius runs r0 to r1 and materials alternate per segment.</summary>
        public void Tube(IList<Vector3> pts, float r0, float r1, int sides, params int[] mats)
        {
            int n = pts.Count;
            var dir = Fr.Norm(pts[1] - pts[0]);
            var fr = Fr.Along(pts[0], dir);
            Vector3 ax = fr.X;
            var ring = new Vector3[n, sides];
            for (int i = 0; i < n; i++)
            {
                var t = Fr.Norm(pts[Math.Min(i + 1, n - 1)] - pts[Math.Max(i - 1, 0)]);
                ax = Fr.Norm(ax - t * Vector3.Dot(ax, t));
                var ay = Vector3.Cross(t, ax);
                float r = r0 + (r1 - r0) * i / (n - 1);
                for (int s = 0; s < sides; s++)
                {
                    float a = Pi2 * s / sides;
                    ring[i, s] = pts[i] + ax * ((float)Math.Cos(a) * r) + ay * ((float)Math.Sin(a) * r);
                }
            }
            for (int i = 0; i + 1 < n; i++)
            {
                var c = (pts[i] + pts[i + 1]) * 0.5f;
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    var mid = (ring[i, s] + ring[i, s2] + ring[i + 1, s] + ring[i + 1, s2]) * 0.25f;
                    Face(mats[i % mats.Length], mid - c, ring[i, s], ring[i + 1, s], ring[i + 1, s2], ring[i, s2]);
                }
            }
            for (int s = 1; s + 1 < sides; s++)
            {
                if (r0 > 0.0015f) Face(mats[0], pts[0] - pts[1], ring[0, 0], ring[0, s], ring[0, s + 1]);
                if (r1 > 0.0015f) Face(mats[(n - 2) % mats.Length], pts[n - 1] - pts[n - 2], ring[n - 1, 0], ring[n - 1, s], ring[n - 1, s + 1]);
            }
        }

        /// <summary>
        /// A flat outline (visible around its centre) `thick` deep, with the middle raised by `puff`
        /// on both sides. The back is skipped with `back: false` for pieces lying on a surface.
        /// </summary>
        public void Shape(Fr f, Vector2[] poly, float thick, float puff, int mat, int edge = -1, bool back = true)
        {
            if (edge < 0) edge = mat;
            float h = thick * 0.5f, x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
            foreach (var p in poly) { x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x); y0 = Math.Min(y0, p.y); y1 = Math.Max(y1, p.y); }
            bool full = DecorMats.Full(mat);
            Vector2 U(Vector2 p) => new Vector2((p.x - x0) / (x1 - x0), (p.y - y0) / (y1 - y0));
            for (int i = 0; i < poly.Length; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Length];
                var uv = full ? new[] { U(new Vector2(0, 0)), U(a), U(b) } : null;
                Face(mat, f.Z, f.P(0, 0, h + puff), f.P(a.x, a.y, h), f.P(b.x, b.y, h), null, uv);
                if (back) Face(mat, f.Z * -1f, f.P(0, 0, -h - puff), f.P(a.x, a.y, -h), f.P(b.x, b.y, -h), null, uv);
                if (thick > 0.001f)
                {
                    var o = f.X * (b.y - a.y) - f.Y * (b.x - a.x);
                    var m = f.X * (a.x + b.x) + f.Y * (a.y + b.y);
                    if (Area(poly) < 0f) o = o * -1f;
                    Face(edge, o.sqrMagnitude > 0 ? o : m, f.P(a.x, a.y, -h), f.P(a.x, a.y, h), f.P(b.x, b.y, h), f.P(b.x, b.y, -h));
                }
            }
        }

        static float Area(Vector2[] p)
        {
            float a = 0;
            for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; a += p[i].x * q.y - q.x * p[i].y; }
            return a;
        }

        /// <summary>A thin three-sided spike (pine needles, grass, icicles, sun rays).</summary>
        public void Spike(Vector3 at, Vector3 dir, float len, float wid, int mat)
        {
            var f = Fr.Along(at, dir);
            var tip = f.P(0, len, 0);
            for (int i = 0; i < 3; i++)
            {
                double a = Math.PI * 2 * i / 3, b = Math.PI * 2 * (i + 1) / 3, m = (a + b) / 2;
                Face(mat, f.X * (float)Math.Cos(m) + f.Z * (float)Math.Sin(m),
                    f.P((float)Math.Cos(a) * wid, 0, (float)Math.Sin(a) * wid), tip,
                    f.P((float)Math.Cos(b) * wid, 0, (float)Math.Sin(b) * wid));
            }
        }

        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            ['O'] = "01110100011000110001100011000101110", ['W'] = "10001100011000110101101011101110001",
            ['N'] = "10001110011010110011100011000110001", ['E'] = "11111100001000011110100001000011111",
            ['R'] = "11110100011000111110101001001010001", ['I'] = "01110001000010000100001000010001110",
            ['P'] = "11110100011000111110100001000010000",
            ['0'] = "01110100011001110101110011000101110", ['1'] = "00100011000010000100001000010001110",
            ['2'] = "01110100010000100110010001000011111", ['3'] = "11110000010000101110000010000111110",
            ['4'] = "00010001100101010010111110001000010", ['5'] = "11111100001111000001000011000101110",
            ['6'] = "00110010001000011110100011000101110", ['7'] = "11111000010001000100010000100001000",
            ['8'] = "01110100011000101110100011000101110", ['9'] = "01110100011000101111000010001001100",
        };

        /// <summary>Raised pixel letters, centred on the frame and facing its Z axis.</summary>
        public void Text(Fr f, string s, float px, float depth, int mat, float grow = 0f)
        {
            float x = -(s.Length * 6 - 1) * px * 0.5f;
            foreach (char ch in s)
            {
                if (Glyphs.TryGetValue(ch, out var g))
                    for (int r = 0; r < 7; r++)
                    for (int c = 0; c < 5; c++)
                    {
                        if (g[r * 5 + c] != '1') continue;
                        int e = c; while (e + 1 < 5 && g[r * 5 + e + 1] == '1') e++;
                        float w = (e - c + 1) * px;
                        Box(f.At(x + c * px + w * 0.5f, (3 - r) * px, depth * 0.5f), w + grow, px + grow, depth, mat);
                        c = e;
                    }
                x += 6 * px;
            }
        }

        // ── Outlines and paths ───────────────────────────────────────────────────

        public static Vector2[] Star(int points, float outer, float inner)
        {
            var p = new Vector2[points * 2];
            for (int i = 0; i < p.Length; i++)
            {
                double a = Math.PI * i / points; float r = i % 2 == 0 ? outer : inner;
                p[i] = new Vector2((float)Math.Sin(a) * r, (float)Math.Cos(a) * r);
            }
            return p;
        }

        public static Vector2[] Oval(float w, float h, int n = 10, float point = 0f)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                double a = Math.PI * 2 * i / n; float y = (float)Math.Cos(a);
                p[i] = new Vector2((float)Math.Sin(a) * w * 0.5f * (1f - point * Math.Max(0f, y)), y * h * 0.5f);
            }
            return p;
        }

        public static Vector2[] Heart(float s)
        {
            float[] q = { 0f, .24f, .10f, .40f, .28f, .46f, .44f, .36f, .50f, .16f, .44f, -.06f, .26f, -.28f, 0f, -.52f };
            return Mirror(q, s);
        }

        public static Vector2[] Maple(float s)
        {
            float[] q = { 0f, .52f, .09f, .30f, .19f, .36f, .17f, .14f, .34f, .26f, .37f, .16f, .52f, .12f, .40f, -.04f, .44f, -.12f, .20f, -.22f, .22f, -.32f, .02f, -.28f, .02f, -.52f };
            return Mirror(q, s);
        }

        public static Vector2[] Poly(float s, params float[] q)
        {
            var p = new Vector2[q.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(q[i * 2] * s, q[i * 2 + 1] * s);
            return p;
        }

        /// <summary>Mirrors a right-hand outline (top to bottom) into a closed one.</summary>
        public static Vector2[] Mirror(float[] q, float s)
        {
            var p = new List<Vector2>();
            for (int i = 0; i < q.Length; i += 2) p.Add(new Vector2(q[i] * s, q[i + 1] * s));
            for (int i = q.Length - 2; i >= 0; i -= 2) if (q[i] > 0.001f) p.Add(new Vector2(-q[i] * s, q[i + 1] * s));
            return p.ToArray();
        }

        public static Vector3[] Curve(int n, Func<float, Vector3> f)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) p[i] = f((float)i / n);
            return p;
        }

        public static Vector3[] Droop(Vector3 a, Vector3 b, float sag, int n) =>
            Curve(n, t => a + (b - a) * t + new Vector3(0, -sag * 4f * t * (1f - t), 0));
    }
}
