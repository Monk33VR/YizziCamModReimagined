using System;
using System.Collections;


using UnityEngine;
using UnityEngine.UI;
#pragma warning disable CS0618
namespace YizziCamModV2.Comps
{
    class YzGButton : MonoBehaviour
    {
        // _origLabel: text at the moment Flash() fired (captured fresh each flash).
        // _isFlashing: true from Flash() until the coroutine completes or OnEnable restores.
        // OnEnable only restores when _isFlashing is true — so permanent label changes
        // (e.g. "PIN" → "MUSIC CTRL" via RefreshPinnedShortcutLabel) are never reverted.
        string _origLabel;
        bool   _isFlashing;

        void FlashDone()            => Flash("DONE!");
        void FlashLabel(string msg) => Flash(msg);

        void Flash(string msg)
        {
            var lbl = GetComponentInChildren<Text>(true);
            if (lbl == null) return;
            _origLabel  = lbl.text;   // capture the current label as the restore target
            _isFlashing = true;
            lbl.text    = msg;
            StartCoroutine(RestoreLabel(lbl, 1.4f));
        }

        IEnumerator RestoreLabel(Text lbl, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (lbl != null) lbl.text = _origLabel ?? lbl.text;
            _isFlashing = false;
        }

        void Start()
        {
            this.gameObject.layer = 18;
            ButtonDiag.WriteHeaderOnce(this.gameObject);
        }

        void OnEnable()
        {
            // Only restore if a flash coroutine was killed mid-flight by deactivation
            if (_isFlashing && _origLabel != null)
            {
                var lbl = GetComponentInChildren<Text>(true);
                if (lbl != null) lbl.text = _origLabel;
                _isFlashing = false;
            }
            Invoke("ButtonTimer", 0.3f);
        }
        void OnDisable()
        {
            CameraController.Instance.canbeused = false;
            if (_deletePresses > 0) ResetDelete(GetComponentInChildren<Text>(true));
        }

        // A profile is deleted only on the third press within a few seconds.
        const int   DeletePressesNeeded = 3;
        const float DeletePressWindow   = 3f;
        const string DeleteLabel        = "DEL";
        int       _deletePresses;
        Coroutine _deleteReset;

        void PressDelete(int slot)
        {
            var cc  = CameraController.Instance;
            var lbl = GetComponentInChildren<Text>(true);
            if (_deleteReset != null) { StopCoroutine(_deleteReset); _deleteReset = null; }
            if (!cc.ProfileExists(slot))
            {
                ResetDelete(lbl);
                FlashLabel("EMPTY");
                return;
            }
            _deletePresses++;
            if (_deletePresses >= DeletePressesNeeded)
            {
                ResetDelete(lbl);
                cc.DeleteProfile(slot);
                FlashLabel("DELETED");
                return;
            }
            if (lbl != null) lbl.text = "SURE?\n" + (DeletePressesNeeded - _deletePresses) + " MORE";
            _deleteReset = StartCoroutine(ResetDeleteLater(lbl));
        }

        IEnumerator ResetDeleteLater(Text lbl)
        {
            yield return new WaitForSeconds(DeletePressWindow);
            _deleteReset = null;
            ResetDelete(lbl);
        }

        void ResetDelete(Text lbl)
        {
            _deletePresses = 0;
            if (lbl != null && !_isFlashing) lbl.text = DeleteLabel;
        }
        void ButtonTimer()
        {
            ResolveHands();

            if (!this.enabled)
            {
                CameraController.Instance.canbeused = false;
            }
            CameraController.Instance.canbeused = true;
        }

        // ---- Fingertip-only hand detection --------------------------------------
        // Evidence from BepInEx\YizziButtonDiag.log (2026-08-09) showed exactly what
        // touches a tablet button:
        //
        //   LeftHandTriggerCollider / RightHandTriggerCollider
        //       Small SphereColliders carrying GorillaTriggerColliderHandIndicator.
        //       These are the index-fingertip press colliders, and they are the very
        //       same ones vanilla Gorilla Tag buttons respond to.
        //
        //   GorillaHandClimber
        //       A large collider wrapping the WHOLE hand. Accepting this is what made
        //       it so easy to hit the wrong button, so it is deliberately rejected.
        //
        // We therefore accept only the two fingertip colliders. The indicator-component
        // check remains solely as a fallback for the case where GorillaTagger stops
        // exposing those fields, so a future rename still cannot kill the buttons.

        static GameObject _leftTip, _rightTip;
        static float _nextHandResolve;

        static void ResolveHands()
        {
            if (_leftTip != null && _rightTip != null) return;
            if (Time.unscaledTime < _nextHandResolve) return;   // re-probe at most once a second
            _nextHandResolve = Time.unscaledTime + 1f;

            var gt = GorillaTagger.Instance;
            if (gt == null) return;
            try
            {
                if (_leftTip == null)  _leftTip  = gt.leftHandTriggerCollider;
                if (_rightTip == null) _rightTip = gt.rightHandTriggerCollider;
            }
            catch { /* fields unavailable on this build - fall back to the indicator */ }
        }

