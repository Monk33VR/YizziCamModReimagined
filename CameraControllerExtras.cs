using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using GorillaNetworking;
using YizziCamModV2.Comps;
using Player = GorillaLocomotion.GTPlayer;

namespace YizziCamModV2
{
    public partial class CameraController
    {
        // ── Smoothing ─────────────────────────────────────────────────────────────
        // `smoothing` is a level 0..10 in steps of 0.5: 0 = off, each level adds 25 ms of
        // rotation lag. Older configs stored a per-frame lerp factor (0.005..0.10);
        // NormalizeSmoothing converts those to the level with the same feel.
        public const int SmoothingMaxLevel = 10;
        public const float SmoothingStep = 0.5f;
        const float SmoothingSecondsPerLevel = 0.025f;

        static float RoundSmoothing(float v) => Mathf.Round(v / SmoothingStep) * SmoothingStep;

        public static float NormalizeSmoothing(float v)
        {
            if (float.IsNaN(v) || v <= 0f) return 0f;
            if (v < 0.3f)
            {
                float tau = -1f / (90f * Mathf.Log(1f - Mathf.Clamp(v, 0.0001f, 0.99f)));
                return Mathf.Clamp(RoundSmoothing(tau / SmoothingSecondsPerLevel), SmoothingStep, SmoothingMaxLevel);
            }
            return Mathf.Clamp(RoundSmoothing(v), 0f, SmoothingMaxLevel);
        }

        public string SmoothingLabel() => smoothing <= 0f
            ? "OFF"
            : smoothing.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        public void StepSmoothing(int dir)
        {
            smoothing = Mathf.Clamp(RoundSmoothing(smoothing) + dir * SmoothingStep, 0f, SmoothingMaxLevel);
            if (SmoothText != null) SmoothText.text = SmoothingLabel();
        }

        bool RotationIsRaw => fpvRawRotation || smoothing <= 0f;

        /// <summary>
        /// Advances the shared smoothed head rotation once per frame and returns it.
        /// Every head-pinned camera (FPV, cam-dis, settings preview) reads this, so they
        /// all follow the head identically.
        /// </summary>
        Quaternion StepSmoothedRot(Quaternion target)
        {
            if (RotationIsRaw)
            {
                _fpvSmoothedRot   = target;
                _fpvSmoothedInit  = true;
                _fpvSmoothedFrame = Time.frameCount;
                return target;
            }
            if (Time.frameCount != _fpvSmoothedFrame)
            {
                // A stale accumulator (not stepped for a few frames) would swing in from an
                // old orientation, so snap instead.
                bool stale = !_fpvSmoothedInit || Time.frameCount - _fpvSmoothedFrame > 2;
                _fpvSmoothedFrame = Time.frameCount;
                if (stale)
                {
                    _fpvSmoothedRot  = target;
                    _fpvSmoothedInit = true;
                }
                else
                {
                    float tau = smoothing * SmoothingSecondsPerLevel;
                    float t   = 1f - Mathf.Exp(-Time.deltaTime / tau);
                    _fpvSmoothedRot = Quaternion.Slerp(_fpvSmoothedRot, target, t);
                }
            }
            return _fpvSmoothedRot;
        }

        Quaternion ApplyRollLock(Quaternion rot)
        {
            if (!fpvRollLock) return rot;
            var fwd = rot * Vector3.forward;
            return fwd.sqrMagnitude > 0.001f ? Quaternion.LookRotation(fwd, PlayerUp) : rot;
        }

        // ── Rig clipping ──────────────────────────────────────────────────────────
        /// <summary>Rig clipping only engages while the player moves at least this fast (m/s). 0 = any speed.</summary>
        public float clipMinSpeed = 0f;
        public const float ClipMinSpeedMax = 10f;
        public const float ClipMinSpeedStep = 0.5f;

        // Trail: fine 0.1 steps up to 2, then 0.5 steps up to 10.
        public const float ClipTrailMin = 0.1f, ClipTrailMax = 10f, ClipTrailFineLimit = 2f;

        public void StepClipTrail(int dir)
        {
            float v = clipTrailAmount;
            bool coarse = dir > 0 ? v >= ClipTrailFineLimit - 0.001f : v > ClipTrailFineLimit + 0.001f;
            v += dir * (coarse ? 0.5f : 0.1f);
            clipTrailAmount = Mathf.Clamp(Mathf.Round(v * 10f) / 10f, ClipTrailMin, ClipTrailMax);
            SyncCameraPageTexts();
        }
        Text _clipSpeedText;

        public void SetClipMinSpeed(float v)
        {
            clipMinSpeed = Mathf.Clamp(Mathf.Round(v / ClipMinSpeedStep) * ClipMinSpeedStep, 0f, ClipMinSpeedMax);
            PlayerPrefs.SetFloat("YizziClipMinSpeed", clipMinSpeed);
            SyncCameraPageTexts();
        }

        // Clipping only runs while a hand touches a surface, and by then the body has
        // already been stopped, so the speed check uses the peak speed from just before
        // contact (latched for the whole touch) as well as the current speed.
        float _clipPeakSpeed, _clipPeakTime;
        bool  _clipPrevContact, _clipSpeedLatched;
        const float ClipPeakHoldSeconds = 0.3f;

        static bool HandsTouching(Player p) => p != null && (p.LeftHand.wasColliding || p.RightHand.wasColliding);

        void UpdateClipSpeedTracking()
        {
            var p = Player.Instance;
            if (p == null) return;
            // In body sizes per second, so shrunk players reach the same threshold.
            float speed = p.AveragedVelocity.magnitude / PlayerScale;
            float now   = Time.time;
            if (speed >= _clipPeakSpeed || now - _clipPeakTime > ClipPeakHoldSeconds)
            {
                _clipPeakSpeed = speed;
                _clipPeakTime  = now;
            }
            bool contact = HandsTouching(p);
            if (!contact)                 _clipSpeedLatched = false;
            else if (!_clipPrevContact)   _clipSpeedLatched = _clipPeakSpeed >= clipMinSpeed;
            else if (speed >= clipMinSpeed) _clipSpeedLatched = true;
            _clipPrevContact = contact;
        }

        bool ClipSpeedAllows => clipMinSpeed <= 0f || _clipSpeedLatched;

        Vector3 ClippedLensPos(Vector3 pos)
        {
            if (!fpvClipping) { _clipPulling = false; return pos; }
            if (!_clipInitialized) { _clipCurrentPos = pos; _clipVelocity = Vector3.zero; _clipInitialized = true; }

            if (Time.frameCount != _clipFrame)
            {
                _clipFrame = Time.frameCount;
                if (HandsTouching(Player.Instance) && ClipSpeedAllows)
                {
                    float smoothTime = 0.05f * (Time.deltaTime * 26.75f) * clipTrailAmount;
                    _clipCurrentPos = Vector3.SmoothDamp(_clipCurrentPos, pos, ref _clipVelocity, smoothTime);
                }
                else
                {
                    _clipCurrentPos = pos;
                    _clipVelocity = Vector3.zero;
                }
                float lag = (_clipCurrentPos - pos).magnitude / PlayerScale;
                _clipPulling = lag > (_clipPulling ? ClipShowHeadOff : ClipShowHeadOn);
            }
            return _clipCurrentPos;
        }

        // While clipping holds the lens away from the eyes the head is shown again, even with
        // Hide Head on (two thresholds so it doesn't flicker at the edge; metres at normal size).
        bool _clipPulling;
        const float ClipShowHeadOn = 0.04f, ClipShowHeadOff = 0.02f;

        bool HideHeadNow => fpvHideHead && !_clipPulling;

        // ── Camera POV mode ───────────────────────────────────────────────────────
        /// <summary>
        /// True when the user explicitly chose the camera model's own view (Flip button,
        /// or turning Camera Disconnect off). Suppresses cam-dis head tracking.
        /// </summary>
        public bool camPov;

        /// <summary>Cam-dis is driving the lens from the head (not TPV, Follow Player or camera POV).</summary>
        bool CamDisHeadTracking => camDisconnect && !tpv && !fp && !camPov;

        public void ReattachCameras()
        {
            if (TabletCameraGO != null && TabletCameraGO.transform.parent != CameraTablet.transform)
                TabletCameraGO.transform.SetParent(CameraTablet.transform, false);
            if (ThirdPersonCameraGO != null && ThirdPersonCameraGO.transform.parent != CameraTablet.transform)
                ThirdPersonCameraGO.transform.SetParent(CameraTablet.transform, false);
            _fpvLsDetached = false;
        }

        bool AnyTabletPageActive()
        {
            GameObject[] pages = { MainPage, MiscPage, ExtraPage, WardrobePage, WeatherTimePage, CameraClipPage,
                                   GeneralPage, ThemesPage, ReportPage, MusicPage, PinSelectorPage, ProfilePage, NameTagsPage,
                                   CameraModelPage, UpdatePage };
            foreach (var p in pages)
                if (p != null && p.activeSelf) return true;
            return false;
        }

