using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Last phase (P6): the spike floors keep coming. Whenever fewer than Max of the six floor sections
    /// are armed, a random idle one gets the vanilla ATTACK event (wind-up, slam, 8 s of spikes), staggered so the
    /// wind-ups never line up. Vanilla telegraphs are untouched, so a new section always warns before it hits.</summary>
    public static class SpikeStorm
    {
        static readonly HashSet<int> started = new HashSet<int>();

        public static void Begin(PlayMakerFSM phase, Tune t)
        {
            if (phase == null || !t.SpikeStorm) return;
            int id = phase.GetInstanceID();
            if (!started.Add(id)) return;
            Plugin.Instance.StartCoroutine(Run(phase, t));
            Plugin.Log.LogInfo($"Any GMS: spike storm on (max {t.SpikeFloorsMax} of 6 floors).");
        }

        static bool Bad(string s, params string[] prefixes)
        {
            if (string.IsNullOrEmpty(s)) return true;
            foreach (var p in prefixes) if (s.StartsWith(p)) return true;
            return false;
        }

        static IEnumerator Run(PlayMakerFSM phase, Tune t)
        {
            var boss = phase.gameObject;
            PlayMakerFSM attack = null, control = null;
            foreach (var f in boss.GetComponents<PlayMakerFSM>())
            { if (f.FsmName == "Attack Control") attack = f; else if (f.FsmName == "Control") control = f; }
            List<PlayMakerFSM> floors = null;
            float next = 0f;
            while (phase != null && boss != null)
            {
                yield return new WaitForSeconds(0.2f);
                if (floors == null)
                {
                    floors = new List<PlayMakerFSM>();
                    foreach (var f in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (f != null && f.FsmName == "Control" && f.gameObject.name.StartsWith("Spike Floor ")) floors.Add(f);
                    if (floors.Count == 0) { floors = null; continue; }
                }
                string ph = phase.ActiveStateName;
                bool p5 = ph == "P5" && Plugin.C.P5SpikeAll.Value;
                if (ph != "P6" && ph != "HP Check 6" && !p5) continue;             // the last phase, and phase 5 when its spike mode is on
                if (attack == null || control == null) continue;
                if (Bad(attack.ActiveStateName, "Dormant", "Init", "Roar", "Attack Stop")) continue;   // not during the phase roar
                if (Bad(control.ActiveStateName, "Dormant", "Intro", "Title", "Begin", "Rerise", "Stun", "Weak Stun", "Bound", "Unbound", "Stunned")) continue; // not while the boss is stunned
                if (Time.time < next) continue;
                int armed = 0; var idle = new List<PlayMakerFSM>();
                foreach (var f in floors)
                {
                    if (f == null) continue;
                    if (f.ActiveStateName == "Idle") idle.Add(f); else armed++;
                }
                int max = (p5 || Plugin.C.LastSpikeAll.Value) ? 6 : t.SpikeFloorsMax;
                if (armed >= max || idle.Count == 0) continue;
                var pick = idle[Random.Range(0, idle.Count)];
                pick.SendEvent("ATTACK");
                next = Time.time + t.SpikeStagger;
                Plugin.Dbg($"spike storm: {pick.gameObject.name} armed ({armed + 1}/{max})");
            }
            started.Remove(phase != null ? phase.GetInstanceID() : 0);
        }
    }
}
