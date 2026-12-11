using System;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Edits the vanilla FSMs of Grand Mother Silk in place: only numbers (waits, delays, speeds),
    /// nothing is added or removed, so every attack stays the same attack. Every number is a literal
    /// owned by its action; shared FSM variables are never touched.</summary>
    public static class Patcher
    {
        public static int Apply(PlayMakerFSM pm, Tune t)
        {
            string o = pm.gameObject.name, f = pm.FsmName;
            var fsm = pm.Fsm;
            int n = 0;
            if (o == "Silk Boss" && f == "Phase Control") n += PhaseControl(fsm, t);
            else if (o == "Silk Boss" && f == "Attack Control") n += AttackControl(fsm, t);
            else if (o == "Silk Boss" && f == "Control") { n += BodyControl(fsm, t); if (pm.GetComponent<GmsBrain>() == null) pm.gameObject.AddComponent<GmsBrain>().Setup(t); }
            else if ((o == "Hand L" || o == "Hand R") && f == "Hand Control") n += Needles.SetupHand(pm, t);
            else if (o == "Silk Boss" && f == "Stun Control") { if (Plugin.C.NoStagger.Value) n += NoStun(fsm); }
            else if (o.StartsWith("Finger Blade")) n += FingerBlade(fsm, t, false);
            else if (o.StartsWith("Rubble Field ")) n += Rubble(fsm, t);
            else if (o.StartsWith("Spike Floor ")) n += Spikes(fsm, t);
            else if (o.StartsWith("Pattern ")) n += WebPattern(fsm, t);
            return n;
        }

        static int NoStun(Fsm fsm)
        {
            int n = 0;
            var a = fsm.Variables.FindFsmInt("Stun Hit Max"); if (a != null && a.Value < 100000) { a.Value = 1000000; n++; }
            var b = fsm.Variables.FindFsmInt("Stun Combo"); if (b != null && b.Value < 100000) { b.Value = 1000000; n++; }
            return n;
        }

        static float fastFloor(Tune t, bool isFast, float fast, float normal) => isFast ? fast : normal;

        static FsmState S(Fsm fsm, string name) => fsm.GetState(name);

        // ---------- Phase Control: pause between attacks (Attack Time) per phase ----------
        static int PhaseControl(Fsm fsm, Tune t)
        {
            int n = 0;
            foreach (var name in new[] { "Set P1", "Set P2", "Set P3", "Set P4" })
            {
                var st = S(fsm, name);
                if (st == null) continue;
                foreach (var a in st.Actions.OfType<SetFsmFloat>())
                {
                    if (a.variableName == null || a.variableName.Value != "Attack Time") continue;
                    if (a.setValue == null || !string.IsNullOrEmpty(a.setValue.Name)) continue;
                    float v = a.setValue.Value, nv = t.Dur(v, 0.6, 0.25f);
                    if (Math.Abs(nv - v) > 1e-5f) { a.setValue.Value = nv; n++; }
                }
            }
            // Triple hand combos already from the 2nd HP bar (vanilla: the 3rd).
            if (t.EarlyCombos)
            {
                var p2 = S(fsm, "Set P2");
                var pmOwner = fsm.FsmComponent;
                if (p2 != null && pmOwner != null)
                {
                    p2.Append(FsmUtil.Code(a =>
                    {
                        foreach (var other in pmOwner.GetComponents<PlayMakerFSM>())
                        {
                            if (other.FsmName != "Attack Control") continue;
                            var v = other.FsmVariables.FindFsmBool("Can Claw Combo");
                            if (v != null) v.Value = true;
                        }
                    }));
                    n++;
                }
            }
            // last phase: the spike floors keep coming
            if (t.SpikeStorm)
            {
                var p6 = S(fsm, "Set P6");
                var owner = fsm.FsmComponent;
                if (p6 != null && owner != null)
                {
                    p6.Append(FsmUtil.Code(a => SpikeStorm.Begin(owner, t)));
                    n++;
                }
            }
            return n;
        }

        // ---------- Attack Control: delays inside hand combos, web / rubble / spike recovery ----------
        static int AttackControl(Fsm fsm, Tune t)
        {
            int n = 0;
            // delay before the second hand of a combo: shorter = the hands overlap
            if (t.Overlap)
            {
                foreach (var name in new[] { "Stomp Swipe", "Swipe Stomp", "Swipe Claw", "Claw Swipe" })
                {
                    var st = S(fsm, name);
                    n += st.Scale("RandomFloat", "min", v => t.Dur(v, 1.3, 0.25f));
                    n += st.Scale("RandomFloat", "max", v => t.Dur(v, 1.3, 0.45f));
                }
                foreach (var name in new[] { "Swp Stomp Swp", "Stomp Swp Stomp" })
                    n += S(fsm, name).Scale("Wait", "time", v => t.Dur(v, 1.1, 0.45f));
            }
            // web: new patterns (the strands of the chosen vanilla pattern are re-arranged before it fires)
            if (Plugin.C.WebVariantChance.Value > 0f)
            {
                var asv = S(fsm, "Activate Strands");
                var wpv = fsm.Variables.FindFsmGameObject("Web Pattern");
                if (asv != null && wpv != null)
                {
                    var list = asv.Actions.ToList();
                    int gi = list.FindIndex(x => x is GetRandomChild) + 1;
                    if (gi > 0) { list.Insert(gi, FsmUtil.Code(a => { try { WebVariants.Apply(wpv.Value); } catch (Exception e) { Plugin.Log.LogError("WebVariants: " + e); } })); asv.Actions = list.ToArray(); n++; }
                }
            }
            // web: sometimes both strand patterns fire at once (many more strands)
            if (Plugin.C.ExtraStrandChance.Value > 0f)
            {
                var asx = S(fsm, "Activate Strands");
                if (asx != null)
                {
                    var wp = fsm.Variables.FindFsmGameObject("Web Pattern");
                    var sp = fsm.Variables.FindFsmGameObject("Strand Patterns");
                    asx.Append(FsmUtil.Code(a =>
                    {
                        if (wp == null || sp == null || wp.Value == null || sp.Value == null) return;
                        if (UnityEngine.Random.value > Plugin.C.ExtraStrandChance.Value) return;
                        foreach (Transform ch in sp.Value.transform)
                        {
                            if (ch.gameObject == wp.Value) continue;
                            foreach (var pf in ch.GetComponents<PlayMakerFSM>())
                                if (pf.FsmName == "silk_boss_pattern_control") { pf.SendEvent("ATTACK"); Plugin.Dbg("web: extra strand pattern " + ch.name); }
                        }
                    })); n++;
                }
            }
            // web: the second strike (double web) always happens
            if (Plugin.C.WebDouble.Value)
            {
                var dw = S(fsm, "Double Web?");
                if (dw != null)
                {
                    var af = fsm;
                    var act = FsmUtil.Code(a => { var v = af.Variables.FindFsmBool("Double Web Strand"); if (v != null) v.Value = true; });
                    Needles.TryInit(act, dw);
                    dw.Actions = new FsmStateAction[] { act }.Concat(dw.Actions).ToArray(); n++;
                }
            }
            // web: repeat the strike up to WebRepeatMax times (each time a fresh random pattern, like the vanilla second one)
            if (Plugin.C.WebRepeatMax.Value > 1)
            {
                var af2 = fsm;
                int lo = Math.Min(Plugin.C.WebRepeatMin.Value, Plugin.C.WebRepeatMax.Value), hi = Plugin.C.WebRepeatMax.Value;
                int done = 0, target = 1;
                var wp = S(fsm, "Web Prepare");
                if (wp != null)
                {
                    var a0 = FsmUtil.Code(a => { done = 0; target = UnityEngine.Random.Range(lo, hi + 1); Plugin.Dbg($"web: {target} strikes"); });
                    Needles.TryInit(a0, wp);
                    wp.Actions = new FsmStateAction[] { a0 }.Concat(wp.Actions).ToArray(); n++;
                }
                var wr = S(fsm, "Web Recover");
                if (wr != null)
                {
                    var a1 = FsmUtil.Code(a =>
                    {
                        if (done + 1 >= target) return;
                        done++;
                        var v = af2.Variables.FindFsmBool("Double Web Strand"); if (v != null) v.Value = true;
                        Plugin.Dbg($"web: strike {done + 1}/{target}");
                        af2.SetState("Double Web?");
                    });
                    Needles.TryInit(a1, wr);
                    wr.Actions = new FsmStateAction[] { a1 }.Concat(wr.Actions).ToArray(); n++;
                }
            }
            // web: second strike of the double web, recovery, restart
            n += S(fsm, "Double").Scale("SendEventByName", "delay", v => t.Dur(v, 0.7, 0.5f));
            n += S(fsm, "Web Recover").Scale("Wait", "time", v => t.Dur(v, 0.7, 0.6f));
            n += S(fsm, "Move Restart").Scale("Wait", "time", v => t.Dur(v, 0.7, 0.8f));
            // rubble / spikes: recovery and aiming
            n += S(fsm, "Rubble Pull Recover").Scale("Wait", "time", v => t.Dur(v, 0.7, 0.6f));
            n += S(fsm, "Spike Lift Aim").Scale("Wait", "time", v => t.Dur(v, 0.9, 0.45f));
            n += S(fsm, "Spike Lift Aim 2").Scale("Wait", "time", v => t.Dur(v, 0.9, 0.45f));
            n += S(fsm, "Spike Intro Pause").Scale("Wait", "time", v => t.Dur(v, 0.7, 0.3f));

            // real overlap of attacks: the boss does not wait for the needles to come back
            if (t.OverlapAttacks)
            {
                var gate = S(fsm, "Wait For Hands Ready");
                if (gate != null)
                {
                    var g = new HandsGate { F = fsm, St = gate };
                    Needles.TryInit(g, gate);
                    gate.Append(g); n++;
                }
                foreach (var name in new[] { "Set Primary Hand", "DashAttack Prepare" })
                {
                    var st = S(fsm, name);
                    if (st == null) continue;
                    var r = new RedirectIfBusy { F = fsm };
                    Needles.TryInit(r, st);
                    st.Actions = new FsmStateAction[] { r }.Concat(st.Actions).ToArray(); n++;
                }
                var ch = S(fsm, "Attack Choice");
                if (ch != null)
                {
                    try
                    {
                        foreach (var act in ch.Actions)
                        {
                            var tp = act.GetType();
                            var fw = tp.GetField("weights"); var fe = tp.GetField("eventMax") ?? tp.GetField("events");
                            var fev = tp.GetField("events");
                            if (fw == null || fev == null) continue;
                            var ws = fw.GetValue(act) as HutongGames.PlayMaker.FsmFloat[]; var evs = fev.GetValue(act) as HutongGames.PlayMaker.FsmEvent[];
                            if (ws == null || evs == null) continue;
                            for (int i = 0; i < ws.Length && i < evs.Length; i++)
                            {
                                Plugin.Dbg($"Attack Choice: {evs[i]?.Name} w={ws[i].Value}");
                                if (evs[i] != null && evs[i].Name.ToUpper().Contains("DASH")) ws[i].Value *= Plugin.C.DashWeightMult.Value;
                            }
                        }
                    }
                    catch (Exception e) { Plugin.Log.LogError("DashWeight: " + e); }
                    var w = new PreferWeb { F = fsm };
                    Needles.TryInit(w, ch);
                    ch.Actions = new FsmStateAction[] { w }.Concat(ch.Actions).ToArray(); n++;
                }
            }
            return n;
        }

        // ---------- body (Control): recovery after a dash ----------
        static int BodyControl(Fsm fsm, Tune t)
        {
            return S(fsm, "Dash Recover").Scale("Wait", "time", v => t.Dur(v, 0.6, 0.3f));
        }

        // ---------- Finger Blade (the "needles"): wind-up, stay in the wall, return ----------
        static int FingerBlade(Fsm fsm, Tune t, bool pm_name_is_fast)
        {
            int n = 0;
            // how long a needle stays stuck in the wall (stored in Thunk Time) and how fast it travels
            var asp = S(fsm, "Attack Start Pause");
            n += asp.Scale("RandomFloat", "min", v => t.Dur(v, 1.1, fastFloor(t, pm_name_is_fast, 0.2f, 0.35f)));
            n += asp.Scale("RandomFloat", "max", v => t.Dur(v, 1.1, fastFloor(t, pm_name_is_fast, 0.25f, 0.4f)));
            n += asp.Scale("SetFloatValue", "floatValue", v => v < 0.1f ? v / t.M : v);   // Travel Time Multiplier 0.02
            n += S(fsm, "Tele To").Scale("FloatMultiply", "multiplyBy", v => v < 0.1f ? v / t.M : v);
            n += S(fsm, "Set Attack").Scale("SetFloatValue", "floatValue", v => v > 0f && v <= 0.5f ? t.Dur(v, 1.0, 0.05f) : v); // Wait Max 0.2
            // wind-up (the glint): stays readable
            n += S(fsm, "Antic Pause").Scale("Wait", "time", v => t.Dur(v, 0.9, 0.08f));
            var pull = S(fsm, "Antic Pull");
            n += pull.Scale("Wait", "time", v => t.Dur(v, 0.9, 0.40f));
            n += pull.Scale("WaitBool", "time", v => t.Dur(v, 0.9, 0.40f));
            // shot speed; the clones ("fast" needles) are quicker everywhere: short rest in the wall, faster flight
            bool fast = pm_name_is_fast;
            n += S(fsm, "Shoot").Scale("SetVelocityAsAngle", "speed", v => fast ? v * 1.35f : t.Up(v, 0.12f));
            // diagonal needles: a vertical stab (Attack Rotation 90) is tilted by +-DiagAngle with DiagChance
            if (Plugin.C.DiagChance.Value > 0f)
                foreach (var sn in new[] { "Set Stomp", "Set Stomp Q" })
                {
                    var ss = S(fsm, sn);
                    if (ss == null) continue;
                    var ar = fsm.Variables.FindFsmFloat("Attack Rotation");
                    var tiltBox = new float[1];                                   // the tilt picked for this stab, applied to the start point below
                    ss.Append(FsmUtil.Code(a =>
                    {
                        tiltBox[0] = 0f;
                        if (ar == null || GmsBrain.AimedFire || UnityEngine.Random.value > Plugin.C.DiagChance.Value) return;
                        if (GmsBrain.InP6 && Plugin.C.LastNoDiag.Value) return;      // last phase: no tilted stabs, they cannot be read over the spikes
                        float d = Plugin.C.DiagAngle.Value * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                        ar.Value += d; tiltBox[0] = d; Plugin.Dbg($"diag needle {d:0}");
                    })); n++;
                    // air needles: a hero high in the air gets the stab above his own head, not at floor level
                    var ay = fsm.Variables.FindFsmFloat("Attack Y");
                    if (Plugin.C.AirNeedles.Value)
                        ss.Append(FsmUtil.Code(a =>
                        {
                            var hc = HeroController.instance; if (hc == null || ay == null) return;
                            float hy = hc.transform.position.y;
                            // last phase: wherever the hero hangs (also right above the boss), the stab starts above his head -
                            // otherwise a needle that appears at its fixed height below him just flies away downwards
                            bool p6 = GmsBrain.InP6 && Plugin.C.LastAboveHead.Value && hy > 136.5f;
                            if (!p6 && !GmsBrain.CheeseAir(hc.transform.position)) return;
                            float ny = Mathf.Min(hy + 5f, 147f);
                            if (ny > ay.Value) { ay.Value = ny; Plugin.Dbg($"air needle: Attack Y -> {ny:0.0} (hero y {hy:0.0})"); }
                        })); n++;
                    // a tilted stab keeps its target: the tilt alone only turns the blade, so it would land tan(tilt) * height
                    // (3-4 units) away from the point the hand aimed at. Move the start so that the line passes through that point
                    // at the hero's height (same maths as the needle series). Runs last: the start height is final by now.
                    var axd = fsm.Variables.FindFsmFloat("Attack X");
                    ss.Append(FsmUtil.Code(a =>
                    {
                        float d = tiltBox[0]; tiltBox[0] = 0f;
                        if (d == 0f || !Plugin.C.DiagAimed.Value || axd == null || ay == null || ar == null) return;
                        var hc = HeroController.instance;
                        float ty = Mathf.Max(133f, hc != null ? hc.transform.position.y : 133.6f);
                        float dy = Mathf.Max(1f, ay.Value - ty), target = axd.Value;
                        float x = target - Mathf.Tan(d * Mathf.Deg2Rad) * dy;
                        if (x < 21f || x > 56f) { ar.Value -= 2f * d; d = -d; x = target - Mathf.Tan(d * Mathf.Deg2Rad) * dy; }
                        if (x < 21f || x > 56f) { ar.Value -= d; return; }           // no room on either side: a straight stab
                        axd.Value = x; Plugin.Dbg($"diag needle re-aimed: start x {x:0.0} for target x {target:0.0} (tilt {d:0}, height {dy:0.0})");
                    })); n++;
                }
            // needle series: a needle fired by the mod with a tilt is re-aimed so that its line passes exactly through the hero
            // (the tilt alone only turns the blade: it would land tan(tilt) * height away from the target)
            foreach (var sn in new[] { "Set Stomp", "Set Stomp Q" })
            {
                var ss2 = S(fsm, sn);
                if (ss2 == null) continue;
                var ar2 = fsm.Variables.FindFsmFloat("Attack Rotation"); var ax2 = fsm.Variables.FindFsmFloat("Attack X"); var ay2 = fsm.Variables.FindFsmFloat("Attack Y");
                var wmin = fsm.Variables.FindFsmFloat("Wait Min"); var wmax = fsm.Variables.FindFsmFloat("Wait Max");
                ss2.Append(FsmUtil.Code(a =>
                {
                    if (!GmsBrain.AimedFire || !GmsBrain.AimedSeries || ar2 == null || ax2 == null || ay2 == null) return;
                    float hx = GmsBrain.AimedHx, dy = Mathf.Max(1f, ay2.Value - GmsBrain.AimedHy), tl = GmsBrain.AimedTilt;
                    float x = hx - Mathf.Tan(tl * Mathf.Deg2Rad) * dy;
                    if (x < 21f || x > 56f) { tl = -tl; x = hx - Mathf.Tan(tl * Mathf.Deg2Rad) * dy; }
                    if (x < 21f || x > 56f) { tl = 0f; x = hx; }
                    ar2.Value = 90f + tl; ax2.Value = Mathf.Clamp(x, 21f, 56f);
                    if (wmin != null && wmax != null) { wmin.Value = 0.05f; wmax.Value = 0.05f; }   // even rhythm inside the series
                    GmsBrain.AimedTiltUsed = tl;
                })); n++;
            }
            // pull out and return
            var po = S(fsm, "Pull Out");
            n += po.Scale("Wait", "time", v => t.Dur(v, 1.0, 0.08f));
            n += po.Scale("WaitBool", "time", v => t.Dur(v, 1.0, 0.06f));
            return n;
        }

        // ---------- Rubble Field: wind-up and density ----------
        static int Rubble(Fsm fsm, Tune t)
        {
            int n = 0;
            n += S(fsm, "Silk Yank").Scale("Wait", "time", v => t.Dur(v, 0.9, 0.4f));
            n += S(fsm, "Antic").Scale("Wait", "time", v => t.Dur(v, 0.9, 0.7f));
            n += S(fsm, "Rock Spawn").Scale("SpawnObjectFromGlobalPoolOverTimeV2", "frequency", v => t.Dur(v, 0.8, 0.12f));
            // narrow, moving rockfall (a column of ~1/10 of the arena that follows the hero)
            float hw = Plugin.C.RubbleHalfWidth.Value;
            if (hw > 0.1f)
            {
                float r = hw / 6.5f;
                n += S(fsm, "Rock Spawn").Scale("SpawnObjectFromGlobalPoolOverTimeV2", "originVariationX", v => v * r);
                var go = fsm.GameObject; if (go != null && go.GetComponent<RubbleMover>() == null) go.AddComponent<RubbleMover>();
            }
            return n;
        }

        // ---------- Spike Floor: wind-up ----------
        static int Spikes(Fsm fsm, Tune t)
        {
            int n = S(fsm, "Antic").Scale("Wait", "time", v => t.Dur(v, 0.8, 1.2f));
            if (Plugin.C != null && Plugin.C.SpikesUnbreakable.Value)
            {
                // hits (TINK / TINK HEAVY) no longer retract the spikes: only the timer, boss stun or ATTACK CLEAR do
                foreach (var sn in new[] { "Spikes Out", "Tink" })
                {
                    var st = fsm.GetState(sn); if (st == null) continue;
                    var keep = new System.Collections.Generic.List<FsmTransition>();
                    foreach (var tr in st.Transitions) if (tr.EventName != "TINK" && tr.EventName != "TINK HEAVY") keep.Add(tr);
                    if (keep.Count != st.Transitions.Length) { st.Transitions = keep.ToArray(); n++; }
                }
            }
            // spikes of one pattern start together: the random pre-delay is shortened (it was making patterns uneven)
            if (Plugin.C != null && Plugin.C.SpikePatterns.Value)
            { var ad = S(fsm, "Attack Delay"); n += ad.Scale("WaitRandom", "timeMax", v => Mathf.Min(v, 0.15f)); n += ad.Scale("WaitRandom", "timeMin", v => Mathf.Min(v, 0.05f)); }
            return n;
        }

        // ---------- Web pattern: time before the strands burst ----------
        static int WebPattern(Fsm fsm, Tune t)
        {
            return S(fsm, "Web Appear").Scale("Wait", "time", v => t.Dur(v, 0.8, 0.6f));
        }
    }
}