        internal static bool IsHandCollider(Collider col, out string reason)
        {
            reason = "none";
            if (col == null) return false;

            // Never let the tablet trigger its own buttons. Its child "Handle" contains
            // the substring "hand", and the tablet gets re-parented under a hand when
            // grabbed, so a root comparison is not enough - test against the tablet.
            var cc = CameraController.Instance;
            if (cc != null && cc.CameraTablet != null && col.transform.IsChildOf(cc.CameraTablet.transform))
            {
                reason = "self-tablet";
                return false;
            }

            ResolveHands();

            GameObject cgo = col.gameObject;

            if (_leftTip  != null && cgo == _leftTip)  { reason = "fingertip-L"; return true; }
            if (_rightTip != null && cgo == _rightTip) { reason = "fingertip-R"; return true; }

            // If GorillaTagger handed us the fingertip references, trust them exclusively.
            // Anything else touching the button is a palm / climber / world collider.
            if (_leftTip != null || _rightTip != null)
            {
                reason = "not-fingertip";
                return false;
            }

            // Fallback only when the references are unavailable.
            if (col.GetComponent<GorillaTriggerColliderHandIndicator>() != null)
            {
                reason = "indicator";
                return true;
            }

            return false;
        }

        void OnTriggerEnter(Collider col)
        {
            string why;
            bool isHand = IsHandCollider(col, out why);
            bool usable = CameraController.Instance != null && CameraController.Instance.canbeused;

            // Logged unconditionally — a REJECTED touch is exactly what we need to see.
            ButtonDiag.LogTrigger(this, col, isHand, usable, why);

            if (usable && isHand)
            {
                CameraController.Instance.canbeused = false;
                Invoke("ButtonTimer", 0.3f);
                switch (this.name)
                {
                    case "BackButton":
                        if (CameraController.Instance.MiscReturnToExtraInsteadOfMain)
                        {
                            CameraController.Instance.MiscReturnToExtraInsteadOfMain = false;
                            CameraController.Instance.MiscPage.SetActive(false);
                            CameraController.Instance.ExtraPage.SetActive(true);
                            CameraController.Instance.SyncExtraPageUnpin();
                        }
                        else
                        {
                            CameraController.Instance.MainPage.SetActive(true);
                            CameraController.Instance.MiscPage.SetActive(false);
                        }
                        break;
                    case "PinButton":
                        // If something is pinned, act as a quick-access shortcut to it.
                        // If nothing is pinned, open the selector to choose what to pin.
                        if (CameraController.Instance.HasPinnedPage)
                        {
                            string pid = PlayerPrefs.GetString(CameraController.ExtraPinPrefKey, "");
                            CameraController.Instance.OpenPinnedShortcutFromMain();
                            // Flash the button so the user sees the action fired
                            if (pid == "LobbyHopBtn" || pid == "SaveSettsBtn")
                                FlashLabel(pid == "LobbyHopBtn" ? "HOPPING!" : "SAVED!");
                        }
                        else
                        {
                            CameraController.Instance.MainPage.SetActive(false);
                            if (CameraController.Instance.PinSelectorPage != null)
                                CameraController.Instance.PinSelectorPage.SetActive(true);
                        }
                        break;
                    case "MainPinnedShortcutBtn":
                        // Always opens the Extra Options grid
                        CameraController.Instance.MainPage.SetActive(false);
                        CameraController.Instance.MiscPage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    case "ExtraMiscBtn":
                        CameraController.Instance.OpenMiscFromExtraPage();
                        CameraController.Instance.LastOpenPage = "misc";
                        break;
                    case "ExtraBackButton":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        CameraController.Instance.LastOpenPage = "";
                        break;
                    // ── Pin Selector Page buttons ─────────────────────────────────────
                    case "PSCancelButton":
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_WeatherTimeBtn":
                        CameraController.Instance.PinExtraChoice("WeatherTimeBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_CameraClipBtn":
                        CameraController.Instance.PinExtraChoice("CameraClipBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_GeneralBtn":
                        CameraController.Instance.PinExtraChoice("GeneralBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_SaveSettsBtn":
                        CameraController.Instance.PinExtraChoice("SaveSettsBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_LobbyHopBtn":
                        CameraController.Instance.PinExtraChoice("LobbyHopBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_WardrobeBtn":
                        CameraController.Instance.PinExtraChoice("GridBtn_1_1");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_ReportBtn":
                        CameraController.Instance.PinExtraChoice("GridBtn_1_2");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_MiscBtn":
                        CameraController.Instance.PinExtraChoice("ExtraMiscBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "PS_MusicBtn":
                        CameraController.Instance.PinExtraChoice("MusicBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    // ── Sub-page UNPIN button ─────────────────────────────────────────
                    case "UnpinButton":
                        this.transform.parent.gameObject.SetActive(false);
                        CameraController.Instance.UnpinExtraChoice();
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    // ── Extra Options page UNPIN (for action-only pins) ───────────────
                    case "ExtraPageUnpinButton":
                        CameraController.Instance.UnpinExtraChoice();
                        if (CameraController.Instance.ExtraPageUnpinButton != null)
                            CameraController.Instance.ExtraPageUnpinButton.SetActive(false);
                        break;
                    case "WeatherTimeBtn":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        CameraController.Instance.WeatherTimePage.SetActive(true);
                        CameraController.Instance.SyncWeatherPageStatusTexts();
                        CameraController.Instance.SyncSubPageUnpin("WeatherTimeBtn");
                        CameraController.Instance.LastOpenPage = "weathertime";
                        break;
                    case "WTBackButton":
                        CameraController.Instance.WeatherTimePage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    case "CameraClipBtn":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        CameraController.Instance.CameraClipPage.SetActive(true);
                        CameraController.Instance.SyncCameraPageTexts();
                        CameraController.Instance.SyncSubPageUnpin("CameraClipBtn");
                        CameraController.Instance.LastOpenPage = "cameraclip";
                        break;
                    case "CCBackButton":
                        CameraController.Instance.CameraClipPage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    case "GeneralBtn":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        CameraController.Instance.GeneralPage.SetActive(true);
                        CameraController.Instance.SyncGeneralPageStatusTexts();
                        CameraController.Instance.SyncSubPageUnpin("GeneralBtn");
                        CameraController.Instance.LastOpenPage = "general";
                        break;
                    case "GenBackButton":
                        CameraController.Instance.GeneralPage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    case "ProfileBtn":
                        CameraController.Instance.GeneralPage.SetActive(false);
                        CameraController.Instance.ProfilePage.SetActive(true);
                        CameraController.Instance.ProfilePage.transform.Find("UnpinButton")?.gameObject.SetActive(false);
                        CameraController.Instance.LastOpenPage = "general"; // restore to general on summon
                        break;
                    case "ProfBackButton":
                        CameraController.Instance.ProfilePage.SetActive(false);
                        CameraController.Instance.GeneralPage.SetActive(true);
                        CameraController.Instance.SyncGeneralPageStatusTexts();
                        CameraController.Instance.LastOpenPage = "general";
                        break;
                    case "CamModelBtn":
                        CameraController.Instance.GeneralPage.SetActive(false);
                        CameraController.Instance.CameraModelPage.SetActive(true);
                        CameraController.Instance.CameraModelPage.transform.Find("UnpinButton")?.gameObject.SetActive(false);
                        CameraController.Instance.SyncCameraModelTexts();
                        CameraController.Instance.LastOpenPage = "general";
                        break;
                    case "CMBackButton":
                        CameraController.Instance.CameraModelPage.SetActive(false);
                        CameraController.Instance.GeneralPage.SetActive(true);
                        CameraController.Instance.SyncGeneralPageStatusTexts();
                        CameraController.Instance.SyncCameraModelTexts();
                        CameraController.Instance.LastOpenPage = "general";
                        break;
                    case "CMSizeDownBtn":
                        CameraController.Instance.StepCamModelScale(-1);
                        break;
                    case "CMSizeUpBtn":
                        CameraController.Instance.StepCamModelScale(1);
                        break;
                    case "CMSeeOthersBtn":
                        CameraController.Instance.ToggleSeeOtherCams();
                        break;
                    case "CMShowMineBtn":
                        CameraController.Instance.ToggleShowMyCam();
                        break;
                    case "CMThemePrevBtn":
                        CameraController.Instance.StepCamTheme(-1);
                        break;
                    case "CMThemeNextBtn":
                        CameraController.Instance.StepCamTheme(1);
                        break;
                    case "CMAutoThemeBtn":
                        CameraController.Instance.ToggleCamThemeAuto();
                        break;
                    case "UpdLaterBtn":
                        CameraController.Instance.AnswerUpdatePrompt(false);
                        break;
                    case "UpdYesBtn":
                        CameraController.Instance.AnswerUpdatePrompt(true);
                        break;
                    case "SaveSettsBtn":
                        {
                            FlashDone();
                            CameraController.Instance.SaveAllSettings(force: true);
                        }
                        break;
                    case "LobbyHopBtn":
                        FlashDone();
                        CameraController.Instance.LobbyHop();
                        break;
                    case "GridBtn_1_1":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        CameraController.Instance.WardrobePage.SetActive(true);
                        TabletWardrobe.Instance?.RefreshDisplay();
                        CameraController.Instance.SyncSubPageUnpin("GridBtn_1_1");
                        CameraController.Instance.LastOpenPage = "wardrobe";
                        break;
                    case "WBBackButton":
                        CameraController.Instance.WardrobePage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    case "GridBtn_1_2":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        CameraController.Instance.ReportPage.SetActive(true);
                        TabletReport.Instance?.Refresh();
                        CameraController.Instance.SyncSubPageUnpin("GridBtn_1_2");
                        CameraController.Instance.LastOpenPage = "report";
                        break;
                    case "RPBackButton":
                        if (TabletReport.Instance != null && TabletReport.Instance.IsInDetail)
                        {
                            TabletReport.Instance.HideDetail();
                        }
                        else
                        {
                            CameraController.Instance.ReportPage.SetActive(false);
                            CameraController.Instance.ExtraPage.SetActive(true);
                            CameraController.Instance.SyncExtraPageUnpin();
                            CameraController.Instance.LastOpenPage = "extra";
                        }
                        break;
                    case "RPDetailBack":
                        TabletReport.Instance?.HideDetail();
                        break;
                    case "RPPreviewBtn":
                        TabletReport.Instance?.CycleDetailView();
                        break;
                    case "RPHateSpeech":
                    case "RPToxicity":
                    case "RPCheating":
                    {
                        var type = this.name == "RPHateSpeech" ? GorillaPlayerLineButton.ButtonType.HateSpeech
                                 : this.name == "RPToxicity"   ? GorillaPlayerLineButton.ButtonType.Toxicity
                                 :                               GorillaPlayerLineButton.ButtonType.Cheating;
                        if (TabletReport.Instance == null || !TabletReport.Instance.IsInDetail) break;
                        if (!TabletReport.Instance.ReportDetailPlayer(type)) FlashLabel("FAILED");
                        break;
                    }
                    case "RPVoiceFocus":
                        if (TabletReport.Instance != null && TabletReport.Instance.IsInDetail)
                            TabletReport.Instance.ToggleVoiceFocus();
                        break;
                    case "RPMute":
                        if (TabletReport.Instance != null && TabletReport.Instance.IsInDetail)
                            TabletReport.Instance.ToggleMute();
                        break;
                    case "RPHideTag":
                        if (TabletReport.Instance != null && TabletReport.Instance.IsInDetail)
                            TabletReport.Instance.ToggleHideTag();
                        break;
                    case "WBCategoryPrevBtn":
                        TabletWardrobe.Instance?.CycleCategory(-1);
                        break;
                    case "WBCategoryNextBtn":
                        TabletWardrobe.Instance?.CycleCategory(1);
                        break;
                    case "WBPagePrevBtn":
                        TabletWardrobe.Instance?.CyclePage(-1);
                        break;
                    case "WBPageNextBtn":
                        TabletWardrobe.Instance?.CyclePage(1);
                        break;
                    case "WBWear1Btn":
                        TabletWardrobe.Instance?.EquipSlot(0);
                        break;
                    case "WBWear2Btn":
                        TabletWardrobe.Instance?.EquipSlot(1);
                        break;
                    case "WBWear3Btn":
                        TabletWardrobe.Instance?.EquipSlot(2);
                        break;
                    case "WBPreviewBtn":
                        WardrobeModelPreview.Instance?.CycleView();
                        break;
                    case "WBHandBtn":
                        TabletWardrobe.Instance?.TogglePawSide();
                        break;
                    case "WBOutPrevBtn":
                        TabletWardrobe.Instance?.ScrollOutfit(false);
                        break;
                    case "WBOutNextBtn":
                        TabletWardrobe.Instance?.ScrollOutfit(true);
                        break;
                    case "GenCamDisBtn":
                    {
                        var _cc = CameraController.Instance;
                        _cc.camDisconnect = !_cc.camDisconnect;
                        UnityEngine.PlayerPrefs.SetInt("YizziCamDis", _cc.camDisconnect ? 1 : 0);
                        UnityEngine.PlayerPrefs.Save();
                        // Turning cam-dis OFF switches to the camera model's own view
                        // (TPV and Follow Player keep running as they are).
                        if (!_cc.camDisconnect && !_cc.tpv && !_cc.fp)
                            _cc.EnterCameraPov();
                        _cc.SyncGeneralPageStatusTexts();
                        break;
                    }
                    case "GenLockSummonBtn":
                        CameraController.Instance.lockSummon = !CameraController.Instance.lockSummon;
                        // If lock summon is turned off while the camera is locked, dismiss it now
                        if (!CameraController.Instance.lockSummon && CameraController.Instance.lockSummonActive)
                        {
                            CameraController.Instance.CMVirtualCamera.enabled = false;
                            CameraController.Instance._tabletExiled = false;
                            CameraController.Instance.lockSummonActive = false;
                            CameraController.Instance.fp = false;
                            CameraController.Instance.tpv = false;
                            CameraController.Instance.fpv = true;
                            CameraController.Instance.ResetTabletCamera();
                            CameraController.Instance.SwitchToMainPage();
                            CameraController.Instance.HideRigForFPV();
                        }
                        if (CameraController.Instance.GenLockSummonText != null)
                            CameraController.Instance.GenLockSummonText.text = CameraController.Instance.lockSummon ? "LOCK SUM:ON" : "LOCK SUM:OFF";
                        break;
                    case "GenWatermarkBtn":
                        {
                            var ui = CameraController.Instance.GetComponent<UI>();
                            ui.showWatermark = !ui.showWatermark;
                            CameraController.Instance.SyncGeneralPageStatusTexts();
                        }
                        break;
                    case "GenHideCamBtn":
                        CameraController.Instance.SetHideCameraModelFromFeed(!CameraController.Instance.hideCameraModelFromFeed);
                        break;
                    case "WBHatViewBtn":
                        CameraController.Instance.ToggleFirstPersonCosmetics();
                        break;
                    case "GenRawRotBtn":
                        CameraController.Instance.fpvRawRotation = !CameraController.Instance.fpvRawRotation;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "GenRollLockBtn":
                        CameraController.Instance.fpvRollLock = !CameraController.Instance.fpvRollLock;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "GenSummonBtn":
                        {
                            int sm = InputManager.instance.summonInputMode;
                            sm = (sm + 1) % 3;
                            InputManager.instance.summonInputMode = sm;
                            if (sm == 2)
                            {
                                InputManager.instance.waitingForCustomBind = true;
                                if (CameraController.Instance.GenSummonText != null)
                                    CameraController.Instance.GenSummonText.text = "KEY:PRESS...";
                            }
                            else
                            {
                                InputManager.instance.waitingForCustomBind = false;
                                string[] sLabels = { "KEY:F6", "KEY:X/Y" };
                                if (CameraController.Instance.GenSummonText != null)
                                    CameraController.Instance.GenSummonText.text = sLabels[sm];
                            }
                        }
                        break;
                    case "GenFpYMinusBtn":
                        CameraController.Instance.fpvOffsetY = Mathf.Round((CameraController.Instance.fpvOffsetY - 0.01f) * 1000f) / 1000f;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "GenFpYPlusBtn":
                        CameraController.Instance.fpvOffsetY = Mathf.Round((CameraController.Instance.fpvOffsetY + 0.01f) * 1000f) / 1000f;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "GenFpZMinusBtn":
                        CameraController.Instance.fpvOffsetZ = Mathf.Round((CameraController.Instance.fpvOffsetZ - 0.01f) * 1000f) / 1000f;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "GenFpZPlusBtn":
                        CameraController.Instance.fpvOffsetZ = Mathf.Round((CameraController.Instance.fpvOffsetZ + 0.01f) * 1000f) / 1000f;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    // ── Profile slots (0-3) ───────────────────────────────────────
                    case "ProfSaveBtn0":
                    case "ProfSaveBtn1":
                    case "ProfSaveBtn2":
                    case "ProfSaveBtn3":
                    {
                        // A saved slot is never overwritten; it has to be deleted first.
                        int slot = this.name[this.name.Length - 1] - '0';
                        if (CameraController.Instance.ProfileExists(slot)) { FlashLabel("DEL\nFIRST"); break; }
                        CameraController.Instance.SaveProfile(slot);
                        FlashDone();
                        break;
                    }
                    case "ProfLoadBtn0": CameraController.Instance.LoadProfile(0); FlashDone(); break;
                    case "ProfLoadBtn1": CameraController.Instance.LoadProfile(1); FlashDone(); break;
                    case "ProfLoadBtn2": CameraController.Instance.LoadProfile(2); FlashDone(); break;
                    case "ProfLoadBtn3": CameraController.Instance.LoadProfile(3); FlashDone(); break;
                    case "ProfDelBtn0":
                    case "ProfDelBtn1":
                    case "ProfDelBtn2":
                    case "ProfDelBtn3":
                        PressDelete(this.name[this.name.Length - 1] - '0');
                        break;

                    // Hide head / cosmetics apply only to the camera feed (see CameraController.BeginFeedHide).
                    case "CamHideHeadBtn":
                        CameraController.Instance.fpvHideHead = !CameraController.Instance.fpvHideHead;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "CamHideFaceCosBtn":
                        CameraController.Instance.fpvHideFaceCosmetics = !CameraController.Instance.fpvHideFaceCosmetics;
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "CamHideFaceOnlyBtn":
                        CameraController.Instance.ToggleHideFaceOnlyCosmetics();
                        break;
                    case "CCToggleBtn":
                        CameraController.Instance.fpvClipping = !CameraController.Instance.fpvClipping;
                        CameraController.Instance.ResetClipState();
                        CameraController.Instance.SyncCameraPageTexts();
                        break;
                    case "CSMinusBtn":
                    case "CSPlusBtn":
                    {
                        var cc = CameraController.Instance;
                        float step = this.name == "CSPlusBtn" ? CameraController.ClipMinSpeedStep : -CameraController.ClipMinSpeedStep;
                        cc.SetClipMinSpeed(cc.clipMinSpeed + step);
                        break;
                    }
                    case "CTMinusBtn":
                    case "CTPlusBtn":
                        CameraController.Instance.StepClipTrail(this.name == "CTPlusBtn" ? 1 : -1);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "MusicBtn":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        if (CameraController.Instance.MusicPage != null)
                        {
                            CameraController.Instance.MusicPage.SetActive(true);
                            CameraController.Instance.RefreshMediaInfo();
                        }
                        CameraController.Instance.SyncSubPageUnpin("MusicBtn");
                        CameraController.Instance.LastOpenPage = "music";
                        break;
                    case "NameTagBtn":
                        CameraController.Instance.ExtraPage.SetActive(false);
                        if (CameraController.Instance.NameTagsPage != null)
                        {
                            CameraController.Instance.NameTagsPage.SetActive(true);
                            CameraController.Instance.SyncNameTagsPageTexts();
                            CameraController.Instance.SyncSubPageUnpin("NameTagBtn");
                        }
                        CameraController.Instance.LastOpenPage = "nametags";
                        break;
                    case "PS_NameTagBtn":
                        CameraController.Instance.PinExtraChoice("NameTagBtn");
                        if (CameraController.Instance.PinSelectorPage != null)
                            CameraController.Instance.PinSelectorPage.SetActive(false);
                        CameraController.Instance.MainPage.SetActive(true);
                        break;
                    case "NTBackButton":
                        if (CameraController.Instance.NameTagsPage != null)
                            CameraController.Instance.NameTagsPage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    // ── Name Tags sub-page toggles ────────────────────────────────────────
                    case "NTMasterBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntEnabled = !ntm.ntEnabled;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTShowNameBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntShowName = !ntm.ntShowName;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTShowPlatBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntShowPlatform = !ntm.ntShowPlatform;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTPlatModeBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntPlatformAsImg = !ntm.ntPlatformAsImg;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTShowFpsBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntShowFps = !ntm.ntShowFps;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTShowPingBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntShowPing = !ntm.ntShowPing;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTShowJoinBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntShowJoin = !ntm.ntShowJoin;
                            ntm.RefreshAllTags();
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTInCamBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.SetHideFromCamera(!ntm.ntHideFromCamera);
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTDistMinusBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntMaxDist = Mathf.Max(4f, ntm.ntMaxDist - 2f);
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTDistPlusBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntMaxDist = Mathf.Min(20f, ntm.ntMaxDist + 2f);
                            CameraController.Instance.SyncNameTagsPageTexts();
                        }
                        break;
                    case "NTFloatMinusBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntFloatHeight = Mathf.Max(0.10f, ntm.ntFloatHeight - 0.05f);
                            CameraController.Instance.SyncNameTagsPageTexts();
                            CameraController.Instance.canbeused = true;
                        }
                        break;
                    case "NTFloatPlusBtn":
                        {
                            var ntm = NameTagManager.Instance;
                            if (ntm == null) break;
                            ntm.ntFloatHeight = Mathf.Min(1.50f, ntm.ntFloatHeight + 0.05f);
                            CameraController.Instance.SyncNameTagsPageTexts();
                            CameraController.Instance.canbeused = true;
                        }
                        break;
                    case "MusicBackButton":
                        if (CameraController.Instance.MusicPage != null)
                            CameraController.Instance.MusicPage.SetActive(false);
                        CameraController.Instance.ExtraPage.SetActive(true);
                        CameraController.Instance.SyncExtraPageUnpin();
                        CameraController.Instance.LastOpenPage = "extra";
                        break;
                    case "MusicPlayPauseBtn":
                        FlashDone();
                        CameraController.Instance.SendMediaKeyPublic(CameraController.MK_PLAY_PAUSE);
                        break;
                    case "MusicPrevBtn":
                        CameraController.Instance.SendMediaKeyPublic(CameraController.MK_PREV);
                        break;
                    case "MusicNextBtn":
                        CameraController.Instance.SendMediaKeyPublic(CameraController.MK_NEXT);
                        break;
                    case "MusicVolDownBtn":
                        CameraController.Instance.SendMediaKeyPublic(CameraController.MK_VOL_DOWN);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "MusicVolUpBtn":
                        CameraController.Instance.SendMediaKeyPublic(CameraController.MK_VOL_UP);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "MusicMuteBtn":
                        FlashDone();
                        CameraController.Instance.SendMediaKeyPublic(CameraController.MK_MUTE);
                        break;
                    case "WTDawnBtn":
                        { var ui = CameraController.Instance.GetComponent<UI>(); ui.timePreset = 0; }
                        BetterDayNightManager.instance.SetTimeOfDay(1);
                        if (CameraController.Instance.WTTimeStatusText != null)
                            CameraController.Instance.WTTimeStatusText.text = "TIME:DAWN";
                        break;
                    case "WTDayBtn":
                        { var ui = CameraController.Instance.GetComponent<UI>(); ui.timePreset = 1; }
                        BetterDayNightManager.instance.SetTimeOfDay(3);
                        if (CameraController.Instance.WTTimeStatusText != null)
                            CameraController.Instance.WTTimeStatusText.text = "TIME:DAY";
                        break;
                    case "WTNightFallBtn":
                        { var ui = CameraController.Instance.GetComponent<UI>(); ui.timePreset = 2; }
                        BetterDayNightManager.instance.SetTimeOfDay(6);
                        if (CameraController.Instance.WTTimeStatusText != null)
                            CameraController.Instance.WTTimeStatusText.text = "TIME:NIGHT FALL";
                        break;
                    case "WTMidnightBtn":
                        { var ui = CameraController.Instance.GetComponent<UI>(); ui.timePreset = 4; }
                        BetterDayNightManager.instance.SetTimeOfDay(8);
                        if (CameraController.Instance.WTTimeStatusText != null)
                            CameraController.Instance.WTTimeStatusText.text = "TIME:MIDNIGHT";
                        break;
                    case "WTClearBtn":
                        { var ui = CameraController.Instance.GetComponent<UI>(); ui.raining = false; }
                        BetterDayNightManager.instance.ClearFixedWeather();
                        if (CameraController.Instance.WTRainStatusText != null)
                            CameraController.Instance.WTRainStatusText.text = "RAIN:CLEAR";
                        break;
                    case "WTRainBtn":
                        { var ui = CameraController.Instance.GetComponent<UI>(); ui.raining = true; }
                        BetterDayNightManager.instance.SetFixedWeather(BetterDayNightManager.WeatherType.Raining);
                        if (CameraController.Instance.WTRainStatusText != null)
                            CameraController.Instance.WTRainStatusText.text = "RAIN:ON";
                        break;
                    case "ControlsButton":
                        CameraController.Instance.PressControlsButton();
                        break;
                    case "SmoothingDownButton":
                        CameraController.Instance.StepSmoothing(-1);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "SmoothingUpButton":
                        CameraController.Instance.StepSmoothing(1);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "TPVButton":
                    {
                        var cc = CameraController.Instance;
                        if (cc.TPVMode == CameraController.TPVModes.BACK)
                        {
                            if (cc.flipped)
                            {
                                cc.flipped = false;
                                cc.ThirdPersonCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                                cc.TabletCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                            }
                        }
                        else if (cc.TPVMode == CameraController.TPVModes.FRONT)
                        {
                            if (!cc.flipped)
                            {
                                cc.flipped = true;
                                cc.ThirdPersonCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                                cc.TabletCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                            }
                        }
                        cc.fp             = false;
                        cc.fpv            = false;
                        cc._fpvFreeTablet = false;
                        cc.tpv            = true;

                        // When cam-dis is OFF, snap the tablet immediately to the TPV spot
                        // so the first frame already shows a correct third-person feed.
                        // When cam-dis is ON, the tablet stays in place — only the lens moves.
                        if (!cc.camDisconnect)
                        {
                            var pivot = cc.followheadrot
                                ? cc.CameraFollower.transform
                                : cc.TPVBodyFollower.transform;
                            cc.CameraTablet.transform.position = cc.TPVMode == CameraController.TPVModes.BACK
                                ? pivot.TransformPoint(new Vector3(0f, 0.2f, -1.0f))
                                : pivot.TransformPoint(new Vector3(0f, 0.2f,  1.0f));
                        }

                        cc.ResetTabletCamera();
                        break;
                    }
                    case "FPVButton":
                        if (CameraController.Instance.flipped)
                        {
                            CameraController.Instance.flipped = false;
                            CameraController.Instance.ThirdPersonCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                            CameraController.Instance.TabletCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                        }
                        CameraController.Instance.CMVirtualCamera.enabled = false;
                        CameraController.Instance.lockSummonActive = false;
                        CameraController.Instance.fp             = false;
                        CameraController.Instance.tpv            = false;
                        CameraController.Instance.fpv            = true;
                        // Reset free-tablet mode so the tablet snaps back to the head
                        // (normal FPV behaviour) when the user re-enters FPV explicitly.
                        CameraController.Instance._fpvFreeTablet = false;
                        if (CameraController.Instance.FakeCameraGO != null)
                            CameraController.Instance.FakeCameraGO.SetActive(true);
                        break;
                    case "FlipCamButton":
                    {
                        var cc = CameraController.Instance;
                        // With cam-dis on and no mode selected the lens tracks the head, which is
                        // first person in practice — Flip should leave that for the camera's view too.
                        bool inCamPov = !(cc.fpv || cc.fp || cc.tpv || cc.lockSummonActive)
                                        && (!cc.camDisconnect || cc.camPov);
                        if (!inCamPov)
                        {
                            cc.EnterCameraPov();
                            break;
                        }

                        cc.ReattachCameras();
                        cc.flipped = !cc.flipped;
                        cc.ThirdPersonCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                        cc.TabletCameraGO.transform.Rotate(0.0f, 180f, 0.0f);
                        cc.ResetCamPovNudge();
                        cc.ResetClipState();
                        break;
                    }
                    case "FovDown":
                        CameraController.Instance.TabletCamera.fieldOfView -= 5f;
                        if (CameraController.Instance.TabletCamera.fieldOfView < 20)
                        {
                            CameraController.Instance.TabletCamera.fieldOfView = 130f;
                            CameraController.Instance.ThirdPersonCamera.fieldOfView = 130f;
                        }
                        CameraController.Instance.ThirdPersonCamera.fieldOfView = CameraController.Instance.TabletCamera.fieldOfView;
                        CameraController.Instance.FovText.text = CameraController.Instance.TabletCamera.fieldOfView.ToString();
                        CameraController.Instance.canbeused = true;
                        break;
                    case "FovUP":
                        CameraController.Instance.TabletCamera.fieldOfView += 5f;
                        if (CameraController.Instance.TabletCamera.fieldOfView > 130)
                        {
                            CameraController.Instance.TabletCamera.fieldOfView = 20f;
                            CameraController.Instance.ThirdPersonCamera.fieldOfView = 20f;
                        }
                        CameraController.Instance.ThirdPersonCamera.fieldOfView = CameraController.Instance.TabletCamera.fieldOfView;
                        CameraController.Instance.FovText.text = CameraController.Instance.TabletCamera.fieldOfView.ToString();
                        CameraController.Instance.canbeused = true;
                        break;
                    case "NearClipDown":
                        CameraController.Instance.StepNearClip(-1);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "NearClipUp":
                        CameraController.Instance.StepNearClip(1);
                        CameraController.Instance.canbeused = true;
                        break;
                    case "FPButton":
                    {
                        var cc = CameraController.Instance;
                        cc.lockSummonActive = false;
                        bool enabling = !cc.fp;
                        cc.fp = enabling;
                        cc.flipped = false;
                        if (enabling)
                        {
                            cc.tpv            = false;
                            cc.fpv            = false;
                            cc._fpvFreeTablet = false;
                            cc.ResetTabletCamera();
                            if (cc.FakeCameraGO != null && !cc.FakeCameraGO.activeSelf)
                                cc.FakeCameraGO.SetActive(true);
                            foreach (var mr in cc.meshRenderers) mr.enabled = true;
                            if (!cc.MainPage.activeSelf) cc.MainPage.SetActive(true);
                        }
                        cc.ResetCamPovNudge();
                        break;
                    }
                    case "MinDistDownButton":
                    case "MinDistUpButton":
                    {
                        var cc = CameraController.Instance;
                        float step = this.name == "MinDistUpButton" ? 0.5f : -0.5f;
                        cc.minDist = Mathf.Clamp(Mathf.Round((cc.minDist + step) * 2f) / 2f,
                            CameraController.FpMinDistMin, CameraController.FpMinDistMax);
                        cc.SyncMiscPageTexts();
                        cc.canbeused = true;
                        break;
                    }
                    case "SpeedUpButton":
                    case "SpeedDownButton":
                    {
                        var cc = CameraController.Instance;
                        int level = Mathf.Clamp(cc.FpSpeedLevel + (this.name == "SpeedUpButton" ? 1 : -1), 1, 10);
                        cc.fpspeed = level / 100f;
                        cc.SyncMiscPageTexts();
                        cc.canbeused = true;
                        break;
                    }
                    case "TPModeDownButton":
                    case "TPModeUpButton":
                        CameraController.Instance.TPVMode = CameraController.Instance.TPVMode == CameraController.TPVModes.BACK
                            ? CameraController.TPVModes.FRONT
                            : CameraController.TPVModes.BACK;
                        CameraController.Instance.SyncMiscPageTexts();
                        break;
                    case "TPRotButton":
                    case "TPRotButton1":
                        CameraController.Instance.followheadrot = !CameraController.Instance.followheadrot;
                        CameraController.Instance.SyncMiscPageTexts();
                        break;
                    default:
                        if (this.name.StartsWith("RPPlayerBtn_"))
                        {
                            var idxStr = this.name.Substring("RPPlayerBtn_".Length);
                            if (int.TryParse(idxStr, out int idx) && TabletReport.Instance != null)
                            {
                                int actor = TabletReport.Instance.GetActorNumberForIndex(idx);
                                if (actor > 0) TabletReport.Instance.ShowDetail(actor);
                            }
                        }
                        break;
                }
            }
        }
    }
}
