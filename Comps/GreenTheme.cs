using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace YizziCamModV2.Comps
{
    /// <summary>
    /// "GREEN" tablet theme - a flat, rounded, semi-transparent green panel with a dark
    /// green outline, and flat rounded buttons done the same way.
    ///
    /// Design notes (these matter, do not "optimise" them away):
    ///
    ///  * NO MODELS. Every shape here is a mesh generated at runtime: a flat rounded
    ///    rectangle for the faces, and a flat rounded RING for the borders.
    ///
    ///  * NOTHING MOVES. ApplyTheme() aliases this theme onto the DEFAULT geometry pass,
    ///    which restores original meshes, positions and scales. We then swap only the
    ///    MeshFilter meshes. No transform is touched, so buttons stay exactly put.
    ///
    ///  * Borders are RINGS, not larger solid copies. A ring cannot hide the panel no
    ///    matter which side of it ends up nearer the camera, so there is no need to guess
    ///    a "push back" direction.
    ///
    ///  * AXES: on this tablet the face plane is Y-Z and X is depth. Proof from existing
    ///    code: back buttons are nudged "right (-Z) up (+Y)" and page title canvases are
    ///    rotated Euler(0, 90, 0). All generated meshes therefore live in the Y-Z plane.
    ///
    ///  * Every face mesh is built from the ORIGINAL mesh's local bounds, so the flat
    ///    version occupies exactly the same footprint as the shape it replaces.
    /// </summary>
    internal static class GreenTheme
    {
        // ---- Palette -------------------------------------------------------------
        // Buttons are deliberately LIGHTER and more opaque than the panel. The first
        // attempt made them darker, which made them melt into the background.
        // Panel and buttons share the SAME vibrant green. Only the alpha differs, so the
        // panel stays see-through while the buttons read as solid.
        const string GreenHex = "#0F3D24";

        static readonly Color PanelFill   = Hex(GreenHex, 0.72f);  // vibrant green, see-through
        static readonly Color PanelBorder = Hex("#000000", 1.00f); // BLACK outline
        static readonly Color ButtonFill  = Hex(GreenHex, 0.92f);  // same green, more solid
        static readonly Color ButtonEdge  = Hex("#000000", 1.00f); // BLACK outline

        // ---- Outline -------------------------------------------------------------
        // Thickness in METRES, converted per-axis so the tablet's non-uniform scale
        // cannot make the outline thicker vertically than horizontally.
        const float OutlineWorldThickness = 0.006f;

        // ---- Flush -------------------------------------------------------------
        // Pulls the pages (buttons + labels) and the camera screen toward the panel
        // plane. 1 = unchanged, 0 = flat against the panel.
        const float FlushFactor = 0.10f;

        // After flushing, nudge these back out along the panel normal so they sit ON the
        // surface rather than inside it. In metres, applied on whichever side the object
        // originally sat, so no direction guessing.
        const float ScreenLift = 0.008f;   // previews were clipping through the tablet
        const float TextLift   = 0.004f;   // labels were sinking into buttons/panel
        static readonly Color LabelColor  = Color.white;            // like the reference shot

        // ---- Font restyling: OFF, and it should stay off ------------------------
        // These labels were laid out for the mod's original font, at hand-tuned sizes and
        // positions. Swapping in Arial changed the metrics and broke them three separate
        // ways: mid-word wrapping ("GENERAL" -> "GENER AL"), then giant overflowing
        // labels, then overlapping status lines ("RAW:OFFTHEME:GRN").
        //
        // Colour is safe to change because it cannot affect layout. Font, size, wrapping
        // and best-fit are NOT safe. Only turn this on with a font whose metrics match,
        // e.g. JetBrains Mono Bold (Apache-2.0), and expect to re-tune the label boxes.
        static readonly bool RestyleFont = false;

        // ---- Tablet size ---------------------------------------------------------
        // Scales the whole tablet root, so every page and button grows together and the
        // layout is preserved exactly (nothing shifts relative to anything else).
        const float TabletScale = 1.35f;

        // ---- Render order --------------------------------------------------------
        // Everything here is transparent with ZWrite off, so Unity would otherwise sort
        // these purely by camera distance. Buttons sit almost coplanar with the panel,
        // so that sorting flickered some of them BEHIND it and tinted them green.
        // Explicit queues force the correct back-to-front order every frame.
        // CRITICAL: Unity UI text renders at queue 3000. Everything here must stay BELOW
        // that, or the buttons paint over their own labels (which is exactly what
        // happened when these were 3000-3012). Panel first, then borders, then buttons,
        // then the text on top at 3000.
        const int QPanel       = 2985;
        const int QPanelBorder = 2987;
        const int QButton      = 2992;
        const int QButtonEdge  = 2994;

        // ---- Shape tuning --------------------------------------------------------
        // The panel's corner radius is computed in LOCAL space and then stretched by the
        // tablet's very non-uniform scale (Y ~25x vs Z ~14x). That is exactly the
        // "bevel a square, then stretch it into a rectangle" look - so we just need the
        // radius to be big enough for the stretch to read.
        const float PanelCornerFrac  = 0.20f;  // corner radius as a fraction of the short side
        const float ButtonCornerFrac = 0.22f;  // buttons are small, so proportionally rounder
        const float BorderFrac       = 0.05f;  // ring thickness as a fraction of the short side
        const float BorderMinFrac    = 0.02f;  // ...but never thinner than this
        const int   CornerSegments   = 6;      // smoothness of each rounded corner
        const float BorderLift       = 0.0015f;// tiny X offset so the ring never z-fights
        const string BorderName      = "YzGreenBorder";

        static bool _active;
        static Font _arialBold;

        // Saved originals so the theme reverts cleanly.
        static readonly Dictionary<Renderer, Material[]> _origMats   = new Dictionary<Renderer, Material[]>();
        static readonly Dictionary<MeshFilter, Mesh>     _origMeshes = new Dictionary<MeshFilter, Mesh>();
        static readonly Dictionary<Text, Font>              _origFonts  = new Dictionary<Text, Font>();
        static readonly Dictionary<Text, FontStyle>         _origStyles = new Dictionary<Text, FontStyle>();
        static readonly Dictionary<Text, Color>             _origColors = new Dictionary<Text, Color>();
        static readonly Dictionary<Text, HorizontalWrapMode> _origHWrap = new Dictionary<Text, HorizontalWrapMode>();
        static readonly Dictionary<Text, VerticalWrapMode>   _origVWrap = new Dictionary<Text, VerticalWrapMode>();
        static readonly Dictionary<Text, bool>               _origBestFit = new Dictionary<Text, bool>();
        static readonly Dictionary<Text, int>                _origMinSize = new Dictionary<Text, int>();
        static readonly Dictionary<Text, int>                _origMaxSize = new Dictionary<Text, int>();
        static readonly List<GameObject>                 _borders    = new List<GameObject>();

        static Color Hex(string hex, float a)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.green;
            c.a = a;
            return c;
        }

        // ---- Flat mesh generation -------------------------------------------------

        /// <summary>Perimeter of a rounded rectangle in the Y-Z plane, counter-clockwise.</summary>
        static List<Vector2> RoundedPerimeter(float hy, float hz, float radius)
        {
            radius = Mathf.Max(0f, Mathf.Min(radius, Mathf.Min(hy, hz) * 0.95f));

            var pts = new List<Vector2>();

            // Corner arc centres, walking counter-clockwise in (y, z).
            Vector2[] centres =
            {
                new Vector2( hy - radius,  hz - radius),   //  +y +z
                new Vector2(-hy + radius,  hz - radius),   //  -y +z
                new Vector2(-hy + radius, -hz + radius),   //  -y -z
                new Vector2( hy - radius, -hz + radius),   //  +y -z
            };
            float[] startAngle = { 0f, 90f, 180f, 270f };

            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= CornerSegments; s++)
                {
                    float a = (startAngle[c] + 90f * s / CornerSegments) * Mathf.Deg2Rad;
                    pts.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }
            return pts;
        }

        /// <summary>Solid flat rounded rectangle, double sided, lying at local X = x.</summary>
        static Mesh MakeFlatFace(float hy, float hz, float radius, float x, Vector2 centre, string name)
        {
            var ring = RoundedPerimeter(hy, hz, radius);
            int n = ring.Count;

            var verts = new List<Vector3>(2 * (n + 1));
            var tris  = new List<int>();

            // --- front ---
            int frontCentre = verts.Count;
            verts.Add(new Vector3(x, centre.x, centre.y));
            for (int i = 0; i < n; i++)
                verts.Add(new Vector3(x, centre.x + ring[i].x, centre.y + ring[i].y));

            for (int i = 0; i < n; i++)
            {
                int a = frontCentre + 1 + i;
                int b = frontCentre + 1 + ((i + 1) % n);
                tris.Add(frontCentre); tris.Add(a); tris.Add(b);
            }

            // --- back (duplicated verts, reversed winding) ---
            int backCentre = verts.Count;
            verts.Add(new Vector3(x, centre.x, centre.y));
            for (int i = 0; i < n; i++)
                verts.Add(new Vector3(x, centre.x + ring[i].x, centre.y + ring[i].y));

            for (int i = 0; i < n; i++)
            {
                int a = backCentre + 1 + i;
                int b = backCentre + 1 + ((i + 1) % n);
                tris.Add(backCentre); tris.Add(b); tris.Add(a);
            }

            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Flat rounded ring (outline), double sided, lying at local X = x.</summary>
        static Mesh MakeFlatRing(float hy, float hz, float radius, float thickness, float x, Vector2 centre, string name)
        {
            var outer = RoundedPerimeter(hy, hz, radius);
            var inner = RoundedPerimeter(Mathf.Max(0.0001f, hy - thickness),
                                         Mathf.Max(0.0001f, hz - thickness),
                                         Mathf.Max(0f, radius - thickness));
            int n = Mathf.Min(outer.Count, inner.Count);

            var verts = new List<Vector3>(4 * n);
            var tris  = new List<int>();

            // --- front ---
            int baseF = verts.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(x, centre.x + outer[i].x, centre.y + outer[i].y));
                verts.Add(new Vector3(x, centre.x + inner[i].x, centre.y + inner[i].y));
            }
            for (int i = 0; i < n; i++)
            {
                int o0 = baseF + 2 * i;
                int i0 = o0 + 1;
                int o1 = baseF + 2 * ((i + 1) % n);
                int i1 = o1 + 1;
                tris.Add(o0); tris.Add(o1); tris.Add(i1);
                tris.Add(o0); tris.Add(i1); tris.Add(i0);
            }

            // --- back ---
            int baseB = verts.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(x, centre.x + outer[i].x, centre.y + outer[i].y));
                verts.Add(new Vector3(x, centre.x + inner[i].x, centre.y + inner[i].y));
            }
            for (int i = 0; i < n; i++)
            {
                int o0 = baseB + 2 * i;
                int i0 = o0 + 1;
                int o1 = baseB + 2 * ((i + 1) % n);
                int i1 = o1 + 1;
                tris.Add(o0); tris.Add(i1); tris.Add(o1);
                tris.Add(o0); tris.Add(i0); tris.Add(i1);
            }

            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---- Custom tablet model (Assets/YizziTablet.stl) ------------------------
        // Monk's own model: a flat rounded panel, 620 triangles, centred on origin,
        // X = 0 (no thickness), Y = 1.0 (long side), Z = 0.56 (short side).
        //
        // The catch: the Tablet GameObject carries a very non-uniform scale
        // (~2.35, 25.15, 14.24). Feeding it a correctly proportioned mesh would stretch
        // it ~10x more on one axis than the other. So we bake a per-axis factor of
        // S / lossyScale into the vertices, which makes the TOTAL transform uniform and
        // the model render at its true modelled proportions.

        static Mesh _customTablet;
        static bool _customTried;

        static Mesh ParseBinaryStl(byte[] data, string name)
        {
            if (data == null || data.Length < 84) return null;

            uint triCount = System.BitConverter.ToUInt32(data, 80);
            if (triCount == 0 || data.Length < 84 + (long)triCount * 50) return null;

            int vCount = (int)triCount * 3;
            var verts = new Vector3[vCount];
            var tris  = new int[vCount];

            int offset = 84;
            for (uint t = 0; t < triCount; t++)
            {
                offset += 12;                       // skip the face normal
                int baseIdx = (int)t * 3;
                for (int v = 0; v < 3; v++)
                {
                    verts[baseIdx + v] = new Vector3(
                        System.BitConverter.ToSingle(data, offset),
                        System.BitConverter.ToSingle(data, offset + 4),
                        System.BitConverter.ToSingle(data, offset + 8));
                    tris[baseIdx + v] = baseIdx + v;
                    offset += 12;
                }
                offset += 2;                        // attribute byte count
            }

            var mesh = new Mesh { name = name };
            if (vCount > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices  = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh LoadCustomTabletMesh()
        {
            if (_customTried) return _customTablet;
            _customTried = true;

            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream("YizziCamModV2.Assets.YizziTablet"))
                {
                    if (s == null) { ButtonDiag.Note("GreenTheme: YizziTablet.stl resource MISSING"); return null; }
                    byte[] data;
                    using (var ms = new System.IO.MemoryStream()) { s.CopyTo(ms); data = ms.ToArray(); }
                    _customTablet = ParseBinaryStl(data, "YizziCustomTablet");
                    ButtonDiag.Note("GreenTheme: custom tablet STL loaded, tris="
                        + (_customTablet != null ? (_customTablet.triangles.Length / 3).ToString() : "FAILED")
                        + (_customTablet != null ? " bounds=" + _customTablet.bounds.size : ""));
                }
            }
            catch (System.Exception e) { ButtonDiag.Note("GreenTheme: STL load failed: " + e.Message); }

            return _customTablet;
        }

        /// <summary>
        /// Builds an outline that follows the silhouette of a FLAT mesh.
        ///
        /// Boundary edges (used by exactly one triangle) form the outline loop. Each
        /// boundary vertex is pushed outward along the average of its adjacent edge
        /// normals, which keeps the thickness even around corners.
        ///
        /// All the maths is done in world-proportional space (local * lossyScale), so the
        /// tablet's very non-uniform scale cannot make the outline ~1.8x thicker
        /// vertically than horizontally. The offset is converted back at the end.
        /// </summary>
        static Mesh MakeOutline(Mesh src, float worldThickness, Vector3 lossy, string name)
        {
            if (src == null) return null;

            var verts = src.vertices;
            var tris  = src.triangles;
            if (verts.Length == 0 || tris.Length < 3) return null;

            float sy = Mathf.Abs(lossy.y) > 1e-6f ? Mathf.Abs(lossy.y) : 1f;
            float sz = Mathf.Abs(lossy.z) > 1e-6f ? Mathf.Abs(lossy.z) : 1f;

            // --- weld duplicate vertices (STL stores every triangle separately) ---
            var map     = new Dictionary<long, int>();
            var welded  = new List<Vector3>();
            var index   = new int[verts.Length];
            const float Q = 100000f;

            for (int i = 0; i < verts.Length; i++)
            {
                int qy = Mathf.RoundToInt(verts[i].y * Q);
                int qz = Mathf.RoundToInt(verts[i].z * Q);
                long key = (((long)qy) << 32) | (uint)qz;

                int id;
                if (!map.TryGetValue(key, out id))
                {
                    id = welded.Count;
                    welded.Add(verts[i]);
                    map[key] = id;
                }
                index[i] = id;
            }

            // --- count edges; boundary edges belong to exactly one triangle ---
            var edgeCount = new Dictionary<long, int>();
            var edgePair  = new Dictionary<long, int[]>();

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                for (int e = 0; e < 3; e++)
                {
                    int a = index[tris[t + e]];
                    int b = index[tris[t + (e + 1) % 3]];
                    if (a == b) continue;

                    int lo = Mathf.Min(a, b), hi = Mathf.Max(a, b);
                    long key = (((long)lo) << 32) | (uint)hi;

                    int c;
                    edgeCount[key] = edgeCount.TryGetValue(key, out c) ? c + 1 : 1;
                    if (!edgePair.ContainsKey(key)) edgePair[key] = new[] { lo, hi };
                }
            }

            var boundary = new List<int[]>();
            foreach (var kv in edgeCount)
                if (kv.Value == 1) boundary.Add(edgePair[kv.Key]);

            if (boundary.Count == 0) return null;

            // --- centroid of the boundary, in world-proportional space ---
            Vector2 centroid = Vector2.zero;
            int cN = 0;
            foreach (var e in boundary)
            {
                centroid += new Vector2(welded[e[0]].y * sy, welded[e[0]].z * sz);
                centroid += new Vector2(welded[e[1]].y * sy, welded[e[1]].z * sz);
                cN += 2;
            }
            centroid /= Mathf.Max(1, cN);

            // --- accumulate outward normals per boundary vertex ---
            var normal = new Dictionary<int, Vector2>();
            foreach (var e in boundary)
            {
                Vector2 pa = new Vector2(welded[e[0]].y * sy, welded[e[0]].z * sz);
                Vector2 pb = new Vector2(welded[e[1]].y * sy, welded[e[1]].z * sz);

                Vector2 d = (pb - pa).normalized;
                Vector2 n = new Vector2(d.y, -d.x);
                if (Vector2.Dot(n, ((pa + pb) * 0.5f) - centroid) < 0f) n = -n;

                Vector2 acc;
                normal[e[0]] = normal.TryGetValue(e[0], out acc) ? acc + n : n;
                normal[e[1]] = normal.TryGetValue(e[1], out acc) ? acc + n : n;
            }

            // --- outer position for each boundary vertex ---
            var outer = new Dictionary<int, Vector3>();
            foreach (var kv in normal)
            {
                Vector2 n = kv.Value.sqrMagnitude > 1e-12f ? kv.Value.normalized : Vector2.up;
                Vector2 off = n * worldThickness;
                Vector3 p = welded[kv.Key];
                outer[kv.Key] = new Vector3(p.x, p.y + off.x / sy, p.z + off.y / sz);
            }

            // --- ribbon between the silhouette and its offset copy, double sided ---
            var ov = new List<Vector3>();
            var ot = new List<int>();

            foreach (var e in boundary)
            {
                Vector3 ia = welded[e[0]], ib = welded[e[1]];
                Vector3 oa = outer[e[0]],  ob = outer[e[1]];

                int b0 = ov.Count;
                ov.Add(ia); ov.Add(ib); ov.Add(ob); ov.Add(oa);

                ot.Add(b0); ot.Add(b0 + 1); ot.Add(b0 + 2);
                ot.Add(b0); ot.Add(b0 + 2); ot.Add(b0 + 3);

                ot.Add(b0); ot.Add(b0 + 2); ot.Add(b0 + 1);
                ot.Add(b0); ot.Add(b0 + 3); ot.Add(b0 + 2);
            }

            var m = new Mesh { name = name };
            if (ov.Count > 65535) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(ov);
            m.SetTriangles(ot, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();

            ButtonDiag.Note("GreenTheme: outline built from " + boundary.Count
                + " boundary edges (" + welded.Count + " welded verts)");
            return m;
        }

        /// <summary>Applies Monk's STL to the tablet body. Returns false to fall back.</summary>
        static bool ApplyCustomTablet(GameObject host, Material fill)
        {
            if (host == null) return false;

            var src = LoadCustomTabletMesh();
            if (src == null) return false;

            var mf = host.GetComponent<MeshFilter>();
            var mr = host.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return false;

            if (!_origMeshes.ContainsKey(mf)) _origMeshes[mf] = mf.sharedMesh;

            Bounds ob = _origMeshes[mf].bounds;
            Vector3 ls = host.transform.lossyScale;
            Bounds sb = src.bounds;

            // Match the panel's existing world length along the long (Y) axis.
            float origWorldY = ob.size.y * Mathf.Abs(ls.y);
            float srcY = Mathf.Max(1e-6f, sb.size.y);
            float S = origWorldY / srcY;

            float sx = Mathf.Abs(ls.x) > 1e-6f ? S / Mathf.Abs(ls.x) : S;
            float sy = Mathf.Abs(ls.y) > 1e-6f ? S / Mathf.Abs(ls.y) : S;
            float sz = Mathf.Abs(ls.z) > 1e-6f ? S / Mathf.Abs(ls.z) : S;

            var verts = src.vertices;
            for (int i = 0; i < verts.Length; i++)
                verts[i] = new Vector3(verts[i].x * sx, verts[i].y * sy, verts[i].z * sz);

            var m = new Mesh { name = "YizziCustomTablet_Fitted" };
            if (verts.Length > 65535) m.indexFormat = IndexFormat.UInt32;
            m.vertices  = verts;
            m.triangles = src.triangles;
            m.RecalculateNormals();
            m.RecalculateBounds();

            mf.sharedMesh = m;
            SwapMaterial(mr, fill);

            // Black outline traced from the model's own silhouette.
            if (host.transform.Find(BorderName) == null)
            {
                var outline = MakeOutline(m, OutlineWorldThickness, ls, "YzTabletOutline");
                if (outline != null)
                {
                    var go = new GameObject(BorderName);
                    go.transform.SetParent(host.transform, false);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale    = Vector3.one;
                    go.layer = host.layer;

                    go.AddComponent<MeshFilter>().sharedMesh = outline;
                    var omr = go.AddComponent<MeshRenderer>();
                    omr.sharedMaterial    = MakeMat(PanelBorder, QPanelBorder);
                    omr.shadowCastingMode = ShadowCastingMode.Off;
                    omr.receiveShadows    = false;
                    _borders.Add(go);
                }
            }

            ButtonDiag.Note("GreenTheme: custom tablet fitted. lossyScale=" + ls
                + " S=" + S.ToString("F4")
                + " meshScale=(" + sx.ToString("F5") + "," + sy.ToString("F5") + "," + sz.ToString("F5") + ")"
                + " finalWorld=" + new Vector3(sb.size.x * sx * Mathf.Abs(ls.x),
                                               sb.size.y * sy * Mathf.Abs(ls.y),
                                               sb.size.z * sz * Mathf.Abs(ls.z)));
            return true;
        }

        // ---- Unity's built-in 9-slice UI sprite ----------------------------------
        // CastingShouldBeFree's tablet is simply:
        //     Image sprite=Background type=Sliced border=(10,10,10,10) rect=32x32
        // "Background" is a STOCK UNITY sprite (the same prefabs also use UISprite and
        // UIMask, which are stock too), so we can use the identical asset ourselves.
        // 9-slicing is what gives their panel crisp, uniform corners at any size, versus
        // generated geometry whose corners stretch with the rectangle.

        static Sprite _bgSprite;
        static bool _bgTried;

        /// <summary>Border inset as a 0-1 UV fraction (theirs is 10px on a 32px sprite).</summary>
        static float SpriteUvBorder(Sprite s)
        {
            if (s == null) return 10f / 32f;
            float w = s.rect.width > 0f ? s.rect.width : 32f;
            float b = s.border.x > 0f ? s.border.x : 10f;
            return Mathf.Clamp(b / w, 0.05f, 0.45f);
        }

        static Sprite BackgroundSprite()
        {
            if (_bgTried) return _bgSprite;
            _bgTried = true;

            string[] builtin = { "UI/Skin/Background.psd", "UI/Skin/UISprite.psd" };
            foreach (var n in builtin)
            {
                try { _bgSprite = Resources.GetBuiltinResource<Sprite>(n); } catch { }
                if (_bgSprite != null) break;
            }

            ButtonDiag.Note("GreenTheme: builtin sprite = "
                + (_bgSprite == null ? "NONE (falling back to generated rounded rect)"
                                     : _bgSprite.name + " tex=" + (_bgSprite.texture != null ? _bgSprite.texture.name : "null")));
            return _bgSprite;
        }

        /// <summary>
        /// A 9-sliced quad in the Y-Z plane: a 4x4 vertex grid where the corner cells keep
        /// a fixed size and only the middle row/column stretch. This is exactly what
        /// UnityEngine.UI.Image does for Image.Type.Sliced.
        /// </summary>
        static Mesh MakeNineSlice(float hy, float hz, float corner, float x, Vector2 c, float uvBorder, string name)
        {
            corner = Mathf.Min(corner, Mathf.Min(hy, hz) * 0.98f);

            float[] ys = { -hy, -hy + corner,  hy - corner,  hy };
            float[] zs = { -hz, -hz + corner,  hz - corner,  hz };
            float[] vs = { 0f, uvBorder, 1f - uvBorder, 1f };
            float[] us = { 0f, uvBorder, 1f - uvBorder, 1f };

            var verts = new List<Vector3>(32);
            var uvs   = new List<Vector2>(32);
            var tris  = new List<int>();

            // front grid
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    verts.Add(new Vector3(x, c.x + ys[i], c.y + zs[j]));
                    uvs.Add(new Vector2(us[j], vs[i]));
                }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    int a = i * 4 + j, b2 = a + 1, d = a + 4, e = d + 1;
                    tris.Add(a); tris.Add(d); tris.Add(e);
                    tris.Add(a); tris.Add(e); tris.Add(b2);
                }

            // back grid (duplicated verts, reversed winding) so it reads from both sides
            int off = verts.Count;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    verts.Add(new Vector3(x, c.x + ys[i], c.y + zs[j]));
                    uvs.Add(new Vector2(us[j], vs[i]));
                }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    int a = off + i * 4 + j, b2 = a + 1, d = a + 4, e = d + 1;
                    tris.Add(a); tris.Add(e); tris.Add(d);
                    tris.Add(a); tris.Add(b2); tris.Add(e);
                }

            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---- Materials -----------------------------------------------------------

        static Shader FindBestShader()
        {
            string[] candidates =
            {
                "Universal Render Pipeline/Unlit",
                "Universal Render Pipeline/Lit",
                "Unlit/Color",
                "Sprites/Default",
                "Standard"
            };
            foreach (var n in candidates)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        static void SetCol(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor"))  m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color"))      m.SetColor("_Color", c);
            if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", c);
        }

        static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface"))   m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend"))     m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
            if (m.HasProperty("_SrcBlend"))  m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend"))  m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite"))    m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull"))      m.SetFloat("_Cull", (float)CullMode.Off);

            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static Material MakeMat(Color c, int queue, Texture tex = null)
        {
            var sh = FindBestShader();
            var m = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            m.name = "YzGreen_" + ColorUtility.ToHtmlStringRGBA(c);
            SetCol(m, c);

            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);  // double sided
            if (c.a < 0.999f) MakeTransparent(m);
            m.renderQueue = queue;   // set LAST - MakeTransparent also touches renderQueue
            return m;
        }

        static void SwapMaterial(Renderer r, Material m)
        {
            if (r == null) return;
            if (!_origMats.ContainsKey(r)) _origMats[r] = r.sharedMaterials;

            int count = r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length;
            var arr = new Material[count];
            for (int i = 0; i < count; i++) arr[i] = m;
            r.sharedMaterials = arr;
        }

        // ---- Flattening one object ------------------------------------------------

        /// <summary>
        /// Replaces the object's mesh with a flat rounded rectangle of the same footprint
        /// and attaches a matching outline ring. The transform is never touched.
        /// </summary>
        static void Flatten(GameObject host, Material fill, Material edge, float cornerFrac)
        {
            if (host == null) return;

            var mf = host.GetComponent<MeshFilter>();
            var mr = host.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;

            if (!_origMeshes.ContainsKey(mf)) _origMeshes[mf] = mf.sharedMesh;

            // Footprint taken from the mesh we are replacing, so size stays identical.
            Bounds b = _origMeshes[mf].bounds;
            float hy = Mathf.Max(0.0001f, b.extents.y);
            float hz = Mathf.Max(0.0001f, b.extents.z);
            float shortSide = Mathf.Min(hy, hz);
            var centre = new Vector2(b.center.y, b.center.z);

            float radius = shortSide * cornerFrac * 2f;
            float thick  = Mathf.Max(shortSide * BorderMinFrac, shortSide * BorderFrac);

            // Prefer the same 9-slice technique CastingShouldBeFree uses: corners keep a
            // fixed size, only the edges stretch. Falls back to generated geometry if the
            // built-in sprite is unavailable.
            var sprite = BackgroundSprite();
            Mesh flat = sprite != null
                ? MakeNineSlice(hy, hz, shortSide * cornerFrac * 2f, b.center.x, centre,
                                SpriteUvBorder(sprite), "Yz9Slice_" + host.name)
                : MakeFlatFace(hy, hz, radius, b.center.x, centre, "YzFlat_" + host.name);
            mf.sharedMesh = flat;
            SwapMaterial(mr, fill);

            ButtonDiag.Note(string.Format(
                "flatten '{0}': origMesh='{1}' bounds c=({2:F3},{3:F3},{4:F3}) e=({5:F3},{6:F3},{7:F3}) "
                + "-> hy={8:F3} hz={9:F3} r={10:F3} thick={11:F3} verts={12} lossyScale=({13:F3},{14:F3},{15:F3})",
                host.name, _origMeshes[mf].name,
                b.center.x, b.center.y, b.center.z,
                b.extents.x, b.extents.y, b.extents.z,
                hy, hz, radius, thick, flat.vertexCount,
                host.transform.lossyScale.x, host.transform.lossyScale.y, host.transform.lossyScale.z));

            // Outline ring as a child, so it inherits the host's transform exactly.
            if (host.transform.Find(BorderName) == null)
            {
                var go = new GameObject(BorderName);
                go.transform.SetParent(host.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale    = Vector3.one;
                go.layer = host.layer;

                go.AddComponent<MeshFilter>().sharedMesh =
                    MakeFlatRing(hy, hz, radius, thick, b.center.x + BorderLift, centre, "YzRing_" + host.name);

                var rmr = go.AddComponent<MeshRenderer>();
                rmr.sharedMaterial   = edge;
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows    = false;

                // No collider: the outline must never intercept a fingertip press.
                _borders.Add(go);
            }
        }

        /// <summary>
        /// Recolours a button's CHILD renderers - the "mesh label covers" cloned from the
        /// MiscPage GreenScreenButton to mask baked-in prefab text. They are separate
        /// objects, so they kept the prefab's bright green and showed as small bright
        /// squares inside the buttons. Our own outline child is left alone.
        /// </summary>
        static void RecolorChildRenderers(GameObject host, Material m)
        {
            if (host == null) return;

            foreach (var mr in host.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                if (mr.gameObject == host) continue;             // the button face itself
                if (mr.gameObject.name == BorderName) continue;  // our black outline
                SwapMaterial(mr, m);
            }
        }

        static void ClearBorders()
        {
            foreach (var b in _borders)
                if (b != null) Object.Destroy(b);
            _borders.Clear();
        }

        static void RestoreMeshes()
        {
            foreach (var kv in _origMeshes)
                if (kv.Key != null) kv.Key.sharedMesh = kv.Value;
            _origMeshes.Clear();
        }

        // ---- Font ----------------------------------------------------------------

        static Font ArialBold()
        {
            if (_arialBold != null) return _arialBold;
            try { _arialBold = Font.CreateDynamicFontFromOSFont("Arial", 16); } catch { }
            if (_arialBold == null)
            {
                try { _arialBold = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            }
            return _arialBold;
        }

        static void ApplyFont(Transform root)
        {
            if (root == null) return;

            // Only resolve a font if we are actually restyling. Previously a failed font
            // lookup returned early and skipped the colour change as well.
            Font f = RestyleFont ? ArialBold() : null;

            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                if (t == null) continue;
                if (!_origFonts.ContainsKey(t))
                {
                    _origFonts[t]   = t.font;
                    _origStyles[t]  = t.fontStyle;
                    _origColors[t]  = t.color;
                    _origHWrap[t]   = t.horizontalOverflow;
                    _origVWrap[t]   = t.verticalOverflow;
                }
                // Colour only - safe, cannot shift any layout.
                t.color = LabelColor;

                if (!RestyleFont || f == null) continue;   // leave font/size/wrapping as authored

                t.font      = f;
                t.fontStyle = FontStyle.Bold;

                // Arial is wider than the font these labels were laid out for. Plain
                // Overflow stopped the mid-word wrapping but produced enormous labels
                // spilling across the panel. Best-fit shrinks each label until it fits
                // its own box instead, which solves both. Explicit "\n" still honoured.
                if (!_origBestFit.ContainsKey(t))
                {
                    _origBestFit[t] = t.resizeTextForBestFit;
                    _origMinSize[t] = t.resizeTextMinSize;
                    _origMaxSize[t] = t.resizeTextMaxSize;
                }
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize    = 1;
                t.resizeTextMaxSize    = Mathf.Max(2, t.fontSize);
            }
        }

        static void RestoreFonts()
        {
            foreach (var kv in _origFonts)
                if (kv.Key != null) kv.Key.font = kv.Value;
            foreach (var kv in _origStyles)
                if (kv.Key != null) kv.Key.fontStyle = kv.Value;
            foreach (var kv in _origColors)
                if (kv.Key != null) kv.Key.color = kv.Value;
            foreach (var kv in _origHWrap)
                if (kv.Key != null) kv.Key.horizontalOverflow = kv.Value;
            foreach (var kv in _origVWrap)
                if (kv.Key != null) kv.Key.verticalOverflow = kv.Value;
            foreach (var kv in _origBestFit)
                if (kv.Key != null) kv.Key.resizeTextForBestFit = kv.Value;
            foreach (var kv in _origMinSize)
                if (kv.Key != null) kv.Key.resizeTextMinSize = kv.Value;
            foreach (var kv in _origMaxSize)
                if (kv.Key != null) kv.Key.resizeTextMaxSize = kv.Value;

            _origBestFit.Clear();
            _origMinSize.Clear();
            _origMaxSize.Clear();
            _origFonts.Clear();
            _origStyles.Clear();
            _origColors.Clear();
            _origHWrap.Clear();
            _origVWrap.Clear();
        }

        // ---- Grips ---------------------------------------------------------------

        /// <summary>
        /// The tablet's renderers get bulk re-enabled from nine different places, so a
        /// one-shot "disable" would be undone almost immediately. This re-asserts it.
        /// </summary>
        internal class GripHider : MonoBehaviour
        {
            MeshRenderer _mr;
            void Awake() { _mr = GetComponent<MeshRenderer>(); }
            void LateUpdate()
            {
                if (_mr == null) { Object.Destroy(this); return; }
                if (_active && _mr.enabled) _mr.enabled = false;
            }
        }

        static void SetHidden(GameObject go, bool hide)
        {
            if (go == null) return;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) return;

            if (hide)
            {
                mr.enabled = false;
                if (go.GetComponent<GripHider>() == null) go.AddComponent<GripHider>();
            }
            else
            {
                var h = go.GetComponent<GripHider>();
                if (h != null) Object.Destroy(h);
                mr.enabled = true;
            }
        }

        static void SetupGrips(bool hide)
        {
            // Grips
            SetHidden(GameObject.Find("CameraTablet(Clone)/Handle"),  hide);
            SetHidden(GameObject.Find("CameraTablet(Clone)/Handle2"), hide);

            // Fake camera body - hidden for this theme. Several code paths call
            // FakeCameraGO.SetActive(true), so GripHider re-asserts it each frame
            // rather than fighting them.
            var cc = CameraController.Instance;
            if (cc != null && cc.FakeCameraGO != null)
            {
                foreach (var mr in cc.FakeCameraGO.GetComponentsInChildren<MeshRenderer>(true))
                    if (mr != null) SetHidden(mr.gameObject, hide);
            }
        }

        // ---- Flush: pull pages / screen toward the panel --------------------------
        // Everything on the tablet (pages of buttons, their labels, the camera screen)
        // sits proud of the panel along the tablet's local X (its depth axis). Scaling
        // each child's X gap toward the panel is direction-agnostic: it simply shrinks
        // the gap, so it works whether they sit at +X or -X.

        static readonly Dictionary<Transform, Vector3> _origLocalPos = new Dictionary<Transform, Vector3>();

        static bool Skip(Transform t)
        {
            if (t == null) return true;
            string n = t.name;
            if (n == "Tablet" || n == "Handle" || n == "Handle2") return true;
            if (n == "LeftGrabCol" || n == "RightGrabCol") return true;      // grab triggers
            if (t.GetComponentInChildren<Camera>(true) != null) return true; // camera feed
            return false;
        }

        /// <summary>Pushes one transform toward the panel plane, measured in world space.</summary>
        static float FlushOne(Transform t, Vector3 planePoint, Vector3 normal)
        {
            if (!_origLocalPos.ContainsKey(t)) _origLocalPos[t] = t.localPosition;

            // Always start from the stored original so repeated applies are idempotent.
            t.localPosition = _origLocalPos[t];

            Vector3 wp = t.position;
            float d = Vector3.Dot(wp - planePoint, normal);   // signed gap from the panel
            t.position = wp - normal * (d * (1f - FlushFactor));
            return d;
        }

        /// <summary>
        /// Nudges a transform back out along the panel normal, on the side it already sits.
        /// Runs after the flush so things rest on the surface instead of inside it.
        /// </summary>
        static void Lift(Transform t, Vector3 planePoint, Vector3 normal, float amount)
        {
            if (t == null || amount <= 0f) return;

            if (!_origLocalPos.ContainsKey(t)) _origLocalPos[t] = t.localPosition;

            float d = Vector3.Dot(t.position - planePoint, normal);
            float sign = d >= 0f ? 1f : -1f;         // keep to the side it was already on
            t.position = t.position + normal * (sign * amount);
        }

        static void SetFlush(bool on)
        {
            if (!on)
            {
                foreach (var kv in _origLocalPos)
                    if (kv.Key != null) kv.Key.localPosition = kv.Value;
                _origLocalPos.Clear();
                return;
            }

            var cc = CameraController.Instance;
            if (cc == null || cc.CameraTablet == null) return;

            var root = cc.CameraTablet.transform;
            var body = root.Find("Tablet");
            if (body == null) return;

            // Reset everything previously moved BEFORE measuring anything. Pass 2's lift is
            // additive, so without this a second apply would stack another lift on top and
            // the screens would drift further out every time the theme is re-selected.
            foreach (var kv in _origLocalPos)
                if (kv.Key != null) kv.Key.localPosition = kv.Value;

            // The STL is flat along the body's local X, so the panel's normal in WORLD
            // space is body.right. Projecting against this plane is orientation- and
            // parent-agnostic: no guessing which local axis happens to be "depth".
            Vector3 normal     = body.right.normalized;
            Vector3 planePoint = body.position;

            // Collect everything that stands proud of the panel.
            var targets = new HashSet<Transform>();

            // 1. Buttons.
            if (cc.Buttons != null)
                foreach (var b in cc.Buttons)
                    if (b != null && !Skip(b.transform)) targets.Add(b.transform);

            // 2. World-space canvases (page titles, button labels, status readouts).
            foreach (var cv in root.GetComponentsInChildren<Canvas>(true))
                if (cv != null && !Skip(cv.transform)) targets.Add(cv.transform);

            // 3. EVERY other mesh: the camera preview screen, the wardrobe model preview
            //    quad and the report preview quad are plain MeshRenderers, so none of them
            //    were caught by the button/canvas passes above.
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                var t = mr.transform;
                if (Skip(t) || t.name == BorderName) continue;
                targets.Add(t);
            }

            // Drop anything whose ancestor is also being moved - otherwise a child would be
            // shifted once by its parent and then again on its own, compounding the offset.
            var final = new List<Transform>();
            foreach (var t in targets)
            {
                bool nested = false;
                for (Transform p = t.parent; p != null; p = p.parent)
                    if (targets.Contains(p)) { nested = true; break; }
                if (!nested) final.Add(t);
            }

            int moved = 0;
            float dMin = float.MaxValue, dMax = float.MinValue;

            // --- pass 1: flatten everything toward the panel ---
            foreach (var t in final)
            {
                float d = FlushOne(t, planePoint, normal);
                dMin = Mathf.Min(dMin, d); dMax = Mathf.Max(dMax, d);
                moved++;
            }

            // --- pass 2: lift screens and text back out so they are not buried ---
            // Applied to nested objects too (button labels live under their buttons), which
            // pass 1 deliberately skipped to avoid compounding the flush.
            var buttonSet = new HashSet<Transform>();
            if (cc.Buttons != null)
                foreach (var b in cc.Buttons)
                    if (b != null) buttonSet.Add(b.transform);

            int lifted = 0;

            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                var t = mr.transform;
                if (Skip(t) || t.name == BorderName) continue;
                if (buttonSet.Contains(t)) continue;      // buttons stay flush
                Lift(t, planePoint, normal, ScreenLift);
                lifted++;
            }

            foreach (var cv in root.GetComponentsInChildren<Canvas>(true))
            {
                if (cv == null || Skip(cv.transform)) continue;
                Lift(cv.transform, planePoint, normal, TextLift);
                lifted++;
            }

            ButtonDiag.Note("GreenTheme: flush moved " + moved + " objects, lifted " + lifted
                + " (factor " + FlushFactor + ", screenLift " + ScreenLift + ", textLift " + TextLift
                + ", normal=" + normal
                + ", gap range " + (moved > 0 ? dMin.ToString("F4") + " .. " + dMax.ToString("F4") : "n/a") + ")");
        }

        // ---- Tablet scaling ------------------------------------------------------

        static Vector3 _origTabletScale;
        static bool _scaled;

        static void SetTabletScale(bool bigger)
        {
            var cc = CameraController.Instance;
            if (cc == null || cc.CameraTablet == null) return;
            var t = cc.CameraTablet.transform;

            if (bigger)
            {
                if (_scaled) return;
                _origTabletScale = t.localScale;
                t.localScale = _origTabletScale * TabletScale;
                _scaled = true;
                ButtonDiag.Note("GreenTheme: tablet scaled " + _origTabletScale + " -> " + t.localScale);
            }
            else if (_scaled)
            {
                t.localScale = _origTabletScale;
                _scaled = false;
            }
        }

        // ---- Entry point ---------------------------------------------------------

        public static void Apply(bool enable, List<GameObject> buttons)
        {
            _active = enable;

            if (!enable)
            {
                ClearBorders();
                RestoreMeshes();
                RestoreFonts();
                foreach (var kv in _origMats)
                    if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
                _origMats.Clear();
                SetupGrips(false);
                SetTabletScale(false);
                SetFlush(false);
                return;
            }

            var sh = FindBestShader();
            ButtonDiag.Note("GreenTheme: shader = " + (sh == null ? "NONE FOUND (!!)" : sh.name)
                            + ", buttons in list = " + (buttons == null ? 0 : buttons.Count));

            // Log what hamburbur's bundle contains so the right mesh can be chosen later.
#if YIZZI_CASTING
            CastingModel.DumpContents();
            CastingModel.DumpPrefabs();
#endif

            var spr = BackgroundSprite();
            var tex = spr != null ? spr.texture : null;

            var panelFill = MakeMat(PanelFill,   QPanel,       tex);
            var panelEdge = MakeMat(PanelBorder, QPanelBorder, tex);
            var btnFill   = MakeMat(ButtonFill,  QButton,      tex);
            var btnEdge   = MakeMat(ButtonEdge,  QButtonEdge,  tex);

            // Tablet body -> Monk's own STL model if it loads, else the generated panel.
            // No border ring here: the model already has its own outline shape.
            var tabletGO = GameObject.Find("CameraTablet(Clone)/Tablet");
            if (!ApplyCustomTablet(tabletGO, panelFill))
                Flatten(tabletGO, panelFill, panelEdge, PanelCornerFrac);

            // Buttons -> flat rounded squares (transforms untouched, so nothing moves)
            if (buttons != null)
            {
                foreach (var b in buttons)
                {
                    Flatten(b, btnFill, btnEdge, ButtonCornerFrac);
                    RecolorChildRenderers(b, btnFill);
                }
            }

            // Labels
            var tablet = GameObject.Find("CameraTablet(Clone)");
            if (tablet != null) ApplyFont(tablet.transform);

            SetupGrips(true);
            SetTabletScale(true);
            SetFlush(true);
        }
    }
}
