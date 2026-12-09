using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace YizziCamModV2.Comps
{
    /// <summary>
    /// Temporary diagnostics for the "tablet menu renders but no button responds" breakage
    /// introduced by the Gorilla Tag update (Assembly-CSharp rebuilt 2026-08-08).
    ///
    /// Writes a small report to  BepInEx\YizziButtonDiag.log .
    ///
    /// The header is written as soon as the FIRST button spawns, so the report is produced
    /// even if no trigger ever fires — which is itself the key diagnostic:
    ///   * Header present, zero TRIGGER lines  -> colliders never touch (layer / rigidbody / isTrigger)
    ///   * TRIGGER lines with matched=False    -> collider name changed (detection problem)
    ///   * TRIGGER lines with canbeused=False  -> the global debounce flag is wedged
    ///
    /// Self-limiting: deduplicated and capped, so it cannot bloat or spam.
    /// Set <see cref="Enabled"/> to false to silence it entirely.
    /// </summary>
    internal static class ButtonDiag
    {
        /// <summary>Master switch. Safe to leave on: output is capped and deduplicated.</summary>
        public static bool Enabled = true;

        const int MaxTriggerLines = 60;

        static string _path;
        static bool _headerWritten;
        static int _triggerLines;
        static readonly HashSet<string> _seen = new HashSet<string>();

        static string PathFor()
        {
            if (_path != null) return _path;

            try { _path = ModPaths.File("YizziButtonDiag.log"); }
            catch { _path = "YizziButtonDiag.log"; }
            return _path;
        }

        static void Write(string line)
        {
            if (!Enabled) return;
            try { File.AppendAllText(PathFor(), line + Environment.NewLine, Encoding.UTF8); }
            catch { Enabled = false; }   // never let logging break the mod
        }

        static string FullPath(Transform t)
        {
            if (t == null) return "<null>";
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        // GorillaTagger exposes the hand trigger colliders as GameObject, not Collider.
        static void DumpCollider(string label, GameObject go)
        {
            if (go == null) { Write(label + " = NULL"); return; }

            int layer = go.layer;
            var c = go.GetComponent<Collider>();

            Write(string.Format(
                "{0}: name='{1}' layer={2}('{3}') activeInHierarchy={4}",
                label, go.name, layer, LayerMask.LayerToName(layer), go.activeInHierarchy));
            Write("    path       = " + FullPath(go.transform));
            Write("    collider   = " + (c == null
                        ? "NONE (!!)"
                        : c.GetType().Name + " enabled=" + c.enabled + " isTrigger=" + c.isTrigger));
            Write("    indicator  = " + (go.GetComponent<GorillaTriggerColliderHandIndicator>() != null));

            var rb = c != null ? c.attachedRigidbody : go.GetComponentInParent<Rigidbody>();
            Write("    rigidbody  = " + (rb == null
                        ? "NONE (Unity needs a Rigidbody on one side for trigger events!)"
                        : rb.name + " kinematic=" + rb.isKinematic));
        }

        /// <summary>Writes a line verbatim, with NO de-duplication.</summary>
        /// <remarks>
        /// Note() collapses repeats, which is wrong for hierarchy dumps where identical
        /// lines are meaningful (e.g. several buttons with the same component set).
        /// </remarks>
        public static void Raw(string line)
        {
            if (!Enabled) return;
            Write(line);
        }

        /// <summary>Records a one-off note (e.g. an automatic fix-up that was applied).</summary>
        public static void Note(string msg)
        {
            if (!Enabled) return;
            if (!_seen.Add("note:" + msg)) return;   // never repeat the same note
            Write("NOTE: " + msg);
        }

        /// <summary>Dumps the environment once, as soon as the first button exists.</summary>
        public static void WriteHeaderOnce(GameObject button)
        {
            if (_headerWritten || !Enabled) return;
            _headerWritten = true;

            try { File.WriteAllText(PathFor(), string.Empty, Encoding.UTF8); } catch { }

            Write("==== YizziCamMod button diagnostics ====");
            Write("UTC           : " + DateTime.UtcNow.ToString("u"));
            Write("Unity         : " + Application.unityVersion);
            Write("Mod version   : " + PluginInfo.Version);
            Write(string.Empty);

            var gt = GorillaTagger.Instance;
            Write("GorillaTagger.Instance = " + (gt == null ? "NULL" : "ok"));

            GameObject left = null, right = null;
            if (gt != null)
            {
                try { left = gt.leftHandTriggerCollider; } catch (Exception e) { Write("left  read failed: " + e.Message); }
                try { right = gt.rightHandTriggerCollider; } catch (Exception e) { Write("right read failed: " + e.Message); }
                DumpCollider("leftHandTriggerCollider ", left);
                DumpCollider("rightHandTriggerCollider", right);
            }

            Write(string.Empty);
            if (button != null)
            {
                int bl = button.layer;
                Write(string.Format("button '{0}' layer={1}('{2}')", button.name, bl, LayerMask.LayerToName(bl)));

                var bc = button.GetComponent<Collider>();
                Write("button collider = " + (bc == null
                        ? "NONE (!!) - a button with no Collider can never receive OnTriggerEnter"
                        : bc.GetType().Name + " isTrigger=" + bc.isTrigger + " enabled=" + bc.enabled));
                Write("button rigidbody = " + (button.GetComponent<Rigidbody>() == null ? "none" : "present"));

                // Direct test of the "layer collision matrix changed" theory.
                GameObject handRef = left != null ? left : right;
                if (handRef != null)
                {
                    int hl = handRef.layer;
                    bool ignored = Physics.GetIgnoreLayerCollision(bl, hl);
                    Write(string.Format(
                        "Physics.GetIgnoreLayerCollision(button={0}, hand={1}) = {2}{3}",
                        bl, hl, ignored,
                        ignored ? "   <-- ROOT CAUSE: these layers cannot collide" : "   (ok, layers can collide)"));
                }
            }

            Write(string.Empty);
            Write("--- trigger events (deduplicated, max " + MaxTriggerLines + ") ---");
        }

        /// <summary>Logs every collider that enters a button, whether or not it was accepted.</summary>
        public static void LogTrigger(MonoBehaviour button, Collider col, bool matched, bool canBeUsed, string reason)
        {
            if (!Enabled) return;

            if (!_headerWritten && button != null)
                WriteHeaderOnce(button.gameObject);

            if (_triggerLines >= MaxTriggerLines) return;

            int layer = col == null ? -1 : col.gameObject.layer;
            string key = (col == null ? "null" : col.name) + "|" + layer + "|" + matched + "|" + canBeUsed;
            if (!_seen.Add(key)) return;     // only log each distinct situation once

            _triggerLines++;
            Write(string.Format(
                "TRIGGER button='{0}' col='{1}' layer={2}('{3}') matched={4} via={5} canbeused={6}",
                button == null ? "?" : button.name,
                col == null ? "null" : col.name,
                layer, LayerMask.LayerToName(layer),
                matched, reason, canBeUsed));

            if (col != null)
                Write("        path = " + FullPath(col.transform));

            if (_triggerLines == MaxTriggerLines)
                Write("--- cap reached, no further trigger logging ---");
        }
    }
}
