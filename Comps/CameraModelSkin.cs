using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace YizziCamModV2.Comps
{
    public enum CamTheme
    {
        None, Christmas, NewYear, Winter, Valentines, StPatricks, Easter,
        Spring, Summer, Halloween, Fall, Thanksgiving, Owner
    }

    public static class CamThemes
    {
        public const int Count = (int)CamTheme.Owner + 1;

        // SHA-256 (lowercase hex) of the owner's Gorilla Tag player ID, upper-cased and trimmed.
        // Empty = nobody gets the owner model.
        const string OwnerIdSha256 = "012459014be6d2b5b48ce40dbc1dfa641cdb427c324ef6191cbb291d2e79544c";

        public static string Label(CamTheme t)
        {
            switch (t)
            {
                case CamTheme.Christmas:    return "CHRISTMAS";
                case CamTheme.NewYear:      return "NEW YEAR";
                case CamTheme.Winter:       return "WINTER";
                case CamTheme.Valentines:   return "VALENTINE";
                case CamTheme.StPatricks:   return "ST PATRICK";
                case CamTheme.Easter:       return "EASTER";
                case CamTheme.Spring:       return "SPRING";
                case CamTheme.Summer:       return "SUMMER";
                case CamTheme.Halloween:    return "HALLOWEEN";
                case CamTheme.Fall:         return "FALL";
                case CamTheme.Thanksgiving: return "THANKS\nGIVING";
                case CamTheme.Owner:        return "OWNER";
                default:                    return "NONE";
            }
        }

        public static string ShortLabel(CamTheme t)
        {
            switch (t)
            {
                case CamTheme.Christmas:    return "XMAS";
                case CamTheme.Valentines:   return "VALENTINE";
                case CamTheme.StPatricks:   return "ST PAT";
                case CamTheme.Thanksgiving: return "THANKS";
                default:                    return Label(t);
            }
        }

        public static bool TryParse(string s, out CamTheme t)
        {
            if (Enum.TryParse(s, out t) && (int)t >= 0 && (int)t < Count) return true;
            t = CamTheme.None;
            return false;
        }

        /// <summary>The holiday or season for a date.</summary>
        public static CamTheme ForDate(DateTime now)
        {
            var d = now.Date;
            int m = d.Month, day = d.Day;
            if ((m == 12 && day >= 27) || (m == 1 && day <= 3)) return CamTheme.NewYear;
            if (m == 12) return CamTheme.Christmas;
            if (m == 2 && day >= 7 && day <= 15) return CamTheme.Valentines;
            if (m == 3 && day >= 10 && day <= 18) return CamTheme.StPatricks;
            var easter = EasterSunday(d.Year);
            if (d >= easter.AddDays(-7) && d <= easter.AddDays(1)) return CamTheme.Easter;
            if (m <= 2 || (m == 3 && day < 20)) return CamTheme.Winter;
            if (m <= 5) return CamTheme.Spring;
            if (m <= 8) return CamTheme.Summer;
            if ((m == 10 && day >= 15) || (m == 11 && day == 1)) return CamTheme.Halloween;
            if (m == 11)
            {
                var thanks = ThanksgivingDay(d.Year);
                if (d >= thanks.AddDays(-10)) return CamTheme.Thanksgiving;
            }
            return CamTheme.Fall;
        }

        static DateTime EasterSunday(int y)
        {
            int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4;
            int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
            return new DateTime(y, month, day);
        }

        static DateTime ThanksgivingDay(int y)
        {
            var first = new DateTime(y, 11, 1);
            int toThursday = ((int)DayOfWeek.Thursday - (int)first.DayOfWeek + 7) % 7;
            return first.AddDays(toThursday + 21);
        }

        static readonly Dictionary<string, bool> _ownerCache = new Dictionary<string, bool>();

        /// <summary>Whether a Gorilla Tag player ID (the Photon user ID) is the owner's.</summary>
        public static bool IsOwnerId(string userId)
        {
            if (string.IsNullOrEmpty(OwnerIdSha256) || string.IsNullOrWhiteSpace(userId)) return false;
            if (_ownerCache.TryGetValue(userId, out bool cached)) return cached;
            string hex;
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(userId.Trim().ToUpperInvariant()));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                hex = sb.ToString();
            }
            bool owner = hex == OwnerIdSha256;
            _ownerCache[userId] = owner;
            return owner;
        }

        public static bool LocalIsOwner
        {
            get
            {
                string id = null;
                try { id = PhotonNetwork.LocalPlayer?.UserId; } catch { }
                if (string.IsNullOrEmpty(id))
                {
                    try { id = PhotonNetwork.AuthValues?.UserId; } catch { }
                }
                return IsOwnerId(id);
            }
        }
    }

    /// <summary>
    /// Theme decor and colours for one camera model: the player's own tablet or a copy of
    /// another player's. The decor is one child object; Apply(None) removes it and puts the
    /// original materials back. Meshes and textures are built once per theme and shared.
    /// </summary>
    public sealed class CameraModelSkin
    {
        static readonly Color Gold = new Color(1f, 0.76f, 0.2f);
        static readonly Dictionary<CamTheme, Mesh> Meshes = new Dictionary<CamTheme, Mesh>();
        static readonly Dictionary<(CamTheme, bool, Texture), Texture2D> Recoloured = new Dictionary<(CamTheme, bool, Texture), Texture2D>();
        static Texture2D _atlas;
        static Material _decorMat;

        readonly Transform _root;
        readonly Renderer _body;
        readonly List<Renderer> _handles;
        readonly List<Renderer> _lens;
        readonly List<Renderer> _ownerExtras = new List<Renderer>();
        readonly Dictionary<Renderer, Material[]> _orig = new Dictionary<Renderer, Material[]>();
        readonly List<Material> _made = new List<Material>();
        GameObject _decor;
        bool _visible = true;

        public CamTheme Applied { get; private set; } = (CamTheme)(-1);
        public Renderer DecorRenderer { get; private set; }

        public CameraModelSkin(Transform root, Renderer body, List<Renderer> handles, List<Renderer> lens)
        {
            _root = root;
            _body = body;
            _handles = handles ?? new List<Renderer>();
            _lens = lens ?? new List<Renderer>();
        }

        /// <summary>Extra renderers (the tablet's buttons) that only the owner model recolours.</summary>
        public void SetOwnerExtras(IEnumerable<Renderer> extras)
        {
            _ownerExtras.Clear();
            foreach (var r in extras)
                if (r != null && r != _body && !_handles.Contains(r) && !_lens.Contains(r)) _ownerExtras.Add(r);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (Applied == CamTheme.Owner) KeepGold();
            if (_decor != null && _decor.activeSelf != visible) _decor.SetActive(visible);
        }

        public void Apply(CamTheme theme)
        {
            if (theme == Applied)
            {
                if (theme == CamTheme.Owner) KeepGold();
                return;
            }
            Clear();
            Applied = theme;
            if (theme == CamTheme.None || _body == null) return;

            var template = _body.sharedMaterial;
            _shiny = theme == CamTheme.Owner && GoldShine.Ready;
            if (_shiny)
            {
                SetAll(_body, GoldShine.Metal);
                foreach (var r in _handles) SetAll(r, GoldShine.Metal);
                foreach (var r in _lens) SetAll(r, GoldShine.Metal);
                _nextButtonPass = 0f;
                KeepGold();
            }
            else
            {
                Recolour(_body, theme, true);
                foreach (var r in _handles) Recolour(r, theme, false);
                foreach (var r in _lens) Recolour(r, theme, false);
            }
            // The buttons are a warmer gold than the panel so they stand out from it.
            if (theme == CamTheme.Owner)
                foreach (var r in _ownerExtras)
                    if (_shiny) SetAll(r, GoldShine.Button); else Paint(r, Gold);

            var mat = DecorMaterial(template);
            if (_shiny && mat != null) mat = GoldShine.Decor(_atlas);
            if (mat == null) return;
            _decor = new GameObject("YizziDecor") { layer = _body.gameObject.layer };
            _decor.transform.SetParent(_root, false);
            _decor.AddComponent<MeshFilter>().sharedMesh = DecorMeshFor(theme);
            var mr = _decor.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            DecorRenderer = mr;
            _decor.SetActive(_visible);
        }

        public void Dispose()
        {
            Clear();
            Applied = (CamTheme)(-1);
        }

        void Clear()
        {
            if (_decor != null) Object.Destroy(_decor);
            _decor = null;
            DecorRenderer = null;
            foreach (var kv in _orig)
                if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            _orig.Clear();
            foreach (var m in _made)
                if (m != null) Object.Destroy(m);
            _made.Clear();
            if (_goldFilter != null && _goldFilter.sharedMesh == _goldMesh) _goldFilter.sharedMesh = _plainMesh;
            _goldFilter = null;
            _plainMesh = null;
            foreach (var kv in _plainButtons)
                if (kv.Key != null && Array.IndexOf(GoldButtons, kv.Key.sharedMesh) >= 0) kv.Key.sharedMesh = kv.Value;
            _plainButtons.Clear();
            _shiny = false;
        }

        // ── Shiny gold (owner) ───────────────────────────────────────────────────

        static Mesh _goldMesh;
        MeshFilter _goldFilter;
        Mesh _plainMesh;
        bool _shiny;
        static readonly Mesh[] GoldButtons = new Mesh[3];
        readonly Dictionary<MeshFilter, Mesh> _plainButtons = new Dictionary<MeshFilter, Mesh>();
        float _nextButtonPass;

        // The plain tablet mesh has no normals, which reflections need, so it is swapped for a
        // hammered-gold one. A tablet theme may put its own mesh back, hence the repeated check.
        void KeepGold()
        {
            if (_body == null) return;
            if (!_shiny)
            {
                // The game's materials may still have been loading; try again until they are there.
                if (!GoldShine.Ready) return;
                Clear();
                Applied = (CamTheme)(-1);
                Apply(CamTheme.Owner);
                return;
            }
            if (Time.unscaledTime >= _nextButtonPass)
            {
                _nextButtonPass = Time.unscaledTime + 0.5f;
                foreach (var r in _ownerExtras) HammerButton(r);
            }
            if (_goldFilter == null) _goldFilter = _body.GetComponent<MeshFilter>();
            var now = _goldFilter != null ? _goldFilter.sharedMesh : null;
            if (now == null || now == _goldMesh || now.HasVertexAttribute(VertexAttribute.Normal)) return;
            if (_goldMesh == null)
            {
                var d = DecorThemes.GoldPanel();
                var toBody = _body.transform.worldToLocalMatrix * _root.localToWorldMatrix;
                var v = new List<Vector3>(d.Verts.Count);
                foreach (var p in d.Verts) v.Add(toBody.MultiplyPoint3x4(p));
                if (toBody.determinant < 0f) d.Tris.Reverse();
                _goldMesh = GoldMesh("YizziGoldPanel", v, d);
            }
            _plainMesh = now;
            _goldFilter.sharedMesh = _goldMesh;
        }

        // Only plain cube buttons are swapped; the bevel and green tablet themes have their own shapes.
        void HammerButton(Renderer r)
        {
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            var now = mf != null ? mf.sharedMesh : null;
            if (now == null || !now.name.StartsWith("Cube")) return;
            // The side the player looks at, as an axis of the button itself.
            var n = r.transform.InverseTransformDirection(_root.forward);
            float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
            int axis = x >= y && x >= z ? 0 : y >= z ? 1 : 2;
            if (GoldButtons[axis] == null)
            {
                var d = DecorThemes.GoldButton(axis);
                GoldButtons[axis] = GoldMesh("YizziGoldButton" + axis, d.Verts, d);
            }
            _plainButtons[mf] = now;
            mf.sharedMesh = GoldButtons[axis];
        }

        static Mesh GoldMesh(string name, List<Vector3> verts, DecorMesh d)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, d.Uvs);
            mesh.SetTriangles(d.Tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void SetAll(Renderer r, Material m)
        {
            if (r == null) return;
            var src = r.sharedMaterials;
            if (!_orig.ContainsKey(r)) _orig[r] = src;
            var arr = new Material[src.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            r.sharedMaterials = arr;
        }

        // ── Shared decor ─────────────────────────────────────────────────────────

        static Mesh DecorMeshFor(CamTheme theme)
        {
            if (Meshes.TryGetValue(theme, out var mesh) && mesh != null) return mesh;
            var now = DateTime.Now;
            var d = DecorThemes.Build(theme, now.Month >= 7 ? now.Year + 1 : now.Year);
            mesh = new Mesh { name = "YizziDecor_" + theme, hideFlags = HideFlags.DontUnloadUnusedAsset };
            if (d.Verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(d.Verts);
            mesh.SetUVs(0, d.Uvs);
            mesh.SetTriangles(d.Tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            Meshes[theme] = mesh;
            return mesh;
        }

        // The tablet's own shader is known to draw in the game (and shows its texture as is),
        // so the decor uses a copy of its material with the decor's texture sheet.
        static Material DecorMaterial(Material template)
        {
            if (_decorMat != null) return _decorMat;
            if (template == null) return null;
            if (_atlas == null)
            {
                // Four mip levels: a 16 px tile never blends with its neighbours.
                _atlas = new Texture2D(DecorMats.Width, DecorMats.Height, TextureFormat.RGBA32, 4, false)
                {
                    name = "YizziDecorAtlas", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };
                _atlas.SetPixels32(DecorMats.Paint());
                _atlas.Apply(true, true);
            }
            _decorMat = new Material(template) { name = "YizziDecor", hideFlags = HideFlags.DontUnloadUnusedAsset };
            SetTex(_decorMat, _atlas);
            SetCol(_decorMat, Color.white);
            return _decorMat;
        }

        // ── Recolouring the camera itself ────────────────────────────────────────

        void Recolour(Renderer r, CamTheme theme, bool wood)
        {
            if (r == null || !DecorMats.Recolours((int)theme, wood)) return;
            var src = r.sharedMaterials;
            if (!_orig.ContainsKey(r)) _orig[r] = src;
            var arr = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] == null) continue;
                var m = new Material(src[i]) { name = src[i].name + "_Yz" + theme };
                _made.Add(m);
                arr[i] = m;
                var tex = TextureFor(src[i].mainTexture, theme, wood);
                if (tex == null) continue;
                SetTex(m, tex, false);
                SetCol(m, Color.white);
            }
            r.sharedMaterials = arr;
        }

        void Paint(Renderer r, Color c)
        {
            if (r == null) return;
            var src = r.sharedMaterials;
            if (!_orig.ContainsKey(r)) _orig[r] = src;
            var arr = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] == null) continue;
                arr[i] = new Material(src[i]);
                SetCol(arr[i], c);
                _made.Add(arr[i]);
            }
            r.sharedMaterials = arr;
        }

        // The tablet's shader has no colour setting, so its texture is copied and repainted.
        static Texture2D TextureFor(Texture src, CamTheme theme, bool wood)
        {
            if (src == null) return null;
            var key = (theme, wood, src);
            if (Recoloured.TryGetValue(key, out var done) && done != null) return done;

            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, src.mipmapCount > 1, false)
                {
                    name = src.name + "_" + theme, filterMode = src.filterMode, wrapMode = src.wrapMode,
                    anisoLevel = src.anisoLevel, hideFlags = HideFlags.DontUnloadUnusedAsset
                };
                t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0, false);
                var px = t.GetPixels32();
                for (int i = 0; i < px.Length; i++) px[i] = DecorMats.Recolour((int)theme, wood, px[i]);
                t.SetPixels32(px);
                t.Apply(true, true);
                Recoloured[key] = t;
                return t;
            }
            catch { return null; }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static void SetTex(Material m, Texture t, bool resetTiling = true)
        {
            foreach (var n in new[] { "_MainTex", "_BaseMap" })
            {
                if (!m.HasProperty(n)) continue;
                m.SetTexture(n, t);
                if (!resetTiling) continue;
                m.SetTextureScale(n, Vector2.one);
                m.SetTextureOffset(n, Vector2.zero);
            }
        }

        static void SetCol(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }

    /// <summary>
    /// The look of the game's golden space helmet: its shader with the same settings and the
    /// chrome reflection picture, both borrowed from the running game.
    /// </summary>
    static class GoldShine
    {
        const string ShaderName = "GorillaTag/UberShader", ReflectionName = "env_studio_chrome";
        const int MaxTries = 40;
        static Material _metal, _button, _decor;
        static Shader _shader;
        static Texture _reflection;
        static float _nextTry;
        static int _tries;

        public static bool Ready
        {
            get
            {
                if (_shader != null && _reflection != null) return true;
                if (_tries >= MaxTries || Time.unscaledTime < _nextTry) return false;
                _nextTry = Time.unscaledTime + 3f;
                _tries++;
                foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (m == null || m.shader == null || m.shader.name != ShaderName || !m.HasProperty("_ReflectTex")) continue;
                    var t = m.GetTexture("_ReflectTex");
                    if (t == null || t.name != ReflectionName) continue;
                    _shader = m.shader;
                    _reflection = t;
                    return true;
                }
                return false;
            }
        }

        public static Material Metal => _metal != null ? _metal : _metal = Make("YizziGold", new Color(1f, 0.974f, 0f), null, 1f);

        /// <summary>Warmer than the panel, and never so dark that the black labels get lost.</summary>
        public static Material Button => _button != null ? _button : _button = Make("YizziGoldButton", new Color(1f, 0.76f, 0.2f), null, 0.85f);

        /// <summary>The decor keeps its own colours under a softer reflection.</summary>
        public static Material Decor(Texture sheet) => _decor != null ? _decor : _decor = Make("YizziGoldDecor", Color.white, sheet, 0.55f);

        static Material Make(string name, Color colour, Texture map, float strength)
        {
            var m = new Material(_shader) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset, enableInstancing = true };
            foreach (var k in new[] { "_REFLECTIONS", "_REFLECTIONS_ALBEDO_TINT", "_USE_TEXTURE", "_UV_SOURCE__UV0" }) m.EnableKeyword(k);
            m.SetFloat("_ReflectToggle", 1f);
            m.SetFloat("_ReflectAlbedoTint", 1f);
            m.SetFloat("_ReflectOpacity", strength);
            m.SetFloat("_ReflectExposure", 1f);
            m.SetColor("_ReflectTint", Color.white);
            m.SetTexture("_ReflectTex", _reflection);
            m.SetColor("_BaseColor", colour);
            if (map != null) m.SetTexture("_BaseMap", map);
            return m;
        }
    }
}
