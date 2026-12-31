using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using PlayFab;
using PlayFab.ClientModels;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.UI;

namespace YizziCamModV2.Comps
{
    public class TabletReport : MonoBehaviour
    {
        public static TabletReport Instance { get; private set; }

        // --- Grid view state ---
        readonly List<GameObject> _items = new List<GameObject>();
        readonly List<int> _playerActorNumbers = new List<int>();
        readonly List<SpeakerEntry> _speakerEntries = new List<SpeakerEntry>();
        GorillaPlayerScoreboardLine[] _cachedLines;
        float _nextSpeakerCheck;
        float _nextRefreshCheck;
        float _nextForceRefresh;
        const float SpeakerCheckInterval = 0.3f;
        const float RefreshCheckInterval = 1.5f;
        const float ForceRefreshInterval = 3f;
        int _lastPlayerHash;
        Transform _container;
        GameObject _btnTemplate;

        // --- Detail view state ---
        bool _inDetail;
        int _detailActorNumber;
        readonly List<GameObject> _detailItems = new List<GameObject>();
        ReportPlayerPreview _preview;
        Material _detailPreviewMat;
        VRRig _detailRig;
        int _detailViewIndex;
        Text _detailFpsText;
        Text _detailPlatformText;
        Text _detailInfoText;
        Text _detailJoinText;
        float _nextDetailFpsUpdate;
        bool _voiceFocusActive;

        const float BananaLaserRange = 24f;
        const float BananaTriggerOpenCooldown = 0.22f;
        const float BananaRaySphereRadius = 0.055f;
        const float BananaTriggerSqueeze = 0.18f;
        const float BananaDotSeparationHalf = 0.044f;
        const float BananaDotSphereDiameter = 0.018f;
        const float BananaMidGirth = 0.0125f;
        const float BananaMidSpan = 0.064f;
        const int BananaHudFontSize = 150;
        const float BananaHudWorldScale = 0.0085f;
        static readonly Vector2 BananaHudCanvasSize = new Vector2(1000f, 260f);

        GameObject _bananaGripRoot;
        Transform _bananaAimPivot;
        Transform _gunBodyTransform;
        LineRenderer _bananaLaser;
        Material _bananaDotBrownMat;
        Material _bananaMidYellowMat;
        Material _bananaLaserMat;
        float _lastBananaTriggerOpenAt;
        bool _prevLeftTrigDown;
        bool _prevRightTrigDown;
        float _prevBananaTrigAnalogL;
        float _prevBananaTrigAnalogR;
        GameObject _bananaTargetHudRoot;
        Text _bananaTargetHudText;

        GorillaPlayerScoreboardLine[] _bananaSbLinesCache;
        float _bananaSbLinesNextRefresh;
        const float BananaScoreboardLinesRefreshSec = 0.75f;
        const float BananaGripNudgeTowardLeftX = -0.07f;
        const float BananaGripNudgeAlongControllerForward = 0.045f;
        const float BananaGripRollTowardLeftDegrees = 80f;

        struct SpeakerEntry
        {
            public int actorNumber;
            public GameObject iconGO;
        }

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CleanupBananaGripVisual();
            CleanupDetailCamera();
        }

        internal void Init(Transform container, GameObject btnTemplate)
        {
            _container = container;
            _btnTemplate = btnTemplate;
            RestoreZeroVolumeVoices();
        }

        void LateUpdate()
        {
            if (!gameObject.activeInHierarchy) return;

            UpdateBananaPointerWhileReporting();

            EnforceVoiceFocus();

            if (_inDetail)
            {
                UpdateDetailInfo();
                if (_inDetail) RenderDetailPreview();
                return;
            }

            if (Time.time >= _nextForceRefresh)
            {
                _nextForceRefresh = Time.time + ForceRefreshInterval;
                Refresh();
                return;
            }

            if (Time.time >= _nextRefreshCheck)
            {
                _nextRefreshCheck = Time.time + RefreshCheckInterval;
                int hash = ComputePlayerHash();
                if (hash != _lastPlayerHash)
                {
                    _lastPlayerHash = hash;
                    Refresh();
                    return;
                }
            }

            if (_speakerEntries.Count == 0) return;
            if (Time.time < _nextSpeakerCheck) return;
            _nextSpeakerCheck = Time.time + SpeakerCheckInterval;

            if (_cachedLines == null)
                _cachedLines = SharedScoreboardLines();

            foreach (var entry in _speakerEntries)
            {
                if (entry.iconGO == null) continue;
                bool talking = false;
                foreach (var line in _cachedLines)
                {
                    if (line == null) { _cachedLines = null; break; }
                    if (line.playerActorNumber == entry.actorNumber &&
                        line.speakerIcon != null && line.speakerIcon.enabled &&
                        line.speakerIcon.gameObject.activeSelf)
                    {
                        talking = true;
                        break;
                    }
                }
                entry.iconGO.SetActive(talking);
            }
        }

