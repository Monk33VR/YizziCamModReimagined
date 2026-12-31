using System.Collections.Generic;
using GorillaNetworking;
using UnityEngine;
using UnityEngine.UI;

namespace YizziCamModV2.Comps
{
    /// <summary>
    /// Mirrors Gorilla stump wardrobe lists (<c>CosmeticsController</c> unlock arrays). Applies with
    /// <see cref="CosmeticsController.PressWardrobeItemButton" /> so cosmetics persist like the real wardrobe.
    /// </summary>
    public class TabletWardrobe : MonoBehaviour
    {
        public static TabletWardrobe Instance { get; private set; }

        readonly string[] CatLabels =
        {
            "HAT", "FACE", "BADGE", "PAW", "FUR", "SHIRT", "PANTS", "ARMS", "BACK", "CHEST", "TAG FX"
        };

        const int CategoryCount = 11;

        int _category;
        int _page;
        bool _pawEquipRightHand = true;

        public Text SummaryText { get; private set; }
        public GameObject HandButtonRoot { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        internal void AttachUi(Text summary, GameObject handRow)
        {
            SummaryText = summary;
            HandButtonRoot = handRow;
            RefreshDisplay();
        }

        public void TogglePawSide()
        {
            if (_category != 3)
                return;
            _pawEquipRightHand = !_pawEquipRightHand;
            RefreshDisplay();
        }

        public void CycleCategory(int delta)
        {
            var cc = CosmeticsController.instance;
            if (cc == null)
                return;

            var start = _category;
            for (var step = 0; step < CategoryCount; step++)
            {
                _category = ((_category + delta) % CategoryCount + CategoryCount) % CategoryCount;
                var list = GetList(cc, _category);
                if (list != null && list.Count > 0)
                {
                    _page = 0;
                    ClampPage(cc);
                    RefreshDisplay();
                    return;
                }
            }

            _category = start;
            ClampPage(cc);
            RefreshDisplay();
        }

        public void CyclePage(int delta)
        {
            var cc = CosmeticsController.instance;
            if (cc == null)
                return;
            var list = GetList(cc, _category);
            if (list == null || list.Count == 0)
            {
                RefreshDisplay();
                return;
            }

            var maxPage = Mathf.Max(0, (list.Count - 1) / 3);
            _page = Mathf.Clamp(_page + delta, 0, maxPage);
            RefreshDisplay();
        }

        public void EquipSlot(int slotIndexInPage)
        {
            if (slotIndexInPage < 0 || slotIndexInPage > 2)
                return;
            var cc = CosmeticsController.instance;
            if (cc == null)
                return;

            var list = GetList(cc, _category);
            if (list == null || list.Count == 0)
                return;

            var idx = _page * 3 + slotIndexInPage;
            if (idx < 0 || idx >= list.Count)
                return;

            var item = list[idx];
            if (item.isNullItem || string.IsNullOrEmpty(item.itemName))
                return;

            var isLeftHand = _category == 3 && !_pawEquipRightHand;
            cc.PressWardrobeItemButton(item, isLeftHand, false);
            RefreshDisplay();
        }

        public void ScrollOutfit(bool forward)
        {
            var cc = CosmeticsController.instance;
            if (cc == null || !CosmeticsController.CanScrollOutfits())
                return;
            if (!OutfitColorWouldSync(cc, forward))
            {
                if (SummaryText != null)
                    SummaryText.text = "OUTFIT HAS A\nDIFFERENT COLOR\n\nSWITCH IT NEAR A\nWARDROBE SO OTHERS\nSEE THE NEW COLOR";
                return;
            }
            cc.PressWardrobeScrollOutfit(forward);
            RefreshDisplay();
        }

        // Other players only accept a color change while the sender stands near a wardrobe or
        // on the friend-join pad. Switching outfits elsewhere would send the new outfit but keep
        // the old color for everyone else (a fur tinted with the previous outfit's color), so an
        // outfit with a different color is only switched to where the color goes through.
        static readonly System.Reflection.FieldInfo SavedColorsField =
            typeof(CosmeticsController).GetField("savedColors", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.FieldInfo MaxOutfitsField =
            typeof(CosmeticsController).GetField("maxOutfits", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

        static bool OutfitColorWouldSync(CosmeticsController cc, bool forward)
        {
            try
            {
                if (!Photon.Pun.PhotonNetwork.InRoom || ColorChangeAccepted()) return true;
                var colors = SavedColorsField?.GetValue(cc) as Vector3[];
                int max = MaxOutfitsField != null ? (int)MaxOutfitsField.GetValue(null) : -1;
                if (colors == null || max <= 0 || colors.Length < max) return true;
                int cur  = CosmeticsController.SelectedOutfit;
                int next = forward ? (cur + 1) % max : (cur - 1 + max) % max;
                var rig = VRRig.LocalRig;
                if (rig == null) return true;
                Color now = rig.playerColor;
                Vector3 want = colors[next];
                return Mathf.Abs(want.x - now.r) < 0.01f && Mathf.Abs(want.y - now.g) < 0.01f && Mathf.Abs(want.z - now.b) < 0.01f;
            }
            catch { return true; }
        }

        static bool ColorChangeAccepted()
        {
            var me = Photon.Pun.PhotonNetwork.LocalPlayer;
            if (me == null) return true;
            if (CosmeticWardrobeProximityDetector.IsUserNearWardrobe(me.ActorNumber)) return true;
            var pad = GorillaComputer.instance != null ? GorillaComputer.instance.friendJoinCollider : null;
            return pad != null && !string.IsNullOrEmpty(me.UserId) && pad.playerIDsCurrentlyTouching.Contains(me.UserId);
        }

        public void RefreshDisplay()
        {
            var cc = CosmeticsController.instance;
            if (SummaryText == null)
                return;

            if (HandButtonRoot != null)
                HandButtonRoot.SetActive(_category == 3);

            if (cc == null)
            {
                SummaryText.text = "COSMETICS\nNOT READY";
                return;
            }

            var list = GetList(cc, _category);
            if (list == null || list.Count == 0)
            {
                _page = 0;
                SummaryText.text = $"{CatLabels[_category]}\n\n(NO ITEMS)";
                return;
            }

            var maxPage = Mathf.Max(0, (list.Count - 1) / 3);
            _page = Mathf.Clamp(_page, 0, maxPage);

            var lines = $"{CatLabels[_category]}    PAGE {_page + 1}/{maxPage + 1}    x{list.Count}\n";
            for (var s = 0; s < 3; s++)
            {
                var i = _page * 3 + s;
                var label = "---";
                var equipped = false;
                if (i < list.Count)
                {
                    label = TrimName(list[i]);
                    equipped = !list[i].isNullItem && cc.IsCosmeticEquipped(list[i]);
                }
                if (equipped)
                    lines += $"\n<color=green>[{s + 1}] {label}</color>";
                else
                    lines += $"\n[{s + 1}] {label}";
            }

            if (_category == 3)
                lines += _pawEquipRightHand ? "\n\nHAND: RIGHT" : "\n\nHAND: LEFT";
            SummaryText.text = lines;
        }

        void ClampPage(CosmeticsController cc)
        {
            var list = GetList(cc, _category);
            if (list == null || list.Count == 0)
            {
                _page = 0;
                return;
            }

            var maxPage = Mathf.Max(0, (list.Count - 1) / 3);
            _page = Mathf.Clamp(_page, 0, maxPage);
        }

        static string TrimName(CosmeticsController.CosmeticItem item)
        {
            if (item.isNullItem)
                return "---";
            var s = item.overrideDisplayName;
            if (string.IsNullOrEmpty(s))
                s = item.displayName;
            if (string.IsNullOrEmpty(s))
                s = item.itemName;
            if (string.IsNullOrEmpty(s))
                return "---";
            return s.Length <= 14 ? s : s.Substring(0, 13) + ">";
        }

        static List<CosmeticsController.CosmeticItem> GetList(CosmeticsController cc, int catIndex)
        {
            return catIndex switch
            {
                0 => cc.unlockedHats,
                1 => cc.unlockedFaces,
                2 => cc.unlockedBadges,
                3 => cc.unlockedPaws,
                4 => cc.unlockedFurs,
                5 => cc.unlockedShirts,
                6 => cc.unlockedPants,
                7 => cc.unlockedArms,
                8 => cc.unlockedBacks,
                9 => cc.unlockedChests,
                10 => cc.unlockedTagFX,
                _ => null
            };
        }
    }
}
