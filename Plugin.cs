using System.Collections;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AnyGms
{
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "com.abdulbasit.silksong.anygms";
        public const string NAME = "Any GMS";
        public const string VERSION = "0.5.80";

        internal static ManualLogSource Log;
        internal static Cfg C;
        internal static Plugin Instance;
        internal static void Dbg(string m) { if (C != null && C.DebugLog.Value) Log.LogInfo("[dbg] " + m); }
        static readonly HashSet<int> patched = new HashSet<int>();
        static int changedTotal, fsmTotal;

        /// <summary>For other mods (SilksongRecorder): non-empty while the buff is active in this fight.</summary>
        public static string ActiveTag = "";

        void Awake()
        {
            Log = Logger;
            Instance = this;
            C = new Cfg(Config);
            SceneManager.sceneLoaded += (s, m) => { if (C.Enabled.Value && C.Level.Value > 0f) StartCoroutine(ScanBurst(s.name)); };
            Log.LogInfo($"{NAME} {VERSION} loaded. Enabled={C.Enabled.Value}, Level={C.Level.Value}");
        }

        // The boss objects live in the arena from the start; a few scans after every scene load
        // are enough. Matching by object + FSM name (not scene name) also covers Gods of Pharloom.
        IEnumerator ScanBurst(string scene)
        {
            changedTotal = 0; fsmTotal = 0;
            float[] at = { 0f, 0.3f, 1f, 2f, 4f, 8f };
            float t = 0f;
            foreach (float d in at)
            {
                if (d > t) yield return new WaitForSeconds(d - t);
                t = d;
                Scan();
            }
            if (fsmTotal > 0)
                Log.LogInfo($"Any GMS {VERSION}: scene '{scene}', Level={C.Level.Value}, patched {fsmTotal} FSMs, {changedTotal} numbers changed.");
        }

        static void Scan()
        {
            var tune = new Tune(C.Level.Value, C.Overlap.Value, C.OverlapAttacks.Value, C.EarlyCombos.Value, C.DebugLog.Value, C.Needles.Value, C.NeedleDelay.Value, C.SpikeStorm.Value, C.SpikeFloorsMax.Value, C.SpikeStagger.Value);
            foreach (var pm in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (pm == null || pm.Fsm == null) continue;
                string o = pm.gameObject.name, f = pm.FsmName;
                bool hit =
                    (o == "Silk Boss" && (f == "Attack Control" || f == "Phase Control" || f == "Control" || f == "Stun Control")) ||
                    ((o == "Hand L" || o == "Hand R") && f == "Hand Control") ||
                    (o.StartsWith("Finger Blade") && f == "Control") ||
                    (o.StartsWith("Rubble Field ") && f == "FSM") ||
                    (o.StartsWith("Spike Floor ") && f == "Control") ||
                    (o.StartsWith("Pattern ") && f == "silk_boss_pattern_control");
                if (!hit) continue;
                int id = pm.GetInstanceID();
                if (patched.Contains(id)) continue;
                try
                {
                    int n = Patcher.Apply(pm, tune);
                    patched.Add(id);
                    fsmTotal++; changedTotal += n;
                    ActiveTag = "AnyGms " + VERSION + " L" + C.Level.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                    if (tune.Debug) Log.LogInfo($"patched {o}/{f}: {n} numbers");
                }
                catch (System.Exception e)
                {
                    patched.Add(id);
                    Log.LogError($"Failed to patch {o}/{f}: {e}");
                }
            }
        }
    }
}
