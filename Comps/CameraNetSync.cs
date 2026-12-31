using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace YizziCamModV2.Comps
{
    /// <summary>The render-only parts of the camera model (body, handles, lens), for copies.</summary>
    public sealed class CameraModelTemplate
    {
        public enum Role { Body, Handle, Lens }

        struct Part
        {
            public string Name;
            public Mesh Mesh;
            public Material[] Materials;
            public Matrix4x4 ToRoot;
            public Role Role;
        }

        readonly List<Part> _parts = new List<Part>();
        public int Layer { get; private set; }

        public static CameraModelTemplate Capture(Transform root)
        {
            var t = new CameraModelTemplate { Layer = root.gameObject.layer };
            t.Add(root, "Tablet", Role.Body);
            t.Add(root, "Handle", Role.Handle);
            t.Add(root, "Handle2", Role.Handle);
            t.Add(root, "FakeCamera", Role.Lens);
            return t;
        }

        void Add(Transform root, string child, Role role)
        {
            var tf = root.Find(child);
            if (tf == null) return;
            foreach (var mr in tf.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                _parts.Add(new Part
                {
                    Name = mr.name,
                    Mesh = mf.sharedMesh,
                    Materials = mr.sharedMaterials,
                    ToRoot = root.worldToLocalMatrix * mr.transform.localToWorldMatrix,
                    Role = role,
                });
            }
        }

        public bool HasBody => _parts.Exists(p => p.Role == Role.Body);

        public GameObject Build(string name, out Renderer body, out List<Renderer> handles, out List<Renderer> lens)
        {
            var root = new GameObject(name) { layer = Layer };
            body = null;
            handles = new List<Renderer>();
            lens = new List<Renderer>();
            foreach (var p in _parts)
            {
                var go = new GameObject(p.Name) { layer = Layer };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = p.ToRoot.GetColumn(3);
                go.transform.localRotation = p.ToRoot.rotation;
                go.transform.localScale = p.ToRoot.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.Materials;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                switch (p.Role)
                {
                    case Role.Body:   if (body == null) body = mr; break;
                    case Role.Handle: handles.Add(mr); break;
                    default:          lens.Add(mr); break;
                }
            }
            return root;
        }
    }

    /// <summary>
    /// Shows other mod users' camera models. Each player advertises the mod with a player
    /// property; poses go only to players who have it and want to see other cameras.
    /// </summary>
    public class CameraNetSync : MonoBehaviour
    {
        public const byte EventCode = 187;
        const string PropKey = "YizziCam";
        const float SendInterval = 0.125f;
        const float KeepAliveInterval = 1f;
        const float HiddenKeepAlive = 3f;
        const float StaleAfter = 4f;
        const float ForgetAfter = 30f;
        const float MaxDistanceFromOwner = 25f;
        const int MaxEventsPerSecond = 30;

        public static CameraNetSync Instance { get; private set; }

        CameraModelTemplate _template;
        readonly Dictionary<int, Remote> _remotes = new Dictionary<int, Remote>();
        readonly List<int> _targets = new List<int>();
        readonly List<int> _toRemove = new List<int>();
        readonly float[] _sendBuf = new float[10];
        float[] _lastSent;
        float _nextSend, _lastSendTime, _nextHousekeeping;
        string _advertised, _room;

        sealed class Remote
        {
            public GameObject Go;
            public CameraModelSkin Skin;
            public Vector3 Pos, TargetPos;
            public Quaternion Rot = Quaternion.identity, TargetRot = Quaternion.identity;
            public float Scale, TargetScale;
            public bool Visible, HasPose, Near;
            public float NextNearCheck;
            public CamTheme Theme;
            public float LastReceived;
            public float WindowStart;
            public int WindowCount;
        }

        public void Init(CameraModelTemplate template)
        {
            _template = template;
        }

        void Awake() => Instance = this;

        void OnEnable()
        {
            if (PhotonNetwork.NetworkingClient != null)
                PhotonNetwork.NetworkingClient.EventReceived += OnEvent;
        }

        void OnDisable()
        {
            if (PhotonNetwork.NetworkingClient != null)
                PhotonNetwork.NetworkingClient.EventReceived -= OnEvent;
            ClearRemotes();
        }

        void Update()
        {
            var cc = CameraController.Instance;
            if (cc == null || _template == null) return;
            if (!PhotonNetwork.InRoom)
            {
                if (_remotes.Count > 0) ClearRemotes();
                _room = null;
                _lastSent = null;
                return;
            }

            string room = PhotonNetwork.CurrentRoom?.Name;
            if (room != _room)
            {
                ClearRemotes();
                _room = room;
                _lastSent = null;
            }

            Advertise(cc);
            if (Time.unscaledTime >= _nextSend)
            {
                _nextSend = Time.unscaledTime + SendInterval;
                SendPose(cc);
            }
            UpdateRemotes(cc);
        }

        void Advertise(CameraController cc)
        {
            string value = PluginInfo.Version + (cc.seeOtherCams ? ";1" : ";0");
            var me = PhotonNetwork.LocalPlayer;
            if (me == null) return;
            if (value == _advertised && me.CustomProperties.TryGetValue(PropKey, out var cur) && (cur as string) == value)
                return;
            me.SetCustomProperties(new Hashtable { { PropKey, value } });
            _advertised = value;
        }

        static bool WantsCameras(Player p)
        {
            if (p == null || p.IsLocal) return false;
            return p.CustomProperties.TryGetValue(PropKey, out var v) && v is string s && !s.EndsWith(";0");
        }

        void SendPose(CameraController cc)
        {
            _targets.Clear();
            foreach (var p in PhotonNetwork.PlayerListOthers)
                if (WantsCameras(p)) _targets.Add(p.ActorNumber);
            if (_targets.Count == 0) { _lastSent = null; return; }

            var tablet = cc.CameraTablet != null ? cc.CameraTablet.transform : null;
            bool visible = cc.showMyCam && cc.CameraModelVisible && tablet != null;
            if (visible)
            {
                var pos = tablet.position;
                var rot = tablet.rotation;
                _sendBuf[0] = pos.x; _sendBuf[1] = pos.y; _sendBuf[2] = pos.z;
                _sendBuf[3] = rot.x; _sendBuf[4] = rot.y; _sendBuf[5] = rot.z; _sendBuf[6] = rot.w;
                _sendBuf[7] = tablet.lossyScale.x;
            }
            else
            {
                for (int i = 0; i < 8; i++) _sendBuf[i] = 0f;
            }
            _sendBuf[8] = (int)cc.EffectiveCamTheme;
            _sendBuf[9] = visible ? 1f : 0f;

            bool changed = _lastSent == null || Changed(_lastSent, _sendBuf);
            float since = Time.unscaledTime - _lastSendTime;
            if (!changed && since < (visible ? KeepAliveInterval : HiddenKeepAlive)) return;

            bool stateFlip = _lastSent == null || _lastSent[9] != _sendBuf[9] || _lastSent[8] != _sendBuf[8];
            var data = (float[])_sendBuf.Clone();
            var options = new RaiseEventOptions { TargetActors = _targets.ToArray() };
            PhotonNetwork.RaiseEvent(EventCode, data, options,
                stateFlip ? SendOptions.SendReliable : SendOptions.SendUnreliable);
            _lastSent = data;
            _lastSendTime = Time.unscaledTime;
        }

        static bool Changed(float[] a, float[] b)
        {
            if (a[9] != b[9] || a[8] != b[8]) return true;
            var pa = new Vector3(a[0], a[1], a[2]);
            var pb = new Vector3(b[0], b[1], b[2]);
            if ((pa - pb).sqrMagnitude > 0.0001f) return true;
            float dot = Mathf.Abs(a[3] * b[3] + a[4] * b[4] + a[5] * b[5] + a[6] * b[6]);
            if (dot < 0.99995f) return true;
            return Mathf.Abs(a[7] - b[7]) > 0.001f;
        }

        void OnEvent(EventData ev)
        {
            if (ev.Code != EventCode) return;
            try { Receive(ev.Sender, ev.CustomData as float[]); }
            catch { }
        }

        void Receive(int sender, float[] d)
        {
            if (d == null || d.Length < 10 || !PhotonNetwork.InRoom) return;
            if (PhotonNetwork.LocalPlayer != null && sender == PhotonNetwork.LocalPlayer.ActorNumber) return;
            var player = PhotonNetwork.CurrentRoom?.GetPlayer(sender);
            if (player == null) return;
            for (int i = 0; i < 10; i++)
                if (float.IsNaN(d[i]) || float.IsInfinity(d[i])) return;

            if (!_remotes.TryGetValue(sender, out var r))
            {
                r = new Remote();
                _remotes[sender] = r;
            }

            float now = Time.unscaledTime;
            if (now - r.WindowStart > 1f) { r.WindowStart = now; r.WindowCount = 0; }
            if (++r.WindowCount > MaxEventsPerSecond) return;

            r.LastReceived = now;
            int themeIdx = Mathf.RoundToInt(d[8]);
            var theme = themeIdx >= 0 && themeIdx < CamThemes.Count ? (CamTheme)themeIdx : CamTheme.None;
            if (theme == CamTheme.Owner && !CamThemes.IsOwnerId(player.UserId)) theme = CamTheme.None;
            r.Theme = theme;
            r.Visible = d[9] > 0.5f;
            if (!r.Visible) return;

            var rot = new Quaternion(d[3], d[4], d[5], d[6]);
            float mag = Mathf.Sqrt(rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w);
            if (mag < 0.5f) { r.Visible = false; return; }
            rot = new Quaternion(rot.x / mag, rot.y / mag, rot.z / mag, rot.w / mag);
            r.TargetPos = new Vector3(d[0], d[1], d[2]);
            r.TargetRot = rot;
            r.TargetScale = Mathf.Clamp(d[7], 0.01f, 1.2f);
            if (!r.HasPose)
            {
                r.Pos = r.TargetPos; r.Rot = r.TargetRot; r.Scale = r.TargetScale;
                r.HasPose = true;
            }
        }

        void UpdateRemotes(CameraController cc)
        {
            float now = Time.unscaledTime;
            bool housekeeping = now >= _nextHousekeeping;
            if (housekeeping) _nextHousekeeping = now + 1f;
            _toRemove.Clear();

            foreach (var kv in _remotes)
            {
                int actor = kv.Key;
                var r = kv.Value;
                if (housekeeping && (PhotonNetwork.CurrentRoom?.GetPlayer(actor) == null || now - r.LastReceived > ForgetAfter))
                {
                    _toRemove.Add(actor);
                    continue;
                }

                bool show = cc.seeOtherCams && r.Visible && r.HasPose && now - r.LastReceived < StaleAfter;
                if (show && now >= r.NextNearCheck)
                {
                    r.Near = NearOwner(actor, r.TargetPos);
                    r.NextNearCheck = now + 0.5f;
                }
                show &= r.Near;

                if (!show)
                {
                    if (r.Go != null && r.Go.activeSelf) r.Go.SetActive(false);
                    continue;
                }

                if (r.Go == null) BuildProxy(actor, r);
                if (r.Go == null) continue;
                if (!r.Go.activeSelf)
                {
                    r.Pos = r.TargetPos; r.Rot = r.TargetRot; r.Scale = r.TargetScale;
                    r.Go.SetActive(true);
                }
                r.Skin.Apply(r.Theme);

                float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
                if ((r.Pos - r.TargetPos).sqrMagnitude > 9f) r.Pos = r.TargetPos;
                r.Pos = Vector3.Lerp(r.Pos, r.TargetPos, k);
                r.Rot = Quaternion.Slerp(r.Rot, r.TargetRot, k);
                r.Scale = Mathf.Lerp(r.Scale, r.TargetScale, k);
                var tf = r.Go.transform;
                tf.SetPositionAndRotation(r.Pos, r.Rot);
                tf.localScale = Vector3.one * r.Scale;
            }

            foreach (int actor in _toRemove)
            {
                DestroyRemote(_remotes[actor]);
                _remotes.Remove(actor);
            }
        }

        // A camera far from its owner's gorilla is not drawn.
        static bool NearOwner(int actor, Vector3 camPos)
        {
            var rig = TabletReport.FindRigForActor(actor);
            if (rig == null) return false;
            return (rig.transform.position - camPos).sqrMagnitude < MaxDistanceFromOwner * MaxDistanceFromOwner;
        }

        void BuildProxy(int actor, Remote r)
        {
            if (!_template.HasBody) return;
            r.Go = _template.Build("YizziRemoteCam_" + actor, out var body, out var handles, out var lens);
            r.Skin = new CameraModelSkin(r.Go.transform, body, handles, lens);
            r.Go.SetActive(false);
        }

        void DestroyRemote(Remote r)
        {
            r.Skin?.Dispose();
            if (r.Go != null) Destroy(r.Go);
            r.Go = null;
            r.Skin = null;
        }

        void ClearRemotes()
        {
            foreach (var r in _remotes.Values) DestroyRemote(r);
            _remotes.Clear();
        }

        void OnDestroy()
        {
            ClearRemotes();
            if (Instance == this) Instance = null;
        }
    }
}