        /// <summary>
        /// Switches the feed to the camera model's own lens: leaves FPV/TPV/Follow Player,
        /// re-attaches the lenses to the tablet and puts the tablet in front of the player.
        /// </summary>
        public void EnterCameraPov()
        {
            CMVirtualCamera.enabled = false;
            lockSummonActive  = false;
            fp                = false;
            tpv               = false;
            fpv               = false;
            _fpvFreeTablet    = false;
            _tabletExiled     = false;
            _camDisTpvEntered = false;
            flipped           = false;
            camPov            = true;

            ReattachCameras();

            if (FakeCameraGO != null) FakeCameraGO.SetActive(true);
            foreach (var mr in meshRenderers) mr.enabled = true;
            ShowButtonRenderers();
            if (!AnyTabletPageActive()) MainPage.SetActive(true);

            if (CameraTablet.transform.parent == null)
                SummonForCameraPov();
            else
                ResetTabletCamera();
            ResetClipState();
        }

        // ── Follow Player ─────────────────────────────────────────────────────────
        Vector3 _fpFollowVel;
        public const float FpMinDistMin = 0.5f, FpMinDistMax = 10f;

        /// <summary>Follow speed level 1..10 (stored in fpspeed as 0.01..0.10 for old configs).</summary>
        public int FpSpeedLevel => Mathf.Clamp(Mathf.RoundToInt(fpspeed * 100f), 1, 10);

        void UpdateFollowPlayer()
        {
            if (_fpvLsDetached) ReattachCameras();
            TabletCameraGO.transform.localPosition      = tabletCamOrigLocalPos;
            ThirdPersonCameraGO.transform.localPosition = tpCamOrigLocalPos;
            if (!flipped)
            {
                flipped = true;
                TabletCameraGO.transform.localRotation      = tabletCamDefaultLocalRot * Quaternion.Euler(0f, 180f, 0f);
                ThirdPersonCameraGO.transform.localRotation = tpCamDefaultLocalRot * Quaternion.Euler(0f, 180f, 0f);
            }

            // Held in a hand: the hand moves the camera; only keep facing the player.
            bool free = CameraTablet.transform.parent == null;
            Vector3 target = CameraFollower.transform.position;
            Vector3 pos    = CameraTablet.transform.position;
            float dt = Time.deltaTime;

            if (free)
            {
                Vector3 away = pos - target;
                dist = away.magnitude;
                float followDist = minDist * PlayerScale;
                if (dist > followDist && dist > 0.0001f)
                {
                    // Glide toward the point followDist away from the player; higher speed = shorter glide.
                    float t01 = (FpSpeedLevel - 1) / 9f;
                    float smoothTime = Mathf.Lerp(1.2f, 0.15f, t01);
                    Vector3 goal = target + away / dist * followDist;
                    CameraTablet.transform.position = Vector3.SmoothDamp(pos, goal, ref _fpFollowVel, smoothTime, Mathf.Infinity, dt);
                }
                else
                {
                    _fpFollowVel = Vector3.Lerp(_fpFollowVel, Vector3.zero, 1f - Mathf.Exp(-dt * 8f));
                    CameraTablet.transform.position += _fpFollowVel * dt;
                }
            }

            Vector3 look = CameraTablet.transform.position - target;
            if (look.sqrMagnitude > 0.0001f)
            {
                var want = Quaternion.LookRotation(look);
                CameraTablet.transform.rotation = free
                    ? Quaternion.Slerp(CameraTablet.transform.rotation, want, 1f - Mathf.Exp(-dt * 10f))
                    : want;
            }
        }

        public void SyncMiscPageTexts()
        {
            if (MinDistText != null) MinDistText.text = minDist.ToString("F1") + "M";
            if (SpeedText   != null) SpeedText.text   = FpSpeedLevel.ToString();
            if (TPText      != null) TPText.text      = TPVMode.ToString();
            if (TPRotText   != null) TPRotText.text   = followheadrot ? "ON" : "OFF";
        }

        // ── Camera-feed-only hiding ───────────────────────────────────────────────
        // Head / face cosmetics / the camera model are hidden only while one of OUR
        // cameras renders (recording, tablet screen, settings preview) and restored right
        // after, so the VR view and mirrors always see the real thing.
        public bool hideCameraModelFromFeed;
        public Text GenHideCamText;

        /// <summary>Hide only the Face-slot cosmetic (glasses, masks…) from first-person feeds.</summary>
        public bool fpvHideFaceOnlyCosmetics;
        public Text CamHideFaceOnlyText;

        public void ToggleHideFaceOnlyCosmetics()
        {
            fpvHideFaceOnlyCosmetics = !fpvHideFaceOnlyCosmetics;
            PlayerPrefs.SetInt("YizziHideFaceOnlyCosm", fpvHideFaceOnlyCosmetics ? 1 : 0);
            PlayerPrefs.Save();
            SyncCameraPageTexts();
        }

        readonly List<Renderer> _feedHiddenRenderers = new List<Renderer>();
        readonly List<Canvas>   _feedHiddenCanvases  = new List<Canvas>();
        readonly List<Renderer> _feedShownRenderers  = new List<Renderer>();
        readonly List<KeyValuePair<Transform, Vector3>> _feedZeroedBones = new List<KeyValuePair<Transform, Vector3>>();
        readonly List<Renderer> _feedForcedOff = new List<Renderer>();
        readonly List<Renderer> _feedForcedOn  = new List<Renderer>();
        bool _feedHideActive;

        // Headless bodies we enabled (kept invisible except for first-person feed cameras),
        // with their original updateWhenOffscreen so they're skinned even while hidden.
        readonly Dictionary<SkinnedMeshRenderer, bool> _feedPreparedNoHeadOffscreen = new Dictionary<SkinnedMeshRenderer, bool>();
        readonly Dictionary<SkinnedMeshRenderer, List<GameObject>> _feedPreparedNoHeadBones = new Dictionary<SkinnedMeshRenderer, List<GameObject>>();
        readonly Dictionary<SkinnedMeshRenderer, Material[]> _feedPreparedNoHeadMaterials = new Dictionary<SkinnedMeshRenderer, Material[]>();
        readonly HashSet<SkinnedMeshRenderer> _feedPreparedNoHead = new HashSet<SkinnedMeshRenderer>();
        readonly List<SkinnedMeshRenderer> _feedNoHeadBuf = new List<SkinnedMeshRenderer>();

        void UpdateFeedHeadlessBodies()
        {
            var offline = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            var online  = GetOnlineLocalVRRig();
            PrepareHeadless(offline);
            if (online != null && !ReferenceEquals(online, offline)) PrepareHeadless(online);
        }

        void PrepareHeadless(VRRig rig)
        {
            if (rig == null || rig.bodyRenderer == null) return;
            EnsureBodyRendererReflection();
            var bodyDefault = _brBodyDefault?.GetValue(rig.bodyRenderer) as SkinnedMeshRenderer;
            var bodyNoHead  = _brBodyNoHead?.GetValue(rig.bodyRenderer)  as SkinnedMeshRenderer;
            if (bodyDefault == null || bodyNoHead == null) return;

            bool prepared = _feedPreparedNoHead.Contains(bodyNoHead);
            var gameBody  = rig.bodyRenderer.bodyType;

            // The game itself shows the headless body (a headless outfit): it owns it.
            if (gameBody == GorillaBodyType.NoHead)
            {
                if (prepared) ReleaseHeadless(bodyNoHead, disable: false);
                return;
            }
            // Otherwise the game never has the headless body on, so if it is on and isn't ours
            // it was left behind by an outfit change — both bodies would draw over each other.
            bool stale = !prepared && bodyNoHead.enabled;

            if (fpvHideHead && gameBody == GorillaBodyType.Default && bodyDefault.enabled)
            {
                if (prepared)
                {
                    SyncHeadlessMaterials(bodyDefault, bodyNoHead);
                    return;
                }
                _feedPreparedNoHeadMaterials[bodyNoHead] = stale ? null : bodyNoHead.sharedMaterials;
                SyncHeadlessMaterials(bodyDefault, bodyNoHead);
                _feedPreparedNoHeadOffscreen[bodyNoHead] = bodyNoHead.updateWhenOffscreen;
                _feedPreparedNoHead.Add(bodyNoHead);
                bodyNoHead.forceRenderingOff   = true;
                bodyNoHead.updateWhenOffscreen = true;
                bodyNoHead.enabled             = true;
                // Mirrors GorillaBodyRenderer.SetBodyEnabled, which also activates the bones.
                var activated = new List<GameObject>();
                foreach (var bone in bodyNoHead.bones)
                    if (bone != null && !bone.gameObject.activeSelf)
                    {
                        bone.gameObject.SetActive(true);
                        activated.Add(bone.gameObject);
                    }
                _feedPreparedNoHeadBones[bodyNoHead] = activated;
            }
            else if (prepared)
                ReleaseHeadless(bodyNoHead, disable: true);
            else if (stale)
            {
                bodyNoHead.forceRenderingOff = false;
                bodyNoHead.enabled = false;
            }
        }

        // Costume skins (fur etc.) are applied to the default body only, and the game leaves the
        // headless body on the plain skin unless the costume allows headless — so mirror them.
        readonly List<Material> _headlessMatBufA = new List<Material>();
        readonly List<Material> _headlessMatBufB = new List<Material>();

        void SyncHeadlessMaterials(SkinnedMeshRenderer bodyDefault, SkinnedMeshRenderer bodyNoHead)
        {
            bodyDefault.GetSharedMaterials(_headlessMatBufA);
            bodyNoHead.GetSharedMaterials(_headlessMatBufB);
            bool same = _headlessMatBufA.Count == _headlessMatBufB.Count;
            for (int i = 0; same && i < _headlessMatBufA.Count; i++)
                same = _headlessMatBufA[i] == _headlessMatBufB[i];
            if (!same) bodyNoHead.sharedMaterials = _headlessMatBufA.ToArray();
        }

