using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace YizziCamModV2.Comps
{
    public class InputManager : MonoBehaviour
    {
        public static InputManager instance;
        public bool LeftGrip;
        public bool RightGrip;
        public bool LeftTrigger;
        public bool RightTrigger;
        public bool LeftPrimaryButton;
        public bool RightPrimaryButton;
        public bool TeleportCamera;
        /// <summary>0 = F6, 1 = left X/Y, 2 = custom binding.</summary>
        public int summonInputMode = 1;
        public Vector2 GPLeftStick;
        public Vector2 GPRightStick;

        public bool waitingForCustomBind;
        /// <summary>Index into CustomBindNames / polling logic.</summary>
        public int customBindIndex = -1;

        public static readonly string[] CustomBindNames =
        {
            "A BUTTON",       // 0: right primary
            "B BUTTON",       // 1: right secondary
            "X BUTTON",       // 2: left primary
            "Y BUTTON",       // 3: left secondary
            "L GRIP",         // 4
            "R GRIP",         // 5
            "L TRIGGER",      // 6
            "R TRIGGER",      // 7
            "L STICK",        // 8: left stick click
            "R STICK",        // 9: right stick click
        };

        static readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();
        /// <summary>Gorilla Tag resolves these once per frame — not the same as GetDevicesAtXRNode (OpenXR/Steam).</summary>
        static FieldInfo _fLeftCtrlDev;
        static FieldInfo _fRightCtrlDev;

        static UnityEngine.XR.InputDevice GetGorillaPairedDevice(bool leftHand)
        {
            _fLeftCtrlDev ??= typeof(ControllerInputPoller).GetField("leftControllerDevice", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _fRightCtrlDev ??= typeof(ControllerInputPoller).GetField("rightControllerDevice", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var poller = ControllerInputPoller.instance;
            if (poller == null || _fLeftCtrlDev == null || _fRightCtrlDev == null)
                return default;
            object raw = leftHand ? _fLeftCtrlDev.GetValue(poller) : _fRightCtrlDev.GetValue(poller);
            return raw is UnityEngine.XR.InputDevice d ? d : default;
        }

        /// <returns>True if this device reports a thumbstick/zones click (whatever the XR runtime exposes).</returns>
        static bool TryStickClickOnDevice(UnityEngine.XR.InputDevice dev)
        {
            if (!dev.isValid) return false;
            // Standard Unity mappings
            if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool pc) && pc) return true;
            if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondary2DAxisClick, out bool sc) && sc) return true;

            var boolUsages = new List<InputFeatureUsage>();
            if (!dev.TryGetFeatureUsages(boolUsages)) return false;

            foreach (var u in boolUsages)
            {
                if (u.type != typeof(bool)) continue;
                var n = u.name;
                if (n.IndexOf("2DAxisClick", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("AxisClick", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("thumbstick", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("joystick", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                try
                {
                    if (dev.TryGetFeatureValue(new InputFeatureUsage<bool>(n), out bool v) && v)
                        return true;
                }
                catch { /* ignore malformed usage reads */ }
            }

            return false;
        }

        void Start()
        {
            instance = this;
            customBindIndex = PlayerPrefs.GetInt("YizziCustomBind", -1);
        }

        void Update()
        {
            LeftGrip = ControllerInputPoller.instance.leftGrab;
            RightGrip = ControllerInputPoller.instance.rightGrab;
            LeftPrimaryButton = ControllerInputPoller.instance.leftControllerPrimaryButton;
            RightPrimaryButton = ControllerInputPoller.instance.rightControllerPrimaryButton;
            LeftTrigger = ControllerInputPoller.instance.leftControllerIndexFloat > 0.5f;
            RightTrigger = ControllerInputPoller.instance.rightControllerIndexFloat > 0.5f;

            if (waitingForCustomBind)
            {
                TeleportCamera = false;
                ListenForCustomBind();
                return;
            }
            _listenPrimed = false;

            TeleportCamera = summonInputMode == 0
                ? Keyboard.current != null && Keyboard.current.f6Key.isPressed
                : summonInputMode == 1
                    ? ControllerInputPoller.instance.leftControllerPrimaryButton
                    : CheckCustomBind();

            if (Gamepad.current != null)
            {
                GPLeftStick = Gamepad.current.leftStick.ReadValue();
                GPRightStick = Gamepad.current.rightStick.ReadValue();
            }
        }

        bool ReadButton(int idx)
        {
            switch (idx)
            {
                case 0: return ControllerInputPoller.instance.rightControllerPrimaryButton;
                case 1: return ControllerInputPoller.instance.rightControllerSecondaryButton;
                case 2: return ControllerInputPoller.instance.leftControllerPrimaryButton;
                case 3: return ControllerInputPoller.instance.leftControllerSecondaryButton;
                case 4: return ControllerInputPoller.instance.leftGrab;
                case 5: return ControllerInputPoller.instance.rightGrab;
                case 6: return ControllerInputPoller.instance.leftControllerIndexFloat > 0.5f;
                case 7: return ControllerInputPoller.instance.rightControllerIndexFloat > 0.5f;
                case 8: return ReadStickClick(true);
                case 9: return ReadStickClick(false);
                default: return false;
            }
        }

        // On SteamVR the game reads every button through its SteamVR actions and the Unity XR
        // devices report nothing; the game's action set already defines the stick clicks
        // (gorillaTag_Left/RightJoystickClick). Read via reflection: SteamVR_Actions.dll isn't
        // referenced and isn't present on every platform.
        static bool _steamClickResolved;
        static PropertyInfo _steamLeftClick, _steamRightClick;
        static MethodInfo _steamGetState;
        static object _steamSrcLeft, _steamSrcRight;

        static void ResolveSteamStickClick()
        {
            _steamClickResolved = true;
            try
            {
                System.Type actions = null, sources = null;
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    actions ??= asm.GetType("SteamVR_Actions") ?? asm.GetType("Valve.VR.SteamVR_Actions");
                    sources ??= asm.GetType("Valve.VR.SteamVR_Input_Sources") ?? asm.GetType("SteamVR_Input_Sources");
                }
                if (actions == null || sources == null) return;
                const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
                _steamLeftClick  = actions.GetProperty("gorillaTag_LeftJoystickClick", flags);
                _steamRightClick = actions.GetProperty("gorillaTag_RightJoystickClick", flags);
                if (_steamLeftClick == null || _steamRightClick == null) return;
                _steamGetState = _steamLeftClick.PropertyType.GetMethod("GetState", new[] { sources });
                _steamSrcLeft  = System.Enum.Parse(sources, "LeftHand");
                _steamSrcRight = System.Enum.Parse(sources, "RightHand");
            }
            catch { _steamGetState = null; }
        }

        static bool TrySteamStickClick(bool leftHand)
        {
            if (!_steamClickResolved) ResolveSteamStickClick();
            if (_steamGetState == null) return false;
            try
            {
                var action = (leftHand ? _steamLeftClick : _steamRightClick).GetValue(null);
                return action != null
                    && _steamGetState.Invoke(action, new[] { leftHand ? _steamSrcLeft : _steamSrcRight }) is bool b && b;
            }
            catch
            {
                _steamGetState = null; // SteamVR not running — stop trying
                return false;
            }
        }

        static bool ReadStickClick(bool leftHand)
        {
            if (TrySteamStickClick(leftHand))
                return true;

            // Same InputDevices GT uses — GetDevicesAtXRNode often misses stick click on PC OpenXR
            if (TryStickClickOnDevice(GetGorillaPairedDevice(leftHand)))
                return true;

            _xrDevices.Clear();
            InputDevices.GetDevicesAtXRNode(leftHand ? XRNode.LeftHand : XRNode.RightHand, _xrDevices);
            foreach (var dev in _xrDevices)
            {
                if (TryStickClickOnDevice(dev))
                    return true;
            }

            try
            {
                var ctrl = leftHand
                    ? UnityEngine.InputSystem.XR.XRController.leftHand
                    : UnityEngine.InputSystem.XR.XRController.rightHand;
                if (ctrl != null)
                {
                    foreach (var name in new[] { "thumbstickClicked", "joystickClicked", "trackpadClicked",
                                                 "primary2DAxisClick", "secondary2DAxisClick" })
                    {
                        var click = ctrl.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>(name);
                        if (click != null && click.isPressed) return true;
                    }
                }
            }
            catch { }

            return false;
        }
        // Buttons already held when listening began (e.g. the grip holding the tablet, or the
        // trigger of the hand that pressed the button). Ignored until released, otherwise
        // they'd be captured on the first frame and a stick click could never be bound.
        readonly bool[] _heldAtListenStart = new bool[10];
        bool _listenPrimed;

        void ListenForCustomBind()
        {
            if (!_listenPrimed)
            {
                for (int i = 0; i < _heldAtListenStart.Length; i++)
                    _heldAtListenStart[i] = ReadButton(i);
                _listenPrimed = true;
                return;
            }

            // Stick clicks first: clicking a stick can also brush the face buttons.
            int[] order = { 8, 9, 0, 1, 2, 3, 4, 5, 6, 7 };
            foreach (int i in order)
            {
                bool down = ReadButton(i);
                if (_heldAtListenStart[i])
                {
                    if (!down) _heldAtListenStart[i] = false;
                    continue;
                }
                if (down)
                {
                    _listenPrimed = false;
                    customBindIndex = i;
                    PlayerPrefs.SetInt("YizziCustomBind", i);
                    PlayerPrefs.Save();
                    waitingForCustomBind = false;

                    if (CameraController.Instance != null && CameraController.Instance.GenSummonText != null)
                        CameraController.Instance.GenSummonText.text = "KEY:" + CustomBindNames[i];
                    return;
                }
            }
        }

        bool CheckCustomBind()
        {
            if (customBindIndex < 0 || customBindIndex >= CustomBindNames.Length) return false;
            return ReadButton(customBindIndex);
        }

        public string GetCustomBindLabel()
        {
            if (waitingForCustomBind) return "KEY:PRESS...";
            if (customBindIndex >= 0 && customBindIndex < CustomBindNames.Length)
                return "KEY:" + CustomBindNames[customBindIndex];
            return "KEY:CUSTOM";
        }
    }
}
