using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YizziCamModV2.Comps;

namespace YizziCamModV2
{
    public partial class CameraController
    {
        // ── Camera model: size, sharing, holiday themes, owner model, update prompt ──
        public const float CamModelScaleMin  = 0.5f;
        public const float CamModelScaleMax  = 2f;
        public const float CamModelScaleStep = 0.1f;

        public float    camModelScale  = 1f;
        public bool     seeOtherCams   = true;
        public bool     showMyCam      = true;
        public CamTheme camThemeChoice = CamTheme.None;
        public bool     camThemeAuto   = true;

        public GameObject CameraModelPage;
        public GameObject UpdatePage;
        Text GenCamModelText;
        Text _cmSizeText, _cmSeeLabel, _cmShowLabel, _cmThemeText, _cmAutoLabel, _cmInfoText, _updText;

        CameraModelSkin _localSkin;
        CamTheme _dateTheme = CamTheme.None;
        bool  _localOwner;
        float _nextThemeCheck;
        float _nextOwnerTextPass;
        bool  _updatePromptDone;
        readonly Dictionary<Graphic, Color> _ownerTextColors = new Dictionary<Graphic, Color>();
        readonly List<Graphic> _ownerTextBuf = new List<Graphic>();

        /// <summary>Whether the camera model is drawn right now (it is hidden in first person).</summary>
        public bool CameraModelVisible
        {
            get
            {
                var body = meshRenderers.Count > 0 ? meshRenderers[0] : null;
                return CameraTablet != null && CameraTablet.activeInHierarchy && body != null && body.enabled;
            }
        }

        public bool LocalIsOwner => _localOwner;

        public CamTheme EffectiveCamTheme
        {
            get
            {
                if (camThemeAuto) return _localOwner ? CamTheme.Owner : _dateTheme;
                if (camThemeChoice == CamTheme.Owner && !_localOwner) return CamTheme.None;
                return camThemeChoice;
            }
        }

        void InitCameraModelExtras()
        {
            if (CameraTablet == null || meshRenderers.Count == 0) return;
            var template = CameraModelTemplate.Capture(CameraTablet.transform);

            var handles = new List<Renderer>();
            for (int i = 1; i < meshRenderers.Count; i++)
                if (meshRenderers[i] != null && meshRenderers[i].name.StartsWith("Handle")) handles.Add(meshRenderers[i]);
            var lens = new List<Renderer>();
            if (FakeCameraGO != null) lens.AddRange(FakeCameraGO.GetComponentsInChildren<MeshRenderer>(true));

            _localSkin = new CameraModelSkin(CameraTablet.transform, meshRenderers[0], handles, lens);
            var extras = new List<Renderer>();
            foreach (var b in Buttons)
            {
                var r = b != null ? b.GetComponent<MeshRenderer>() : null;
                if (r != null) extras.Add(r);
            }
            _localSkin.SetOwnerExtras(extras);

            _dateTheme = CamThemes.ForDate(DateTime.Now);
            var sync = gameObject.GetComponent<CameraNetSync>() ?? gameObject.AddComponent<CameraNetSync>();
            sync.Init(template);
            if (gameObject.GetComponent<UpdateChecker>() == null) gameObject.AddComponent<UpdateChecker>();
            SyncCameraModelTexts();
        }

        void UpdateCameraModelExtras()
        {
            if (_localSkin == null) return;
            float now = Time.unscaledTime;
            if (now >= _nextThemeCheck)
            {
                _nextThemeCheck = now + 2f;
                _dateTheme = CamThemes.ForDate(DateTime.Now);
                _localOwner = CamThemes.LocalIsOwner;
            }

            var theme = EffectiveCamTheme;
            if (_localSkin.Applied != theme)
            {
                _localSkin.Apply(theme);
                SyncCameraModelTexts();
            }
            _localSkin.SetVisible(CameraModelVisible);
            UpdateOwnerTextColors(theme == CamTheme.Owner);
            UpdateUpdatePrompt();
        }

        // The owner model's gold tablet uses black text.
        void UpdateOwnerTextColors(bool owner)
        {
            if (!owner)
            {
                if (_ownerTextColors.Count == 0) return;
                foreach (var kv in _ownerTextColors)
                    if (kv.Key != null) kv.Key.color = kv.Value;
                _ownerTextColors.Clear();
                return;
            }
            if (Time.unscaledTime < _nextOwnerTextPass || CameraTablet == null) return;
            _nextOwnerTextPass = Time.unscaledTime + 0.5f;
            CameraTablet.GetComponentsInChildren(true, _ownerTextBuf);
            foreach (var g in _ownerTextBuf)
            {
                if (!(g is Text) && !(g is TMP_Text)) continue;
                if (g.color == Color.black) continue;
                _ownerTextColors[g] = g.color;
                g.color = Color.black;
            }
        }