        void ReleaseHeadless(SkinnedMeshRenderer bodyNoHead, bool disable)
        {
            if (bodyNoHead == null) return;
            bodyNoHead.forceRenderingOff = false;
            if (_feedPreparedNoHeadOffscreen.TryGetValue(bodyNoHead, out bool offscreen))
                bodyNoHead.updateWhenOffscreen = offscreen;
            if (_feedPreparedNoHeadBones.TryGetValue(bodyNoHead, out var bones))
            {
                if (disable)
                    foreach (var go in bones)
                        if (go != null) go.SetActive(false);
                _feedPreparedNoHeadBones.Remove(bodyNoHead);
            }
            // If the game switched to the headless body itself it has already set its materials.
            if (_feedPreparedNoHeadMaterials.TryGetValue(bodyNoHead, out var mats))
            {
                if (disable && mats != null) bodyNoHead.sharedMaterials = mats;
                _feedPreparedNoHeadMaterials.Remove(bodyNoHead);
            }
            if (disable) bodyNoHead.enabled = false;
            _feedPreparedNoHead.Remove(bodyNoHead);
            _feedPreparedNoHeadOffscreen.Remove(bodyNoHead);
        }

        void ReleaseAllHeadless()
        {
            _feedNoHeadBuf.Clear();
            _feedNoHeadBuf.AddRange(_feedPreparedNoHead);
            foreach (var b in _feedNoHeadBuf) ReleaseHeadless(b, disable: true);
        }

        readonly List<Renderer> _tabletRenderBuf = new List<Renderer>();
        readonly List<Canvas>   _tabletCanvasBuf = new List<Canvas>();
        readonly List<Renderer> _rigRenderBuf    = new List<Renderer>();

        bool IsFeedCamera(Camera cam) =>
            cam != null && (cam == ThirdPersonCamera || cam == TabletCamera || (_ccPreviewCam != null && cam == _ccPreviewCam));

        /// <summary>The lens sits at the player's head (head/cosmetics would block the view).</summary>
        bool FeedIsFirstPerson(Camera cam) => cam == _ccPreviewCam || fpv || CamDisHeadTracking;

        /// <summary>The feed is filmed from the camera model's own lens.</summary>
        bool LensOnTablet(Camera cam) =>
            cam != null && CameraTablet != null && !tpv && !FeedIsFirstPerson(cam)
            && (CameraTablet.transform.InverseTransformPoint(cam.transform.position) - tabletCamOrigLocalPos).sqrMagnitude < 0.25f;

        /// <summary>Flipped: the lens looks back at the player through its own tablet and buttons.</summary>
        bool LensFacesTablet(Camera cam) =>
            LensOnTablet(cam) && Vector3.Dot(cam.transform.forward, CameraTablet.transform.forward) < 0f;

        void FeedBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (!init || !IsFeedCamera(cam)) return;
            if (cam == _ccPreviewCam) PinSettingsPreview();
            BeginScaledNearClip(cam);
            BeginOverlayMask(cam);
            BeginFeedHide(cam);
        }

