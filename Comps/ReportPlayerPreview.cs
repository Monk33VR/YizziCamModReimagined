using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace YizziCamModV2.Comps
{
    /// <summary>
    /// Standalone "turntable" model of a remote player for the report detail view.
    ///
    /// The target rig is never modified: its visible renderers are mirrored onto a
    /// private hierarchy of bare transforms (no game components, no colliders, no
    /// network objects) that lives far outside every map on an isolated layer, and a
    /// dedicated camera renders only that layer into a RenderTexture. Skinned meshes
    /// reuse the original mesh + materials and are skinned against the mirrored bones,
    /// so cosmetics, body colour, tag material and face all match what other players
    /// see. Mirrored local poses are copied every tick, so the model moves live.
    /// </summary>
    internal sealed class ReportPlayerPreview
    {
        const int PreviewLayer = 31;
        const float RenderInterval = 1f / 20f;
        const float RescanInterval = 1f;
        const float MaterialSyncInterval = 0.25f;
        const int MaxProxies = 400;
        const float CameraFov = 30f;
        const float FrameMargin = 1.3f;
        const float TurnSpeedDegPerSec = 540f;

        // Far outside any Gorilla Tag map and beyond every game camera's far plane. Above the
        // map, not below it: the game's shaders tint anything under the zone's water plane.
        static readonly Vector3 StageOrigin = new Vector3(3000f, 3000f, 3000f);
        static readonly int WaterPlaneProp = Shader.PropertyToID("_GlobalMainWaterSurfacePlane");
        static readonly Vector4 WaterPlaneFarBelow = new Vector4(0f, 1f, 0f, 10000f);
        static readonly Color Background = new Color(0.06f, 0.06f, 0.08f, 1f);

        sealed class Pair
        {
            public Transform Src;
            public Transform Dst;
            public bool Detached; // source is not under the rig root → copy rig-relative matrix
        }

        sealed class Proxy
        {
            public Renderer Src;
            public Renderer Dst;
            public SkinnedMeshRenderer SrcSkin;
            public SkinnedMeshRenderer DstSkin;
        }

        public RenderTexture Texture { get; private set; }

        GameObject _stage;
        Transform _turntable;
        Transform _content;
        Camera _cam;

        VRRig _rig;
        Transform _rigRoot;
        readonly Dictionary<Transform, Transform> _mirrors = new Dictionary<Transform, Transform>();
        readonly List<Pair> _pairs = new List<Pair>();
        readonly Dictionary<Renderer, Proxy> _proxyBySrc = new Dictionary<Renderer, Proxy>();
        readonly List<Proxy> _proxies = new List<Proxy>();
        readonly List<Material> _matScratchA = new List<Material>();
        readonly List<Material> _matScratchB = new List<Material>();
        MaterialPropertyBlock _mpb;

        int _viewIndex;
        float _yaw;
        float _nextRender;
        float _nextRescan;
        float _nextMaterialSync;
        bool _framed;
        Vector3 _centerTarget, _center;
        float _distTarget = 1.6f, _dist = 1.6f;
        bool _disposed;

        public ReportPlayerPreview(int width, int height)
        {
            Texture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 1,
                name = "YizziReportModelRT"
            };
            Texture.Create();
            _mpb = new MaterialPropertyBlock();
            EnsureStage();
        }

        public VRRig Target => _rig;

        public void SetTarget(VRRig rig)
        {
            if (_disposed) return;
            if (rig == _rig && (rig == null || _rigRoot != null)) return;
            ClearModel();
            _rig = rig;
            _rigRoot = rig != null ? rig.transform : null;
            _framed = false;
            _nextRescan = 0f;
            _nextMaterialSync = 0f;
        }

        public void SetView(int viewIndex)
        {
            _viewIndex = ((viewIndex % 4) + 4) % 4;
        }

        /// <summary>Call once per frame while the detail view is visible.</summary>
        public void Tick()
        {
            if (_disposed) return;
            if (!EnsureStage()) return;

            if (_rig == null || _rigRoot == null)
            {
                if (_proxies.Count > 0 || _pairs.Count > 0) ClearModel();
            }
            else
            {
                float now = Time.unscaledTime;
                if (now >= _nextRescan)
                {
                    _nextRescan = now + RescanInterval;
                    Rescan();
                }

                SyncPoses();

                bool syncMats = now >= _nextMaterialSync;
                if (syncMats) _nextMaterialSync = now + MaterialSyncInterval;
                SyncRenderers(syncMats);

                UpdateFraming();
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _yaw = Mathf.MoveTowardsAngle(_yaw, _viewIndex * 90f, TurnSpeedDegPerSec * dt);
            _turntable.localRotation = Quaternion.Euler(0f, _yaw, 0f);

            float k = _framed ? 1f - Mathf.Exp(-dt * 6f) : 1f;
            _center = Vector3.Lerp(_center, _centerTarget, k);
            _dist = Mathf.Lerp(_dist, _distTarget, k);
            _content.localPosition = -_center;
            _cam.transform.localPosition = new Vector3(0f, 0f, _dist);
            _cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _cam.farClipPlane = Mathf.Max(10f, _dist * 4f);

            if (Time.unscaledTime < _nextRender) return;
            _nextRender = Time.unscaledTime + RenderInterval;

            _cam.enabled = false;
            Vector4 waterPlane = Shader.GetGlobalVector(WaterPlaneProp);
            Shader.SetGlobalVector(WaterPlaneProp, WaterPlaneFarBelow);
            try { _cam.Render(); }
            catch (System.Exception ex)
            {
                BepInEx.Logging.Logger.CreateLogSource("YizziCam")
                    .LogWarning("Report preview render failed: " + ex.Message);
                _nextRender = Time.unscaledTime + 2f;
            }
            finally { Shader.SetGlobalVector(WaterPlaneProp, waterPlane); }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ClearModel();
            if (_stage != null) Object.Destroy(_stage);
            _stage = null;
            _turntable = null;
            _content = null;
            _cam = null;
            if (Texture != null)
            {
                Texture.Release();
                Object.Destroy(Texture);
            }
            Texture = null;
            _rig = null;
            _rigRoot = null;
        }

        // ── Stage / camera ───────────────────────────────────────────────────────

        bool EnsureStage()
        {
            if (_stage != null && _turntable != null && _content != null && _cam != null)
                return true;
            if (Texture == null) return false;

            if (_stage != null) Object.Destroy(_stage);
            _mirrors.Clear();
            _pairs.Clear();
            _proxyBySrc.Clear();
            _proxies.Clear();

            _stage = new GameObject("YizziReportModelStage");
            Object.DontDestroyOnLoad(_stage);
            _stage.layer = PreviewLayer;
            _stage.transform.position = StageOrigin;
            _stage.transform.rotation = Quaternion.identity;

            var tt = new GameObject("Turntable");
            tt.layer = PreviewLayer;
            tt.transform.SetParent(_stage.transform, false);
            _turntable = tt.transform;

            var content = new GameObject("Model");
            content.layer = PreviewLayer;
            content.transform.SetParent(_turntable, false);
            _content = content.transform;

            var camGo = new GameObject("YizziReportModelCam");
            camGo.layer = PreviewLayer;
            camGo.transform.SetParent(_stage.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.targetTexture = Texture;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Background;
            _cam.cullingMask = 1 << PreviewLayer;
            _cam.depth = -80;
            _cam.nearClipPlane = 0.03f;
            _cam.farClipPlane = 10f;
            _cam.fieldOfView = CameraFov;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.useOcclusionCulling = false;
            AddPipelineCameraData(_cam);

            _cam.transform.localPosition = new Vector3(0f, 0f, _dist);
            _cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _nextRescan = 0f;
            _framed = false;
            return true;
        }

        static void AddPipelineCameraData(Camera cam)
        {
            try
            {
                Camera src = null;
                if (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null)
                    src = GorillaTagger.Instance.mainCamera.GetComponent<Camera>();
                if (src == null) src = Camera.main;
                if (src == null) return;
                var urpData = src.GetComponent("UniversalAdditionalCameraData");
                if (urpData != null && cam.GetComponent(urpData.GetType()) == null)
                    cam.gameObject.AddComponent(urpData.GetType());
            }
            catch { /* the pipeline adds its own data component if this fails */ }
        }

        // ── Model mirroring ──────────────────────────────────────────────────────

        void ClearModel()
        {
            _proxyBySrc.Clear();
            _proxies.Clear();
            _pairs.Clear();
            _mirrors.Clear();
            if (_content != null)
            {
                for (int i = _content.childCount - 1; i >= 0; i--)
                {
                    var child = _content.GetChild(i).gameObject;
                    child.SetActive(false); // Destroy is deferred; keep it out of this frame's render
                    Object.Destroy(child);
                }
            }
        }

        void Rescan()
        {
            // A destroyed source anywhere means the cosmetic layout changed under us;
            // rebuilding from scratch is simplest and still cheap at 1 Hz worst case.
            bool stale = false;
            for (int i = 0; i < _pairs.Count && !stale; i++)
                if (_pairs[i].Src == null) stale = true;
            for (int i = 0; i < _proxies.Count && !stale; i++)
                if (_proxies[i].Src == null) stale = true;
            if (stale)
            {
                ClearModel();
                _framed = false;
            }

            Renderer[] rends;
            try { rends = _rigRoot.GetComponentsInChildren<Renderer>(false); }
            catch { return; }

            int mainMask = MainCameraMask();
            foreach (var r in rends)
            {
                if (_proxies.Count >= MaxProxies) break;
                if (r == null || _proxyBySrc.ContainsKey(r)) continue;
                if (!IsEligible(r)) continue;
                if (!IsVisible(r, mainMask)) continue;
                try { CreateProxy(r); }
                catch { /* skip odd renderers rather than breaking the whole preview */ }
            }

            if (TurntableAtRest()) ComputeFramingTarget();
        }

        static bool IsEligible(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr)
            {
                if (smr.sharedMesh == null) return false;
            }
            else if (r is MeshRenderer)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return false;
            }
            else
            {
                return false; // particles, lines, trails, sprites
            }

            var go = r.gameObject;
            if (go.name.StartsWith("Yizzi", System.StringComparison.Ordinal)) return false;
            // Name tags / text meshes are not part of the gorilla.
            if (go.GetComponent<TMPro.TMP_Text>() != null) return false;
            if (go.GetComponent<TMPro.TMP_SubMesh>() != null) return false;
            if (go.GetComponent<TextMesh>() != null) return false;
            return true;
        }

        static int MainCameraMask()
        {
            try
            {
                Camera main = null;
                if (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null)
                    main = GorillaTagger.Instance.mainCamera.GetComponent<Camera>();
                if (main == null) main = Camera.main;
                if (main != null && main.cullingMask != 0) return main.cullingMask;
            }
            catch { }
            return ~0;
        }

        static bool IsVisible(Renderer r, int mainMask)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return false;
            if (r.forceRenderingOff) return false;
            if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) return false;
            return ((mainMask >> r.gameObject.layer) & 1) != 0;
        }

        Transform Mirror(Transform src)
        {
            if (src == null) return _content;
            if (src == _rigRoot) return _content;
            if (_mirrors.TryGetValue(src, out var existing) && existing != null)
                return existing;

            bool underRig = src.IsChildOf(_rigRoot);
            Transform parent = underRig && src.parent != null ? Mirror(src.parent) : _content;

            var go = new GameObject(src.name);
            go.layer = PreviewLayer;
            go.transform.SetParent(parent, false);
            var pair = new Pair { Src = src, Dst = go.transform, Detached = !underRig };
            CopyPose(pair);
            _mirrors[src] = go.transform;
            _pairs.Add(pair);
            return go.transform;
        }

        void CopyPose(Pair p)
        {
            if (!p.Detached)
            {
                p.Dst.localPosition = p.Src.localPosition;
                p.Dst.localRotation = p.Src.localRotation;
                p.Dst.localScale = p.Src.localScale;
                return;
            }

            Matrix4x4 rel = _rigRoot.worldToLocalMatrix * p.Src.localToWorldMatrix;
            if (!rel.ValidTRS()) return;
            p.Dst.localPosition = rel.GetColumn(3);
            p.Dst.localRotation = rel.rotation;
            p.Dst.localScale = rel.lossyScale;
        }

        void CreateProxy(Renderer src)
        {
            // The model root stands in for the rig root and carries no renderer of its own.
            if (src.transform == _rigRoot) return;
            Transform dst = Mirror(src.transform);
            Renderer dstRenderer;
            SkinnedMeshRenderer srcSkin = src as SkinnedMeshRenderer;
            SkinnedMeshRenderer dstSkin = null;

            if (srcSkin != null)
            {
                var srcBones = srcSkin.bones;
                var bones = new Transform[srcBones.Length];
                for (int i = 0; i < srcBones.Length; i++)
                    bones[i] = Mirror(srcBones[i]);

                dstSkin = dst.gameObject.AddComponent<SkinnedMeshRenderer>();
                dstSkin.sharedMesh = srcSkin.sharedMesh;
                dstSkin.bones = bones;
                dstSkin.rootBone = srcSkin.rootBone != null ? Mirror(srcSkin.rootBone) : null;
                dstSkin.localBounds = srcSkin.localBounds;
                dstSkin.quality = srcSkin.quality;
                // Only a manually rendered camera ever sees this renderer, so Unity's
                // "was visible last frame" skinning skip would leave it stale/bind-posed.
                dstSkin.updateWhenOffscreen = true;
                dstSkin.skinnedMotionVectors = false;
                dstRenderer = dstSkin;
            }
            else
            {
                var srcFilter = src.GetComponent<MeshFilter>();
                var mf = dst.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = srcFilter.sharedMesh;
                dstRenderer = dst.gameObject.AddComponent<MeshRenderer>();
            }

            dstRenderer.sharedMaterials = src.sharedMaterials;
            dstRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dstRenderer.receiveShadows = false;
            dstRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            dstRenderer.allowOcclusionWhenDynamic = false;
            dstRenderer.renderingLayerMask = src.renderingLayerMask;
            dstRenderer.sortingLayerID = src.sortingLayerID;
            dstRenderer.sortingOrder = src.sortingOrder;
            dstRenderer.lightProbeUsage = src.lightProbeUsage == LightProbeUsage.UseProxyVolume
                ? LightProbeUsage.BlendProbes
                : src.lightProbeUsage;
            dstRenderer.reflectionProbeUsage = src.reflectionProbeUsage;
            // Sample light/reflection probes where the real player stands so the model
            // is lit like they are, even though it renders far outside the map.
            dstRenderer.probeAnchor = src.probeAnchor != null ? src.probeAnchor : src.transform;

            var proxy = new Proxy { Src = src, Dst = dstRenderer, SrcSkin = srcSkin, DstSkin = dstSkin };
            _proxyBySrc[src] = proxy;
            _proxies.Add(proxy);
            SyncMaterials(proxy);
        }

        void SyncPoses()
        {
            for (int i = 0; i < _pairs.Count; i++)
            {
                var p = _pairs[i];
                if (p.Src == null || p.Dst == null) continue;
                CopyPose(p);
            }
        }

        void SyncRenderers(bool syncMaterials)
        {
            int mainMask = MainCameraMask();
            for (int i = 0; i < _proxies.Count; i++)
            {
                var p = _proxies[i];
                if (p.Dst == null) continue;
                bool vis = p.Src != null && IsVisible(p.Src, mainMask);
                if (p.Dst.enabled != vis) p.Dst.enabled = vis;
                if (!vis || !syncMaterials) continue;
                SyncMaterials(p);
            }
        }

        void SyncMaterials(Proxy p)
        {
            try
            {
                p.Src.GetSharedMaterials(_matScratchA);
                p.Dst.GetSharedMaterials(_matScratchB);
                bool same = _matScratchA.Count == _matScratchB.Count;
                for (int i = 0; same && i < _matScratchA.Count; i++)
                    if (_matScratchA[i] != _matScratchB[i]) same = false;
                if (!same) p.Dst.sharedMaterials = _matScratchA.ToArray();

                if (p.Src.HasPropertyBlock())
                {
                    p.Src.GetPropertyBlock(_mpb);
                    p.Dst.SetPropertyBlock(_mpb);
                }
                else if (p.Dst.HasPropertyBlock())
                {
                    p.Dst.SetPropertyBlock(null);
                }

                if (p.SrcSkin != null && p.DstSkin != null)
                {
                    if (p.DstSkin.sharedMesh != p.SrcSkin.sharedMesh)
                    {
                        p.DstSkin.sharedMesh = p.SrcSkin.sharedMesh;
                        p.DstSkin.localBounds = p.SrcSkin.localBounds;
                    }
                    var mesh = p.SrcSkin.sharedMesh;
                    int shapes = mesh != null ? mesh.blendShapeCount : 0;
                    for (int s = 0; s < shapes; s++)
                        p.DstSkin.SetBlendShapeWeight(s, p.SrcSkin.GetBlendShapeWeight(s));
                }
                else if (!(p.Src is SkinnedMeshRenderer))
                {
                    var sf = p.Src.GetComponent<MeshFilter>();
                    var df = p.Dst.GetComponent<MeshFilter>();
                    if (sf != null && df != null && df.sharedMesh != sf.sharedMesh)
                        df.sharedMesh = sf.sharedMesh;
                }
            }
            catch { /* source mid-teardown; the next rescan rebuilds */ }
        }

        // ── Framing ──────────────────────────────────────────────────────────────

        void ComputeFramingTarget()
        {
            Renderer body = null;
            try
            {
                var active = _rig != null && _rig.bodyRenderer != null ? _rig.bodyRenderer.ActiveBody : null;
                if (active != null && _proxyBySrc.TryGetValue(active, out var bp) && bp.Dst != null && bp.Dst.enabled)
                    body = bp.Dst;
            }
            catch { }

            bool have = false;
            Bounds b = default;
            if (body != null)
            {
                b = body.bounds;
                have = b.size.sqrMagnitude > 1e-6f;
            }
            if (!have)
            {
                foreach (var p in _proxies)
                {
                    if (p.Dst == null || !p.Dst.enabled) continue;
                    var pb = p.Dst.bounds;
                    if (pb.size.sqrMagnitude < 1e-8f) continue;
                    if (!have) { b = pb; have = true; }
                    else b.Encapsulate(pb);
                }
            }
            if (!have) return;

            // Bounds are in world space on the (possibly rotated) turntable; the AABB
            // centre of a rotated box is the rotated box centre, so this is exact.
            Vector3 c = _content.InverseTransformPoint(b.center);
            float height = Mathf.Max(b.size.y, 0.05f);
            float width = Mathf.Max(Mathf.Max(b.size.x, b.size.z), 0.05f);

            float aspect = Texture != null && Texture.height > 0 ? (float)Texture.width / Texture.height : 1f;
            float tanV = Mathf.Tan(CameraFov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * aspect;
            float dist = Mathf.Max(height * 0.5f * FrameMargin / tanV,
                                   width * 0.5f * FrameMargin / Mathf.Max(tanH, 0.01f));
            dist += width * 0.5f;

            _centerTarget = c;
            _distTarget = Mathf.Clamp(dist, 0.35f, 8f);
            if (!_framed)
            {
                _center = _centerTarget;
                _dist = _distTarget;
                _framed = true;
            }
        }

        // Re-aim only when the turntable is at rest so mid-turn AABBs don't jitter.
        bool TurntableAtRest() => Mathf.Abs(Mathf.DeltaAngle(_yaw, _viewIndex * 90f)) <= 0.5f;

        void UpdateFraming()
        {
            if (!_framed && TurntableAtRest()) ComputeFramingTarget();
        }
    }
}