        // ── Settings ─────────────────────────────────────────────────────────────

        public void SetCamModelScale(float value)
        {
            float old = camModelScale;
            camModelScale = Mathf.Clamp(Mathf.Round(value / CamModelScaleStep) * CamModelScaleStep,
                                        CamModelScaleMin, CamModelScaleMax);
            // A held tablet keeps its parent-relative scale, so resize it here.
            if (CameraTablet != null && CameraTablet.transform.parent != null && old > 0f && !Mathf.Approximately(old, camModelScale))
                CameraTablet.transform.localScale *= camModelScale / old;
            SyncCameraModelTexts();
        }

        public void StepCamModelScale(int dir) => SetCamModelScale(camModelScale + dir * CamModelScaleStep);

        public void ToggleSeeOtherCams()
        {
            seeOtherCams = !seeOtherCams;
            SyncCameraModelTexts();
        }

        public void ToggleShowMyCam()
        {
            showMyCam = !showMyCam;
            SyncCameraModelTexts();
        }

        public void StepCamTheme(int dir)
        {
            int count = _localOwner ? CamThemes.Count : CamThemes.Count - 1;
            int idx = (int)EffectiveCamTheme;
            if (idx >= count) idx = 0;
            idx = ((idx + dir) % count + count) % count;
            camThemeChoice = (CamTheme)idx;
            camThemeAuto = false;
            SyncCameraModelTexts();
        }

        public void ToggleCamThemeAuto()
        {
            camThemeAuto = !camThemeAuto;
            if (!camThemeAuto) camThemeChoice = EffectiveCamThemeFor(true);
            SyncCameraModelTexts();
        }

        CamTheme EffectiveCamThemeFor(bool auto) => auto ? (_localOwner ? CamTheme.Owner : _dateTheme) : camThemeChoice;

        void WriteCameraModelSettings(Action<string, string> write)
        {
            write("camModelScale", Settings.Num(camModelScale, "F1"));
            write("seeOtherCams", seeOtherCams ? "1" : "0");
            write("showMyCam", showMyCam ? "1" : "0");
            write("camTheme", camThemeChoice.ToString());
            write("camThemeAuto", camThemeAuto ? "1" : "0");
        }

        void ApplyCameraModelSettings(Dictionary<string, string> s)
        {
            if (s.TryGetValue("camModelScale", out var v)) SetCamModelScale(Settings.ParseFloat(v, camModelScale));
            if (s.TryGetValue("seeOtherCams", out v)) seeOtherCams = v == "1";
            if (s.TryGetValue("showMyCam", out v)) showMyCam = v == "1";
            if (s.TryGetValue("camTheme", out v) && CamThemes.TryParse(v, out var t)) camThemeChoice = t;
            if (s.TryGetValue("camThemeAuto", out v)) camThemeAuto = v == "1";
            SyncCameraModelTexts();
        }

        // ── Tablet page ──────────────────────────────────────────────────────────

        public void SyncCameraModelTexts()
        {
            var theme = EffectiveCamTheme;
            if (GenCamModelText != null) GenCamModelText.text = CamThemes.ShortLabel(theme);
            if (_cmSizeText != null) _cmSizeText.text = "SIZE\n" + camModelScale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x";
            if (_cmSeeLabel != null) _cmSeeLabel.text = "SEE\nOTHERS\n" + OnOff(seeOtherCams);
            if (_cmShowLabel != null) _cmShowLabel.text = "SHOW\nMINE\n" + OnOff(showMyCam);
            if (_cmThemeText != null) _cmThemeText.text = CamThemes.Label(theme);
            if (_cmAutoLabel != null) _cmAutoLabel.text = "AUTO\nTHEME\n" + OnOff(camThemeAuto);
            if (_cmInfoText != null)
                _cmInfoText.text = camThemeAuto
                    ? "AUTO: " + CamThemes.ShortLabel(EffectiveCamThemeFor(true)) + " (BY DATE)"
                    : "AUTO OFF - PRESS AUTO TO FOLLOW THE DATE";
        }

