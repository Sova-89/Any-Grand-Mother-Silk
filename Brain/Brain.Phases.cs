using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Phase modes: spike patterns of phase 4, the spike floor of phase 5, the last phase (centre, turns, side rockfall).</summary>
    public partial class GmsBrain
    {
        // ---- last phase mode (P6): the boss hangs low in the centre, no dashes/web/rubble/spikes from the dispatcher, hands fire non-stop,
        //      and between the hand volleys the mod takes its turn: one attack per turn (no standing still, no healing, no static pogo) ----
        System.Collections.Generic.Dictionary<int, float> dashOrig = new System.Collections.Generic.Dictionary<int, float>();
        float p6NeedleT = -99f, p6AtkSince; string p6AtkPrev; bool p6ModTurn = true;
        // one attack of the mod per turn (picked when the turn starts): 0 = combo of two needles from different sides, one after the other
        // (from above and horizontal, in random order), 2 = wave, 3 = pair
        float p6TurnStart; bool p6TurnUsed, p6ComboHorizFirst; int p6TurnKind, p6ComboStep, p6ComboCount = 2; float p6ComboAt;
        public static bool InP6;
        bool P6Turn(int kind) { return p6ModTurn && !p6TurnUsed && p6TurnKind == kind; }
        void SetDash(bool zero)
        {
            var st = atk.Fsm.GetState("Attack Choice"); if (st == null) return;
            foreach (var act in st.Actions)
            {
                var tp = act.GetType(); var fw = tp.GetField("weights"); var fev = tp.GetField("events");
                if (fw == null || fev == null) continue;
                var ws = fw.GetValue(act) as FsmFloat[]; var evs = fev.GetValue(act) as FsmEvent[];
                if (ws == null || evs == null) continue;
                for (int i = 0; i < ws.Length && i < evs.Length; i++)
                {
                    if (evs[i] == null || !evs[i].Name.ToUpper().Contains("DASH")) continue;
                    int key = act.GetHashCode() * 31 + i;
                    if (zero) { if (!dashOrig.ContainsKey(key)) dashOrig[key] = ws[i].Value; ws[i].Value = 0f; }
                    else { float o; if (dashOrig.TryGetValue(key, out o)) { ws[i].Value = o; dashOrig.Remove(key); } }
                }
            }
        }

        // ---- last phase: spike floors that came out stay out (the timer no longer retracts them) ----
        readonly System.Collections.Generic.Dictionary<FsmState, FsmTransition[]> spikeStayOrig = new System.Collections.Generic.Dictionary<FsmState, FsmTransition[]>();
        readonly System.Collections.Generic.Dictionary<Fsm, FsmTransition[]> spikeStayGlobal = new System.Collections.Generic.Dictionary<Fsm, FsmTransition[]>();
        void SpikesStay(bool on)
        {
            if (!on)
            {
                foreach (var kv in spikeStayOrig) if (kv.Key != null) kv.Key.Transitions = kv.Value;
                foreach (var kv in spikeStayGlobal) if (kv.Key != null) kv.Key.GlobalTransitions = kv.Value;
                if (spikeStayOrig.Count > 0) Plugin.Log.LogInfo("Any GMS: spikes: timer restored");
                spikeStayOrig.Clear(); spikeStayGlobal.Clear(); return;
            }
            int n = 0;
            foreach (var f in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None))
            {
                if (f.FsmName != "Control" || !f.gameObject.name.StartsWith("Spike Floor ")) continue;
                // "Spikes Out" loses its timer; in every state the boss's own ATTACK CLEAR (sent before the roar and when its attacks
                // are reset) no longer takes the spikes away. The retreat after the hero was spiked (global HERO SPIKED) stays
                // unless SpikesNoMercy is on.
                bool any = false;
                foreach (var sn in new[] { "Spikes Out", "Tink", "Yank", "Antic", "Attack Delay" })
                {
                    var st = f.Fsm.GetState(sn); if (st == null || spikeStayOrig.ContainsKey(st)) continue;
                    var keep = new System.Collections.Generic.List<FsmTransition>();
                    foreach (var tr in st.Transitions)
                        if (!(tr.EventName == "ATTACK CLEAR" || (sn == "Spikes Out" && tr.EventName == "FINISHED"))) keep.Add(tr);
                    if (keep.Count == st.Transitions.Length) continue;
                    spikeStayOrig[st] = st.Transitions; st.Transitions = keep.ToArray(); any = true;
                }
                if (Plugin.C.SpikesNoMercy.Value && !spikeStayGlobal.ContainsKey(f.Fsm))
                {
                    var keepG = new System.Collections.Generic.List<FsmTransition>();
                    foreach (var tr in f.Fsm.GlobalTransitions) if (tr.EventName != "HERO SPIKED") keepG.Add(tr);
                    if (keepG.Count != f.Fsm.GlobalTransitions.Length) { spikeStayGlobal[f.Fsm] = f.Fsm.GlobalTransitions; f.Fsm.GlobalTransitions = keepG.ToArray(); any = true; }
                }
                if (any) n++;
            }
            Plugin.Log.LogInfo("Any GMS: spikes stay out (" + n + " floors)");
        }

        // ---- phase 5: the whole floor in spikes, no rockfall; and the "spikes stay out" switch for P5 / P6 ----
        bool p5Mode, stayOn;
        static readonly string[] P5Off = { "Can Rubble Attack", "Can Spike Pull" }, P6Off = { "Can Web Strand Attack", "Can Rubble Attack", "Can Spike Pull" };
        void SpikeFloorMode()
        {
            if (Plugin.C == null || ph == null || atk == null) return;
            string s = ph.ActiveStateName ?? "";
            bool p5 = s == "P5" && Plugin.C.P5SpikeAll.Value;
            if (p5 && !p5Mode)
            {
                p5Mode = true;
                try { SpikeStorm.Begin(ph, tune); } catch (System.Exception e) { Plugin.Log.LogError("P5 spikes: " + e); }
                Plugin.Log.LogInfo(Plugin.C.P5SideRubble.Value > 0.5f ? $"Any GMS: phase 5 mode ON (whole floor in spikes, narrow rockfall at both walls, {Plugin.C.P5SideRubble.Value:0.0} wide)" : "Any GMS: phase 5 mode ON (whole floor in spikes, no rockfall)");
            }
            else if (!p5 && p5Mode)
            {
                p5Mode = false; if (!p6Active) SideRubble = false;
                var cr0 = V.B(atk, "Can Rubble Attack"); if (cr0 != null) cr0.Value = true;
                Plugin.Log.LogInfo("Any GMS: phase 5 mode off");
            }
            if (p5Mode)
            {
                // the dispatcher gets neither rockfall nor its own spike pull: the floor is handled by the spike storm
                foreach (var nm in P5Off) { var b = V.B(atk, nm); if (b != null && b.Value) b.Value = false; }
                float sw = Plugin.C.P5SideRubble.Value;
                if (sw > 0.5f)
                {
                    // narrow side columns at the walls (the last phase's side rockfall, thinner): the middle stays free
                    const float lo = 22.5f, hi = 56.5f;
                    SideRubble = true; SideHw = sw * 0.5f; SideLX = lo + SideHw; SideRX = hi - SideHw;
                }
                else
                {
                    FindRubble();
                    if (rf != null) foreach (var f in rf)
                    {
                        if (f == null) continue; string st = f.ActiveStateName ?? "";
                        if (st == "Silk Yank" || st == "Antic" || st == "Set Attack" || st == "Set Attack Long") { f.Fsm.SetState("Idle"); Plugin.Dbg("phase 5: rockfall cancelled (" + f.gameObject.name + ")"); }
                    }
                }
            }
            P6Hands = p6Active && Plugin.C.LastBusyMax.Value >= 0;
            bool want = (p6Active && Plugin.C.LastSpikesStay.Value) || (p5Mode && Plugin.C.P5SpikesStay.Value);
            if (want != stayOn) { stayOn = want; try { SpikesStay(want); } catch (System.Exception e) { Plugin.Log.LogError("SpikesStay: " + e); } }
        }
        void LastPhase()
        {
            if (Plugin.C == null || !Plugin.C.LastPhaseMode.Value) { p6Active = false; SideRubble = false; return; }
            if (ph == null || atk == null) { p6Active = false; SideRubble = false; return; }
            bool p6 = ph.ActiveStateName == "P6";
            if (!p6)
            {
                if (p6Active) { try { SetDash(false); } catch { } p6Active = false; Plugin.Dbg("last phase mode: off"); }
                SideRubble = false;
                return;
            }
            if (!p6Active) { p6Active = true; try { SetDash(true); } catch (System.Exception e) { Plugin.Log.LogError("SetDash: " + e); } Plugin.Log.LogInfo("Any GMS: last phase mode ON (centre, no dash/web/rubble, turns of " + Plugin.C.LastTurn.Value.ToString("0.0") + " s)"); }
            // permanent rockfall on both sides, only the centre stays free
            {
                float cx = Plugin.C.LastX.Value, cw = Plugin.C.LastCenterWidth.Value, lo = 22.5f, hi = 56.5f;
                float gl = cx - cw * 0.5f, gr = cx + cw * 0.5f;
                SideRubble = Plugin.C.LastSideRubble.Value && gl - lo > 2f && hi - gr > 2f;
                SideLX = (lo + gl) * 0.5f; SideRX = (gr + hi) * 0.5f; SideHw = Mathf.Min(gl - lo, hi - gr) * 0.5f;
            }
            // dispatcher: only hands
            foreach (var nm in P6Off) { var b = V.B(atk, nm); if (b != null && b.Value) b.Value = false; }
            var at = V.F(atk, "Attack Time");
            // turns: a hand volley of the boss, then LastTurn seconds of the mod's needles (one attack per turn), then the hands again
            if (at != null) at.Value = Plugin.C.LastTurn.Value;
            string atNow = atk.ActiveStateName ?? "";
            bool early = Plugin.C.LastComboOverlap.Value;
            bool turnSt = atNow == "Idle" || (early && atNow.StartsWith("Move Restart"));
            if (atNow != p6AtkPrev)
            {
                bool wasTurn = p6AtkPrev == "Idle" || (early && p6AtkPrev != null && p6AtkPrev.StartsWith("Move Restart"));
                p6AtkPrev = atNow; p6AtkSince = Time.time;
                if (turnSt && !wasTurn)
                {
                    p6TurnStart = Time.time;
                    p6TurnUsed = false; float r = Random.value;
                    bool waveOk = forceWaveAt > 0f || Time.time - waveLast >= Plugin.C.LastWaveCooldown.Value;
                    bool pairOk = Time.time - pairLast >= Plugin.C.PairCooldown.Value;
                    bool ringOk = Plugin.C.Orbs.Value && Plugin.C.OrbRing.Value && Time.time - orbRingLast >= Plugin.C.OrbRingCooldown.Value;
                    bool streamOk = Plugin.C.Orbs.Value && Plugin.C.OrbStream.Value && Time.time - orbStreamLast >= Plugin.C.OrbStreamCooldown.Value;
                    p6TurnKind = forceWaveAt > 0f ? 2 : (streamOk && Random.value < Plugin.C.OrbStreamChance.Value) ? 5 : (ringOk && Random.value < Plugin.C.OrbRingChance.Value) ? 4 : r < 0.7f ? 0 : (r < 0.85f && waveOk) ? 2 : pairOk ? 3 : 0;
                    p6ComboStep = 0; p6ComboCount = 2; p6ComboAt = Time.time + (early ? 0f : 0.3f); p6ComboHorizFirst = Random.value < 0.5f;
                }
            }
            // time into the mod's turn: from the end of the hand volley when the turn starts early, else from Idle
            float inIdle = turnSt ? Time.time - p6TurnStart : Time.time - p6AtkSince;
            p6ModTurn = (turnSt && inIdle >= (early ? 0f : 0.3f) && inIdle <= Plugin.C.LastTurn.Value - 0.9f + (early ? 0.6f : 0f));
            // the picked attack could not start (cooldown, no free needle): fall back to the single needle
            if (!p6TurnUsed && p6TurnKind != 0 && turnSt && inIdle > 0.8f)
            { p6TurnKind = 0; p6ComboStep = 0; p6ComboCount = 1; p6ComboAt = Time.time; p6ComboHorizFirst = false; }
            // no dashes and no evasive moves: cancel the dash attack if it was picked anyway, and keep the body out of Juke / Dash / Drift
            string ast6 = atk.ActiveStateName ?? "";
            if (ast6.StartsWith("DashAttack") || ast6.StartsWith("Dash Attack"))
            { atk.Fsm.SetState("Idle"); var apf = ctl != null ? V.B(ctl, "Attack Prepare") : null; if (apf != null) apf.Value = false; Plugin.Dbg("last phase: dash attack cancelled"); }
            if (ctl != null)
            {
                string cs6 = ctl.ActiveStateName ?? "";
                if (cs6 == "Dash Antic" && forceWaveAt < 0f) { forceWaveAt = Time.time + Plugin.C.DashFakeDelay.Value; Plugin.Dbg("last phase: dash antic -> needle wave in " + Plugin.C.DashFakeDelay.Value.ToString("0.00") + " s"); }
                // not during the phase roar: its states wait for the Roar clip's events, and Control's Idle would replace that clip
                if (!ast6.StartsWith("Roar") && (cs6.StartsWith("Juke") || cs6.StartsWith("Dash") || cs6.StartsWith("Drift") || cs6 == "Attack Prepare"))
                { ctl.Fsm.SetState("Idle"); Plugin.Dbg("last phase: body held in Idle (was " + cs6 + ")"); }
            }
            // hold the boss low in the centre (hard lock: quick glide, then pinned)
            var p = transform.position;
            bool free = ctl != null && !FreeState(ctl.ActiveStateName);
            if (free)
            {
                var tgt = new Vector3(Plugin.C.LastX.Value, Plugin.C.LastY.Value, p.z);
                transform.position = Vector3.MoveTowards(p, tgt, 14f * Time.deltaTime);
            }
            // the turn's ring of orbs: laid out around the boss at once, flies after its wind-up
            if (p6TurnKind == 4 && turnSt && !p6TurnUsed && FireOrbRing()) p6TurnUsed = true;
            if (p6TurnKind == 5 && turnSt && !p6TurnUsed && FireOrbStream()) p6TurnUsed = true;
            {
                // the turn's combo: two needles one after the other, never together - one from above, one horizontal at the hero's height
                if (p6TurnKind == 0 && turnSt && p6ComboStep < p6ComboCount && Time.time >= p6ComboAt
                    && (p6ComboStep == 0 || inIdle <= Plugin.C.LastTurn.Value - 0.6f))
                {
                    bool horiz = p6ComboCount > 1 && ((p6ComboStep == 0) == p6ComboHorizFirst);
                    bool ok = horiz ? FireAirSwipe() : FireP6Needle();
                    if (!ok && horiz) ok = FireP6Needle();
                    if (ok) { p6ComboStep++; p6ComboAt = Time.time + Plugin.C.LastComboGap.Value; p6TurnUsed = true; p6NeedleT = Time.time; }
                }
            }
        }
        bool FireP6Needle()
        {
            var hc = HeroController.instance; if (hc == null) return false;
            EnsureAllBlades();
            int off = allBlades.Length > 0 ? Random.Range(0, allBlades.Length) : 0;
            for (int bi = 0; bi < allBlades.Length; bi++)
            {
                var b = allBlades[(bi + off) % allBlades.Length];
                if (b == null) continue;
                var ready = V.B(b, "Ready"); var ax = V.F(b, "Attack X");
                if (ready == null || ax == null || !ready.Value) continue;
                p6NeedleT = Time.time;
                ax.Value = Mathf.Clamp(hc.transform.position.x, 23f, 55f);
                try { Needles.SetStyle(b, true, tune); } catch { }
                aimedId = b.GetInstanceID(); aimedT = Time.time; aimedTrackT = -1f;
                PrepStomp(b); AimedFire = true; try { b.SendEvent("STOMP"); } finally { AimedFire = false; }
                Plugin.Dbg($"last phase needle via {b.gameObject.name} at x={ax.Value:0.0}");
                return true;
            }
            return false;
        }


        // ---- phase 4: spike floors come in fixed patterns (6 sections, 'S' = spikes), the pattern changes every SpikePatternTime s ----
        PlayMakerFSM[] patFloors; float patScanT = -99f, patNext = -1f; int patIdx = -1; bool patWasActive;
        void SpikePattern()
        {
            if (Plugin.C == null || !Plugin.C.SpikePatterns.Value || ph == null || atk == null) return;
            bool p4 = ph.ActiveStateName == "P4";
            if (!p4) { patWasActive = false; patNext = -1f; return; }
            if (!patWasActive) { patWasActive = true; patNext = Time.time + 1.5f; patIdx = -1; Plugin.Log.LogInfo("Any GMS: spike patterns ON (phase 4)"); }
            var cs = V.B(atk, "Can Spike Pull"); if (cs != null && cs.Value) cs.Value = false;   // no random spikes from the dispatcher
            if ((patFloors == null || patFloors.Length != 6 || System.Array.IndexOf(patFloors, null) >= 0) && Time.time - patScanT > 2f)
            {
                patScanT = Time.time;
                var l = new System.Collections.Generic.List<PlayMakerFSM>();
                foreach (var f in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) if (f.FsmName == "Control" && f.gameObject.name.StartsWith("Spike Floor ")) l.Add(f);
                l.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
                patFloors = l.ToArray();
            }
            if (patFloors == null || patFloors.Length != 6) return;
            string a0 = atk.ActiveStateName ?? ""; string c0 = ctl != null ? (ctl.ActiveStateName ?? "") : "";
            if (a0 == "Dormant" || a0 == "Init" || a0.StartsWith("Roar") || a0 == "Attack Stop" || c0 == "Dormant" || c0.StartsWith("Rerise") || c0.Contains("Stun")) return;
            if (Time.time < patNext) return;
            foreach (var f in patFloors) if (f == null || f.ActiveStateName != "Idle") return;     // the previous pattern must be gone first
            var list = Plugin.C.SpikePatternList.Value.Split(new[] { ',', ';', ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (list.Length == 0) return;
            int n = list.Length, next = patIdx < 0 ? Random.Range(0, n) : (patIdx + 1 + (n > 2 ? Random.Range(0, n - 1) : 0)) % n;
            patIdx = next; string pat = list[next];
            int cnt = 0;
            for (int i = 0; i < 6 && i < pat.Length; i++)
                if (pat[i] == 'S' || pat[i] == 's' || pat[i] == 'Ш' || pat[i] == 'ш' || pat[i] == '1') { patFloors[i].SendEvent("ATTACK"); cnt++; }
            patNext = Time.time + Plugin.C.SpikePatternTime.Value;
            Plugin.Log.LogInfo("Any GMS: spike pattern " + pat + " (" + cnt + " floors)");
        }



        // ---- last phase: the horizontal needle of the turn's combo follows the hero's height for a moment while it winds up ----
        float airSwipeLast = -99f, airTrackT = -1f; int airSwipeSide = 1; PlayMakerFSM airSwipeBlade;
        void AirSwipeTrack()
        {
            var hc = HeroController.instance;
            if (!p6Active || hc == null || !Plugin.C.LastAirSwipe.Value) { airSwipeBlade = null; return; }
            if (airSwipeBlade == null) return;
            string bs = airSwipeBlade.ActiveStateName ?? "";
            if (bs == "Antic Pause" || bs == "Antic Pull")
            {
                if (airTrackT < 0f) airTrackT = Time.time;
                if (Time.time - airTrackT < Plugin.C.AimTrackTime.Value)
                { var hp = hc.transform.position; var p = airSwipeBlade.transform.position; p.y = Mathf.MoveTowards(p.y, Mathf.Clamp(hp.y, 135.5f, 146f), Plugin.C.AimTrackSpeed.Value * Time.deltaTime); airSwipeBlade.transform.position = p; }
            }
            else if (airTrackT > 0f || Time.time - airSwipeLast > 2f) airSwipeBlade = null;
        }
        bool FireAirSwipe()
        {
            var hc = HeroController.instance; if (hc == null || Plugin.C == null || !Plugin.C.LastAirSwipe.Value) return false;
            var hp = hc.transform.position;
            var b = FreeBlade(); if (b == null) return false;
            var ar = V.F(b, "Attack Rotation"); var ay = V.F(b, "Attack Y"); var ys = V.F(b, "Attack Y Scale");
            if (ar == null || ay == null) return false;
            airSwipeSide = -airSwipeSide;
            float sx = Mathf.Clamp(hp.x + airSwipeSide * 12f, 23f, 55f);
            if (Mathf.Abs(sx - hp.x) < 7f) { airSwipeSide = -airSwipeSide; sx = Mathf.Clamp(hp.x + airSwipeSide * 12f, 23f, 55f); }
            bool fromRight = sx > hp.x;                       // rotation 0 flies to the left, 180 to the right
            V.F(b, "Attack X").Value = sx; ay.Value = Mathf.Clamp(hp.y, 135.5f, 146f);
            ar.Value = fromRight ? 0f : 180f; if (ys != null) ys.Value = fromRight ? 1f : -1f;
            try { Needles.SetStyle(b, true, tune); } catch { }
            AimedFire = true; try { b.SendEvent("ATTACK"); } finally { AimedFire = false; }
            airSwipeLast = Time.time; airSwipeBlade = b; airTrackT = -1f; p6NeedleT = Time.time;
            Plugin.Log.LogInfo($"Any GMS: last phase air needle from x={sx:0.0} at y={ay.Value:0.0} (hero {hp.x:0.0},{hp.y:0.0}) via {b.gameObject.name}");
            return true;
        }
    }
}