        static Shader BananaPointerShaderFallback()
        {
            var s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null) return s;
            s = Shader.Find("Unlit/Color");
            if (s != null) return s;
            return Shader.Find("Sprites/Default");
        }

        // ── Lit banana materials ────────────────────────────────────────────────
        // The banana-shaped grab handles on the camera tablet get their shading from
        // a lit material; the gun copies that material (recoloured) so it is lit the
        // same way instead of rendering as a flat unlit silhouette.

        static Material FindTabletHandleMaterial(CameraController cc)
        {
            var candidates = new List<MeshRenderer>();
            if (cc != null && cc.meshRenderers != null)
            {
                if (cc.meshRenderers.Count > 1) candidates.Add(cc.meshRenderers[1]);
                if (cc.meshRenderers.Count > 2) candidates.Add(cc.meshRenderers[2]);
            }
            foreach (var path in new[] { "CameraTablet(Clone)/Handle", "CameraTablet(Clone)/Handle2" })
            {
                var go = GameObject.Find(path);
                if (go != null) candidates.Add(go.GetComponent<MeshRenderer>());
            }

            foreach (var mr in candidates)
            {
                if (mr == null) continue;
                var m = mr.sharedMaterial;
                if (m != null && m.shader != null && m.shader.isSupported && !ShaderLooksUnlit(m.shader))
                    return m;
            }
            return null;
        }

        static bool ShaderLooksUnlit(Shader s)
        {
            string n = s != null ? s.name ?? "" : "";
            return n.IndexOf("Unlit", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n.StartsWith("Sprites/", System.StringComparison.Ordinal)
                || n.StartsWith("UI/", System.StringComparison.Ordinal)
                || n.StartsWith("Hidden/", System.StringComparison.Ordinal);
        }

        static Shader BananaLitShaderFallback()
        {
            foreach (var name in new[]
                     {
                         "Universal Render Pipeline/Lit",
                         "Universal Render Pipeline/Simple Lit",
                         "Universal Render Pipeline/Complex Lit",
                         "Standard"
                     })
            {
                var s = Shader.Find(name);
                if (s != null && s.isSupported) return s;
            }
            return null;
        }

        static void SetMaterialColor(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color"))     m.SetColor("_Color", c);
        }

        static Material CreateBananaLitMaterial(CameraController cc, Color color, string name)
        {
            Material m = null;
            var handle = FindTabletHandleMaterial(cc);
            if (handle != null)
            {
                m = new Material(handle);
                // The gun/banana meshes have no UVs, so any texture would collapse to a
                // single texel; the handle's shading comes from its lit shader.
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
            }
            else
            {
                var lit = BananaLitShaderFallback();
                if (lit != null)
                {
                    m = new Material(lit);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
                    if (m.HasProperty("_Metallic"))   m.SetFloat("_Metallic", 0f);
                }
            }
            if (m == null)
                m = new Material(BananaPointerShaderFallback());

            m.name = name;
            SetMaterialColor(m, color);
            return m;
        }

        void CleanupBananaGripVisual()
        {
            if (_bananaDotBrownMat != null)  { Destroy(_bananaDotBrownMat);  _bananaDotBrownMat  = null; }
            if (_bananaMidYellowMat != null) { Destroy(_bananaMidYellowMat); _bananaMidYellowMat = null; }
            if (_bananaLaserMat != null)     { Destroy(_bananaLaserMat);     _bananaLaserMat     = null; }
            if (_gunMat != null)             { Destroy(_gunMat);             _gunMat             = null; }
            _bananaLaser = null;
            _bananaAimPivot = null;
            _gunBodyTransform = null;
            if (_bananaGripRoot != null) { Destroy(_bananaGripRoot); _bananaGripRoot = null; }
        }

        static bool BananaHitIsLocalCollider(Collider hcol)
        {
            if (hcol == null) return false;
            var gt = GorillaTagger.Instance;
            if (gt == null) return false;

            Transform t = hcol.transform;
            try
            {
                if (gt.bodyCollider != null && t.IsChildOf(gt.bodyCollider.transform))
                    return true;
                if (gt.offlineVRRig != null && t.IsChildOf(gt.offlineVRRig.transform))
                    return true;
                CameraController cc = CameraController.Instance;
                if (cc != null)
                {
                    if (cc.LeftHandGO != null && t.IsChildOf(cc.LeftHandGO.transform))
                        return true;
                    if (cc.RightHandGO != null && t.IsChildOf(cc.RightHandGO.transform))
                        return true;
                }
            }
            catch { /* ignore hierarchy edge cases */ }

            return false;
        }

        // ── Gun model ────────────────────────────────────────────────────────────
        static Mesh   _gunMesh;
        static bool   _gunMeshTried;
        Material      _gunMat;

        // Mesh half-extents of the source .obj (measured once):
        // X: ±0.467 (barrel runs along X), Y: ±0.441, Z: ±0.142
        const float GunSrcHalfX  = 0.467f;
        // Scale so the gun is ~22 cm long along the barrel
        const float GunTargetLen = 0.22f;
        const float GunScale     = GunTargetLen / (GunSrcHalfX * 2f); // ≈ 0.236

        static Mesh LoadGunMesh()
        {
            if (_gunMeshTried) return _gunMesh;
            _gunMeshTried = true;

            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                var stream = asm.GetManifestResourceStream("YizziCamModV2.Assets.YizziCamGun");
                if (stream == null) return null;

                byte[] data;
                using (var ms = new System.IO.MemoryStream())
                {
                    stream.CopyTo(ms);
                    data = ms.ToArray();
                }

                // Binary STL: 80-byte header, 4-byte triangle count, then 50 bytes per triangle
                if (data.Length < 84) return null;
                uint triCount = System.BitConverter.ToUInt32(data, 80);
                if (data.Length < 84 + triCount * 50) return null;

                int vCount = (int)triCount * 3;
                var verts = new Vector3[vCount];
                var tris  = new int[vCount];

                int offset = 84;
                for (uint t = 0; t < triCount; t++)
                {
                    offset += 12; // facet normal — recomputed from the geometry below

                    int baseIdx = (int)t * 3;
                    for (int v = 0; v < 3; v++)
                    {
                        float vx = System.BitConverter.ToSingle(data, offset);
                        float vy = System.BitConverter.ToSingle(data, offset + 4);
                        float vz = System.BitConverter.ToSingle(data, offset + 8);
                        verts[baseIdx + v] = new Vector3(vx, vy, vz);
                        tris[baseIdx + v]  = baseIdx + v;
                        offset += 12;
                    }
                    offset += 2; // attribute byte count
                }

                // With a lit material the winding and normals matter: make the
                // triangles wind outward (positive signed volume) so Unity's back-face
                // culling keeps the outside, then derive normals from that winding.
                double signedVolume = 0;
                for (int i = 0; i < vCount; i += 3)
                    signedVolume += Vector3.Dot(verts[i], Vector3.Cross(verts[i + 1], verts[i + 2]));
                if (signedVolume < 0)
                {
                    for (int i = 0; i < vCount; i += 3)
                    {
                        int tmp = tris[i + 1];
                        tris[i + 1] = tris[i + 2];
                        tris[i + 2] = tmp;
                    }
                }

                var norms = BuildCreaseNormals(verts, tris, GunCreaseAngle);

                var mesh = new Mesh { name = "YizziGun" };
                if (vCount > 65535)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices  = verts;
                mesh.normals   = norms;
                mesh.triangles = tris;
                mesh.RecalculateBounds();
                return _gunMesh = mesh;
            }
            catch (System.Exception ex)
            {
                BepInEx.Logging.Logger.CreateLogSource("YizziCam")
                    .LogWarning("Gun mesh load failed: " + ex.Message);
                return null;
            }
        }

        const float GunCreaseAngle = 40f;

        /// <summary>
        /// Per-corner normals for an unwelded triangle soup: corners that share a
        /// position are smoothed together when their faces are within
        /// <paramref name="creaseDeg"/> of each other, so curved surfaces shade smoothly
        /// while hard edges stay crisp. <paramref name="tris"/> must index each vertex once.
        /// </summary>
        static Vector3[] BuildCreaseNormals(Vector3[] verts, int[] tris, float creaseDeg)
        {
            int n = verts.Length;
            var faceN = new Vector3[n];   // area-weighted face normal per corner
            var faceU = new Vector3[n];   // unit face normal per corner
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 fn = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                Vector3 fu = fn.sqrMagnitude > 1e-20f ? fn.normalized : Vector3.zero;
                faceN[a] = faceN[b] = faceN[c] = fn;
                faceU[a] = faceU[b] = faceU[c] = fu;
            }

            var groups = new Dictionary<Vector3Int, List<int>>(n / 3);
            for (int i = 0; i < n; i++)
            {
                Vector3 v = verts[i] * 100000f;
                var key = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                if (!groups.TryGetValue(key, out var list))
                    groups[key] = list = new List<int>(6);
                list.Add(i);
            }

            float cosCrease = Mathf.Cos(creaseDeg * Mathf.Deg2Rad);
            var normals = new Vector3[n];
            foreach (var list in groups.Values)
            {
                for (int x = 0; x < list.Count; x++)
                {
                    int i = list[x];
                    Vector3 sum = Vector3.zero;
                    for (int y = 0; y < list.Count; y++)
                    {
                        int j = list[y];
                        if (Vector3.Dot(faceU[i], faceU[j]) >= cosCrease)
                            sum += faceN[j];
                    }
                    normals[i] = sum.sqrMagnitude > 1e-20f ? sum.normalized
                               : (faceU[i] != Vector3.zero ? faceU[i] : Vector3.up);
                }
            }
            return normals;
        }

        void EnsureBananaGripVisual(CameraController cc)
        {
            if (_bananaGripRoot != null) return;

            Shader sh = BananaPointerShaderFallback();
            var root = new GameObject("YizziGunPointer");
            root.transform.SetParent(null, false);
            root.SetActive(false);
            _bananaGripRoot = root;

            Mesh gun = LoadGunMesh();
            if (gun != null)
            {
                // ── Gun body ──────────────────────────────────────────────────
                var gunGO = new GameObject("GunBody");
                gunGO.transform.SetParent(root.transform, false);
                gunGO.transform.localScale = Vector3.one * GunScale;
                // localPosition and localRotation are both set each frame in
                // UpdateBananaPointerWhileReporting so they can mirror for each hand.
                _gunBodyTransform = gunGO.transform;

                var mf = gunGO.AddComponent<MeshFilter>();
                mf.sharedMesh = gun;

                _gunMat = CreateBananaLitMaterial(cc, new Color(1f, 0.88f, 0.12f), "YizziGunLit");
                var mr = gunGO.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _gunMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // Aim pivot at the muzzle (+X end of source mesh → +Z after rotation)
                float muzzleZ = GunSrcHalfX * GunScale;   // ≈ 0.110 m
                var aimPivotGO = new GameObject("GunAimPivot");
                aimPivotGO.transform.SetParent(root.transform, false);
                aimPivotGO.transform.localPosition = new Vector3(0f, 0f, muzzleZ);
                _bananaAimPivot = aimPivotGO.transform;
            }
            else
            {
                // ── Fallback banana shape (gun model not found) ───────────────
                _bananaDotBrownMat  = CreateBananaLitMaterial(cc, new Color(0.45f, 0.26f, 0.09f), "YizziBananaTipLit");
                _bananaMidYellowMat = CreateBananaLitMaterial(cc, new Color(1f, 0.94f, 0.18f), "YizziBananaLit");

                GameObject MakeDot(string name, Vector3 lp)
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    s.name = name;
                    s.transform.SetParent(root.transform, false);
                    s.transform.localPosition = lp;
                    s.transform.localScale    = Vector3.one * BananaDotSphereDiameter;
                    var col = s.GetComponent<SphereCollider>(); if (col) Destroy(col);
                    var mr  = s.GetComponent<MeshRenderer>();   if (mr)  mr.sharedMaterial = _bananaDotBrownMat;
                    return s;
                }

                float h = BananaDotSeparationHalf;
                MakeDot("BananaDotBack",  new Vector3(0f, 0f, -h));
                var mid = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mid.name = "BananaMid";
                mid.transform.SetParent(root.transform, false);
                mid.transform.localScale = new Vector3(BananaMidGirth, BananaMidGirth, BananaMidSpan);
                var midCol = mid.GetComponent<SphereCollider>(); if (midCol) Destroy(midCol);
                var midMr  = mid.GetComponent<MeshRenderer>();   if (midMr)  midMr.sharedMaterial = _bananaMidYellowMat;
                MakeDot("BananaDotFront", new Vector3(0f, 0f,  h));

                var aimPivotGO = new GameObject("BananaAimPivot");
                aimPivotGO.transform.SetParent(root.transform, false);
                aimPivotGO.transform.localPosition = new Vector3(0f, 0f, h);
                _bananaAimPivot = aimPivotGO.transform;
            }

            // ── Laser beam (shared by both gun and banana) ────────────────────
            var lrGo = new GameObject("GunLaser");
            lrGo.transform.SetParent(root.transform, false);
            _bananaLaser = lrGo.AddComponent<LineRenderer>();
            _bananaLaserMat = new Material(sh) { color = new Color(1f, 1f, 0.15f, 0.92f) };
            _bananaLaser.material       = _bananaLaserMat;
            _bananaLaser.positionCount  = 2;
            _bananaLaser.startWidth     = 0.005f;
            _bananaLaser.endWidth       = 0.002f;
            _bananaLaser.numCapVertices = 3;
            _bananaLaser.textureMode    = LineTextureMode.Stretch;
            _bananaLaser.useWorldSpace  = true;
        }

        static string BananaNickForPhotonActor(int actorNr)
        {
            if (actorNr <= 0 || !PhotonNetwork.InRoom || PhotonNetwork.PlayerList == null)
                return "---";
            foreach (var pl in PhotonNetwork.PlayerList)
            {
                if (pl == null || pl.ActorNumber != actorNr) continue;
                return NameTagManager.ResolveDisplayName(actorNr, FindRigForActor(actorNr));
            }
            return "P" + actorNr;
        }

        void EnsureBananaTargetHud()
        {
            if (_bananaTargetHudRoot != null) return;
            if (_bananaGripRoot == null) return;

            var hudGO = new GameObject("BananaTargetNameHud");
            hudGO.transform.SetParent(_bananaGripRoot.transform, false);

            var canvas = hudGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = hudGO.GetComponent<RectTransform>();
            rt.sizeDelta = BananaHudCanvasSize;

            hudGO.transform.localRotation = Quaternion.identity;
            hudGO.transform.localScale = Vector3.one * BananaHudWorldScale;

            var textGO = new GameObject("NameText");
            textGO.transform.SetParent(hudGO.transform, false);
            var txt = textGO.AddComponent<Text>();
            txt.text = "---";
            txt.fontSize = BananaHudFontSize;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            if (CameraController.Instance?.FovText != null && CameraController.Instance.FovText.font != null)
                txt.font = CameraController.Instance.FovText.font;
            var trt = textGO.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            _bananaTargetHudRoot = hudGO;
            _bananaTargetHudText = txt;
        }

        void BananaRefreshTargetHud(Vector3 nearLaserTipWorld, Camera faceCam, int hitActorNr)
        {
            EnsureBananaTargetHud();
            if (_bananaTargetHudRoot == null || _bananaTargetHudText == null) return;
            _bananaTargetHudRoot.SetActive(true);

            var hudRt = _bananaTargetHudRoot.GetComponent<RectTransform>();
            if (hudRt != null)
                hudRt.sizeDelta = BananaHudCanvasSize;
            _bananaTargetHudRoot.transform.localScale = Vector3.one * BananaHudWorldScale;
            _bananaTargetHudText.fontSize = BananaHudFontSize;

            Vector3 worldPos = nearLaserTipWorld;
            if (faceCam != null)
                worldPos += faceCam.transform.up * 0.09f + faceCam.transform.right * -0.02f;
            else
                worldPos += Vector3.up * 0.1f;

            _bananaTargetHudRoot.transform.position = worldPos;
            if (faceCam != null)
            {
                Vector3 dir = worldPos - faceCam.transform.position;
                if (dir.sqrMagnitude > 1e-6f)
                    _bananaTargetHudRoot.transform.rotation = Quaternion.LookRotation(dir, faceCam.transform.up);
            }

            if (hitActorNr > 0 && hitActorNr != (PhotonNetwork.LocalPlayer?.ActorNumber ?? -1))
            {
                _bananaTargetHudText.color = new Color(1f, 0.95f, 0.2f);
                string nick = BananaNickForPhotonActor(hitActorNr);
                _bananaTargetHudText.text = nick;
            }
            else
            {
                _bananaTargetHudText.color = new Color(0.85f, 0.85f, 0.85f);
                _bananaTargetHudText.text = "---";
            }
        }

        GorillaPlayerScoreboardLine[] GetBananaScoreboardLinesCached()
        {
            if (_bananaSbLinesCache == null || Time.time >= _bananaSbLinesNextRefresh)
            {
                _bananaSbLinesCache = SharedScoreboardLines();
                _bananaSbLinesNextRefresh = Time.time + BananaScoreboardLinesRefreshSec;
            }
            return _bananaSbLinesCache;
        }

        static int ValidateResolvedRemoteActor(int actorNr)
        {
            if (actorNr <= 0) return -1;
            bool inRoom = false;
            foreach (var p in PhotonNetwork.PlayerList)
            {
                if (p != null && p.ActorNumber == actorNr) { inRoom = true; break; }
            }
            if (!inRoom) return -1;
            int localNr = PhotonNetwork.LocalPlayer?.ActorNumber ?? -1;
            if (actorNr == localNr) return -1;
            return actorNr;
        }

        static int ResolveActorFromRayHit(Collider hc, GorillaPlayerScoreboardLine[] sbLines)
        {
            if (hc == null) return -1;

            Transform ht = hc.transform;

            VRRig rigHit = hc.GetComponentInParent<VRRig>();
            if (rigHit != null && rigHit.isOfflineVRRig)
                return -1;

            if (PhotonNetwork.InRoom && sbLines != null)
            {
                for (int i = 0; i < sbLines.Length; i++)
                {
                    GorillaPlayerScoreboardLine line = sbLines[i];
                    VRRig rr = line?.playerVRRig;
                    if (rr == null || line.playerActorNumber <= 0 || rr.isOfflineVRRig)
                        continue;
                    if (ht.IsChildOf(rr.transform))
                        return ValidateResolvedRemoteActor(line.playerActorNumber);
                }
            }

            PhotonView pv = hc.GetComponentInParent<PhotonView>();
            int actorNr = -1;

            if (pv != null && pv.OwnerActorNr > 0)
                actorNr = pv.OwnerActorNr;
            else if (rigHit != null)
            {
                PhotonView rp = rigHit.GetComponent<PhotonView>() ?? rigHit.GetComponentInParent<PhotonView>();
                if (rp != null && rp.OwnerActorNr > 0)
                    actorNr = rp.OwnerActorNr;
                else
                {
                    string vis = rigHit.playerNameVisible?.Trim().ToUpperInvariant();
                    if (!string.IsNullOrEmpty(vis) && PhotonNetwork.InRoom && PhotonNetwork.PlayerList != null)
                    {
                        foreach (var pl in PhotonNetwork.PlayerList)
                        {
                            if (pl == null || pl.IsLocal) continue;
                            string nick = (pl.NickName ?? "").Trim().ToUpperInvariant();
                            if (nick == vis)
                            {
                                actorNr = pl.ActorNumber;
                                break;
                            }
                        }
                    }
                }
            }

            return ValidateResolvedRemoteActor(actorNr);
        }

        static Vector3 BananaGripLocalPosition(bool leftGrip, bool rightGrip)
        {
            bool leftOnly = leftGrip && !rightGrip;
            float lateral = leftOnly ? -0.058f : 0.058f;
            // Negate the nudge for the left hand so it mirrors the right hand position.
            lateral += leftOnly ? -BananaGripNudgeTowardLeftX : BananaGripNudgeTowardLeftX;
            return new Vector3(lateral, -0.018f, -0.048f);
        }

        static Quaternion BananaGripRotationInHand(bool rightGripDominant)
        {
            float rollZ = 6f + (rightGripDominant
                ? -BananaGripRollTowardLeftDegrees
                : BananaGripRollTowardLeftDegrees);
            return Quaternion.Euler(22f, -4f, rollZ);
        }

        void UpdateBananaPointerWhileReporting()
        {
            var cc = CameraController.Instance;
            Transform reportRt = cc != null ? cc.ReportPage?.transform : null;
            bool reportVisible = cc != null && cc.ReportPage != null && cc.ReportPage.activeInHierarchy;

            if (!reportVisible)
            {
                if (_bananaGripRoot != null)
                    _bananaGripRoot.SetActive(false);
                return;
            }

            bool inRoom = PhotonNetwork.InRoom;

            InputManager im = InputManager.instance;
            bool lg = im != null && im.LeftGrip;
            bool rg = im != null && im.RightGrip;
            if (!lg && !rg)
            {
                if (_bananaGripRoot != null)
                    _bananaGripRoot.SetActive(false);
                return;
            }

            Transform handTf = null;
            if (rg)
                handTf = cc.RightHandGO != null ? cc.RightHandGO.transform : null;
            else if (lg)
                handTf = cc.LeftHandGO != null ? cc.LeftHandGO.transform : null;

            if (handTf == null) return;

            EnsureBananaGripVisual(cc);
            if (_bananaAimPivot == null) return;

            var root = _bananaGripRoot;
            root.SetActive(true);
            if (root.transform.parent != handTf)
                root.transform.SetParent(handTf, false);

            Vector3 lp = BananaGripLocalPosition(lg, rg);
            lp.z += BananaGripNudgeAlongControllerForward;
            root.transform.localPosition = lp;
            root.transform.localRotation = BananaGripRotationInHand(rg);

            // Root roll is ~−74° for right hand and ~+86° for left hand, so both the
            // X-offset direction and the gun's pitch need to flip between hands.
            if (_gunBodyTransform != null)
            {
                _gunBodyTransform.localPosition = new Vector3(rg ? 0.04f : -0.04f, 0f, 0.01f);
                _gunBodyTransform.localRotation  = Quaternion.Euler(rg ? 90f : -90f, 90f, 0f);
            }

            Vector3 rayDir = root.transform.forward.normalized;
            float startNudge = 0.045f;
            Vector3 rayOrigin = _bananaAimPivot.position + rayDir * startNudge;
            if (rayDir.sqrMagnitude < 0.0001f)
            {
                rayDir = handTf.forward.normalized;
                rayOrigin = handTf.position + rayDir * startNudge;
            }

            GorillaPlayerScoreboardLine[] sbLines = inRoom ? GetBananaScoreboardLinesCached() : null;

            var hits = Physics.SphereCastAll(rayOrigin, BananaRaySphereRadius, rayDir, BananaLaserRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Vector3 laserEnd = rayOrigin + rayDir * BananaLaserRange;
            int hitActor = -1;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hcol = hits[i].collider;
                if (hcol == null) continue;
                if (reportRt != null && hcol.transform.IsChildOf(reportRt))
                    continue;
                if (cc.CameraTablet != null && hcol.transform.IsChildOf(cc.CameraTablet.transform))
                    continue;
                if (BananaHitIsLocalCollider(hcol))
                    continue;

                int actor = ResolveActorFromRayHit(hcol, sbLines);
                if (actor <= 0) continue;

                hitActor = actor;
                laserEnd = hits[i].point;
                break;
            }

            Camera faceCam = null;
            if (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null)
                faceCam = GorillaTagger.Instance.mainCamera.GetComponent<Camera>();

            if (_bananaLaser != null)
            {
                Vector3 laserStart = _bananaAimPivot.position + rayDir * 0.01f;
                _bananaLaser.SetPosition(0, laserStart);
                _bananaLaser.SetPosition(1, laserEnd);
            }

            int localActor = PhotonNetwork.LocalPlayer?.ActorNumber ?? -1;
            int hudActor = hitActor > 0 && hitActor != localActor ? hitActor : -1;
            BananaRefreshTargetHud(laserEnd, faceCam, hudActor);

            if (hitActor <= 0 || hitActor == localActor || !inRoom)
                return;

            var poller = ControllerInputPoller.instance;
            float rawR = poller != null ? poller.rightControllerIndexFloat : 0f;
            float rawL = poller != null ? poller.leftControllerIndexFloat : 0f;
            bool curR = rawR >= BananaTriggerSqueeze || (im != null && im.RightTrigger);
            bool curL = rawL >= BananaTriggerSqueeze || (im != null && im.LeftTrigger);

            bool edgeR = rg && curR && !_prevRightTrigDown;
            bool edgeL = !rg && lg && curL && !_prevLeftTrigDown;
            bool pulseR = rg && rawR >= 0.48f && _prevBananaTrigAnalogR < 0.38f;
            bool pulseL = !rg && lg && rawL >= 0.48f && _prevBananaTrigAnalogL < 0.38f;

            bool triggerAct = rg ? (edgeR || pulseR) : (edgeL || pulseL);
            _prevLeftTrigDown = curL;
            _prevRightTrigDown = curR;
            _prevBananaTrigAnalogL = rawL;
            _prevBananaTrigAnalogR = rawR;

            if (!triggerAct) return;
            if (_inDetail && _detailActorNumber == hitActor) return;
            if (Time.time - _lastBananaTriggerOpenAt < BananaTriggerOpenCooldown) return;

            _lastBananaTriggerOpenAt = Time.time;
            ShowDetail(hitActor);
        }

        // ========== GRID VIEW ==========

        GameObject _notConnectedLabel;

        public void Refresh()
        {
            if (_inDetail) return;

            foreach (var go in _items)
                if (go != null) Destroy(go);
            _items.Clear();
            _playerActorNumbers.Clear();
            _speakerEntries.Clear();
            _cachedLines = null;
            _bananaSbLinesCache = null;
            _lastPlayerHash = ComputePlayerHash();
            _nextForceRefresh = Time.time + ForceRefreshInterval;

            if (_container == null || _btnTemplate == null) return;

            // Show message when not in a lobby
            if (_notConnectedLabel != null) Destroy(_notConnectedLabel);
            if (!PhotonNetwork.InRoom)
            {
                var baseP = _btnTemplate.transform.localPosition;
                var canvasGO = new GameObject("NotConnectedCanvas");
                canvasGO.transform.SetParent(_container, false);
                canvasGO.transform.localPosition = baseP + new Vector3(-0.02f, 0.40f, -0.65f);
                canvasGO.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                var canvas = canvasGO.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 80);
                canvasGO.transform.localScale = new Vector3(0.004f, 0.004f, 0.004f);
                var txt = canvasGO.AddComponent<Text>();
                txt.text = "YOU ARE NOT CONNECTED\nTO A ROOM";
                txt.fontSize = 22;
                txt.color = Color.yellow;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.fontStyle = FontStyle.Bold;
                if (CameraController.Instance != null && CameraController.Instance.FovText != null)
                    txt.font = CameraController.Instance.FovText.font;
                else
                    txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                _notConnectedLabel = canvasGO;
                return;
            }

            var players = GetPlayers();
            var basePos = _btnTemplate.transform.localPosition;

            const int cols = 3;
            const float spacingZ = 0.46f;
            const float spacingY = 0.26f;
            const float startY = 0.66f;
            const float startZ = -0.20f;
            const float stretchZ = 2.2f;
            const float squishY = 0.65f;

            Sprite speakerSprite = null;
            var sbLines = SharedScoreboardLines();
            foreach (var line in sbLines)
            {
                if (line.speakerIcon != null && line.speakerIcon.sprite != null)
                {
                    speakerSprite = line.speakerIcon.sprite;
                    break;
                }
            }

            for (int i = 0; i < players.Count && i < 9; i++)
            {
                var info = players[i];
                _playerActorNumbers.Add(info.ActorNumber);
                int col = i % cols;
                int row = i / cols;

                float posY = startY - row * spacingY;
                float posZ = startZ - col * spacingZ;

                var btn = Object.Instantiate(_btnTemplate, _container);
                btn.name = "RPPlayerBtn_" + i;
                btn.transform.localPosition = basePos + new Vector3(0f, posY, posZ);

                var origScale = btn.transform.localScale;
                btn.transform.localScale = new Vector3(origScale.x, origScale.y * squishY, origScale.z * stretchZ);

                var existingLabel = btn.GetComponentInChildren<Text>(true);
                if (existingLabel != null) Destroy(existingLabel.transform.parent.gameObject);

                if (!btn.GetComponent<YzGButton>())
                    btn.AddComponent<YzGButton>();

                float invZ = 1f / stretchZ;
                float invY = 1f / squishY;

                var swatchGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
                swatchGO.name = "Swatch";
                swatchGO.layer = btn.layer;
                swatchGO.transform.SetParent(btn.transform, false);
                swatchGO.transform.localPosition = new Vector3(-0.52f, 0f, 0.80f * invZ);
                swatchGO.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                swatchGO.transform.localScale = new Vector3(0.40f * invZ, 0.45f * invY, 1f);
                Object.Destroy(swatchGO.GetComponent<Collider>());

                if (info.SwatchMaterial != null)
                {
                    var mat = new Material(info.SwatchMaterial);
                    mat.color = info.SwatchTint;
                    swatchGO.GetComponent<MeshRenderer>().material = mat;
                }
                else
                {
                    var unlitShader = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                    var mat = new Material(unlitShader);
                    mat.color = info.BodyColor;
                    swatchGO.GetComponent<MeshRenderer>().material = mat;
                }

                if (speakerSprite != null)
                {
                    var iconGO = new GameObject("SpeakerIcon");
                    iconGO.layer = btn.layer;
                    iconGO.transform.SetParent(btn.transform, false);
                    iconGO.transform.localPosition = new Vector3(-0.53f, 0f, 0.80f * invZ);
                    iconGO.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    iconGO.transform.localScale = new Vector3(0.06f * invZ, 0.07f * invY, 1f);
                    var sr = iconGO.AddComponent<SpriteRenderer>();
                    sr.sprite = speakerSprite;
                    sr.color = Color.white;
                    sr.sortingOrder = 2;
                    iconGO.SetActive(false);

                    _speakerEntries.Add(new SpeakerEntry
                    {
                        actorNumber = info.ActorNumber,
                        iconGO = iconGO
                    });
                }

                var canvasGO = new GameObject("LabelCanvas");
                canvasGO.transform.SetParent(btn.transform, false);
                canvasGO.transform.localPosition = new Vector3(-0.52f, 0f, -0.15f * invZ);
                canvasGO.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                canvasGO.transform.localScale = new Vector3(0.01f * invZ, 0.01f * invY, 0.01f);
                var canvas = canvasGO.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 0;
                canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 60f);

                var textGO = new GameObject("Label");
                textGO.transform.SetParent(canvasGO.transform, false);
                var txt = textGO.AddComponent<Text>();
                txt.text = info.DisplayName;
                txt.fontSize = 26;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = Color.white;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                if (CameraController.Instance?.FovText != null)
                    txt.font = CameraController.Instance.FovText.font;
                var textRT = textGO.GetComponent<RectTransform>();
                textRT.sizeDelta = new Vector2(120f, 60f);
                textRT.anchoredPosition = Vector2.zero;

                _items.Add(btn);
            }
        }

        // ========== DETAIL VIEW ==========

        public int GetActorNumberForIndex(int index)
        {
            if (index < 0 || index >= _playerActorNumbers.Count) return -1;
            return _playerActorNumbers[index];
        }

        public void ShowDetail(int actorNumber)
        {
            if (_container == null || _btnTemplate == null) return;

            Player targetPlayer = null;
            foreach (var p in PhotonNetwork.PlayerList)
            {
                if (p.ActorNumber == actorNumber) { targetPlayer = p; break; }
            }
            if (targetPlayer == null) { HideDetail(); return; }

            if (_inDetail && _detailActorNumber == actorNumber)
                return;

            ClearExistingDetailPanels();

            _inDetail = true;
            _detailActorNumber = actorNumber;
            _detailViewIndex = 0;
            RequestAccountCreationDate(actorNumber);
            RestoreZeroVolumeVoices();

            foreach (var go in _items)
                if (go != null) go.SetActive(false);

            var basePos = _btnTemplate.transform.localPosition;

            _detailRig = FindRigForActor(actorNumber);

            string playerName = NameTagManager.ResolveDisplayName(actorNumber, _detailRig);

            // Color from scoreboard swatch (proven to work)
            Color playerColor = Color.gray;
            var sbLine = FindScoreboardLine(actorNumber);
            if (sbLine != null && sbLine.playerSwatch != null)
                playerColor = sbLine.playerSwatch.color;
            else if (_detailRig != null)
                playerColor = _detailRig.playerColor;
            int cr = Mathf.Clamp(Mathf.RoundToInt(playerColor.r * 9f), 0, 9);
            int cg = Mathf.Clamp(Mathf.RoundToInt(playerColor.g * 9f), 0, 9);
            int cb = Mathf.Clamp(Mathf.RoundToInt(playerColor.b * 9f), 0, 9);

            // FPS via reflection
            int fps = GetRigFps(_detailRig);

            // Platform detection (authoritative PlayFab account origination, with heuristic
            // fallbacks; may start as a Quest guess and self-correct once PlayFab responds)
            string platform = DetectPlatform(actorNumber);

            SetPageTitle(playerName);

            // --- Info rows (left side) ---
            string fpsStr = fps >= 0 ? "FPS: " + fps : "FPS: ?";
            MakeInfoButton("DetailFps", basePos + new Vector3(0f, 0.62f, -0.40f), fpsStr);
            _detailFpsText = _detailItems[_detailItems.Count - 1].GetComponentInChildren<Text>(true);
            if (_detailFpsText != null) _detailFpsText.color = Color.white;

            MakeInfoButton("DetailPlatform", basePos + new Vector3(0f, 0.48f, -0.40f), "PLATFORM: " + platform);
            _detailPlatformText = _detailItems[_detailItems.Count - 1].GetComponentInChildren<Text>(true);

            string colorStr = "COLOR: " + cr + " " + cg + " " + cb;
            MakeInfoButton("DetailColor", basePos + new Vector3(0f, 0.34f, -0.40f), colorStr);
            _detailInfoText = _detailItems[_detailItems.Count - 1].GetComponentInChildren<Text>(true);

            string joinStr = FormatJoinLabel(actorNumber);
            MakeInfoButton("DetailJoin", basePos + new Vector3(0f, 0.20f, -0.40f), joinStr);
            _detailJoinText = _detailItems[_detailItems.Count - 1].GetComponentInChildren<Text>(true);

            // --- 3D Preview (right side) ---
            BuildDetailPreview(basePos + new Vector3(0f, 0.42f, -0.90f));

            _voiceFocusActive = _focusedActors.Contains(actorNumber);

            // --- Voice Focus + Mute + Report buttons (bottom) ---
            string[] btnNames = { "RPVoiceFocus", "RPMute", "RPHateSpeech", "RPToxicity", "RPCheating" };
            string[] btnLabels = {
                _voiceFocusActive ? "VOICE\nFOCUS:ON" : "VOICE\nFOCUS",
                MuteLabel(actorNumber),
                ReportLabel(actorNumber, GorillaPlayerLineButton.ButtonType.HateSpeech),
                ReportLabel(actorNumber, GorillaPlayerLineButton.ButtonType.Toxicity),
                ReportLabel(actorNumber, GorillaPlayerLineButton.ButtonType.Cheating)
            };
            for (int i = 0; i < 5; i++)
            {
                var btn = Object.Instantiate(_btnTemplate, _container);
                btn.name = btnNames[i];
                btn.transform.localPosition = basePos + new Vector3(0f, 0.06f, -0.20f - i * 0.22f);
                btn.transform.localScale = _btnTemplate.transform.localScale * 0.65f;
                var existingLabel = btn.GetComponentInChildren<Text>(true);
                if (existingLabel != null) Destroy(existingLabel.transform.parent.gameObject);
                if (!btn.GetComponent<YzGButton>()) btn.AddComponent<YzGButton>();
                AddBtnLabel(btn, btnLabels[i]);
                _detailItems.Add(btn);
            }
        }

        static readonly HashSet<int> _focusedActors = new HashSet<int>();
        const float FocusBoost = 1.5f;
        const float FocusDim = 0.15f;

        static readonly Dictionary<int, AudioSource> _voiceSourceCache = new Dictionary<int, AudioSource>();
        static float _nextVoiceCacheBuild;

        static void BuildVoiceCache()
        {
            if (Time.time < _nextVoiceCacheBuild) return;
            _nextVoiceCacheBuild = Time.time + 3f;
            _voiceSourceCache.Clear();

            // Voice audio lives on "HeadSpeaker" GameObjects with GTSpeaker component,
            // parented under the VRRig hierarchy (NOT under PhotonView).
            // Map HeadSpeaker → VRRig → playerNameVisible → actor number.
            var rigs = SharedRigs();
            foreach (var rig in rigs)
            {
                if (rig.isOfflineVRRig || !rig.gameObject.activeInHierarchy) continue;
                string rigName = (rig.playerNameVisible ?? "").ToUpper().Trim();
                if (string.IsNullOrEmpty(rigName)) continue;

                int actor = -1;
                foreach (var p in PhotonNetwork.PlayerList)
                {
                    if ((p.NickName ?? "").ToUpper().Trim() == rigName) { actor = p.ActorNumber; break; }
                }
                if (actor < 0) continue;

                // Find the HeadSpeaker AudioSource in this rig's children
                var sources = rig.GetComponentsInChildren<AudioSource>(true);
                foreach (var src in sources)
                {
                    if (src.gameObject.name == "HeadSpeaker")
                    {
                        _voiceSourceCache[actor] = src;
                        break;
                    }
                }
            }
        }

        float _nextEnforceTime;

        void EnforceVoiceFocus()
        {
            if (Time.time < _nextEnforceTime) return;
            _nextEnforceTime = Time.time + 0.1f;

            if (_focusedActors.Count == 0)
            {
                // Nothing active — restore any previously-adjusted volumes, then stop
                if (_voiceSourceCache.Count > 0)
                {
                    foreach (var kvp in _voiceSourceCache)
                        if (kvp.Value != null) kvp.Value.volume = 1f;
                    _voiceSourceCache.Clear();
                }
                return;
            }

            BuildVoiceCache();

            foreach (var kvp in _voiceSourceCache)
            {
                var src = kvp.Value;
                if (src == null) continue;
                src.volume = _focusedActors.Contains(kvp.Key) ? FocusBoost : FocusDim;
            }
        }

        /// <summary>
        /// Older builds "muted" by forcing the voice AudioSource volume to 0 and never
        /// restoring it (and rigs are pooled, so the 0 could land on someone else). The
        /// game itself never sets a voice volume of 0 — muting goes through
        /// RigContainer — so any silent HeadSpeaker is put back to normal volume.
        /// </summary>
        static void RestoreZeroVolumeVoices()
        {
            try
            {
                foreach (var rig in SharedRigs())
                {
                    if (rig == null || rig.isOfflineVRRig) continue;
                    foreach (var src in rig.GetComponentsInChildren<AudioSource>(true))
                    {
                        if (src == null || src.gameObject.name != "HeadSpeaker") continue;
                        if (src.volume <= 0.001f) src.volume = 1f;
                    }
                }
            }
            catch { /* rig mid-teardown */ }
        }

        // ── Game mute (identical to the scoreboard MUTE button) ────────────────────
        // GorillaPlayerScoreboardLine.PressButton(Mute): PlayerPrefs[userId] = 0/1 +
        // PlayerPrefs.Save() (persists across sessions), RigContainer.hasManualMute = true,
        // RigContainer.SetMuted(MuteReason.Manual, muted) (disables the Photon speaker),
        // and GorillaScoreboardTotalUpdater.ReportMute(player, muted).

        static NetPlayer GetNetPlayer(int actorNumber)
        {
            try
            {
                var ns = NetworkSystem.Instance;
                return ns != null ? ns.GetPlayer(actorNumber) : null;
            }
            catch { return null; }
        }

        static string GetPlayerUserId(int actorNumber)
        {
            var photon = FindPhotonPlayerByActor(actorNumber);
            if (!string.IsNullOrEmpty(photon?.UserId)) return photon.UserId;
            var np = GetNetPlayer(actorNumber);
            try { return string.IsNullOrEmpty(np?.UserId) ? null : np.UserId; }
            catch { return null; }
        }

        static RigContainer GetRigContainer(int actorNumber)
        {
            var rig = FindRigForActor(actorNumber);
            return rig != null ? rig.GetComponent<RigContainer>() : null;
        }

        /// <summary>Every scoreboard line (active or sleeping) currently bound to this actor.</summary>
        static List<GorillaPlayerScoreboardLine> ScoreboardLinesForActor(int actorNumber)
        {
            var result = new List<GorillaPlayerScoreboardLine>();
            void Consider(GorillaPlayerScoreboardLine line)
            {
                if (line == null || result.Contains(line)) return;
                int lineActor = line.linePlayer != null ? line.linePlayer.ActorNumber : line.playerActorNumber;
                if (lineActor == actorNumber) result.Add(line);
            }
            try
            {
                foreach (var line in GorillaScoreboardTotalUpdater.allScoreboardLines) Consider(line);
            }
            catch { }
            foreach (var line in SharedScoreboardLines()) Consider(line);
            return result;
        }

        /// <returns>True when the game has this player manually muted; <paramref name="autoMuted"/>
        /// reports the game's automatic (PlayFab "ShouldUserAutomutePlayer") mute.</returns>
        static bool IsGameMuted(int actorNumber, out bool autoMuted)
        {
            autoMuted = false;
            string uid = GetPlayerUserId(actorNumber);
            var rc = GetRigContainer(actorNumber);

            bool manual;
            if (!string.IsNullOrEmpty(uid) && PlayerPrefs.HasKey(uid))
                manual = PlayerPrefs.GetInt(uid, 0) != 0;
            else
                manual = rc != null && rc.IsMutedFor(RigContainer.MuteReason.Manual);

            if (!manual && rc != null)
            {
                try { autoMuted = rc.GetIsPlayerAutoMuted(); } catch { }
            }
            return manual;
        }

        static string MuteLabel(int actorNumber)
        {
            bool manual = IsGameMuted(actorNumber, out bool auto);
            if (manual) return "UNMUTE";
            return auto ? "UNMUTE\n(AUTO)" : "MUTE";
        }

        /// <summary>Applies the game's own manual mute/unmute for a player.</summary>
        static bool SetGameMute(int actorNumber, bool mute)
        {
            string uid = GetPlayerUserId(actorNumber);
            if (string.IsNullOrEmpty(uid)) return false;
            int value = mute ? 1 : 0;

            bool handledByLine = false;
            foreach (var line in ScoreboardLinesForActor(actorNumber))
            {
                try
                {
                    if (!handledByLine && line.linePlayer != null && line.linePlayer.InRoom && line.playerVRRig != null)
                    {
                        if (line.muteButton != null) line.muteButton.isOn = mute;
                        line.PressButton(mute, GorillaPlayerLineButton.ButtonType.Mute);
                        handledByLine = true;
                    }
                    else if (line.muteButton != null)
                    {
                        line.muteButton.isOn = mute;
                        line.muteButton.isAutoOn = false;
                        line.muteButton.UpdateColor();
                    }
                }
                catch (System.Exception ex)
                {
                    BepInEx.Logging.Logger.CreateLogSource("YizziCam")
                        .LogWarning("Scoreboard mute sync failed: " + ex.Message);
                }
            }

            // Make sure the mute is persisted and applied even when no scoreboard line is
            // loaded (or the line had no rig container bound yet). All idempotent.
            if (!handledByLine || PlayerPrefs.GetInt(uid, -1) != value)
            {
                PlayerPrefs.SetInt(uid, value);
                PlayerPrefs.Save();
            }
            var rc = GetRigContainer(actorNumber);
            if (rc != null)
            {
                rc.hasManualMute = true;
                rc.SetMuted(RigContainer.MuteReason.Manual, mute);
            }
            if (!handledByLine)
            {
                var np = GetNetPlayer(actorNumber);
                if (np != null)
                {
                    try { GorillaScoreboardTotalUpdater.ReportMute(np, value); } catch { }
                }
            }
            return true;
        }

        public void ToggleMute()
        {
            if (!_inDetail || _detailActorNumber <= 0) return;
            int actor = _detailActorNumber;

            // Same rule as the scoreboard button: an auto-muted player gets unmuted
            // (manual override), otherwise the manual mute flips.
            bool manual = IsGameMuted(actor, out bool auto);
            SetGameMute(actor, !(manual || auto));

            // A voice the old volume-0 mute silenced must come back on unmute.
            RestoreZeroVolumeVoices();
            UpdateMuteLabel();
        }

        public void ToggleVoiceFocus()
        {
            _voiceFocusActive = !_voiceFocusActive;
            if (_voiceFocusActive)
            {
                _focusedActors.Add(_detailActorNumber);
                _nextVoiceCacheBuild = 0f;
            }
            else
            {
                _focusedActors.Remove(_detailActorNumber);
                // Restore all non-muted players to normal volume
                foreach (var kvp in _voiceSourceCache)
                {
                    if (kvp.Value != null)
                        kvp.Value.volume = 1f;
                }
            }
            foreach (var go in _detailItems)
            {
                if (go == null || go.name != "RPVoiceFocus") continue;
                var txt = go.GetComponentInChildren<Text>(true);
                if (txt != null) txt.text = _voiceFocusActive ? "VOICE\nFOCUS:ON" : "VOICE\nFOCUS";
            }
        }

        static bool _audioDumpDone;
        static void DumpAudioSources()
        {
            if (_audioDumpDone) return;
            _audioDumpDone = true;
            try
            {
                var path = ModPaths.File("YizziAudioDump.txt");
                using (var sw = new StreamWriter(path, false))
                {
                    var allSrc = FindObjectsOfType<AudioSource>(true);
                    sw.WriteLine($"=== ALL AudioSources: {allSrc.Length} ===\n");
                    foreach (var src in allSrc)
                    {
                        var go = src.gameObject;
                        sw.Write($"  [{go.name}] active={go.activeInHierarchy} vol={src.volume} mute={src.mute}");
                        var pv = src.GetComponentInParent<PhotonView>();
                        if (pv != null)
                            sw.Write($" pv_owner={pv.OwnerActorNr} pv_id={pv.ViewID}");
                        sw.WriteLine();
                        var comps = go.GetComponents<MonoBehaviour>();
                        foreach (var c in comps)
                        {
                            if (c != null)
                                sw.WriteLine($"    comp: {c.GetType().FullName}");
                        }
                        // Also check parent for voice-related components
                        if (go.transform.parent != null)
                        {
                            sw.WriteLine($"    parent: {go.transform.parent.name}");
                            var parentComps = go.transform.parent.GetComponents<MonoBehaviour>();
                            foreach (var c in parentComps)
                            {
                                if (c != null && c.GetType().Name.ToLower().Contains("voice") || 
                                    c != null && c.GetType().Name.ToLower().Contains("speak"))
                                    sw.WriteLine($"    parent_comp: {c.GetType().FullName}");
                            }
                        }
                    }
                }
            }
            catch { }
        }

        void UpdateMuteLabel()
        {
            if (_detailActorNumber <= 0) return;
            SetDetailButtonLabel("RPMute", MuteLabel(_detailActorNumber));
        }

        void SetDetailButtonLabel(string buttonName, string label)
        {
            foreach (var go in _detailItems)
            {
                if (go == null || go.name != buttonName) continue;
                var txt = go.GetComponentInChildren<Text>(true);
                if (txt != null && txt.text != label) txt.text = label;
            }
        }

        // ── Reporting ────────────────────────────────────────────────────────────
        // The scoreboard's HATE SPEECH / TOXICITY / CHEATING buttons end in
        // GorillaPlayerScoreboardLine.SetReportState(false, type), which calls the static
        // GorillaPlayerScoreboardLine.ReportPlayer(userId, type, nickName): one reliable
        // Photon event (code 50, WebFlags 3 → server webhook) — no PlayFab round trip.
        // The game sends each category once per player per room (reportedX flags, mirrored
        // into GorillaScoreboardTotalUpdater.reportDict, cleared on leaving the room).
        // Going through a scoreboard line instead depends on that line being loaded,
        // bound to the right NetPlayer and not mid "report in progress", which is what
        // made the old path slow or silently do nothing.

        static readonly HashSet<string> _reportsSentThisRoom = new HashSet<string>();
        static string _reportsRoomName;

        static string ReportKey(string userId, GorillaPlayerLineButton.ButtonType type) => userId + "|" + (int)type;

        static bool IsReportType(GorillaPlayerLineButton.ButtonType type) =>
            type == GorillaPlayerLineButton.ButtonType.HateSpeech ||
            type == GorillaPlayerLineButton.ButtonType.Toxicity ||
            type == GorillaPlayerLineButton.ButtonType.Cheating;

        static void SyncReportRoom()
        {
            string room = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom?.Name : null;
            if (room != _reportsRoomName)
            {
                _reportsRoomName = room;
                _reportsSentThisRoom.Clear();
            }
        }

        static bool IsAlreadyReported(int actorNumber, GorillaPlayerLineButton.ButtonType type)
        {
            SyncReportRoom();
            string uid = GetPlayerUserId(actorNumber);
            if (!string.IsNullOrEmpty(uid) && _reportsSentThisRoom.Contains(ReportKey(uid, type)))
                return true;

            try
            {
                var upd = GorillaScoreboardTotalUpdater.instance;
                if (upd != null && upd.reportDict != null && upd.reportDict.TryGetValue(actorNumber, out var r))
                {
                    if (type == GorillaPlayerLineButton.ButtonType.HateSpeech && r.hateSpeech) return true;
                    if (type == GorillaPlayerLineButton.ButtonType.Toxicity   && r.toxicity)   return true;
                    if (type == GorillaPlayerLineButton.ButtonType.Cheating   && r.cheating)   return true;
                }
            }
            catch { }

            foreach (var line in ScoreboardLinesForActor(actorNumber))
            {
                if (type == GorillaPlayerLineButton.ButtonType.HateSpeech && line.reportedHateSpeech) return true;
                if (type == GorillaPlayerLineButton.ButtonType.Toxicity   && line.reportedToxicity)   return true;
                if (type == GorillaPlayerLineButton.ButtonType.Cheating   && line.reportedCheating)   return true;
            }
            return false;
        }

        static string ReportLabel(int actorNumber, GorillaPlayerLineButton.ButtonType type)
        {
            bool done = IsAlreadyReported(actorNumber, type);
            switch (type)
            {
                case GorillaPlayerLineButton.ButtonType.HateSpeech: return done ? "HATE\nREPORTED"  : "HATE\nSPEECH";
                case GorillaPlayerLineButton.ButtonType.Toxicity:   return done ? "TOXIC\nREPORTED" : "TOXIC\nITY";
                case GorillaPlayerLineButton.ButtonType.Cheating:   return done ? "CHEAT\nREPORTED" : "CHEAT\nING";
                default: return "";
            }
        }

        static string ReportButtonName(GorillaPlayerLineButton.ButtonType type)
        {
            switch (type)
            {
                case GorillaPlayerLineButton.ButtonType.HateSpeech: return "RPHateSpeech";
                case GorillaPlayerLineButton.ButtonType.Toxicity:   return "RPToxicity";
                case GorillaPlayerLineButton.ButtonType.Cheating:   return "RPCheating";
                default: return null;
            }
        }

        /// <summary>
        /// Reports the player open in the detail view, immediately, through the game's own
        /// report call. Returns true when the report was sent (or this category was already
        /// reported for this player in this room — the game only sends each once); false
        /// when not in the detail view, the type is not a report category, or the player
        /// cannot be resolved.
        /// </summary>
        public bool ReportDetailPlayer(GorillaPlayerLineButton.ButtonType type)
        {
            if (!_inDetail || _detailActorNumber <= 0) return false;
            if (!IsReportType(type)) return false;
            if (!PhotonNetwork.InRoom) return false;

            int actor = _detailActorNumber;
            InvalidateScoreboardCache();
            var photon = FindPhotonPlayerByActor(actor);
            if (photon == null || photon.IsLocal) return false;
            string uid = GetPlayerUserId(actor);
            if (string.IsNullOrEmpty(uid)) return false;

            var lines = ScoreboardLinesForActor(actor);
            bool sent;
            if (IsAlreadyReported(actor, type))
            {
                sent = true;
            }
            else
            {
                // Same nickname the scoreboard line would send (its normalised visible name).
                string nick = null;
                foreach (var line in lines)
                    if (!string.IsNullOrEmpty(line.playerNameVisible)) { nick = line.playerNameVisible; break; }
                if (string.IsNullOrEmpty(nick))
                {
                    var rig = FindRigForActor(actor);
                    nick = rig != null && !string.IsNullOrEmpty(rig.playerNameVisible) ? rig.playerNameVisible : photon.NickName;
                }
                nick ??= "";

                try
                {
                    GorillaPlayerScoreboardLine.ReportPlayer(uid, type, nick);
                    sent = true;
                }
                catch (System.Exception ex)
                {
                    BepInEx.Logging.Logger.CreateLogSource("YizziCam")
                        .LogWarning("Report failed: " + ex.Message);
                    return false;
                }
                SyncReportRoom();
                _reportsSentThisRoom.Add(ReportKey(uid, type));
            }

            MarkReportedInGame(actor, type, lines);
            string btn = ReportButtonName(type);
            if (btn != null) SetDetailButtonLabel(btn, ReportLabel(actor, type));
            return sent;
        }

        /// <summary>Mirrors the game's post-report state so the scoreboard shows the
        /// report and the game won't send a duplicate from its own buttons.</summary>
        static void MarkReportedInGame(int actorNumber, GorillaPlayerLineButton.ButtonType type,
                                       List<GorillaPlayerScoreboardLine> lines)
        {
            bool hate  = type == GorillaPlayerLineButton.ButtonType.HateSpeech;
            bool toxic = type == GorillaPlayerLineButton.ButtonType.Toxicity;
            bool cheat = type == GorillaPlayerLineButton.ButtonType.Cheating;

            foreach (var line in lines)
            {
                try
                {
                    line.reportedHateSpeech |= hate;
                    line.reportedToxicity   |= toxic;
                    line.reportedCheating   |= cheat;
                    line.doneReporting = true;
                    if (line.reportButton != null)
                    {
                        line.reportButton.isOn = true;
                        line.reportButton.UpdateColor();
                    }
                }
                catch { /* line UI not fully wired — state flags above still applied */ }
            }

            try
            {
                var upd = GorillaScoreboardTotalUpdater.instance;
                if (upd == null || upd.reportDict == null) return;
                upd.reportDict.TryGetValue(actorNumber, out var r);
                r.hateSpeech |= hate;
                r.toxicity   |= toxic;
                r.cheating   |= cheat;
                upd.reportDict[actorNumber] = r;
            }
            catch { }
        }

        void SetPageTitle(string text)
        {
            var titleCanvas = _container.Find("PageTitleCanvas");
            if (titleCanvas == null) return;
            var txt = titleCanvas.GetComponentInChildren<Text>(true);
            if (txt != null) txt.text = text;
        }

        void MakeInfoButton(string name, Vector3 localPos, string text)
        {
            const float scaleY = 0.55f;
            const float scaleZ = 2.0f;
            float invY = 1f / scaleY;
            float invZ = 1f / scaleZ;

            var btn = Object.Instantiate(_btnTemplate, _container);
            btn.name = name;
            btn.transform.localPosition = localPos;
            var origScale = btn.transform.localScale;
            btn.transform.localScale = new Vector3(origScale.x, origScale.y * scaleY, origScale.z * scaleZ);
            var existingLabel = btn.GetComponentInChildren<Text>(true);
            if (existingLabel != null) Destroy(existingLabel.transform.parent.gameObject);
            var col = btn.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);

            var canvasGO = new GameObject("LabelCanvas");
            canvasGO.transform.SetParent(btn.transform, false);
            canvasGO.transform.localPosition = new Vector3(-0.52f, 0f, 0f);
            canvasGO.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            canvasGO.transform.localScale = new Vector3(0.01f * invZ, 0.01f * invY, 0.01f);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 0;
            canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, 60f);

            var textGO = new GameObject("Label");
            textGO.transform.SetParent(canvasGO.transform, false);
            var txt = textGO.AddComponent<Text>();
            txt.text = text;
            txt.fontSize = 22;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color = Color.white;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            if (CameraController.Instance?.FovText != null)
                txt.font = CameraController.Instance.FovText.font;
            var rt = textGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(200f, 60f);
            rt.anchoredPosition = Vector2.zero;

            _detailItems.Add(btn);
        }

        void ClearExistingDetailPanels()
        {
            CleanupDetailCamera();
            foreach (var go in _detailItems)
                if (go != null) Destroy(go);
            _detailItems.Clear();
            _detailFpsText = null;
            _detailPlatformText = null;
            _detailInfoText = null;
            _detailJoinText = null;
        }

        public void HideDetail()
        {
            _inDetail = false;
            _detailActorNumber = -1;
            _detailRig = null;
            _detailFpsText = null;
            _detailPlatformText = null;
            _detailInfoText = null;
            _detailJoinText = null;

            CleanupDetailCamera();

            foreach (var go in _detailItems)
                if (go != null) Destroy(go);
            _detailItems.Clear();

            foreach (var go in _items)
                if (go != null) go.SetActive(true);

            SetPageTitle("REPORT");

            _nextForceRefresh = Time.time + 0.1f;
        }

        public void CycleDetailView()
        {
            _detailViewIndex = (_detailViewIndex + 1) % 4;
            _preview?.SetView(_detailViewIndex);
        }

        public bool IsInDetail => _inDetail;
        public int DetailActorNumber => _detailActorNumber;

        GorillaPlayerScoreboardLine[] _reportSbCache;
        float _reportSbCacheTime;

        public void InvalidateScoreboardCache() { _reportSbCache = null; }

        public GorillaPlayerScoreboardLine FindScoreboardLine(int actorNumber)
        {
            if (_reportSbCache == null || Time.time - _reportSbCacheTime > 2f)
            {
                _reportSbCache = SharedScoreboardLines();
                _reportSbCacheTime = Time.time;
            }
            foreach (var line in _reportSbCache)
            {
                if (line != null && line.playerActorNumber == actorNumber)
                    return line;
            }
            // Cache might be stale — retry with fresh data
            InvalidateSceneCaches();
            _reportSbCache = SharedScoreboardLines();
            _reportSbCacheTime = Time.time;
            foreach (var line in _reportSbCache)
            {
                if (line != null && line.playerActorNumber == actorNumber)
                    return line;
            }
            return null;
        }

        void AddBtnLabel(GameObject btn, string label)
        {
            var canvasGO = new GameObject("LabelCanvas");
            canvasGO.transform.SetParent(btn.transform, false);
            canvasGO.transform.localPosition = new Vector3(-0.60f, -0.02f, 0f);
            canvasGO.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            canvasGO.transform.localScale = Vector3.one * 0.01f;
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 0;
            canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 60f);

            var textGO = new GameObject("Label");
            textGO.transform.SetParent(canvasGO.transform, false);
            var txt = textGO.AddComponent<Text>();
            txt.text = label;
            txt.fontSize = 20;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            if (CameraController.Instance?.FovText != null)
                txt.font = CameraController.Instance.FovText.font;
            var rt = textGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(120f, 60f);
            rt.anchoredPosition = Vector2.zero;
        }

        void BuildDetailPreview(Vector3 localPos)
        {
            CleanupDetailCamera();

            const float w = 0.28f;
            const float h = 0.42f;

            var previewRoot = new GameObject("DetailPreviewRoot");
            previewRoot.transform.SetParent(_container, false);
            previewRoot.transform.localPosition = localPos;
            previewRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "RPPreviewBtn";
            quad.layer = 18;
            quad.transform.SetParent(previewRoot.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, -0.045f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(w, h, 1f);
            Object.Destroy(quad.GetComponent<MeshCollider>());
            var box = quad.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(1f, 1f, 0.05f);
            quad.AddComponent<YzGButton>();

            // RT matches the quad's 2:3 aspect so the model isn't stretched.
            _preview = new ReportPlayerPreview(256, 384);
            _preview.SetView(_detailViewIndex);
            _preview.SetTarget(_detailRig);

            var sh = Shader.Find("Unlit/Texture")
                     ?? Shader.Find("Universal Render Pipeline/Unlit")
                     ?? Shader.Find("Sprites/Default");
            _detailPreviewMat = new Material(sh) { mainTexture = _preview.Texture };
            quad.GetComponent<MeshRenderer>().sharedMaterial = _detailPreviewMat;

            _detailItems.Add(previewRoot);
        }

        void CleanupDetailCamera()
        {
            _preview?.Dispose();
            _preview = null;
            if (_detailPreviewMat != null) Destroy(_detailPreviewMat);
            _detailPreviewMat = null;
        }

        void RenderDetailPreview()
        {
            if (_preview == null) return;
            _preview.SetTarget(_detailRig);
            _preview.Tick();
        }

        /// <summary>
        /// Rigs are pooled by the game (VRRigCache): when a player leaves, their rig is
        /// handed to whoever joins next. Close the detail view when the player is gone and
        /// re-resolve the rig if it was recycled, so the preview never shows someone else.
        /// </summary>
        bool ValidateDetailTarget()
        {
            if (FindPhotonPlayerByActor(_detailActorNumber) == null)
            {
                HideDetail();
                return false;
            }

            bool rigStale = _detailRig == null || !_detailRig.gameObject.activeInHierarchy;
            if (!rigStale)
            {
                try
                {
                    var creator = _detailRig.Creator;
                    if (creator != null && creator.ActorNumber != _detailActorNumber) rigStale = true;
                }
                catch { rigStale = true; }
            }
            if (rigStale)
            {
                InvalidateSceneCaches();
                _detailRig = FindRigForActor(_detailActorNumber);
                if (_detailRig != null)
                {
                    try
                    {
                        var creator = _detailRig.Creator;
                        if (creator != null && creator.ActorNumber != _detailActorNumber) _detailRig = null;
                    }
                    catch { _detailRig = null; }
                }
            }
            return true;
        }

        void UpdateDetailInfo()
        {
            if (Time.time < _nextDetailFpsUpdate) return;
            _nextDetailFpsUpdate = Time.time + 0.5f;

            if (!ValidateDetailTarget()) return;
            UpdateMuteLabel();

            // Update FPS and platform labels
            if (_detailRig != null)
            {
                int fps = GetRigFps(_detailRig);
                if (_detailFpsText != null)
                {
                    _detailFpsText.text  = fps >= 0 ? "FPS: " + fps : "FPS: ?";
                    _detailFpsText.color = Color.white;
                }
                if (_detailPlatformText != null)
                    _detailPlatformText.text = "PLATFORM: " + DetectPlatform(_detailActorNumber);
            }

            // Update color from scoreboard (changes when tagged)
            if (_detailInfoText != null)
            {
                Color playerColor = Color.gray;
                var line = FindScoreboardLine(_detailActorNumber);
                if (line != null && line.playerSwatch != null)
                    playerColor = line.playerSwatch.color;
                else if (_detailRig != null)
                    playerColor = _detailRig.playerColor;

                int cr = Mathf.Clamp(Mathf.RoundToInt(playerColor.r * 9f), 0, 9);
                int cg = Mathf.Clamp(Mathf.RoundToInt(playerColor.g * 9f), 0, 9);
                int cb = Mathf.Clamp(Mathf.RoundToInt(playerColor.b * 9f), 0, 9);
                _detailInfoText.text = "COLOR: " + cr + " " + cg + " " + cb;
            }

            if (_detailJoinText != null)
            {
                RequestAccountCreationDate(_detailActorNumber); // no-op unless a retry is due
                _detailJoinText.text = FormatJoinLabel(_detailActorNumber);
            }
        }


        static string FormatJoinTime(int actorNumber)
        {
            var t = NameTagManager.GetJoinTime(actorNumber);
            if (t == null) return "JOINED: unknown";
            var elapsed = System.DateTime.Now - t.Value;
            if (elapsed.TotalMinutes < 1)
                return "JOINED: just now";
            if (elapsed.TotalHours < 1)
                return $"JOINED: {(int)elapsed.TotalMinutes}m ago";
            return $"JOINED: {(int)elapsed.TotalHours}h {elapsed.Minutes}m ago";
        }

        // ── Account creation date (via PlayFab) ──────────────────────────────
        // Gorilla Tag's PlayFab title rejects GetAccountInfo for other players ("Action
        // not authorized by title"), which is why the date never resolved. The title does
        // allow GetPlayerProfile with ShowCreated (its client profile constraints are
        // ShowDisplayName + ShowCreated only — asking for anything else fails the whole
        // call with "Invalid view constraints"). The Photon UserId is the PlayFab id
        // (Photon custom auth uses the PlayFab session ticket).
        // Cached per PlayFab id, since Photon reuses actor numbers across rooms.

        const int CreationMaxAttempts = 4;
        static readonly Dictionary<string, System.DateTime?> _createdByPlayFabId = new Dictionary<string, System.DateTime?>();
        static readonly HashSet<string> _createdPending = new HashSet<string>();
        static readonly Dictionary<string, float> _createdRetryAt = new Dictionary<string, float>();
        static readonly Dictionary<string, int> _createdFailures = new Dictionary<string, int>();

        static string PlayFabIdForActor(int actorNumber)
        {
            var photonPlayer = FindPhotonPlayerByActor(actorNumber);
            return ResolveUserIdForActor(actorNumber, photonPlayer);
        }

        /// <summary>
        /// Account creation date for name tags / the detail view: "M/d/yyyy" once known,
        /// "..." while loading (or waiting for a retry), "N/A" when PlayFab has no date
        /// for the player or every attempt failed.
        /// </summary>
        public static string FormatAccountCreation(int actorNumber)
        {
            string pfId = PlayFabIdForActor(actorNumber);
            if (string.IsNullOrEmpty(pfId))
                return FindPhotonPlayerByActor(actorNumber) == null ? "N/A" : "...";
            if (_createdByPlayFabId.TryGetValue(pfId, out System.DateTime? dt))
                return dt.HasValue
                    ? dt.Value.ToLocalTime().ToString("dd/MMM/yyyy", System.Globalization.CultureInfo.InvariantCulture)
                    : "N/A";
            return "...";
        }

        static string FormatJoinLabel(int actorNumber) => "JOINED: " + FormatAccountCreation(actorNumber);

        /// <summary>Starts (or retries, once its back-off has elapsed) the PlayFab lookup.
        /// Cheap to call every frame; it self-deduplicates.</summary>
        public static void RequestAccountCreationDate(int actorNumber)
        {
            string userId = PlayFabIdForActor(actorNumber);
            if (string.IsNullOrEmpty(userId)) return;
            if (_createdByPlayFabId.ContainsKey(userId) || _createdPending.Contains(userId)) return;
            if (_createdRetryAt.TryGetValue(userId, out float retryAt) && Time.unscaledTime < retryAt) return;

            bool loggedIn;
            try { loggedIn = PlayFabClientAPI.IsClientLoggedIn(); }
            catch { loggedIn = false; }
            if (!loggedIn)
            {
                _createdRetryAt[userId] = Time.unscaledTime + 5f;
                return;
            }

            _createdPending.Add(userId);

            if (PhotonUserIdLooksLikeSteam(userId))
            {
                string steam64 = ExtractSteam64(userId);
                if (string.IsNullOrEmpty(steam64))
                {
                    CompleteCreationLookup(userId, null);
                    return;
                }
                PlayFabClientAPI.GetPlayFabIDsFromSteamIDs(
                    new GetPlayFabIDsFromSteamIDsRequest { SteamStringIDs = new List<string> { steam64 } },
                    res =>
                    {
                        string pfId = res?.Data?.FirstOrDefault()?.PlayFabId;
                        if (!string.IsNullOrEmpty(pfId))
                            FetchAccountCreated(userId, pfId);
                        else
                            CompleteCreationLookup(userId, null);
                    },
                    err => FailCreationLookup(userId, err));
            }
            else
            {
                FetchAccountCreated(userId, userId);
            }
        }

        static void FetchAccountCreated(string cacheKey, string playFabId)
        {
            try
            {
                PlayFabClientAPI.GetPlayerProfile(
                    new GetPlayerProfileRequest
                    {
                        PlayFabId = playFabId,
                        ProfileConstraints = new PlayerProfileViewConstraints { ShowCreated = true }
                    },
                    res => CompleteCreationLookup(cacheKey, res?.PlayerProfile?.Created),
                    err => FailCreationLookup(cacheKey, err));
            }
            catch (System.Exception ex)
            {
                _createdPending.Remove(cacheKey);
                _createdRetryAt[cacheKey] = Time.unscaledTime + 10f;
                LogPlatformDiag("created-ex", -1, playFabId, ex.Message, null);
            }
        }

        static void FailCreationLookup(string cacheKey, PlayFabError err)
        {
            _createdPending.Remove(cacheKey);
            _createdFailures.TryGetValue(cacheKey, out int failures);
            failures++;
            _createdFailures[cacheKey] = failures;

            string msg = err?.ErrorMessage ?? "";
            LogPlatformDiag("created-err", -1, cacheKey, msg, null);

            // Title settings can't change mid-session; transient errors (rate limits,
            // connection drops) get exponential back-off: 5 s, 15 s, 45 s.
            bool permanent = msg.IndexOf("constraint", System.StringComparison.OrdinalIgnoreCase) >= 0
                          || msg.IndexOf("not authorized", System.StringComparison.OrdinalIgnoreCase) >= 0
                          || msg.IndexOf("not found", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (permanent || failures >= CreationMaxAttempts)
                CompleteCreationLookup(cacheKey, null);
            else
                _createdRetryAt[cacheKey] = Time.unscaledTime + 5f * Mathf.Pow(3f, failures - 1);
        }

        static void CompleteCreationLookup(string cacheKey, System.DateTime? created)
        {
            _createdPending.Remove(cacheKey);
            _createdRetryAt.Remove(cacheKey);
            _createdByPlayFabId[cacheKey] = created;

            var inst = Instance;
            if (inst == null || !inst._inDetail || inst._detailJoinText == null) return;
            if (PlayFabIdForActor(inst._detailActorNumber) == cacheKey)
                inst._detailJoinText.text = FormatJoinLabel(inst._detailActorNumber);
        }

        // ── Authoritative platform via PlayFab GetPlayerProfile ───────────────────
        // Gorilla Tag authenticates through PlayFab, so the Photon UserId is the player's
        // PlayFab id (never a raw SteamID64) — meaning there is *no* usable per-player
        // Steam signal on the network layer. The one reliable source is the player's
        // PlayFab profile, which lists the login providers the account is linked to
        // (Steam / PSN / Custom = Meta-Quest). GetPlayerProfile is already used by the
        // base game, and its per-field visibility is controlled by title settings, so we
        // fall back to GetAccountInfo if the profile constraints are not permitted.
        static readonly HashSet<int> _platformLookupPending = new HashSet<int>();
        static readonly HashSet<int> _platformLookupDone    = new HashSet<int>();

        /// <summary>Records a definitively-resolved platform for an actor and pushes it
        /// to the rig cache and any open detail panel.</summary>
        static void SetActorPlatform(int actorNumber, string platform)
        {
            if (string.IsNullOrEmpty(platform)) return;

            var rig = FindRigForActorStatic(actorNumber);
            if (OwnsSteamLoginItem(rig)) platform = "STEAM";

            _actorOriginationPlatform[actorNumber] = platform;
            _platformLookupDone.Add(actorNumber);

            if (rig != null) NameTagManager.SetCachedPlatform(rig, platform);

            if (Instance != null && Instance._detailActorNumber == actorNumber
                && Instance._detailPlatformText != null)
                Instance._detailPlatformText.text = "PLATFORM: " + platform;
        }

        /// <summary>Kicks off the async PlayFab profile lookup that resolves a player's
        /// platform. Safe to call repeatedly; it self-deduplicates.</summary>
        static void RequestPlatformInfo(int actorNumber)
        {
            if (_actorOriginationPlatform.ContainsKey(actorNumber)) return;
            if (_platformLookupPending.Contains(actorNumber) || _platformLookupDone.Contains(actorNumber)) return;

            var photonPlayer = FindPhotonPlayerByActor(actorNumber);
            string playFabId = ResolveUserIdForActor(actorNumber, photonPlayer);
            // No id yet (rig/scoreboard not ready) — leave un-marked so we retry later.
            if (string.IsNullOrEmpty(playFabId)) return;

            // Once the title has rejected both lookups, every further call would fail
            // the same way and just eat into the PlayFab client rate limit.
            if (_profilePlatformRejected && _acctInfoRejected) { _platformLookupDone.Add(actorNumber); return; }
            if (_profilePlatformRejected) { FetchPlatformFromAccountInfo(actorNumber, playFabId); return; }

            _platformLookupPending.Add(actorNumber);

            var req = new GetPlayerProfileRequest
            {
                PlayFabId = playFabId,
                ProfileConstraints = new PlayerProfileViewConstraints
                {
                    ShowLinkedAccounts = true,
                    ShowOrigination    = true,
                    ShowCreated        = true
                }
            };

            PlayFabClientAPI.GetPlayerProfile(req,
                res =>
                {
                    _platformLookupPending.Remove(actorNumber);
                    string plat = PlatformFromProfile(res?.PlayerProfile);
                    LogPlatformDiag("profile", actorNumber, playFabId, DescribeProfile(res?.PlayerProfile), plat);
                    if (!string.IsNullOrEmpty(plat))
                        SetActorPlatform(actorNumber, plat);
                    else
                        FetchPlatformFromAccountInfo(actorNumber, playFabId); // constraints stripped → try account info
                },
                err =>
                {
                    _platformLookupPending.Remove(actorNumber);
                    if (!_profilePlatformRejected)
                        LogPlatformDiag("profile-err", actorNumber, playFabId, err?.ErrorMessage, null);
                    if ((err?.ErrorMessage ?? "").IndexOf("view constraints", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        _profilePlatformRejected = true;
                    FetchPlatformFromAccountInfo(actorNumber, playFabId);
                });
        }

        static bool _profilePlatformRejected;
        static bool _acctInfoRejected;

        /// <summary>Fallback platform lookup via GetAccountInfo (used when the profile
        /// call is not permitted to expose linked accounts / origination).</summary>
        static void FetchPlatformFromAccountInfo(int actorNumber, string playFabId)
        {
            if (_actorOriginationPlatform.ContainsKey(actorNumber)) { _platformLookupDone.Add(actorNumber); return; }
            if (_acctInfoRejected) { _platformLookupDone.Add(actorNumber); return; }

            PlayFabClientAPI.GetAccountInfo(
                new GetAccountInfoRequest { PlayFabId = playFabId },
                res =>
                {
                    string plat = PlatformFromAccountInfo(res?.AccountInfo);
                    LogPlatformDiag("acct", actorNumber, playFabId, DescribeAccountInfo(res?.AccountInfo), plat);
                    if (!string.IsNullOrEmpty(plat)) SetActorPlatform(actorNumber, plat);
                    _platformLookupDone.Add(actorNumber); // tried both sources; stop re-querying
                },
                err =>
                {
                    if (!_acctInfoRejected)
                        LogPlatformDiag("acct-err", actorNumber, playFabId, err?.ErrorMessage, null);
                    if ((err?.ErrorMessage ?? "").IndexOf("not authorized", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        _acctInfoRejected = true;
                    _platformLookupDone.Add(actorNumber);
                });
        }

        /// <summary>Maps a PlayFab profile's linked accounts / origination to a platform.</summary>
        static string PlatformFromProfile(PlayFab.ClientModels.PlayerProfileModel profile)
        {
            if (profile == null) return null;

            var providers = new List<PlayFab.ClientModels.LoginIdentityProvider>();
            if (profile.Origination.HasValue) providers.Add(profile.Origination.Value);
            if (profile.LinkedAccounts != null)
                foreach (var la in profile.LinkedAccounts)
                    if (la?.Platform != null) providers.Add(la.Platform.Value);

            return PlatformFromProviders(providers);
        }

        static string PlatformFromProviders(List<PlayFab.ClientModels.LoginIdentityProvider> providers)
        {
            bool quest = false;
            foreach (var p in providers)
            {
                switch (p)
                {
                    case PlayFab.ClientModels.LoginIdentityProvider.Steam:
                        return "STEAM";                       // definitive — Steam wins over everything
                    case PlayFab.ClientModels.LoginIdentityProvider.PSN:
                        return "PSVR";
                    case PlayFab.ClientModels.LoginIdentityProvider.Custom:
                    case PlayFab.ClientModels.LoginIdentityProvider.AndroidDevice:
                    case PlayFab.ClientModels.LoginIdentityProvider.GooglePlay:
                    case PlayFab.ClientModels.LoginIdentityProvider.NintendoSwitch:
                        quest = true;                         // Meta Quest / standalone storefront
                        break;
                }
            }
            return quest ? "QUEST" : null;
        }

        // ── platform-detection diagnostics ───────────────────────────────────────
        // Concise per-player log (once per player) so the exact PlayFab response that
        // drove each platform label can be verified from the BepInEx log if needed.
        static void LogPlatformDiag(string src, int actor, string pfId, string detail, string result)
        {
            try
            {
                UnityEngine.Debug.Log($"[YizziPlatform] {src} actor={actor} pf={pfId} => {(string.IsNullOrEmpty(result) ? "(none)" : result)} | {detail}");
            }
            catch { }
        }

        static string DescribeProfile(PlayFab.ClientModels.PlayerProfileModel p)
        {
            if (p == null) return "profile=null";
            string linked = "-";
            if (p.LinkedAccounts != null && p.LinkedAccounts.Count > 0)
            {
                var parts = new List<string>();
                foreach (var la in p.LinkedAccounts)
                    parts.Add(la?.Platform?.ToString() ?? "?");
                linked = string.Join(",", parts);
            }
            return $"orig={(p.Origination.HasValue ? p.Origination.Value.ToString() : "-")} linked=[{linked}]";
        }

        static string DescribeAccountInfo(PlayFab.ClientModels.UserAccountInfo a)
        {
            if (a == null) return "account=null";
            return $"orig={(a.TitleInfo?.Origination.HasValue == true ? a.TitleInfo.Origination.Value.ToString() : "-")} " +
                   $"steam={(a.SteamInfo != null)} psn={(a.PsnInfo != null)} custom={(a.CustomIdInfo != null)}";
        }

        /// <summary>
        /// Maps a PlayFab account's linked-login / origination data to a platform label.
        /// Returns null when PlayFab exposes no usable signal (title privacy settings can
        /// strip the linked-account blocks for other players; <see cref="UserTitleInfo.Origination"/>
        /// is non-PII and is the field that reliably survives).
        /// </summary>
        static string PlatformFromAccountInfo(PlayFab.ClientModels.UserAccountInfo info)
        {
            if (info == null) return null;

            // Definitive linked-account blocks (present when the title lets clients see them).
            if (info.SteamInfo != null) return "STEAM";
            if (info.PsnInfo   != null) return "PSVR";

            // Origination = how the account first authenticated. Gorilla Tag logs Steam
            // users in via LoginWithSteam (Origination = Steam) and Meta/Quest users via
            // LoginWithCustomID using the Oculus id (Origination = CustomId).
            var orig = info.TitleInfo?.Origination;
            if (orig.HasValue)
            {
                switch (orig.Value)
                {
                    case PlayFab.ClientModels.UserOrigination.Steam:
                        return "STEAM";
                    case PlayFab.ClientModels.UserOrigination.PSN:
                        return "PSVR";
                    case PlayFab.ClientModels.UserOrigination.CustomId:
                    case PlayFab.ClientModels.UserOrigination.ServerCustomId:
                    case PlayFab.ClientModels.UserOrigination.Android:
                        return "QUEST"; // Meta Quest standalone (and Android-store peers)
                }
            }

            return null;
        }

        static string ExtractSteam64(string userId)
        {
            foreach (var piece in SteamAuthIdSlices(userId))
            {
                string t = piece.Trim();
                if (t.Length >= 17 && t.Length <= 19
                    && t.StartsWith("7656119", System.StringComparison.Ordinal)
                    && AllDigits(t))
                    return t;
            }
            return null;
        }

        public void ToggleHideTag()
        {
            if (_detailActorNumber <= 0) return;
            NameTagManager.ToggleHideTag(_detailActorNumber);
            // Update the button label to reflect the new state
            bool nowHidden = NameTagManager.IsTagHidden(_detailActorNumber);
            foreach (var go in _detailItems)
            {
                if (go == null || go.name != "RPHideTag") continue;
                var lbl = go.GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = nowHidden ? "TAG:\nSHOW" : "TAG:\nHIDE";
            }
        }

        // Authoritative platform derived from the PlayFab account (actor → "STEAM"/"QUEST"/…)
        static readonly Dictionary<int, string>           _actorOriginationPlatform = new Dictionary<int, string>();

        /// <summary>
        /// Drops every per-actor PlayFab cache entry for a player. Photon reuses actor
        /// numbers across rooms, so a stale platform would otherwise be attributed to
        /// whoever inherits the number next. Call on player-leave. (Creation dates are
        /// keyed by PlayFab id, so they stay valid and are reused if the player returns.)
        /// </summary>
        internal static void ForgetActor(int actorNumber)
        {
            _actorOriginationPlatform.Remove(actorNumber);
            _platformLookupPending.Remove(actorNumber);
            _platformLookupDone.Remove(actorNumber);
        }

        static readonly FieldInfo _fpsField = typeof(VRRig).GetField("fps",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo _vrrigSdkIndexField = typeof(VRRig).GetField("SDKIndex",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo _vrrigRankedSubPcField = typeof(VRRig).GetField("currentRankedSubTierPC",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo _vrrigRankedSubQuestField = typeof(VRRig).GetField("currentRankedSubTierQuest",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        static int GetRigFps(VRRig rig)
        {
            if (rig == null || _fpsField == null) return -1;
            try { return (int)_fpsField.GetValue(rig); }
            catch { return -1; }
        }

        static Photon.Realtime.Player FindPhotonPlayerByActor(int actorNumber)
        {
            if (!PhotonNetwork.InRoom || actorNumber <= 0) return null;
            foreach (var p in PhotonNetwork.PlayerList)
            {
                if (p.ActorNumber == actorNumber) return p;
            }
            return null;
        }

        static FieldInfo _fScoreboardNetPlayerField;

        /// <returns>Photon <see cref="Player.UserId"/>, otherwise scoreboard <c>linePlayer</c>'s networked user id.</returns>
        static string ResolveUserIdForActor(int actorNumber, Photon.Realtime.Player photonPlayer)
        {
            if (!string.IsNullOrWhiteSpace(photonPlayer?.UserId))
                return photonPlayer.UserId.Trim();

            foreach (var line in SharedScoreboardLines())
            {
                if (line == null || line.playerActorNumber != actorNumber) continue;

                object np = TryGetScoreboardLinkedNetPlayer(line);
                if (np == null) continue;

                var pu = np.GetType().GetProperty("UserId",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (pu == null || pu.PropertyType != typeof(string)) continue;

                try
                {
                    string u = pu.GetValue(np) as string;
                    if (!string.IsNullOrWhiteSpace(u))
                        return u.Trim();
                }
                catch { /* ignore reflection read errors */ }
            }

            return null;
        }

        static object TryGetScoreboardLinkedNetPlayer(GorillaPlayerScoreboardLine line)
        {
            try
            {
                _fScoreboardNetPlayerField ??= typeof(GorillaPlayerScoreboardLine).GetField(
                    "linePlayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return _fScoreboardNetPlayerField?.GetValue(line);
            }
            catch { return null; }
        }

        /// <summary>
        /// Gorilla Tag: use game-synced ranked subtier fields when available, then SteamID64 / bounded props /
        /// Photon <see cref="RuntimePlatform"/> ints, then XR SDK mismatch from PC, then lobby-style defaults.
        /// </summary>
        /// <summary>Public entry-point used by NameTagManager (same logic as internal DetectPlatform).</summary>
        public static string DetectPlatformPublic(int actorNumber) => DetectPlatform(actorNumber);

        // Set when detection fell all the way through to the coarse heuristic
        // fallback, i.e. the answer is a guess rather than a hard signal. Lets
        // NameTagManager re-resolve such players later instead of caching a
        // possibly-wrong platform forever.
        static bool _lastDetectWasGuess;

        /// <summary>
        /// Same as <see cref="DetectPlatformPublic(int)"/> but also reports whether the
        /// result came from the low-confidence fallback path.
        /// </summary>
        public static string DetectPlatformPublic(int actorNumber, out bool wasGuess)
        {
            _lastDetectWasGuess = false;
            string result = DetectPlatform(actorNumber);
            wasGuess = _lastDetectWasGuess;
            return result;
        }

        static readonly System.Reflection.FieldInfo _ownedCosmeticsField =
            typeof(VRRig).GetField("_playerOwnedCosmetics",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        /// <summary>
        /// Steam accounts own the Steam first-login reward item ("S. FIRST LOGIN"); it can't be
        /// owned from Quest. Its absence proves nothing (the list may not have loaded yet).
        /// PlayFab often reports Steam players as Quest (they share the custom-id login), so
        /// this overrides it.
        /// </summary>
        internal static bool OwnsSteamLoginItem(VRRig rig)
        {
            if (rig == null || _ownedCosmeticsField == null) return false;
            try
            {
                return _ownedCosmeticsField.GetValue(rig) is HashSet<string> owned && owned.Contains("S. FIRST LOGIN");
            }
            catch { return false; }
        }

        static string DetectPlatform(int actorNumber)
        {
            // Ensures the per-player ping patch set is installed (used elsewhere).
            NameTagManager.EnsurePlatformPatches();

            var player = FindPhotonPlayerByActor(actorNumber);
            if (player == null)
                return GuessRemainderForKnownRemotePlayer(null);

            var rig2 = FindRigForActor(actorNumber);
            if (OwnsSteamLoginItem(rig2))
            {
                NameTagManager.SetCachedPlatform(rig2, "STEAM");
                return "STEAM";
            }

            // Cosmetics/PlayFab-derived platform cache on the rig (authoritative once set)
            var cachedPlatform = NameTagManager.GetCachedPlatform(rig2);
            if (!string.IsNullOrEmpty(cachedPlatform))
                return cachedPlatform;

            // Authoritative platform from the player's PlayFab account (linked login /
            // origination). This is the strongest signal for a remote player. If we
            // don't have it yet, kick off the async lookup that will populate it; the
            // next detection pass (or the 2 Hz name-tag refresh) will return it.
            if (_actorOriginationPlatform.TryGetValue(actorNumber, out string originationPlat)
                && !string.IsNullOrEmpty(originationPlat))
            {
                if (rig2 != null) NameTagManager.SetCachedPlatform(rig2, originationPlat);
                return originationPlat;
            }
            RequestPlatformInfo(actorNumber);

            // GT-native platform: game broadcasts each player's platform in custom properties.
            if (player.CustomProperties != null)
            {
                if (player.CustomProperties.TryGetValue("platform", out var pv) && pv is string ps && ps.Length > 0)
                {
                    string psu = ps.ToUpperInvariant();
                    if (psu.Contains("STEAM"))     return "STEAM";
                    if (psu.Contains("OCULUS_PC") || psu.Contains("RIFT")) return "OCULUS PC";
                    if (psu.Contains("QUEST"))     return "QUEST";
                    if (psu.Contains("PSVR"))      return "PSVR";
                    if (psu.Contains("PICO"))      return "PICO";
                    return ps.Trim();
                }
                if (player.CustomProperties.ContainsKey("PLATFORM_STEAM"))    return "STEAM";
                if (player.CustomProperties.ContainsKey("PLATFORM_OCULUS_PC")) return "OCULUS PC";
                if (player.CustomProperties.ContainsKey("PLATFORM_QUEST"))    return "QUEST";
                if (player.CustomProperties.ContainsKey("PLATFORM_PSVR"))     return "PSVR";
                if (player.CustomProperties.ContainsKey("PLATFORM_PICO"))     return "PICO";
            }

            var rig = FindRigForActor(actorNumber);
            if (TryPlatformFromGorillaRankedSubtiers(rig, out string rankedLabel))
                return rankedLabel;

            string resolvedUid = ResolveUserIdForActor(actorNumber, player);
            if (PhotonUserIdLooksLikeSteam(resolvedUid))
                return "STEAM";
            if (CustomPropsContainBoundedSteamAccount(player.CustomProperties))
                return "STEAM";

            int scoreQ = 0, scoreP = 0;
            AccumulateRuntimePlatformFromPhotonProps(player.CustomProperties, ref scoreQ, ref scoreP);

            if (scoreQ > scoreP) return "QUEST";
            if (scoreP > scoreQ) return "STEAM";

            if (TryInferFromVrrigSdkVersusLocal(actorNumber, out string sdkGuess))
                return sdkGuess;

            // Only when you are ON Quest: peers with identical networked SDK indices are fellow Quest/native clients.
            // Doing this while on Steam/PC falsely marks every remote as STEAM once SDK parity matches yours.
            if (TrySameSdkIndexAsHostGuess(actorNumber, out string sameSdkGuess))
                return sameSdkGuess;

            return GuessRemainderForKnownRemotePlayer(player);
        }

        /// <summary>
        /// Networked <see cref="VRRig"/> ranked subtier per store (PC vs Quest). Strong signal when only one
        /// ladder is active or one clearly dominates.
        /// </summary>
        static bool TryPlatformFromGorillaRankedSubtiers(VRRig rig, out string label)
        {
            label = null;
            if (rig == null || _vrrigRankedSubPcField == null || _vrrigRankedSubQuestField == null)
                return false;

            int pc;
            int q;
            try
            {
                pc = (int)_vrrigRankedSubPcField.GetValue(rig);
                q = (int)_vrrigRankedSubQuestField.GetValue(rig);
            }
            catch
            {
                return false;
            }

            if (pc <= 0 && q <= 0)
                return false;

            if (pc > 0 && q <= 0)
            {
                label = "STEAM";
                return true;
            }

            if (q > 0 && pc <= 0)
            {
                label = "QUEST";
                return true;
            }

            if (pc != q)
            {
                label = pc > q ? "STEAM" : "QUEST";
                return true;
            }

            return false;
        }

        /// <summary>PC lobbies skew Steam; subtier/SDK/Photon usually split crossplay before this.</summary>
        static string GuessRemainderForKnownRemotePlayer(Photon.Realtime.Player player)
        {
            // Everything from here down is inference, not a hard platform signal.
            _lastDetectWasGuess = true;

            if (player != null && player.IsLocal)
                return CoarseGuessFromRunningClient();

            if (UnityEngine.Application.platform == RuntimePlatform.Android)
            {
                if (player != null)
                {
                    string uidQ = ResolveUserIdForActor(player.ActorNumber, player);
                    if (PhotonUserIdLooksLikeSteam(uidQ)
                        || CustomPropsContainBoundedSteamAccount(player.CustomProperties))
                        return "STEAM";

                    if (PlayerRunsPropertySettingMods(player))
                        return "STEAM";
                }

                return "QUEST";
            }

            if (player == null)
                return "QUEST";

            string uid = ResolveUserIdForActor(player.ActorNumber, player);
            if (PhotonUserIdLooksLikeSteam(uid) || CustomPropsContainBoundedSteamAccount(player.CustomProperties))
                return "STEAM";

            int aq = 0, ap = 0;
            AccumulateRuntimePlatformFromPhotonProps(player.CustomProperties, ref aq, ref ap);
            if (ap > aq)
                return "STEAM";

            if (RemoteVrrigSdkDiffersFromLocalDesktop(player.ActorNumber))
                return "QUEST";

            // Heuristic PC/Steam hint (what working GT checker mods rely on): the base
            // game only ever sets one player custom property ("didTutorial"), so any
            // player carrying two or more Photon custom properties is running a
            // property-setting mod — overwhelmingly a PC/Steam client in the GT
            // ecosystem. This is the signal that made Steam detection work before; it is
            // still only a guess and is overridden by the definitive PlayFab/ranked
            // result once it resolves.
            if (PlayerRunsPropertySettingMods(player))
                return "STEAM";

            // No positive signal at all. The overwhelming majority of remaining Gorilla
            // Tag players are on Meta Quest, and this branch is only reached before the
            // authoritative PlayFab lookup lands, so defaulting to Quest (rather than
            // Steam) is both more accurate and self-correcting once the profile resolves.
            return "QUEST";
        }

        /// <summary>
        /// Heuristic PC/Steam hint. Gorilla Tag itself only ever sets a single player
        /// custom property ("didTutorial"), so a player carrying two or more Photon
        /// custom properties is running a property-setting BepInEx mod — which in the GT
        /// ecosystem is overwhelmingly a PC/Steam client (Quest players very rarely run
        /// such mods). A guess, never authoritative: a definitive PlayFab-origination or
        /// ranked-subtier result replaces it on a later detection pass.
        /// </summary>
        static bool PlayerRunsPropertySettingMods(Photon.Realtime.Player player)
        {
            return player?.CustomProperties != null && player.CustomProperties.Count >= 2;
        }

        static readonly Regex _rxWholeWordSteam = new Regex(@"\bsteam\b", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Substring + word “steam” in debug/diagnostic scoring only — not used for authoritative labels.</summary>
        static bool PhotonCustomPropsSuggestSteam(IDictionary props)
        {
            if (props == null || props.Count == 0) return false;
            string b = BuildCustomPropertiesBlob(props).ToLowerInvariant();
            return BlobIndicatesSteam(loweredBlob: b);
        }

        static bool CustomPropsContainBoundedSteamAccount(IDictionary props)
        {
            if (props == null || props.Count == 0) return false;
            return LowerAsciiContainsBoundedSteam64(BuildCustomPropertiesBlob(props).ToLowerInvariant());
        }

        static bool RemoteVrrigSdkDiffersFromLocalDesktop(int remoteActorNumber)
        {
            if (!PhotonNetwork.InRoom || remoteActorNumber <= 0) return false;

            RuntimePlatform plat = UnityEngine.Application.platform;
            bool localDesktop = plat == RuntimePlatform.WindowsPlayer ||
                                plat == RuntimePlatform.LinuxPlayer ||
                                plat == RuntimePlatform.OSXPlayer ||
                                plat == RuntimePlatform.WindowsEditor ||
                                plat == RuntimePlatform.LinuxEditor ||
                                plat == RuntimePlatform.OSXEditor;
            if (!localDesktop) return false;

            var localP = PhotonNetwork.LocalPlayer;
            if (localP == null) return false;

            var lrig = FindRigForActor(localP.ActorNumber);
            var rrig = FindRigForActor(remoteActorNumber);
            if (lrig == null || rrig == null) return false;

            int ls = ReadVrrigSdkIndexOrSentinel(lrig);
            int rs = ReadVrrigSdkIndexOrSentinel(rrig);
            return ls != int.MinValue && rs != int.MinValue && ls != rs;
        }

        static bool BlobIndicatesSteam(string loweredBlob)
        {
            if (string.IsNullOrEmpty(loweredBlob)) return false;

            if (LowerAsciiContainsBoundedSteam64(loweredBlob))
                return true;

            foreach (var s in new[] { "steamworks", "steamwin", "csteam", "steam_", "|steam|" })
            {
                if (loweredBlob.IndexOf(s, System.StringComparison.Ordinal) >= 0)
                    return true;
            }

            return _rxWholeWordSteam.IsMatch(loweredBlob);
        }

        /// <summary>
        /// A 7656119… SteamID64 touching non-digits (or blob ends) — avoids matching longer digit hashes that merely contain those digits.
        /// </summary>
        static bool LowerAsciiContainsBoundedSteam64(string lowerAscii)
        {
            if (string.IsNullOrEmpty(lowerAscii)) return false;
            const string prefix = "7656119";

            int i = 0;
            while (i <= lowerAscii.Length - prefix.Length)
            {
                if (lowerAscii.IndexOf(prefix, i, System.StringComparison.Ordinal) < 0)
                    break;

                int start = lowerAscii.IndexOf(prefix, i, System.StringComparison.Ordinal);
                int end = start;
                while (end < lowerAscii.Length && char.IsDigit(lowerAscii[end]))
                    end++;
                int runLen = end - start;
                if (runLen >= 17 && runLen <= 19)
                {
                    bool leftOk = start == 0 || !char.IsDigit(lowerAscii[start - 1]);
                    bool rightOk = end == lowerAscii.Length || !char.IsDigit(lowerAscii[end]);
                    if (leftOk && rightOk && AllDigits(lowerAscii.Substring(start, runLen)))
                        return true;
                }

                i = start + 1;
            }

            return false;
        }


        static bool TrySameSdkIndexAsHostGuess(int actorNumber, out string label)
        {
            label = null;

            // On Steam/PC, matching SDK parity with natives would mis-label every remote as Steam.
            if (UnityEngine.Application.platform != RuntimePlatform.Android)
                return false;

            var lp = PhotonNetwork.LocalPlayer;
            if (lp == null || !PhotonNetwork.InRoom) return false;

            var lrig = FindRigForActor(lp.ActorNumber);
            var rr = FindRigForActor(actorNumber);
            if (lrig == null || rr == null) return false;

            int ls = ReadVrrigSdkIndexOrSentinel(lrig);
            int rs = ReadVrrigSdkIndexOrSentinel(rr);
            if (ls == int.MinValue || rs == int.MinValue || ls != rs) return false;

            label = "QUEST";
            return true;
        }

        /// <summary>Snap to Quest (Android storefront build) vs Steam-style desktop without ever emitting ?.</summary>
        static string CoarseGuessFromRunningClient()
        {
            string coarse = LocalUnityPlatformFallback();
            if (coarse != "?") return coarse;
            return UnityEngine.Application.platform == RuntimePlatform.Android ? "QUEST" : "STEAM";
        }

        /// <returns>SteamID64 only when Photon exposes it as its own numeric token slice (never digit-collapse composites).</returns>
        static bool PhotonUserIdLooksLikeSteam(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return false;

            string u = userId.Trim();

            foreach (var piece in SteamAuthIdSlices(u))
            {
                string t = piece.Trim();
                if (t.Length < 17 || t.Length > 19)
                    continue;
                if (!t.StartsWith("7656119", System.StringComparison.Ordinal) || !AllDigits(t))
                    continue;
                return true;
            }

            string ul = u.ToLowerInvariant();
            return LowerAsciiContainsBoundedSteam64(ul);
        }

        /// <remarks>Photon UserId may concatenate PlayFab/oculus/meta tokens separated by separators.</remarks>
        static IEnumerable<string> SteamAuthIdSlices(string userId)
        {
            string u = userId.Trim();
            yield return u;

            foreach (var part in u.Split(
                         new[]
                         {
                             '|', ':', '/', ';', '_', ',', ' ', '=', '#', '\\', '\t', '\n', '\"', '\''
                         },
                         System.StringSplitOptions.RemoveEmptyEntries))
            {
                string t = part.Trim();
                if (t.Length == 0 || string.Equals(t, u, System.StringComparison.Ordinal))
                    continue;
                yield return t;
            }
        }

        static bool AllDigits(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (!char.IsDigit(s[i])) return false;
            }

            return true;
        }
        static void AccumulateRuntimePlatformFromPhotonProps(IDictionary props, ref int scoreQ, ref int scoreP)
        {
            if (props == null) return;

            foreach (DictionaryEntry kv in props)
            {
                ScorePlatformFromPhotonValue(kv.Key, ref scoreQ, ref scoreP);
                ScorePlatformFromPhotonValue(kv.Value, ref scoreQ, ref scoreP);
            }
        }

        static void ScorePlatformFromPhotonValue(object val, ref int scoreQ, ref int scoreP)
        {
            if (val == null) return;

            switch (val)
            {
                case string s when TryParseRuntimePlatform(s.Trim(), out var rp):
                    AddRuntimePlatformScore(rp, ref scoreQ, ref scoreP);
                    return;
                case ICollection col when !(val is IDictionary):
                    foreach (var item in col)
                        ScorePlatformFromPhotonValue(item, ref scoreQ, ref scoreP);
                    return;
            }

            long num;
            if (TryPhotonIntegral(val, out num) && num >= int.MinValue && num <= int.MaxValue)
            {
                int i = (int)num;
                if (System.Enum.IsDefined(typeof(RuntimePlatform), i))
                    AddRuntimePlatformScore((RuntimePlatform)i, ref scoreQ, ref scoreP);
            }
        }

        static bool TryParseRuntimePlatform(string s, out RuntimePlatform rp)
        {
            try
            {
                return global::System.Enum.TryParse(s, ignoreCase: true, out rp);
            }
            catch
            {
                rp = default;
                return false;
            }
        }

        /// <remarks>Photon may box byte/short/long for small integers.</remarks>
        static bool TryPhotonIntegral(object v, out long n)
        {
            switch (v)
            {
                case byte x: n = x; return true;
                case sbyte x: n = x; return true;
                case short x: n = x; return true;
                case ushort x: n = x; return true;
                case int x: n = x; return true;
                case uint x: n = x; return true;
                case long x: n = x; return true;
                case ulong x:
                    if (x > long.MaxValue) break;
                    n = (long)x;
                    return true;
                default:
                    if (v is float || v is double || v is decimal)
                        break;
                    return long.TryParse(v.ToString()?.Trim(), out n);
            }

            n = 0;
            return false;
        }

        /// <remarks>Maps Unity player build targets; Oculus PC reports Windows/Linux…, Quest storefront = Android.</remarks>
        static void AddRuntimePlatformScore(RuntimePlatform rp, ref int scoreQ, ref int scoreP)
        {
            switch (rp)
            {
                case RuntimePlatform.Android:
                    scoreQ += 8;
                    break;
                case RuntimePlatform.IPhonePlayer:
                    scoreQ += 6;
                    break;
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.OSXPlayer:
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.LinuxEditor:
                case RuntimePlatform.OSXEditor:
                    scoreP += 8;
                    break;
                default:
                    break;
            }
        }

        static int ReadVrrigSdkIndexOrSentinel(VRRig rig)
        {
            try
            {
                if (rig != null && _vrrigSdkIndexField != null && _vrrigSdkIndexField.GetValue(rig) is int i)
                    return i;
            }
            catch { }

            return int.MinValue;
        }

        static bool TryInferFromVrrigSdkVersusLocal(int remoteActorNumber, out string guess)
        {
            guess = null;
            var localP = PhotonNetwork.LocalPlayer;
            if (localP == null || !PhotonNetwork.InRoom) return false;

            RuntimePlatform plat = UnityEngine.Application.platform;
            bool localLikelyPc = plat == RuntimePlatform.WindowsPlayer ||
                                 plat == RuntimePlatform.LinuxPlayer ||
                                 plat == RuntimePlatform.OSXPlayer ||
                                 plat == RuntimePlatform.WindowsEditor ||
                                 plat == RuntimePlatform.LinuxEditor ||
                                 plat == RuntimePlatform.OSXEditor;
            if (!localLikelyPc) return false;

            var lrig = FindRigForActor(localP.ActorNumber);
            var rrig = FindRigForActor(remoteActorNumber);
            if (lrig == null || rrig == null) return false;

            int ls = ReadVrrigSdkIndexOrSentinel(lrig);
            int rs = ReadVrrigSdkIndexOrSentinel(rrig);
            if (ls == int.MinValue || rs == int.MinValue || ls == rs) return false;

            var rp = FindPhotonPlayerByActor(remoteActorNumber);
            string remoteResolvedUid = ResolveUserIdForActor(remoteActorNumber, rp);
            bool remoteSteamEvidence = PhotonUserIdLooksLikeSteam(remoteResolvedUid)
                                       || CustomPropsContainBoundedSteamAccount(rp?.CustomProperties);

            if (remoteSteamEvidence)
                return false;

            guess = "QUEST";
            return true;
        }

        /// <summary>
        /// True when Unity exposes a packaged-app path (Quest / Meta storefront builds are delivered as APK
        /// or split bundles). Some split installs omit <c>.apk</c> in these paths; use
        /// <see cref="IsLikelyQuestStorefrontStandaloneRuntime"/> for a headset-aware fallback.
        /// </summary>
        public static bool UsesAndroidUnityApkPathMarkers()
        {
            try
            {
                return LooksLikeUnityAndroidPackagePath(UnityEngine.Application.dataPath)
                       || LooksLikeUnityAndroidPackagePath(UnityEngine.Application.streamingAssetsPath);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Best-effort standalone Android / Quest-tier runtime (APK path fragment or known HMD model).
        /// </summary>
        public static bool IsLikelyQuestStorefrontStandaloneRuntime()
        {
            if (UnityEngine.Application.platform != RuntimePlatform.Android)
                return false;
            if (UsesAndroidUnityApkPathMarkers())
                return true;
            return LooksLikeStandaloneVrAndroidHeadset();
        }

        static bool LooksLikeUnityAndroidPackagePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (path.IndexOf(".apk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (path.IndexOf(".apks", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (path.IndexOf("apk!", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return path.StartsWith("jar:file:", System.StringComparison.OrdinalIgnoreCase)
                   && path.IndexOf(".apk", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool LooksLikeStandaloneVrAndroidHeadset()
        {
            string dm = (SystemInfo.deviceModel ?? "").ToLowerInvariant();
            if (dm.Length == 0) return false;
            if (dm.IndexOf("quest", System.StringComparison.Ordinal) >= 0) return true;
            if (dm.IndexOf("oculus", System.StringComparison.Ordinal) >= 0) return true;
            if (dm.IndexOf("meta ", System.StringComparison.Ordinal) >= 0) return true;
            if (dm.IndexOf("pico", System.StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static string LocalUnityPlatformFallback()
        {
            switch (UnityEngine.Application.platform)
            {
                case RuntimePlatform.Android:
                    return "QUEST";
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.LinuxEditor:
                case RuntimePlatform.WindowsEditor:
                    return "STEAM";
                default:
                    return "?";
            }
        }

        static string BuildCustomPropertiesBlob(IDictionary props)
        {
            if (props == null || props.Count == 0) return string.Empty;

            var parts = new List<string>();
            foreach (DictionaryEntry kv in props)
            {
                string k = kv.Key?.ToString() ?? "";
                string v = SerializeCustomPropertyValue(kv.Value);
                parts.Add($"{k.ToLowerInvariant()}={v}");
            }
            parts.Sort(System.StringComparer.Ordinal);
            return string.Join("|", parts);
        }

        static string SerializeCustomPropertyValue(object val)
        {
            if (val == null) return "null";

            switch (val)
            {
                case string s:
                    return s.ToLowerInvariant();
                case bool b:
                    return b ? "true" : "false";
                case ICollection col when !(val is IDictionary): // Photon sometimes syncs nested collections
                    {
                        var items = new List<string>();
                        foreach (var item in col)
                            items.Add(SerializeCustomPropertyValue(item));
                        items.Sort(System.StringComparer.Ordinal);
                        return "[" + string.Join(",", items) + "]";
                    }
                default:
                    return val.ToString().ToLowerInvariant();
            }
        }

        /// <remarks>
        /// Tuned for strings that often appear when games encode RuntimePlatform / store / Oculus vs Android.
        /// OpenXR appears on both stacks — not used alone.
        /// </remarks>
        static void ScorePlatformSignals(string lowered, ref int scoreQ, ref int scoreP)
        {
            // Quest-ish — avoid substring "standalone" alone (matches StandaloneWindows)
            foreach (var s in new[]
                     {
                         "android", "standaloneandroid",
                         "oculus_standalone", "oculusstandalone", "meta quest", "meta_quest",
                         "isoculusquest", "quest2", "quest 2", "quest3", "quest 3",
                         "is_quest", "isqueststandalone",
                         "pico neo", "pico4", "pico 4"
                     })
            {
                if (lowered.IndexOf(s, System.StringComparison.Ordinal) >= 0)
                    scoreQ += 4;
            }

            if (BlobIndicatesSteam(lowered))
                scoreP += 8;

            // PC-ish — Windows / Steam / Linux + PC Oculus/OpenVR combos
            foreach (var s in new[]
                     {
                         "standalonewindows", "standalonewindows64", "windowsplayer",
                         "standalone_win", "windowseditor",
                         "windows_player",
                         "oculus_windows", "oculuspc", "oculus pc",
                         "openvrwin64", "openvr/oculus_pc",
                         "rift",
                         "linuxplayer", "linuxeditor"
                     })
            {
                if (lowered.IndexOf(s, System.StringComparison.Ordinal) >= 0)
                    scoreP += 4;
            }

            if (lowered.IndexOf("standaloneosx", System.StringComparison.Ordinal) >= 0
                || lowered.IndexOf("osxplayer", System.StringComparison.Ordinal) >= 0)
                scoreP += 3;
        }

        public static VRRig FindRigForActorStatic(int actorNumber) => FindRigForActor(actorNumber);

        // ── Shared cached scene lookups ──────────────────────────────────────────
        // FindObjectsOfType<T>(true) walks every object in the scene (including
        // inactive ones) and costs several ms in a full lobby. DetectPlatform's
        // fallback chain calls FindRigForActor 8-10 times per player, and each of
        // those used to run 1-2 of those scans. With 9 players resolving in the
        // same RefreshData tick that was ~90 full-scene scans in a single frame,
        // which is what produced the join lag spike. Everything now goes through
        // these short-TTL caches instead.
        const float SceneScanTtl = 1.0f;

        static GorillaPlayerScoreboardLine[] _sharedSbLines;
        static float _sharedSbLinesExpiry;
        static VRRig[] _sharedRigs;
        static float _sharedRigsExpiry;
        static readonly Dictionary<int, VRRig> _rigByActor = new Dictionary<int, VRRig>();
        static float _rigByActorExpiry;

        internal static GorillaPlayerScoreboardLine[] SharedScoreboardLines()
        {
            if (_sharedSbLines == null || Time.unscaledTime >= _sharedSbLinesExpiry)
            {
                _sharedSbLines = FindObjectsOfType<GorillaPlayerScoreboardLine>(true);
                _sharedSbLinesExpiry = Time.unscaledTime + SceneScanTtl;
            }
            return _sharedSbLines;
        }

        internal static VRRig[] SharedRigs()
        {
            if (_sharedRigs == null || Time.unscaledTime >= _sharedRigsExpiry)
            {
                _sharedRigs = FindObjectsOfType<VRRig>(true);
                _sharedRigsExpiry = Time.unscaledTime + SceneScanTtl;
            }
            return _sharedRigs;
        }

        /// <summary>Drops every cached scene scan. Call on player join/leave/room change.</summary>
        internal static void InvalidateSceneCaches()
        {
            _sharedSbLines       = null;
            _sharedRigs          = null;
            _sharedSbLinesExpiry = 0f;
            _sharedRigsExpiry    = 0f;
            _rigByActorExpiry    = 0f;
            _rigByActor.Clear();
        }

        internal static VRRig FindRigForActor(int actorNumber)
        {
            if (actorNumber <= 0) return null;

            if (Time.unscaledTime >= _rigByActorExpiry)
            {
                _rigByActor.Clear();
                _rigByActorExpiry = Time.unscaledTime + SceneScanTtl;
            }
            else if (_rigByActor.TryGetValue(actorNumber, out VRRig cachedRig))
            {
                // Unity's == operator reports destroyed objects as null.
                if (cachedRig != null) return cachedRig;
                _rigByActor.Remove(actorNumber);
            }

            VRRig found = FindRigForActorUncached(actorNumber);
            // Only positives are memoised, so a not-yet-spawned rig keeps retrying;
            // that retry is cheap because it reuses the cached scene arrays.
            if (found != null) _rigByActor[actorNumber] = found;
            return found;
        }

        static VRRig FindRigForActorUncached(int actorNumber)
        {
            if (actorNumber <= 0) return null;

            // Scoreboard binds actorNr → networked rig (much more reliable than nick matching)
            foreach (var sbLine in SharedScoreboardLines())
            {
                if (sbLine == null || sbLine.playerActorNumber != actorNumber) continue;
                var linked = sbLine.playerVRRig;
                if (linked != null && !linked.isOfflineVRRig)
                    return linked;
            }

            Player target = null;
            foreach (var p in PhotonNetwork.PlayerList)
            {
                if (p.ActorNumber == actorNumber) { target = p; break; }
            }

            if (target == null) return null;

            string targetName = (target.NickName ?? "").ToUpper().Trim();
            if (string.IsNullOrEmpty(targetName)) return null;

            VRRig inactiveFallback = null;
            var rigs = SharedRigs();
            foreach (var rig in rigs)
            {
                if (rig.isOfflineVRRig) continue;
                string rigName = (rig.playerNameVisible ?? "").ToUpper().Trim();
                if (rigName != targetName) continue;
                if (rig.gameObject.activeInHierarchy)
                    return rig;
                inactiveFallback ??= rig;
            }

            return inactiveFallback;
        }

        static bool _dumpDone;
        static void DumpDiagnostics(VRRig rig, Player player)
        {
            if (_dumpDone) return;
            _dumpDone = true;
            try
            {
                var path = ModPaths.File("YizziRigDump.txt");
                using (var sw = new StreamWriter(path, false))
                {
                    sw.WriteLine($"=== Target actor = {player?.ActorNumber}, rig = {(rig != null ? rig.name : "NULL")} ===\n");

                    // Enumerate ALL VRRigs in scene
                    var allRigs = FindObjectsOfType<VRRig>(true);
                    sw.WriteLine($"=== ALL VRRigs in scene: {allRigs.Length} ===");
                    foreach (var r in allRigs)
                    {
                        var pv = r.GetComponent<PhotonView>();
                        var pvParent = r.GetComponentInParent<PhotonView>();
                        var pvChild = r.GetComponentInChildren<PhotonView>(true);
                        sw.WriteLine($"  name={r.name} active={r.gameObject.activeInHierarchy} layer={r.gameObject.layer}");
                        sw.WriteLine($"    PhotonView(self)={FormatPV(pv)}");
                        sw.WriteLine($"    PhotonView(parent)={FormatPV(pvParent)}");
                        sw.WriteLine($"    PhotonView(child)={FormatPV(pvChild)}");
                        sw.WriteLine($"    position={r.transform.position}");
                        sw.WriteLine($"    renderers={r.GetComponentsInChildren<Renderer>(true).Length}");

                        // Dump key fields
                        var fields = typeof(VRRig).GetFields(
                            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        int count = 0;
                        foreach (var f in fields)
                        {
                            string n = f.Name.ToLower();
                            bool interesting = n.Contains("player") || n.Contains("owner") ||
                                n.Contains("actor") || n.Contains("creator") || n.Contains("net") ||
                                n.Contains("fps") || n.Contains("frame") || n.Contains("platform") ||
                                n.Contains("quest") || n.Contains("steam") || n.Contains("local") ||
                                n.Contains("offline") || n.Contains("color") || n.Contains("mute") ||
                                f.FieldType == typeof(Player) || f.FieldType == typeof(PhotonView);
                            if (interesting)
                            {
                                string val = "?";
                                try { val = (f.GetValue(r) ?? "null").ToString(); }
                                catch { val = "ERROR"; }
                                sw.WriteLine($"    [{f.FieldType.Name}] {f.Name} = {val}");
                                count++;
                            }
                        }
                        if (count == 0)
                        {
                            // Just dump ALL field names + types
                            sw.WriteLine("    --- ALL FIELDS ---");
                            foreach (var f in fields)
                            {
                                string val = "?";
                                try { val = (f.GetValue(r) ?? "null").ToString(); }
                                catch { val = "ERR"; }
                                sw.WriteLine($"    [{f.FieldType.Name}] {f.Name} = {val}");
                            }
                        }
                        sw.WriteLine();
                    }

                    // Enumerate ALL PhotonViews in scene
                    var allPVs = FindObjectsOfType<PhotonView>(true);
                    sw.WriteLine($"\n=== ALL PhotonViews: {allPVs.Length} ===");
                    foreach (var pv in allPVs)
                    {
                        int ownerActor = -1;
                        try { ownerActor = pv.OwnerActorNr; } catch { }
                        sw.WriteLine($"  {pv.gameObject.name} owner={ownerActor} viewID={pv.ViewID}");
                    }

                    sw.WriteLine($"\n=== Player CustomProperties (actor {player?.ActorNumber}) ===");
                    if (player?.CustomProperties != null)
                    {
                        foreach (var key in player.CustomProperties.Keys)
                        {
                            var val = player.CustomProperties[key];
                            sw.WriteLine($"  [{key}] ({val?.GetType().Name}) = {val}");
                        }
                    }

                    sw.WriteLine("\n=== ALL PlayerList CustomProperties (+ mod platform guess) ===");
                    if (PhotonNetwork.InRoom)
                    {
                        foreach (var pl in PhotonNetwork.PlayerList)
                        {
                            int sdkI = ReadVrrigSdkIndexOrSentinel(FindRigForActor(pl.ActorNumber));
                            string sdkS = sdkI == int.MinValue ? "?" : sdkI.ToString();
                            sw.WriteLine(
                                $"  --- actor {pl.ActorNumber} local={pl.IsLocal} nick={(pl.NickName ?? "")} userid={(pl.UserId ?? "")} rig_sdk={sdkS} modPlatform={DetectPlatform(pl.ActorNumber)} ---");
                            if (pl.CustomProperties == null || pl.CustomProperties.Count == 0)
                                sw.WriteLine("    (no props)");
                            else foreach (var key in pl.CustomProperties.Keys)
                                sw.WriteLine($"    [{key}] ({pl.CustomProperties[key]?.GetType().Name}) = {pl.CustomProperties[key]}");
                        }
                    }

                    sw.WriteLine("\n=== Camera Info ===");
                    var mainCam = Camera.main;
                    sw.WriteLine($"  Camera.main = {(mainCam != null ? mainCam.name : "null")}");
                    if (mainCam != null)
                        sw.WriteLine($"  cullingMask = {mainCam.cullingMask}");
                }
            }
            catch { }
        }

        static string FormatPV(PhotonView pv)
        {
            if (pv == null) return "null";
            try { return $"owner={pv.OwnerActorNr} viewID={pv.ViewID}"; }
            catch { return "ERROR"; }
        }

        // ========== SHARED HELPERS ==========

        struct PlayerInfo
        {
            public string DisplayName;
            public Color BodyColor;
            public Material SwatchMaterial;
            public Color SwatchTint;
            public int ActorNumber;
        }

        static int ComputePlayerHash()
        {
            if (!PhotonNetwork.InRoom) return 0;
            int hash = 17;
            foreach (var p in PhotonNetwork.PlayerList)
            {
                if (p.IsLocal) continue;
                hash = hash * 31 + p.ActorNumber;
            }
            var lines = SharedScoreboardLines();
            foreach (var line in lines)
            {
                if (line.playerActorNumber <= 0) continue;
                if (line.playerSwatch != null)
                {
                    var c = line.playerSwatch.color;
                    hash = hash * 31 + ((int)(c.r * 255) << 16 | (int)(c.g * 255) << 8 | (int)(c.b * 255));
                }
            }
            return hash;
        }

        static List<PlayerInfo> GetPlayers()
        {
            var result = new List<PlayerInfo>();
            if (!PhotonNetwork.InRoom) return result;

            var swatchMap = BuildSwatchMap();
            var colorMap = BuildRigColorMap();

            foreach (var p in PhotonNetwork.PlayerList)
            {
                if (p.IsLocal) continue;

                var name = string.IsNullOrEmpty(p.NickName) ? "P" + p.ActorNumber : p.NickName;
                if (name.Length > 9) name = name.Substring(0, 8) + ">";

                Material swatch = null;
                Color swatchTint = Color.white;
                if (swatchMap.TryGetValue(p.ActorNumber, out var entry))
                {
                    swatch = entry.mat;
                    swatchTint = entry.tint;
                }

                Color color = Color.gray;
                if (colorMap.TryGetValue(p.ActorNumber, out var c))
                    color = c;

                result.Add(new PlayerInfo
                {
                    DisplayName = name,
                    BodyColor = color,
                    SwatchMaterial = swatch,
                    SwatchTint = swatchTint,
                    ActorNumber = p.ActorNumber
                });
            }
            return result;
        }

        struct SwatchEntry
        {
            public Material mat;
            public Color tint;
        }

        static Dictionary<int, SwatchEntry> BuildSwatchMap()
        {
            var map = new Dictionary<int, SwatchEntry>();
            var lines = SharedScoreboardLines();

            foreach (var line in lines)
            {
                if (line.playerActorNumber <= 0) continue;
                if (map.ContainsKey(line.playerActorNumber)) continue;

                if (line.playerSwatch != null)
                {
                    var entry = new SwatchEntry
                    {
                        mat = line.playerSwatch.material != null
                            ? new Material(line.playerSwatch.material)
                            : null,
                        tint = line.playerSwatch.color
                    };
                    if (entry.mat != null)
                        map[line.playerActorNumber] = entry;
                }
            }
            return map;
        }

        static Dictionary<int, Color> BuildRigColorMap()
        {
            var map = new Dictionary<int, Color>();
            var rigs = SharedRigs();

            foreach (var rig in rigs)
            {
                var pv = rig.GetComponent<PhotonView>();
                if (pv == null) continue;
                int owner = pv.OwnerActorNr;
                if (owner <= 0 || map.ContainsKey(owner)) continue;

                var c = rig.playerColor;
                if (c.r > 0.02f || c.g > 0.02f || c.b > 0.02f)
                    map[owner] = c;
            }
            return map;
        }
    }
}