        void PopulateCameraModelPage(GameObject page, GameObject btnTemplate)
        {
            //  Y=0.58  [-] SIZE [+]      [SEE OTHERS] [SHOW MINE]
            //  Y=0.32  [<] THEME [>]     [AUTO THEME]
            //  Y=0.10  BACK   AUTO: CHRISTMAS (BY DATE)
            var bp = btnTemplate.transform.localPosition;
            const float btnScale = 0.7f;
            const float r1 = 0.58f, r2 = 0.32f;
            const float minusZ = -0.22f, valueZ = -0.43f, plusZ = -0.64f, tog1Z = -0.92f, tog2Z = -1.20f;

            Text MakeBtn(string name, string label, float y, float z)
            {
                var btn = Instantiate(btnTemplate, page.transform);
                btn.name = name;
                btn.transform.localPosition = bp + new Vector3(0f, y, z);
                btn.transform.localScale    = btnTemplate.transform.localScale * btnScale;
                AddButtonLabel(btn, label);
                var l = btn.GetComponentInChildren<Text>(true);
                if (l != null)
                {
                    l.resizeTextForBestFit = true;
                    l.resizeTextMinSize    = 8;
                    l.resizeTextMaxSize    = TabletWorldButtonFontSize;
                }
                Buttons.Add(btn);
                btn.AddComponent<YzGButton>();
                return l;
            }

            Text MakeValue(float y, float z, float width, int size)
            {
                var t = CreateStatusCanvas(page, btnTemplate, new Vector3(-0.02f, y, z));
                t.transform.parent.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 60f);
                t.fontSize = size;
                t.horizontalOverflow   = HorizontalWrapMode.Wrap;
                t.verticalOverflow     = VerticalWrapMode.Truncate;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize    = 8;
                t.resizeTextMaxSize    = size;
                return t;
            }

            MakeBtn("CMSizeDownBtn", "-", r1, minusZ);
            _cmSizeText = MakeValue(r1, valueZ, 80f, 20);
            MakeBtn("CMSizeUpBtn", "+", r1, plusZ);
            _cmSeeLabel  = MakeBtn("CMSeeOthersBtn", "SEE\nOTHERS", r1, tog1Z);
            _cmShowLabel = MakeBtn("CMShowMineBtn", "SHOW\nMINE", r1, tog2Z);

            MakeBtn("CMThemePrevBtn", "<", r2, minusZ);
            _cmThemeText = MakeValue(r2, valueZ, 80f, 18);
            MakeBtn("CMThemeNextBtn", ">", r2, plusZ);
            _cmAutoLabel = MakeBtn("CMAutoThemeBtn", "AUTO\nTHEME", r2, tog1Z);

            _cmInfoText = MakeValue(0.10f, -0.75f, 260f, 16);
            SyncCameraModelTexts();
        }

        void BuildUpdatePage(GameObject btnTemplate)
        {
            var bp = btnTemplate.transform.localPosition;
            UpdatePage = CreateSubPage(btnTemplate, "UpdatePage", "UpdLaterBtn", "UPDATE AVAILABLE");
            var later = UpdatePage.transform.Find("UpdLaterBtn");
            if (later != null)
            {
                later.localPosition = bp + new Vector3(0f, 0.22f, -0.38f);
                var l = later.GetComponentInChildren<Text>(true);
                if (l != null) l.text = "LATER";
            }

            var yes = Instantiate(btnTemplate, UpdatePage.transform);
            yes.name = "UpdYesBtn";
            yes.transform.localPosition = bp + new Vector3(0f, 0.22f, -1.0f);
            AddButtonLabel(yes, "YES");
            Buttons.Add(yes);
            yes.AddComponent<YzGButton>();

            _updText = CreateStatusCanvas(UpdatePage, btnTemplate, new Vector3(-0.02f, 0.52f, -0.69f));
            _updText.transform.parent.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 80f);
            _updText.fontSize = 24;
            _updText.text = "DOWNLOAD NEW VERSION?";
        }

        void UpdateUpdatePrompt()
        {
            if (_updatePromptDone || UpdatePage == null || MainPage == null || !UpdateChecker.UpdateAvailable) return;
            if (!CameraModelVisible)
            {
                if (UpdatePage.activeSelf) UpdatePage.SetActive(false);
                return;
            }
            if (UpdatePage.activeSelf)
            {
                if (MainPage.activeSelf) MainPage.SetActive(false);
                return;
            }
            if (!AnyTabletPageActive()) return;

            SwitchToMainPage();
            MainPage.SetActive(false);
            if (_updText != null)
                _updText.text = "NEW VERSION v" + UpdateChecker.LatestVersion + "\nDOWNLOAD NEW VERSION?";
            UpdatePage.SetActive(true);
        }

        public void AnswerUpdatePrompt(bool download)
        {
            _updatePromptDone = true;
            if (UpdatePage != null) UpdatePage.SetActive(false);
            SwitchToMainPage();
            if (download) Application.OpenURL(UpdateChecker.LatestUrl);
        }
    }
}