        void FeedEndCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            EndOverlayMask(cam);
            EndScaledNearClip(cam);
            if (IsFeedCamera(cam)) EndFeedHide();
        }

        void FeedPreCull(Camera cam)
        {
            if (!init || !IsFeedCamera(cam)) return;
            if (cam == _ccPreviewCam) PinSettingsPreview();
            BeginScaledNearClip(cam);
            BeginOverlayMask(cam);
            BeginFeedHide(cam);
        }

        void FeedPostRender(Camera cam)
        {
            EndOverlayMask(cam);
            EndScaledNearClip(cam);
            if (IsFeedCamera(cam)) EndFeedHide();
        }

        void FeedHide(Renderer r)
        {
            if (r is SkinnedMeshRenderer)
            {
                if (r.enabled && !r.forceRenderingOff)
                {
                    r.forceRenderingOff = true;
                    _feedForcedOff.Add(r);
                }
                return;
            }
            if (r != null && r.enabled)
            {
                r.enabled = false;
                _feedHiddenRenderers.Add(r);
            }
        }

        void BeginFeedHide(Camera cam)
        {
            if (_feedHideActive) EndFeedHide();
            bool hideRig = (HideHeadNow || fpvHideFaceCosmetics || fpvHideFaceOnlyCosmetics) && FeedIsFirstPerson(cam);
            bool hideTablet = hideCameraModelFromFeed || LensFacesTablet(cam);
            bool hideDecor = !hideTablet && LensOnTablet(cam) && _localSkin?.DecorRenderer != null;
            if (!hideRig && !hideTablet && !hideDecor) return;
            _feedHideActive = true;
            try
            {
                if (hideRig)
                {
                    var offline = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
                    HideRigForFeed(offline);
                    var online = GetOnlineLocalVRRig();
                    if (online != null && !ReferenceEquals(online, offline)) HideRigForFeed(online);
                }
                if (hideTablet) HideTabletForFeed();
                else if (hideDecor) FeedHide(_localSkin.DecorRenderer);
            }
            catch { }
        }

        void EndFeedHide()
        {
            if (!_feedHideActive) return;
            _feedHideActive = false;
            foreach (var r in _feedHiddenRenderers) if (r != null) r.enabled = true;
            foreach (var c in _feedHiddenCanvases)  if (c != null) c.enabled = true;
            foreach (var r in _feedShownRenderers)  if (r != null) r.enabled = false;
            foreach (var kv in _feedZeroedBones)    if (kv.Key != null) kv.Key.localScale = kv.Value;
            foreach (var r in _feedForcedOff)       if (r != null) r.forceRenderingOff = false;
            foreach (var r in _feedForcedOn)        if (r != null) r.forceRenderingOff = true;
            _feedForcedOff.Clear();
            _feedForcedOn.Clear();
            _feedHiddenRenderers.Clear();
            _feedHiddenCanvases.Clear();
            _feedShownRenderers.Clear();
            _feedZeroedBones.Clear();
        }

        void HideRigForFeed(VRRig rig)
        {
            if (rig == null) return;
            if (HideHeadNow)
            {
                bool headless = false;
                var br = rig.bodyRenderer;
                if (br != null)
                {
                    EnsureBodyRendererReflection();
                    var bodyDefault  = _brBodyDefault?.GetValue(br)  as SkinnedMeshRenderer;
                    var bodyNoHead   = _brBodyNoHead?.GetValue(br)   as SkinnedMeshRenderer;
                    var faceRenderer = _brFaceRenderer?.GetValue(br) as MeshRenderer;
                    if (bodyDefault != null && bodyNoHead != null)
                    {
                        // Skinned meshes ignore `enabled` toggled mid-frame, so the headless body
                        // is pre-enabled by UpdateFeedHeadlessBodies and swapped with forceRenderingOff.
                        if (bodyDefault.enabled && _feedPreparedNoHead.Contains(bodyNoHead))
                        {
                            if (!bodyDefault.forceRenderingOff)
                            {
                                bodyDefault.forceRenderingOff = true;
                                _feedForcedOff.Add(bodyDefault);
                            }
                            if (bodyNoHead.forceRenderingOff)
                            {
                                bodyNoHead.forceRenderingOff = false;
                                _feedForcedOn.Add(bodyNoHead);
                            }
                            headless = true;
                        }
                        else if (!bodyDefault.enabled)
                            headless = true; // the game already shows another body (e.g. a headless cosmetic)
                    }
                    FeedHide(faceRenderer);
                }
                if (!headless)
                {
                    var bone = FindHeadBone(rig);
                    if (bone != null && bone.localScale != Vector3.zero)
                    {
                        _feedZeroedBones.Add(new KeyValuePair<Transform, Vector3>(bone, bone.localScale));
                        bone.localScale = Vector3.zero;
                    }
                }
                // The head's own meshes only — cosmetics are separate toggles.
                FeedHide(rig.faceSkin);
                if (rig.headMesh != null)
                {
                    _rigRenderBuf.Clear();
                    rig.headMesh.GetComponents(_rigRenderBuf);
                    foreach (var r in _rigRenderBuf) FeedHide(r);
                }
            }
            if (fpvHideFaceOnlyCosmetics && !fpvHideFaceCosmetics)
                HideCosmeticSlotForFeed(rig, CosmeticsController.CosmeticSlots.Face);
            if (fpvHideFaceCosmetics)
            {
                if (rig.headMesh != null)
                {
                    _rigRenderBuf.Clear();
                    rig.headMesh.GetComponentsInChildren(false, _rigRenderBuf);
                    foreach (var r in _rigRenderBuf)
                        if (r.gameObject != rig.headMesh && r != rig.faceSkin) FeedHide(r);
                }
                var headBone = FindHeadBone(rig);
                if (rig.activeCosmetics != null)
                {
                    foreach (var co in rig.activeCosmetics)
                    {
                        if (co == null || !co.activeInHierarchy) continue;
                        bool onHead = (rig.headMesh != null && co.transform.IsChildOf(rig.headMesh.transform))
                                   || (headBone != null && co.transform.IsChildOf(headBone));
                        if (!onHead) continue;
                        _rigRenderBuf.Clear();
                        co.GetComponentsInChildren(false, _rigRenderBuf);
                        foreach (var r in _rigRenderBuf) FeedHide(r);
                    }
                }
            }
        }

        void HideCosmeticSlotForFeed(VRRig rig, CosmeticsController.CosmeticSlots slot)
        {
            var items = rig.cosmeticSet?.items;
            int i = (int)slot;
            if (items == null || i >= items.Length || rig.cosmeticsObjectRegistry == null) return;
            CosmeticItemInstance inst;
            try { inst = rig.cosmeticsObjectRegistry.Cosmetic(items[i].itemName); }
            catch { return; }
            if (inst?.allRenderers == null) return;
            foreach (var r in inst.allRenderers)
                if (r != null && r.gameObject.activeInHierarchy) FeedHide(r);
        }

        void HideTabletForFeed()
        {
            if (CameraTablet == null) return;
            // Collected fresh every render: a page opened this frame must be hidden this frame.
            CameraTablet.GetComponentsInChildren(false, _tabletRenderBuf);
            foreach (var r in _tabletRenderBuf) FeedHide(r);

            if (_feedCanvasLayerActive) return;
            // Fallback when the canvases couldn't be moved to the hidden layer.
            CameraTablet.GetComponentsInChildren(false, _tabletCanvasBuf);
            foreach (var c in _tabletCanvasBuf)
            {
                if (c != null && c.enabled)
                {
                    c.enabled = false;
                    _feedHiddenCanvases.Add(c);
                }
            }
        }

        // World-space UI is batched once per frame, so disabling a Canvas inside a camera's
        // render callback doesn't remove it from that camera. Instead the tablet's canvases
        // go on the game's LCKHide layer (made for "VR view only, not recordings") and that
        // layer is dropped from our feed cameras' culling masks.
        const int FeedHideLayer = 17; // UnityLayer.LCKHide
        readonly Dictionary<GameObject, int> _feedLayerMoved = new Dictionary<GameObject, int>();
        readonly HashSet<Camera> _feedMaskRemoved = new HashSet<Camera>();
        readonly List<Transform> _feedTfBuf = new List<Transform>();
        bool _feedCanvasLayerActive;

        bool MainCameraRendersFeedHideLayer()
        {
            Camera main = null;
            var gt = GorillaTagger.Instance;
            if (gt != null && gt.mainCamera != null) main = gt.mainCamera.GetComponentInChildren<Camera>();
            if (main == null) main = Camera.main;
            return main != null && (main.cullingMask & (1 << FeedHideLayer)) != 0;
        }

        public const int FeedHideLayerId = FeedHideLayer;

        /// <summary>Whether objects on the VR-only layer are still drawn in the headset.</summary>
        public bool FeedHideLayerUsable
        {
            get
            {
                if (_feedLayerUsableFrame != Time.frameCount)
                {
                    _feedLayerUsableFrame = Time.frameCount;
                    _feedLayerUsable = MainCameraRendersFeedHideLayer();
                }
                return _feedLayerUsable;
            }
        }
        int  _feedLayerUsableFrame = -1;
        bool _feedLayerUsable;

        void UpdateFeedHiddenCanvases()
        {
            var ntm = Comps.NameTagManager.Instance;
            bool tags = ntm != null && ntm.ntEnabled && ntm.ntHideFromCamera && FeedHideLayerUsable;
            bool want = CameraTablet != null && (hideCameraModelFromFeed || LensFacesTablet(ThirdPersonCamera)) && FeedHideLayerUsable;
            if (!want)
            {
                if (_feedCanvasLayerActive) RestoreFeedCanvasLayers();
                if (tags)
                {
                    ExcludeFeedHideLayer(ThirdPersonCamera);
                    ExcludeFeedHideLayer(TabletCamera);
                    ExcludeFeedHideLayer(_ccPreviewCam);
                }
                else if (_feedMaskRemoved.Count > 0) RestoreFeedMasks();
                return;
            }
            _feedCanvasLayerActive = true;

            // Includes inactive pages, so a page is already on the hidden layer before it opens.
            CameraTablet.GetComponentsInChildren(true, _tabletCanvasBuf);
            foreach (var c in _tabletCanvasBuf)
            {
                if (c == null || c.gameObject.layer == FeedHideLayer) continue;
                c.GetComponentsInChildren(true, _feedTfBuf);
                foreach (var t in _feedTfBuf)
                {
                    var go = t.gameObject;
                    // Button colliders must stay on their own layer to stay pressable.
                    if (go.layer == FeedHideLayer || go.GetComponent<Collider>() != null) continue;
                    _feedLayerMoved[go] = go.layer;
                    go.layer = FeedHideLayer;
                }
            }

            ExcludeFeedHideLayer(ThirdPersonCamera);
            ExcludeFeedHideLayer(TabletCamera);
            ExcludeFeedHideLayer(_ccPreviewCam);
        }

        void ExcludeFeedHideLayer(Camera cam)
        {
            if (cam == null || (cam.cullingMask & (1 << FeedHideLayer)) == 0) return;
            cam.cullingMask &= ~(1 << FeedHideLayer);
            _feedMaskRemoved.Add(cam);
        }

        void RestoreFeedCanvasLayers()
        {
            _feedCanvasLayerActive = false;
            foreach (var kv in _feedLayerMoved)
                if (kv.Key != null) kv.Key.layer = kv.Value;
            _feedLayerMoved.Clear();
            RestoreFeedMasks();
        }

        void RestoreFeedMasks()
        {
            foreach (var cam in _feedMaskRemoved)
                if (cam != null) cam.cullingMask |= 1 << FeedHideLayer;
            _feedMaskRemoved.Clear();
        }

        public void SetHideCameraModelFromFeed(bool hide)
        {
            hideCameraModelFromFeed = hide;
            PlayerPrefs.SetInt("YizziHideCamModel", hide ? 1 : 0);
            PlayerPrefs.Save();
            if (!hide && _feedCanvasLayerActive) RestoreFeedCanvasLayers();
            SyncGeneralPageStatusTexts();
        }

        // ── Camera Settings preview (always first person) ─────────────────────────
        Camera        _ccPreviewCam;
        RenderTexture _ccPreviewRT;

        void CreateSettingsPreview(GameObject page, Vector3 localPos, float width, float height)
        {
            try
            {
                _ccPreviewRT = new RenderTexture(448, Mathf.RoundToInt(448f * height / width), 16) { name = "YizziFpPreviewRT" };
                _ccPreviewRT.Create();

                var camGO = new GameObject("YizziFpPreviewCam");
                DontDestroyOnLoad(camGO);
                _ccPreviewCam = camGO.AddComponent<Camera>();
                if (TabletCamera != null) _ccPreviewCam.CopyFrom(TabletCamera);
                // CopyFrom also brings the tablet camera's viewport/aspect, which crops the image.
                _ccPreviewCam.rect             = new Rect(0f, 0f, 1f, 1f);
                _ccPreviewCam.usePhysicalProperties = false;
                _ccPreviewCam.targetTexture    = _ccPreviewRT;
                _ccPreviewCam.ResetAspect();
                _ccPreviewCam.ResetProjectionMatrix();
                _ccPreviewCam.stereoTargetEye  = StereoTargetEyeMask.None;
                _ccPreviewCam.depth            = (TabletCamera != null ? TabletCamera.depth : 0f) - 1f;
                _ccPreviewCam.enabled          = false;

                var sh = Shader.Find("Unlit/Texture")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
                var mat = new Material(sh) { mainTexture = _ccPreviewRT };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _ccPreviewRT);

                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "FpPreviewScreen";
                quad.transform.SetParent(page.transform, false);
                // Slightly in front of the tablet face (like the status texts), or most of
                // the screen sits inside the tablet body.
                quad.transform.localPosition = localPos + new Vector3(-0.025f, 0f, 0f);
                quad.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                quad.transform.localScale    = new Vector3(width, height, 0.002f);
                quad.GetComponent<MeshRenderer>().material = mat;
                Destroy(quad.GetComponent<Collider>());
                var mf = quad.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = BuildChamferBox(0.5f, 0.5f, 0.04f, 0.06f);
            }
            catch { }
        }

        void UpdateSettingsPreview()
        {
            if (_ccPreviewCam == null) return;
            bool show = CameraClipPage != null && CameraClipPage.activeInHierarchy
                        && meshRenderers.Count > 0 && meshRenderers[0] != null && meshRenderers[0].enabled;
            if (_ccPreviewCam.enabled != show) _ccPreviewCam.enabled = show;
            if (!show) return;
            if (TabletCamera != null)
            {
                _ccPreviewCam.fieldOfView   = TabletCamera.fieldOfView;
                _ccPreviewCam.nearClipPlane = TabletCamera.nearClipPlane;
            }
            PinSettingsPreview();
        }

        void PinSettingsPreview()
        {
            if (_ccPreviewCam == null || FirstPersonCameraGO == null) return;
            var head = FirstPersonCameraGO.transform;
            var pos = head.position + FpvOffset();
            _ccPreviewCam.transform.position = ClippedLensPos(pos);
            _ccPreviewCam.transform.rotation = ApplyRollLock(StepSmoothedRot(head.rotation));
        }

        // ── Camera Settings page texts ────────────────────────────────────────────
        static string OnOff(bool v) => v ? "ON" : "OFF";

        public void SyncCameraPageTexts()
        {
            if (ClipLagStatusText  != null) ClipLagStatusText.text  = "RIG\nCLIP\n" + OnOff(fpvClipping);
            if (GenRawRotText      != null) GenRawRotText.text      = "RAW\nROT\n"  + OnOff(fpvRawRotation);
            if (GenRollLockText    != null) GenRollLockText.text    = "ROLL\nLOCK\n" + OnOff(fpvRollLock);
            if (CamHideHeadText    != null) CamHideHeadText.text    = "HIDE\nHEAD\n" + OnOff(fpvHideHead);
            if (CamHideFaceCosText != null) CamHideFaceCosText.text = "HIDE\nCOSM\n" + OnOff(fpvHideFaceCosmetics);
            if (CamHideFaceOnlyText != null) CamHideFaceOnlyText.text = "HIDE\nFACE C\n" + OnOff(fpvHideFaceOnlyCosmetics);
            if (ClipTrailValueText != null) ClipTrailValueText.text = "TRAIL\n" + clipTrailAmount.ToString("F1");
            if (GenFpZValueText    != null) GenFpZValueText.text    = "FWD\n" + fpvOffsetZ.ToString("F2");
            if (GenFpYValueText    != null) GenFpYValueText.text    = "UP\n"  + fpvOffsetY.ToString("F2");
            if (_clipSpeedText     != null)
                _clipSpeedText.text = "MIN SPD\n" + (clipMinSpeed <= 0f
                    ? "ANY"
                    : clipMinSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        }

        // ── Controls button (needs 3 presses) ─────────────────────────────────────
        const string ControlsUrl = "https://github.com/julievonix/YizziCamModReimagined#controls";
        int    _controlsConfirmStep;
        float  _controlsConfirmAt;
        Action<string> _controlsLabelSet;
        string _controlsLabelOrig;

        // The prefab label is shared with THIRD PERSON ("CONTROLS\n(OPENS URL)\n\n\n\nTHIRD\nPERSON"),
        // so only the CONTROLS part is swapped and the line count is kept.
        const string ControlsLabelPattern = @"CONTROLS(\s*\(OPENS URL\))?";

        string ControlsLabelText(string replacement) =>
            replacement == null ? _controlsLabelOrig : ReplaceKeepingLines(_controlsLabelOrig, ControlsLabelPattern, replacement);

        void ResolveControlsLabel()
        {
            if (_controlsLabelSet != null || MainPage == null) return;
            const StringComparison ic = StringComparison.OrdinalIgnoreCase;
            foreach (var t in MainPage.GetComponentsInChildren<Text>(true))
                if (t != null && t.text != null && t.text.IndexOf("control", ic) >= 0)
                { _controlsLabelOrig = t.text; _controlsLabelSet = s => t.text = ControlsLabelText(s); return; }
            foreach (var t in MainPage.GetComponentsInChildren<TMP_Text>(true))
                if (t != null && t.text != null && t.text.IndexOf("control", ic) >= 0)
                { _controlsLabelOrig = t.text; _controlsLabelSet = s => t.text = ControlsLabelText(s); return; }
            foreach (var t in MainPage.GetComponentsInChildren<TextMesh>(true))
                if (t != null && t.text != null && t.text.IndexOf("control", ic) >= 0)
                { _controlsLabelOrig = t.text; _controlsLabelSet = s => t.text = ControlsLabelText(s); return; }

            var btn = MainPage.transform.Find("ControlsButton");
            if (btn == null) return;
            AddButtonLabel(btn.gameObject, "CONTROLS");
            var lbl = btn.Find("LabelCanvas/Label")?.GetComponent<Text>();
            if (lbl == null) return;
            _controlsLabelOrig = "CONTROLS";
            _controlsLabelSet  = s => lbl.text = ControlsLabelText(s);
        }

        void SetControlsLabel(string text)
        {
            ResolveControlsLabel();
            _controlsLabelSet?.Invoke(text);
        }

        public void PressControlsButton()
        {
            if (_controlsConfirmStep > 0 && Time.time - _controlsConfirmAt > 2f)
                _controlsConfirmStep = 0;
            _controlsConfirmStep++;
            _controlsConfirmAt = Time.time;
            switch (_controlsConfirmStep)
            {
                case 1: SetControlsLabel("SURE?"); break;
                case 2: SetControlsLabel("YES?");  break;
                default:
                    _controlsConfirmStep = 0;
                    SetControlsLabel(null);
                    Application.OpenURL(ControlsUrl);
                    break;
            }
        }

        void UpdateControlsConfirmTimeout()
        {
            if (_controlsConfirmStep > 0 && Time.time - _controlsConfirmAt > 2f)
            {
                _controlsConfirmStep = 0;
                SetControlsLabel(null);
            }
        }

        // ── Wardrobe: the game's own "hat/face cosmetics in first person" toggle ───
        public Text WBHatViewText;
        const string GamePrefFlagsKey = "PlayerPrefFlags0";

        public static bool FirstPersonCosmeticsShown =>
            (PlayerPrefs.GetInt(GamePrefFlagsKey, 1) & (int)PlayerPrefFlags.Flag.SHOW_1P_COSMETICS) != 0;

        /// <summary>Same as the game's PlayerPrefFlags.Flip(SHOW_1P_COSMETICS) (that method is internal).</summary>
        public void ToggleFirstPersonCosmetics()
        {
            bool show = !FirstPersonCosmeticsShown;
            int flags = PlayerPrefs.GetInt(GamePrefFlagsKey, 1);
            flags = show ? flags | (int)PlayerPrefFlags.Flag.SHOW_1P_COSMETICS
                         : flags & ~(int)PlayerPrefFlags.Flag.SHOW_1P_COSMETICS;
            PlayerPrefs.SetInt(GamePrefFlagsKey, flags);
            PlayerPrefs.Save();
            try { PlayerPrefFlags.OnFlagChange?.Invoke(PlayerPrefFlags.Flag.SHOW_1P_COSMETICS, show); }
            catch { }
            SyncWardrobeHatViewText();
        }

        public void SyncWardrobeHatViewText()
        {
            if (WBHatViewText != null)
                WBHatViewText.text = "HAT/FACE\nVIEW\n" + OnOff(FirstPersonCosmeticsShown);
        }

        // ── Per-frame extras, called at the end of LateUpdate ─────────────────────
        void LateUpdateExtras()
        {
            UpdateBootscreenView();
            UpdateSettingsPreview();
            UpdateControlsConfirmTimeout();
            UpdateClipSpeedTracking();
            UpdateFeedHiddenCanvases();
            UpdateTaggedSkinMeshes();
            UpdateFeedHeadlessBodies();
            UpdateLockSummonAnchor();
            ReleaseUnheldTablet();
            KeepTabletPlayerSized();
            UpdateCameraModelExtras();
            UpdateSettingsAutoSave();
        }

        // The game's overlay room (the "Waking up..." startup screen, report/age screens): a
        // dome around the head with the level hidden. The game frames it from the head with
        // its own cameras, so while it is up the mod's cameras do the same.
        public bool BootscreenShowing { get; private set; }
        const float BootscreenNearClip = 0.01f;

        void UpdateBootscreenView()
        {
            LinkOverlayCameras();
            bool showing;
            try { showing = PrivateUIRoom.GetInOverlay(); }
            catch { showing = false; }
            if (showing != BootscreenShowing)
            {
                if (showing) _vcamEnabledBeforeOverlay = CMVirtualCamera != null && CMVirtualCamera.enabled;
                else if (CMVirtualCamera != null) CMVirtualCamera.enabled = _vcamEnabledBeforeOverlay;
            }
            BootscreenShowing = showing;
            if (!showing) return;
            ApplyBootscreenPin(ThirdPersonCamera);
            ApplyBootscreenPin(TabletCamera);
        }

        // The overlay finds the shoulder camera under the game's own camera rig, which the mod
        // has moved onto the tablet. Without it the overlay throws every frame (text never turns
        // to face the player, audio never comes back), so it is handed the camera directly.
        static readonly System.Reflection.FieldInfo _uiRoomShoulderCamField =
            typeof(PrivateUIRoom).GetField("_shoulderCameraReference", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.FieldInfo _uiRoomVcamField =
            typeof(PrivateUIRoom).GetField("_virtualCameraReference", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        bool _vcamEnabledBeforeOverlay;

        void LinkOverlayCameras()
        {
            if (ThirdPersonCamera == null || CMVirtualCamera == null) return;
            try
            {
                if (_uiRoomShoulderCamField != null && !(_uiRoomShoulderCamField.GetValue(null) is Camera c && c != null))
                    _uiRoomShoulderCamField.SetValue(null, ThirdPersonCamera);
                if (_uiRoomVcamField != null && !(_uiRoomVcamField.GetValue(null) is Component v && v != null))
                    _uiRoomVcamField.SetValue(null, CMVirtualCamera);
            }
            catch { }
        }

        static readonly System.Reflection.FieldInfo _uiRoomInstanceField =
            typeof(PrivateUIRoom).GetField("instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.FieldInfo _uiRoomRootField =
            typeof(PrivateUIRoom).GetField("_uiRoot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>The level, steady pose the game frames its overlay from (it only moves after
        /// a big turn or step), so the text stays centred instead of following every head motion.</summary>
        Transform OverlayViewRoot()
        {
            try
            {
                var room = _uiRoomInstanceField?.GetValue(null);
                return room != null ? _uiRoomRootField?.GetValue(room) as Transform : null;
            }
            catch { return null; }
        }

        /// <returns>True when the camera was pinned to the game's overlay viewpoint.</returns>
        bool ApplyBootscreenPin(Camera cam)
        {
            if (!BootscreenShowing || cam == null) return false;
            if (cam != ThirdPersonCamera && cam != TabletCamera) return false;
            var root = OverlayViewRoot();
            if (root != null)
            {
                cam.transform.SetPositionAndRotation(root.position, root.rotation);
                return true;
            }
            if (FirstPersonCameraGO == null) return false;
            var eye = FirstPersonCameraGO.transform;
            cam.transform.SetPositionAndRotation(eye.position, YawOnly(eye.rotation));
            return true;
        }

        // Near clip for the player's size; the camera's own value stays the saved setting
        // outside of rendering.
        Camera _nearClipCam;
        float  _nearClipSaved;

        // The game hides the level while its overlay room is up by masking the main camera and
        // the shoulder camera it finds under its own rig; the mod's cameras live on the tablet,
        // so they copy the main camera's mask while drawing.
        Camera _overlayMaskCam;
        int    _overlayMaskSaved;

        void BeginOverlayMask(Camera cam)
        {
            if (_overlayMaskCam != null) EndOverlayMask(_overlayMaskCam);
            if (!BootscreenShowing || (cam != ThirdPersonCamera && cam != TabletCamera)) return;
            if (FirstPersonCamera == null) return;
            _overlayMaskCam = cam;
            _overlayMaskSaved = cam.cullingMask;
            cam.cullingMask = FirstPersonCamera.cullingMask;
        }

        void EndOverlayMask(Camera cam)
        {
            if (_overlayMaskCam == null || cam != _overlayMaskCam) return;
            _overlayMaskCam.cullingMask = _overlayMaskSaved;
            _overlayMaskCam = null;
        }

        void BeginScaledNearClip(Camera cam)
        {
            if (_nearClipCam != null) EndScaledNearClip(_nearClipCam);
            if (cam != ThirdPersonCamera && cam != TabletCamera && cam != _ccPreviewCam) return;
            float want = BootscreenShowing ? Mathf.Min(cam.nearClipPlane, BootscreenNearClip)
                                           : cam.nearClipPlane * PlayerScale;
            want = Mathf.Max(want, 0.001f);
            if (Mathf.Abs(want - cam.nearClipPlane) < 1e-5f) return;
            _nearClipCam = cam;
            _nearClipSaved = cam.nearClipPlane;
            cam.nearClipPlane = want;
        }

        void EndScaledNearClip(Camera cam)
        {
            if (_nearClipCam == null || cam != _nearClipCam) return;
            _nearClipCam.nearClipPlane = _nearClipSaved;
            _nearClipCam = null;
        }

        /// <summary>The tablet's scale for the player's current size.</summary>
        Vector3 TabletScaleNow => _camTabletBaseScale * (PlayerScale * camModelScale);

        // A held tablet already scales with the hand it is parented to.
        void KeepTabletPlayerSized()
        {
            if (CameraTablet == null || _camThrowing || CameraTablet.transform.parent != null) return;
            if (_camTabletBaseScale == Vector3.zero) return;
            Vector3 want = TabletScaleNow;
            if ((CameraTablet.transform.localScale - want).sqrMagnitude > 1e-8f)
                CameraTablet.transform.localScale = want;
        }

        bool TabletInHand(out bool left)
        {
            var parent = CameraTablet != null ? CameraTablet.transform.parent : null;
            left = parent != null && LeftHandGO != null && parent == LeftHandGO.transform;
            return parent != null && (left || (RightHandGO != null && parent == RightHandGO.transform));
        }

        public void ReleaseTabletFromHand()
        {
            if (TabletInHand(out _)) CameraTablet.transform.SetParent(null, true);
        }

        // The grab triggers only let go while the hand still touches them; once the tablet
        // is dismissed or summoned elsewhere they never fire again, so let go on release here.
        void ReleaseUnheldTablet()
        {
            var im = InputManager.instance;
            if (im == null || !TabletInHand(out bool left)) return;
            bool holding = left ? im.LeftGrip || im.LeftTrigger : im.RightGrip || im.RightTrigger;
            if (!holding) CameraTablet.transform.SetParent(null, true);
        }

        // Costumes with their own body mesh (fur etc.) are built for their own materials; when
        // tagged the game puts the tagged material straight onto that mesh and its layered
        // geometry z-fights. Show the plain body while tagged, then give the costume back.
        readonly Dictionary<GorillaBodyRenderer, KeyValuePair<VRRig, Mesh>> _taggedSkinSwapped =
            new Dictionary<GorillaBodyRenderer, KeyValuePair<VRRig, Mesh>>();
        readonly List<GorillaBodyRenderer> _taggedSkinBuf = new List<GorillaBodyRenderer>();

        void UpdateTaggedSkinMeshes()
        {
            var offline = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            FixTaggedSkinMesh(offline);
            _furWanted.Clear();
            HideCostumeFurWhileTagged(offline);
            var rigs = VRRigCache.ActiveRigs;
            if (rigs != null)
                for (int i = 0; i < rigs.Count; i++)
                    if (rigs[i] != null && !ReferenceEquals(rigs[i], offline))
                    {
                        FixTaggedSkinMesh(rigs[i]);
                        HideCostumeFurWhileTagged(rigs[i]);
                    }

            _furRestoreBuf.Clear();
            foreach (var r in _furHidden) if (!_furWanted.Contains(r)) _furRestoreBuf.Add(r);
            foreach (var r in _furRestoreBuf)
            {
                _furHidden.Remove(r);
                if (r != null) r.enabled = true;
            }

            _taggedSkinBuf.Clear();
            foreach (var kv in _taggedSkinSwapped)
                if (kv.Key == null || kv.Value.Key == null || !kv.Value.Key.isActiveAndEnabled) _taggedSkinBuf.Add(kv.Key);
            foreach (var br in _taggedSkinBuf) RestoreTaggedSkinMesh(br);
        }

        void FixTaggedSkinMesh(VRRig rig)
        {
            if (rig == null || rig.bodyRenderer == null) return;
            EnsureBodyRendererReflection();
            var br    = rig.bodyRenderer;
            var body  = _brBodyDefault?.GetValue(br) as SkinnedMeshRenderer;
            var plain = _brDefaultBodyMesh?.GetValue(br) as Mesh;
            if (body == null || plain == null) return;

            if (rig.setMatIndex > 0)
            {
                var costume = rig.CurrentCosmeticSkin;
                if (body.sharedMesh != null && body.sharedMesh != plain
                    && costume != null && costume.bodyMesh == body.sharedMesh
                    && GorillaSkin.GetActiveSkin(rig, out _) == costume)
                {
                    _taggedSkinSwapped[br] = new KeyValuePair<VRRig, Mesh>(rig, body.sharedMesh);
                    body.sharedMesh = plain;
                }
            }
            else if (_taggedSkinSwapped.ContainsKey(br))
                RestoreTaggedSkinMesh(br);
        }

        void RestoreTaggedSkinMesh(GorillaBodyRenderer br)
        {
            if (!_taggedSkinSwapped.TryGetValue(br, out var entry)) return;
            _taggedSkinSwapped.Remove(br);
            if (br == null || entry.Key == null) return;
            var body  = _brBodyDefault?.GetValue(br) as SkinnedMeshRenderer;
            var plain = _brDefaultBodyMesh?.GetValue(br) as Mesh;
            // Only if the costume is still worn and nothing else changed the mesh meanwhile.
            var costume = entry.Key.CurrentCosmeticSkin;
            if (body != null && body.sharedMesh == plain && costume != null && costume.bodyMesh == entry.Value)
                body.sharedMesh = entry.Value;
        }

        void RestoreTaggedSkinMeshes()
        {
            _taggedSkinBuf.Clear();
            _taggedSkinBuf.AddRange(_taggedSkinSwapped.Keys);
            foreach (var br in _taggedSkinBuf) RestoreTaggedSkinMesh(br);
            foreach (var r in _furHidden) if (r != null) r.enabled = true;
            _furHidden.Clear();
        }

        // A fur costume's own fur pieces hug the body; once the body turns to the tagged
        // material the two surfaces z-fight, so the pieces are hidden while tagged.
        readonly HashSet<Renderer> _furHidden = new HashSet<Renderer>();
        readonly HashSet<Renderer> _furWanted = new HashSet<Renderer>();
        readonly List<Renderer> _furRestoreBuf = new List<Renderer>();
        readonly Dictionary<CosmeticItemInstance, bool> _isCostumeCache = new Dictionary<CosmeticItemInstance, bool>();

        void HideCostumeFurWhileTagged(VRRig rig)
        {
            if (rig == null || rig.setMatIndex <= 0 || rig.CurrentCosmeticSkin == null) return;
            var items = rig.cosmeticSet?.items;
            if (items == null || rig.cosmeticsObjectRegistry == null) return;
            for (int i = 0; i < items.Length; i++)
            {
                string name = items[i].itemName;
                if (string.IsNullOrEmpty(name) || name == "null") continue;
                CosmeticItemInstance inst;
                try { inst = rig.cosmeticsObjectRegistry.Cosmetic(name); }
                catch { continue; }
                if (inst?.allRenderers == null) continue;
                if (i != (int)CosmeticsController.CosmeticSlots.Fur && !IsCostume(inst)) continue;
                foreach (var r in inst.allRenderers)
                {
                    if (r == null) continue;
                    if (r.enabled)
                    {
                        r.enabled = false;
                        _furHidden.Add(r);
                    }
                    if (_furHidden.Contains(r)) _furWanted.Add(r);
                }
            }
        }

        bool IsCostume(CosmeticItemInstance inst)
        {
            if (_isCostumeCache.TryGetValue(inst, out bool costume)) return costume;
            costume = HasSkinToggle(inst.objects) || HasSkinToggle(inst.leftObjects) || HasSkinToggle(inst.rightObjects);
            if (inst.objects.Count + inst.leftObjects.Count + inst.rightObjects.Count > 0)   // not loaded yet otherwise
                _isCostumeCache[inst] = costume;
            return costume;
        }

        static bool HasSkinToggle(List<GameObject> objs)
        {
            if (objs == null) return false;
            foreach (var o in objs)
                if (o != null && o.GetComponentInChildren<GorillaSkinToggle>(true) != null) return true;
            return false;
        }

        void LoadExtraPrefs()
        {
            clipMinSpeed            = Mathf.Clamp(PlayerPrefs.GetFloat("YizziClipMinSpeed", 0f), 0f, ClipMinSpeedMax);
            hideCameraModelFromFeed = PlayerPrefs.GetInt("YizziHideCamModel", 0) == 1;
            fpvHideFaceOnlyCosmetics = PlayerPrefs.GetInt("YizziHideFaceOnlyCosm", 0) == 1;
        }

        // ── Settings file: every setting is written to YizziCamMod.cfg as soon as it changes ─
        bool   _settingsAutoSave;
        string _lastSavedSettings;
        float  _nextSettingsCheck;
        int    _savedViewMode;

        public void BeginSettingsAutoSave()
        {
            _savedViewMode = CurrentViewMode();
            _settingsAutoSave = true;
            _nextSettingsCheck = 0f;
        }

        public void MarkActiveProfileSlot(int slot)
        {
            _activeProfileSlot = slot;
            RefreshGenProfileLabel();
        }

        int CurrentViewMode() => fpv ? 0 : fp ? 1 : tpv ? 2 : 3;

        void UpdateSettingsAutoSave()
        {
            if (!_settingsAutoSave || Time.unscaledTime < _nextSettingsCheck) return;
            _nextSettingsCheck = Time.unscaledTime + 1f;
            SaveAllSettings(force: false);
        }

        void OnApplicationQuit()
        {
            if (_settingsAutoSave) SaveAllSettings(force: false);
        }

        /// <summary>Writes every setting; skipped while nothing changed unless forced.</summary>
        public void SaveAllSettings(bool force)
        {
            string text = BuildSettingsText();
            if (text == null) return;
            if (!force && text == _lastSavedSettings) return;
            if (Settings.WriteAllText(text)) _lastSavedSettings = text;
        }

        string BuildSettingsText()
        {
            var ui  = GetComponent<Comps.UI>();
            var ntm = Comps.NameTagManager.Instance;
            var im  = InputManager.instance;
            // Until these exist their settings are only defaults; saving now would overwrite the file.
            if (!init || ui == null || ntm == null || im == null || TabletCamera == null || ThirdPersonCamera == null)
                return null;

            // Lock summon temporarily leaves every view mode off; keep the mode it came from.
            if (!lockSummonActive) _savedViewMode = CurrentViewMode();

            var sb = new System.Text.StringBuilder(1024);
            void W(string key, string value) => sb.Append(key).Append('=').Append(value).Append('\n');
            void B(string key, bool value) => W(key, value ? "1" : "0");
            void F(string key, float value, string format) => W(key, Settings.Num(value, format));

            W(Settings.FormatKey, "2");
            // Camera
            W("viewMode", _savedViewMode.ToString());
            F("fov", TabletCamera.fieldOfView, "F2");
            F("nearClip", ThirdPersonCamera.nearClipPlane, "F4");
            F("smoothing", smoothing, "F4");
            B("fpvRawRotation", fpvRawRotation);
            B("fpvRollLock", fpvRollLock);
            F("fpvOffsetY", fpvOffsetY, "F4");
            F("fpvOffsetZ", fpvOffsetZ, "F4");
            B("fpvClipping", fpvClipping);
            F("clipTrailAmount", clipTrailAmount, "F2");
            F("clipMinSpeed", clipMinSpeed, "F1");
            B("fpvHideHead", fpvHideHead);
            B("fpvHideCosmetics", fpvHideFaceCosmetics);
            B("fpvHideFaceOnly", fpvHideFaceOnlyCosmetics);
            B("hideCamModel", hideCameraModelFromFeed);
            B("camDisconnect", camDisconnect);
            B("lockSummon", lockSummon);
            F("minDist", minDist, "F1");
            W("fpSpeedLevel", FpSpeedLevel.ToString());
            W("tpvMode", TPVMode.ToString());
            B("followHeadRot", followheadrot);
            W("summonMode", im.summonInputMode.ToString());
            WriteCameraModelSettings(W);
            // World / UI
            B("watermark", ui.showWatermark);
            W("timePreset", ui.timePreset.ToString());
            B("rain", ui.raining);
            // Name tags
            B("ntEnabled", ntm.ntEnabled);
            B("ntShowName", ntm.ntShowName);
            B("ntShowPlatform", ntm.ntShowPlatform);
            B("ntPlatformAsImg", ntm.ntPlatformAsImg);
            B("ntShowFps", ntm.ntShowFps);
            B("ntShowPing", ntm.ntShowPing);
            B("ntShowJoin", ntm.ntShowJoin);
            B("ntHideFromCam", ntm.ntHideFromCamera);
            F("ntMaxDist", ntm.ntMaxDist, "F1");
            F("ntFloatHeight", ntm.ntFloatHeight, "F3");
            return sb.ToString();
        }

        /// <summary>Applies the settings the older loader doesn't know about.</summary>
        public void ApplySavedSettings(Dictionary<string, string> s)
        {
            if (s == null || s.Count == 0) return;
            bool Has(string key, out string v) => s.TryGetValue(key, out v);
            string val;

            if (Has("fpvRollLock", out val))      fpvRollLock = val == "1";
            if (Has("fpvOffsetY", out val))       fpvOffsetY = Settings.ParseFloat(val, fpvOffsetY);
            if (Has("fpvOffsetZ", out val))       fpvOffsetZ = Settings.ParseFloat(val, fpvOffsetZ);
            if (Has("clipTrailAmount", out val))  clipTrailAmount = Mathf.Clamp(Settings.ParseFloat(val, clipTrailAmount), ClipTrailMin, ClipTrailMax);
            if (Has("clipMinSpeed", out val))     SetClipMinSpeed(Settings.ParseFloat(val, clipMinSpeed));
            if (Has("fpvHideHead", out val))      fpvHideHead = val == "1";
            if (Has("fpvHideCosmetics", out val)) fpvHideFaceCosmetics = val == "1";
            if (Has("fpvHideFaceOnly", out val))
            {
                fpvHideFaceOnlyCosmetics = val == "1";
                PlayerPrefs.SetInt("YizziHideFaceOnlyCosm", fpvHideFaceOnlyCosmetics ? 1 : 0);
            }
            if (Has("hideCamModel", out val))     SetHideCameraModelFromFeed(val == "1");
            if (Has("camDisconnect", out val))
            {
                camDisconnect = val == "1";
                PlayerPrefs.SetInt("YizziCamDis", camDisconnect ? 1 : 0);
            }
            if (Has("lockSummon", out val))       lockSummon = val == "1";
            if (Has("minDist", out val))          minDist = Mathf.Clamp(Settings.ParseFloat(val, minDist), FpMinDistMin, FpMinDistMax);
            if (Has("fpSpeedLevel", out val) && int.TryParse(val, out int lvl)) fpspeed = Mathf.Clamp(lvl, 1, 10) / 100f;
            if (Has("tpvMode", out val))          TPVMode = val == "FRONT" ? TPVModes.FRONT : TPVModes.BACK;
            if (Has("followHeadRot", out val))    followheadrot = val == "1";
            if (Has("ntHideFromCam", out val))
            {
                bool hide = val == "1";
                if (Comps.NameTagManager.Instance != null) Comps.NameTagManager.Instance.SetHideFromCamera(hide);
                else PlayerPrefs.SetInt("YizziNtHideFromCam", hide ? 1 : 0);
            }
            ApplyCameraModelSettings(s);
            PlayerPrefs.Save();

            if (GenLockSummonText != null) GenLockSummonText.text = lockSummon ? "LOCK SUM:ON" : "LOCK SUM:OFF";
            SyncCameraPageTexts();
            SyncGeneralPageStatusTexts();
            SyncMiscPageTexts();
        }

        /// <summary>The player's up: flipped or tilted by gravity zones (e.g. reverse gravity).</summary>
        static Vector3 PlayerUp
        {
            get
            {
                Vector3 up = GorillaLocomotion.GTPlayerTransform.Up;
                return up.sqrMagnitude > 0.5f ? up : Vector3.up;
            }
        }

        /// <summary>The player's size (1 = normal; smaller when shrunk).</summary>
        static float PlayerScale
        {
            get
            {
                var p = Player.Instance;
                float s = p != null ? p.scale : 1f;
                return s > 0.01f ? s : 1f;
            }
        }

        /// <summary>The head's facing turned only about the player's up (no pitch or roll).</summary>
        static Quaternion YawOnly(Quaternion rot)
        {
            Vector3 up  = PlayerUp;
            Vector3 fwd = rot * Vector3.forward;
            Vector3 flat = Vector3.ProjectOnPlane(fwd, up);
            if (flat.sqrMagnitude < 1e-6f)   // looking straight up/down: the head's top points the other way
                flat = Vector3.ProjectOnPlane(rot * Vector3.up, up) * (Vector3.Dot(fwd, up) > 0f ? -1f : 1f);
            return flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat, up) : rot;
        }

        /// <summary>The head's facing without roll, and without pitch while looking up; looking
        /// down keeps its pitch.</summary>
        static Quaternion YawAndDownPitch(Quaternion rot)
        {
            Vector3 up  = PlayerUp;
            Vector3 fwd = rot * Vector3.forward;
            Quaternion yaw = YawOnly(rot);
            if (Vector3.Dot(fwd, up) >= 0f) return yaw;
            Vector3 right = yaw * Vector3.right;
            Vector3 down  = Vector3.ProjectOnPlane(fwd, right);
            if (down.sqrMagnitude < 1e-6f) return yaw;
            down.Normalize();
            return Quaternion.LookRotation(down, Vector3.Cross(down, right));
        }

        /// <summary>Direction of the forward camera offset: follows the head left/right and down,
        /// but not up or tilting, so looking down still leans the view forward over the body.</summary>
        Vector3 FpvOffsetForward() =>
            FirstPersonCameraGO != null ? YawAndDownPitch(FirstPersonCameraGO.transform.rotation) * Vector3.forward : Vector3.forward;

        /// <summary>The first-person lens offset from the eyes, sized to the player.</summary>
        Vector3 FpvOffset() =>
            (PlayerUp * fpvOffsetY + FpvOffsetForward() * fpvOffsetZ) * PlayerScale + FpvPivotCorrection();

        // Eye point relative to the neck pivot, in head space (metres).
        static readonly Vector3 EyeFromNeck = new Vector3(0f, 0.11f, 0.08f);
        const float NeckCorrectionFullAt = 0.05f;

        /// <summary>Added to the eye position when an offset is set: cancels the arc the eyes make
        /// around the neck when looking up or tilting the head, so the offset camera only turns in
        /// place (head movement, turning and looking down still move it). Fades in with the offset size so
        /// a zero offset is plain first person.</summary>
        Vector3 FpvPivotCorrection()
        {
            if (FirstPersonCameraGO == null) return Vector3.zero;
            float w = Mathf.Clamp01(Mathf.Max(Mathf.Abs(fpvOffsetY), Mathf.Abs(fpvOffsetZ)) / NeckCorrectionFullAt);
            if (w <= 0f) return Vector3.zero;
            var rot = FirstPersonCameraGO.transform.rotation;
            return w * PlayerScale * (YawAndDownPitch(rot) * EyeFromNeck - rot * EyeFromNeck);
        }

        // ── Lock summon: turns with the head left/right; height and tilt stay fixed ─
        // The tablet keeps the offset/rotation it had when the lock began (or when it was
        // last let go) in the head's yaw frame, pivoting at the head horizontally and at the
        // player's body vertically — looking up/down, tilting and ducking don't move it.
        bool       _lsAnchored;
        Vector3    _lsOffset;
        Quaternion _lsRotation;

        bool LockSummonFollowing =>
            init && lockSummonActive && !_camThrowing && !_tabletExiled
            && CameraTablet != null && CameraTablet.transform.parent == null;

        Transform LockSummonHead()
        {
            var gt = GorillaTagger.Instance;
            if (gt != null && gt.mainCamera != null) return gt.mainCamera.transform;
            return Player.Instance != null ? Player.Instance.headCollider.transform : null;
        }

        void PinLockSummonToHead()
        {
            var head = LockSummonHead();
            if (head == null || Player.Instance == null) return;
            var pivot = new Vector3(head.position.x, Player.Instance.transform.position.y, head.position.z);
            var yaw   = YawOnly(head.rotation);
            if (!_lsAnchored)
            {
                var inv = Quaternion.Inverse(yaw);
                _lsOffset   = inv * (CameraTablet.transform.position - pivot);
                _lsRotation = inv * CameraTablet.transform.rotation;
                _lsAnchored = true;
            }
            CameraTablet.transform.SetPositionAndRotation(pivot + yaw * _lsOffset, yaw * _lsRotation);
        }

        void UpdateLockSummonAnchor()
        {
            if (!LockSummonFollowing) _lsAnchored = false;
        }

        void LockSummonBeforeRender()
        {
            if (LockSummonFollowing && _lsAnchored) PinLockSummonToHead();
        }

        // ── Near clip ─────────────────────────────────────────────────────────────
        public static string FormatNearClip(float v) =>
            v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        public void StepNearClip(int dir)
        {
            // Work in whole hundredths so float drift (0.0799999) never shows up.
            int cm = Mathf.RoundToInt(TabletCamera.nearClipPlane * 100f) + dir;
            if (cm < 1)   cm = 100;
            if (cm > 100) cm = 1;
            float v = cm / 100f;
            TabletCamera.nearClipPlane      = v;
            ThirdPersonCamera.nearClipPlane = v;
            if (NearClipText != null) NearClipText.text = FormatNearClip(v);
        }

        // ── Misc page: green screen removal and credit line ──────────────────────
        /// <summary>Replaces a phrase but keeps its line breaks, so the rest of a shared
        /// multi-line prefab label (e.g. "GREEN\nSCREEN\n\n\n\n\nBACK") stays in place.</summary>
        static string ReplaceKeepingLines(string text, string pattern, string replacement)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return System.Text.RegularExpressions.Regex.Replace(text, pattern, m =>
            {
                int lines = 0;
                foreach (char c in m.Value) if (c == '\n') lines++;
                string r = replacement ?? "";
                foreach (char c in r) if (c == '\n') lines--;
                return r + new string('\n', Mathf.Max(0, lines));
            }, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        void RemoveGreenScreenFromMiscPage()
        {
            if (MiscPage == null) return;
            var greenBtn = MiscPage.transform.Find("GreenScreenButton");
            if (greenBtn != null)
            {
                Buttons.Remove(greenBtn.gameObject);
                Destroy(greenBtn.gameObject);
            }
            foreach (var t in MiscPage.GetComponentsInChildren<Text>(true))
                if (t != null && t.text != null && t.text.IndexOf("GREEN", StringComparison.OrdinalIgnoreCase) >= 0)
                    t.text = ReplaceKeepingLines(t.text, @"GREEN\s*SCREEN", "");
            if (ColorScreenText != null) ColorScreenText.gameObject.SetActive(false);
        }

        void AddMiscPageCredit()
        {
            if (MiscPage == null) return;
            Text madeBy = null;
            foreach (var t in MiscPage.GetComponentsInChildren<Text>(true))
                if (t != null && t.text != null && t.text.IndexOf("MADE BY", StringComparison.OrdinalIgnoreCase) >= 0)
                { madeBy = t; break; }
            if (madeBy == null || madeBy.transform.parent.Find("MonkCreditText") != null) return;

            var credit = Instantiate(madeBy.gameObject, madeBy.transform.parent, false).GetComponent<Text>();
            credit.name = "MonkCreditText";
            madeBy.resizeTextForBestFit = false;
            credit.resizeTextForBestFit = false;
            credit.fontSize             = madeBy.fontSize;
            credit.text                 = "CONTINUE/FIX BY MONK33";
            credit.horizontalOverflow   = HorizontalWrapMode.Overflow;
            credit.verticalOverflow     = VerticalWrapMode.Overflow;

            // MADE BY sits in the bottom-right corner of the Misc canvas. The one-line credit
            // (same font size) is wider than that box, so both lines are right-aligned a little
            // in from the tablet edge and the credit grows left into the empty bottom-centre.
            madeBy.horizontalOverflow = HorizontalWrapMode.Overflow;
            madeBy.verticalOverflow   = VerticalWrapMode.Overflow;
            madeBy.alignment          = TextAnchor.UpperRight;
            credit.alignment          = TextAnchor.UpperRight;
            // In the prefab MADE BY sits behind the canvas plane (z +0.022, other texts are at
            // -0.037), so longer text disappears into the tablet body.
            foreach (var t in new[] { madeBy, credit })
            {
                var lp = t.rectTransform.localPosition;
                t.rectTransform.localPosition = new Vector3(lp.x, lp.y, -0.037f);
            }
            var edgeMargin = new Vector2(-0.04f, 0.03f);
            credit.rectTransform.anchoredPosition += edgeMargin;

            // Credit takes MADE BY's spot at the bottom; MADE BY moves up one line.
            float lineUnits = madeBy.fontSize * 1.15f * Mathf.Max(madeBy.lineSpacing, 0.5f);
            madeBy.rectTransform.anchoredPosition += edgeMargin + new Vector2(0f, lineUnits * madeBy.rectTransform.localScale.y);
        }
    }
}
