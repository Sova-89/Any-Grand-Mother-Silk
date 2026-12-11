using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Everything about the hands' needles (Finger Blades): the registry of blades per hand,
    /// phase detection (armed / in the wall / free), extra needles (clones) and the overlap gate helpers.</summary>
    public static class Needles
    {
        // hand object id -> every blade Control FSM of that hand (3 vanilla + clones)
        static readonly Dictionary<int, List<PlayMakerFSM>> blades = new Dictionary<int, List<PlayMakerFSM>>();
        // delayed extra shots not fired yet (a hand is not free while this is > 0)
        public static int Pending;

        // blade states where the needle is winding up or flying: dangerous and not interruptible
        static readonly HashSet<string> Armed = new HashSet<string>
        {
            "Set Stomp", "Set Swipe L", "Set Swipe R", "Set Swipe L Q", "Set Swipe R Q", "Set Stomp Q", "Set Quick", "Set Attack",
            "Attack Start Pause", "Tele To", "Antic Pause", "Antic Pull", "Shoot",
        };
        // stuck in the wall
        static readonly HashSet<string> InWall = new HashSet<string> { "Thunk", "Thunk Tink" };

        public static PlayMakerFSM ControlOf(GameObject go)
        {
            if (go == null) return null;
            foreach (var f in go.GetComponents<PlayMakerFSM>()) if (f.FsmName == "Control") return f;
            return null;
        }

        public static List<PlayMakerFSM> BladesOf(GameObject hand)
        {
            if (hand == null) return null;
            List<PlayMakerFSM> l;
            return blades.TryGetValue(hand.GetInstanceID(), out l) ? l : null;
        }

        public static bool IsArmed(PlayMakerFSM b) => b != null && Armed.Contains(b.ActiveStateName ?? "");
        public static bool IsInWall(PlayMakerFSM b) => b != null && InWall.Contains(b.ActiveStateName ?? "");

        /// <summary>No needle of this hand is winding up, flying or stuck in the wall (returning needles are fine).</summary>
        public static bool BladesFree(GameObject hand)
        {
            if (Pending > 0) return false;
            var l = BladesOf(hand);
            if (l == null || l.Count == 0) return true;
            foreach (var b in l) if (b != null && (IsArmed(b) || IsInWall(b))) return false;
            return true;
        }

        /// <summary>How many needles of both hands are winding up / flying (and, with wall = true, stuck in the wall), plus deferred sends.</summary>
        public static int BusyCount(Fsm attack, bool wall)
        {
            int c = Pending;
            foreach (var hn in new[] { "Hand L", "Hand R" })
            {
                var l = BladesOf(HandObj(attack, hn));
                if (l == null) continue;
                foreach (var b in l) if (b != null && (IsArmed(b) || (wall && IsInWall(b)))) c++;
            }
            return c;
        }

        /// <summary>No needle of either hand is winding up / flying (stuck in the wall is allowed): the gate of the boss may open.</summary>
        public static bool NoneArmed(Fsm attack)
        {
            if (Pending > 0) return false;
            foreach (var hn in new[] { "Hand L", "Hand R" })
            {
                var l = BladesOf(HandObj(attack, hn));
                if (l == null) continue;
                foreach (var b in l) if (b != null && IsArmed(b)) return false;
            }
            return true;
        }

        public static bool HandsFree(Fsm attack)
        {
            foreach (var hn in new[] { "Hand L", "Hand R" })
            {
                var h = HandObj(attack, hn);
                if (h == null) continue;
                var l = BladesOf(h);
                if (l != null && l.Count > 0) { if (!BladesFree(h)) return false; continue; }
                // blades unknown: fall back to the hand's own Ready flag
                foreach (var f in h.GetComponents<PlayMakerFSM>())
                    if (f.FsmName == "Hand Control") { var r = f.FsmVariables.FindFsmBool("Ready"); if (r != null && !r.Value) return false; }
            }
            return true;
        }

        static GameObject HandObj(Fsm attack, string varName)
        {
            var v = attack.Variables.FindFsmGameObject(varName);
            return v != null ? v.Value : null;
        }

        // ---------------------------------------------------------------------------------------------
        // Hand Control: registry, clones, patched states
        // ---------------------------------------------------------------------------------------------
        public static int SetupHand(PlayMakerFSM pm, Tune t)
        {
            var hand = pm.gameObject;
            int id = hand.GetInstanceID();
            if (blades.ContainsKey(id)) return 0;
            var list = new List<PlayMakerFSM>();
            int n = 0;

            Transform tl = hand.transform.Find("Finger Blade L"), tm = hand.transform.Find("Finger Blade M"), tr = hand.transform.Find("Finger Blade R");
            PlayMakerFSM extraL = null, extraR = null;
            if (tl != null && tm != null && tr != null)
            {
                list.Add(ControlOf(tl.gameObject)); list.Add(ControlOf(tm.gameObject)); list.Add(ControlOf(tr.gameObject));
                int extras = Mathf.Clamp(t.Needles, 3, 5) - 3;
                var oL = ControlOf(tl.gameObject).FsmVariables.FindFsmFloat("Offset X"); var oM = ControlOf(tm.gameObject).FsmVariables.FindFsmFloat("Offset X"); var oR = ControlOf(tr.gameObject).FsmVariables.FindFsmFloat("Offset X");
                if (extras >= 1) { extraL = ControlOf(Clone(tl, -0.8f, "Finger Blade E1")); list.Add(extraL); n++; EvenRow(extraL, oL, oM); Plugin.Instance.StartCoroutine(SyncClone(extraL, ControlOf(tl.gameObject))); }
                if (extras >= 2) { extraR = ControlOf(Clone(tr, +0.8f, "Finger Blade E2")); list.Add(extraR); n++; EvenRow(extraR, oR, oM); Plugin.Instance.StartCoroutine(SyncClone(extraR, ControlOf(tr.gameObject))); }
            }
            else
            {
                // the fight has already started: the blades left the hand. Take what is there, no clones this time.
                foreach (var f in UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (f == null || f.FsmName != "Control" || !f.gameObject.name.StartsWith("Finger Blade")) continue;
                    var ph = f.FsmVariables.FindFsmGameObject("Parent Hand");
                    if (ph != null && ph.Value == hand) list.Add(f);
                }
                Plugin.Log.LogWarning($"{hand.name}: blades already left the hand, extra needles are not created in this fight (re-enter the arena).");
            }
            list.RemoveAll(x => x == null);
            blades[id] = list;
            foreach (var bl in list) { var rb = bl.GetComponent<Rigidbody2D>(); if (rb != null) rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; }

            // fire the extra needles together with the left / right vanilla ones
            foreach (var st in pm.Fsm.States)
            {
                var acts = st.Actions;
                var res = new List<FsmStateAction>(acts.Length + 2);
                bool changed = false;
                foreach (var a in acts)
                {
                    res.Add(a);
                    var se = a as SendEventByName;
                    if (se == null || se.eventTarget == null || se.eventTarget.gameObject == null) continue;
                    var ogo = se.eventTarget.gameObject.GameObject;
                    string tname = null; GameObject tgt = null;
                    if (ogo != null) { tgt = ogo.Value; tname = !string.IsNullOrEmpty(ogo.Name) ? ogo.Name : (tgt != null ? tgt.name : null); }
                    if (tname == null && tgt != null) tname = tgt.name;
                    if (tname == null) continue;
                    PlayMakerFSM srcCtl = tname == "Finger Blade L" ? ControlOf(tl != null ? tl.gameObject : null) : tname == "Finger Blade M" ? ControlOf(tm != null ? tm.gameObject : null) : tname == "Finger Blade R" ? ControlOf(tr != null ? tr.gameObject : null) : null;
                    if (srcCtl == null && tgt != null) srcCtl = ControlOf(tgt);
                    if (srcCtl == null) continue;
                    if (tname == "Finger Blade L" || tname == "Finger Blade M" || tname == "Finger Blade R")
                    {
                        var pre = new StyleRoll { Blade = srcCtl, Tune = t };
                        TryInit(pre, st);
                        res.Insert(res.Count - 1, pre); changed = true; n++;
                        // a needle that is already glowing / flying must not be re-triggered (it would teleport and restart): send only when it is free
                        se.Enabled = false;
                        var gs = new GuardedSend { Send = se, Blade = srcCtl };
                        TryInit(gs, st);
                        res.Add(gs); n++;
                    }
                    PlayMakerFSM ex = null; int dir = 0; string slot = null;
                    if (tname == "Finger Blade L" && extraL != null) { ex = extraL; dir = -1; slot = "L"; }
                    else if (tname == "Finger Blade R" && extraR != null) { ex = extraR; dir = +1; slot = "R"; }
                    else continue;
                    var fire = new FireExtra { Tune = t, Send = se, Src = srcCtl, Mid = ControlOf(tm != null ? tm.gameObject : null), Extra = ex, Dir = dir, Slot = slot, Delay = t.NeedleDelay };
                    TryInit(fire, st);
                    res.Add(fire); changed = true; n++;
                }
                if (changed) st.Actions = res.ToArray();
            }

            // the hand is "ready" as soon as no needle is armed / in the wall (returning ones don't count), clones included
            var att = pm.Fsm.GetState("Attacking");
            if (att != null && list.Count > 0)
            {
                foreach (var a in att.Actions) if (a is BoolAllTrue) a.Enabled = false;
                var all = new AllBladesFree { F = pm.Fsm, Hand = hand };
                TryInit(all, att);
                att.Actions = att.Actions.Concat(new FsmStateAction[] { all }).ToArray();
                n++;
            }
            Plugin.Log.LogInfo($"{hand.name}: {list.Count} needles registered, {n} patches");
            return n;
        }

        // The clones must go through the same life cycle as the vanilla needles (Dormant -> RISE -> ... -> BLADES RETURN -> Begin).
        // If the boss's RISE / BLADES RETURN did not reach a clone (it stays Dormant = invisible), wake it by hand.
        static readonly HashSet<string> Life = new HashSet<string> {
            "Dormant", "Begin", "Rise Side", "Rise L", "Rise R", "Rise", "First Rise", "Rerise Follow",
            "Stagger Pause", "Stagger Anim", "Stagger Drop", "Stagger Bounce", "Stagger Finish",
            "Stun Anim Pause", "Stun Anim", "Drop", "Stun Return", "Blades Away", "Beast Return" };

        // The clones are not in the boss's register, so they miss its events (stagger, phase change, rise, blades away).
        // Mirror the vanilla needle through every life-cycle state so the clone never stays invisible or hangs behind.
        static IEnumerator SyncClone(PlayMakerFSM clone, PlayMakerFSM src)
        {
            string prev = "";
            while (clone != null && src != null)
            {
                yield return new WaitForSeconds(0.1f);
                string s = src.ActiveStateName ?? "", c = clone.ActiveStateName ?? "";
                bool mirror = Life.Contains(s) || (Life.Contains(prev) && Life.Contains(c));
                if (mirror && c != s && !(prev == s))
                {
                    try { clone.Fsm.SetState(s); Plugin.Dbg($"{clone.gameObject.name}: mirror '{c}' -> '{s}'"); }
                    catch (Exception e) { Plugin.Log.LogWarning("mirror failed: " + e.Message); }
                }
                else if (mirror && c != s && Life.Contains(s) && !Life.Contains(c))
                {
                    try { clone.Fsm.SetState(s); } catch { }
                }
                prev = s;
            }
        }

        // resting pose: the extra needle stands one step further out than its vanilla neighbour (even row of 5, not stacked on top of it)
        static void EvenRow(PlayMakerFSM clone, HutongGames.PlayMaker.FsmFloat edge, HutongGames.PlayMaker.FsmFloat mid)
        {
            if (clone == null || edge == null || mid == null) return;
            var o = clone.FsmVariables.FindFsmFloat("Offset X");
            if (o == null) return;
            float step = edge.Value - mid.Value;
            if (Mathf.Abs(step) < 0.3f) step = Mathf.Sign(step == 0 ? 1f : step) * 1.6f;
            o.Value = edge.Value + step;
        }

        static GameObject Clone(Transform src, float dx, string name)
        {
            var go = UnityEngine.Object.Instantiate(src.gameObject, src.parent);
            go.name = name;
            var p = src.localPosition; p.x += dx;
            go.transform.localPosition = p;
            return go;
        }

        // ---------------------------------------------------------------------------------------------
        // Two kinds of needles: every shot is randomly fast or slow. "Slow" = the numbers the patcher already tuned;
        // "fast" = shorter wind-up (not below 0.4 s), faster flight, less time stuck in the wall.
        // ---------------------------------------------------------------------------------------------
        sealed class Base { public float anticPull = -1, anticBool = -1, speed = -1, restMin = -1, restMax = -1; }
        static readonly Dictionary<int, Base> bases = new Dictionary<int, Base>();

        // one needle type: every needle flies at the same speed with the same fixed wind-up, so it can be learned
        public static void RollStyle(PlayMakerFSM b, Tune t) { SetStyle(b, true, t); }

        public static void SetStyle(PlayMakerFSM b, bool unused, Tune t)
        {
            if (b == null) return;
            float fixedDelay = Plugin.C.NeedleFixedDelay.Value;
            var fsm = b.Fsm;
            int id = b.GetInstanceID();
            Base bs;
            if (!bases.TryGetValue(id, out bs))
            {
                bs = new Base();
                fsm.GetState("Antic Pull").Scale("Wait", "time", v => { bs.anticPull = v; return v; });
                fsm.GetState("Antic Pull").Scale("WaitBool", "time", v => { bs.anticBool = v; return v; });
                fsm.GetState("Shoot").Scale("SetVelocityAsAngle", "speed", v => { bs.speed = v; return v; });
                var asp = fsm.GetState("Attack Start Pause");
                asp.Scale("RandomFloat", "min", v => { bs.restMin = v; return v; });
                asp.Scale("RandomFloat", "max", v => { bs.restMax = v; return v; });
                bases[id] = bs;
            }
            // quick flight (capped: faster shots tunnel through the wall collider and never "thunk"), fixed wind-up, short rest
            float fs = Mathf.Min(bs.speed * 1.1f, 125f), rest = Mathf.Max(0.25f, bs.restMin * 0.6f);
            if (bs.anticPull > 0) fsm.GetState("Antic Pull").Scale("Wait", "time", v => fixedDelay);
            if (bs.anticBool > 0) fsm.GetState("Antic Pull").Scale("WaitBool", "time", v => fixedDelay);
            if (bs.speed > 0) fsm.GetState("Shoot").Scale("SetVelocityAsAngle", "speed", v => fs);
            var asp2 = fsm.GetState("Attack Start Pause");
            if (bs.restMin > 0) asp2.Scale("RandomFloat", "min", v => rest);
            if (bs.restMax > 0) asp2.Scale("RandomFloat", "max", v => rest);
        }

        public static void TryInit(FsmStateAction a, FsmState st)
        {
            try { a.Init(st); } catch (Exception e) { Plugin.Log.LogWarning("action Init failed: " + e.Message); }
            a.Enabled = true;
        }
    }

    /// <summary>Replaces a vanilla "send event to Finger Blade": if the needle is still armed / in the wall the order waits
    /// (up to 0.7 s, with the target saved) instead of interrupting the needle mid-attack.</summary>
    public sealed class GuardedSend : FsmStateAction
    {
        public SendEventByName Send;
        public PlayMakerFSM Blade;

        public override void OnEnter()
        {
            try
            {
                string evt = Send != null && Send.sendEvent != null ? Send.sendEvent.Value : null;
                if (Blade != null && !string.IsNullOrEmpty(evt))
                {
                    if (!Needles.IsArmed(Blade) && !Needles.IsInWall(Blade)) Blade.SendEvent(evt);
                    else
                    {
                        var x = Blade.FsmVariables.FindFsmFloat("Attack X"); var y = Blade.FsmVariables.FindFsmFloat("Attack Y");
                        Needles.Pending++;
                        Plugin.Instance.StartCoroutine(Later(Blade, evt, x != null ? x.Value : 0f, y != null ? y.Value : 0f, x != null, y != null));
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogError("GuardedSend: " + e); }
            Finish();
        }

        static IEnumerator Later(PlayMakerFSM b, string evt, float x, float y, bool hx, bool hy)
        {
            float t0 = Time.time;
            while (b != null && Time.time - t0 < 0.7f && (Needles.IsArmed(b) || Needles.IsInWall(b))) yield return null;
            Needles.Pending = Math.Max(0, Needles.Pending - 1);
            if (b == null || Needles.IsArmed(b) || Needles.IsInWall(b)) yield break;
            var vx = b.FsmVariables.FindFsmFloat("Attack X"); var vy = b.FsmVariables.FindFsmFloat("Attack Y");
            if (hx && vx != null) vx.Value = x;
            if (hy && vy != null) vy.Value = y;
            b.SendEvent(evt);
            Plugin.Dbg($"needle {b.gameObject.name}: delayed {evt} until free");
        }
    }

    /// <summary>After a vanilla "send event to Finger Blade L/R" fires the matching extra needle with its own
    /// target: stomps go further out (the gaps of the vanilla needles stay), swipes come as a delayed second wave
    /// at heights between the vanilla ones (so never more than 3 needles hit at once).</summary>
    public sealed class FireExtra : FsmStateAction
    {
        public SendEventByName Send;
        public PlayMakerFSM Src, Extra, Mid;
        public int Dir;
        public string Slot;
        public float Delay;
        public Tune Tune;

        public override void OnEnter()
        {
            try { Run(); }
            catch (Exception e) { Plugin.Log.LogError("FireExtra: " + e); }
            Finish();
        }

        static bool Ready(PlayMakerFSM f)
        {
            string s = f.ActiveStateName ?? "";
            return s.StartsWith("Idle") || s == "Return End" || s == "Tink Idle L" || s == "Tink Idle R" || s == "Return";
        }

        // make the clone behave exactly like a vanilla needle: detached, same scale sign (a mirrored scale = tip at the back), no leftover velocity
        static void Prepare(PlayMakerFSM clone, PlayMakerFSM src)
        {
            var tr = clone.transform;
            if (tr.parent != null) tr.SetParent(null, true);
            var ls = src.transform.lossyScale;
            var cs = tr.localScale;
            tr.localScale = new Vector3(Mathf.Abs(cs.x) * (ls.x < 0 ? -1f : 1f), cs.y, cs.z);
            var rb = clone.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        void Run()
        {
            if (Extra == null || Src == null || Send == null) return;
            string evt = Send.sendEvent != null ? Send.sendEvent.Value : null;
            if (string.IsNullOrEmpty(evt)) return;
            bool stomp = evt.StartsWith("STOMP"), swipe = evt.StartsWith("SWIPE");
            if (!stomp && !swipe) return;
            if (!Ready(Extra)) { Plugin.Dbg($"extra {Extra.gameObject.name} busy in '{Extra.ActiveStateName}', skipped"); return; }
            Needles.Pending++;
            Plugin.Instance.StartCoroutine(Go(evt, stomp, 0f));
        }

        IEnumerator Go(string evt, bool stomp, float delay)
        {
            // wait a beat so the hand has written every needle's Attack X / Y
            yield return null; yield return null;
            Needles.Pending = Math.Max(0, Needles.Pending - 1);
            if (Extra == null || Src == null || !Ready(Extra)) yield break;
            var sx = Src.FsmVariables.FindFsmFloat("Attack X");
            var ax = Extra.FsmVariables.FindFsmFloat("Attack X");
            var ay = Extra.FsmVariables.FindFsmFloat("Attack Y");
            var sy = Src.FsmVariables.FindFsmFloat("Attack Y");
            if (sx == null || ax == null) yield break;
            if (stomp)
            {
                var mx = Mid != null ? Mid.FsmVariables.FindFsmFloat("Attack X") : null;
                float gap = mx != null ? Mathf.Abs(mx.Value - sx.Value) : 0f;
                if (gap < 1.5f || gap > 12f) gap = 4.5f;
                ax.Value = Mathf.Clamp(sx.Value + Dir * gap, 20f, 57f);
            }
            else
            {
                if (ay == null || sy == null) yield break;
                var my = Mid != null ? Mid.FsmVariables.FindFsmFloat("Attack Y") : null;
                // between this side's needle and the middle one; if the middle one has not been set, just offset
                float y = (my != null && Mathf.Abs(my.Value - sy.Value) > 0.3f && Mathf.Abs(my.Value - sy.Value) < 12f) ? (sy.Value + my.Value) * 0.5f : sy.Value + (Slot == "L" ? 2.2f : -2.2f);
                ax.Value = sx.Value;
                ay.Value = y;
            }
            Prepare(Extra, Src);
            Needles.RollStyle(Extra, Tune);
            Extra.SendEvent(evt);
            Plugin.Dbg($"extra needle {Extra.gameObject.name}: {evt} x={ax.Value:0.0} y={(ay != null ? ay.Value : 0):0.0}");
        }

        static IEnumerator Later(PlayMakerFSM f, string evt, float d)
        {
            yield return new WaitForSeconds(d);
            Needles.Pending = Math.Max(0, Needles.Pending - 1);
            if (f != null) f.SendEvent(evt);
        }
    }

    /// <summary>Replaces the vanilla "all three needles Ready" check of the hand: the hand is ready when no needle
    /// (clones included) is armed or stuck in the wall. Needles that are returning don't hold the next attack back.</summary>
    public sealed class AllBladesFree : FsmStateAction
    {
        public Fsm F;
        public GameObject Hand;
        float t0;

        public override void OnEnter() { t0 = Time.time; }

        public override void OnUpdate()
        {
            if (F == null || F.ActiveStateName != "Attacking") return;
            if (Time.time - t0 < 0.15f) return;           // let the blades leave Idle first
            if (Needles.BladesFree(Hand)) F.Event("READY");
        }
    }

    /// <summary>"Wait For Hands Ready" of the boss: opens as soon as the needles have been shot (they are in the wall or
    /// returning), not when they are all back. Strict mode (after a redirect) waits for real readiness.</summary>
    public sealed class HandsGate : FsmStateAction
    {
        public static bool StrictNext;
        public Fsm F;
        public FsmState St;
        float t0;
        bool strict;

        public override void OnEnter() { t0 = Time.time; strict = StrictNext; StrictNext = false; }

        public override void OnUpdate()
        {
            if (F == null || F.ActiveState != St) return;
            float el = Time.time - t0;
            float max = Plugin.C != null ? Plugin.C.HandsMax.Value : 2.5f;
            if (strict)
            {
                // strict mode waits for real readiness, but never hangs: the boss must not stand still for seconds
                if (el < max + 1.5f) return;
                Plugin.Dbg($"strict gate failsafe after {el:0.00}s");
                F.Event(FsmEvent.Finished);
                return;
            }
            if (el < 0.3f) return;                         // blades need a moment to leave Idle
            // last phase: the mod itself fires a needle every second, so "no needle armed" never comes true and the boss's own
            // hand attacks starved. There a few busy needles are allowed (the busy ones get their order later, see GuardedSend).
            bool open = GmsBrain.P6Hands ? Needles.BusyCount(F, false) <= Plugin.C.LastBusyMax.Value : Needles.NoneArmed(F);
            if (el < max && !open) return;  // failsafe, never hang
            Plugin.Dbg($"gate opened after {el:0.00}s");
            F.Event(FsmEvent.Finished);
        }
    }

    /// <summary>First action of states that need both hands (new hand volley, dash): if a needle is still armed or
    /// in the wall, go and wait for the hands strictly instead of restarting them in the middle of an attack.</summary>
    public sealed class RedirectIfBusy : FsmStateAction
    {
        public Fsm F;
        static int lastFrame = -1, sameFrame;

        public override void OnEnter()
        {
            bool busy = false;
            try { busy = !Needles.HandsFree(F); } catch (Exception e) { Plugin.Log.LogError("RedirectIfBusy: " + e); }
            // never bounce between this state and the gate within one frame (PlayMaker stops the whole FSM after 1000 state changes in a frame)
            // last phase: the mod fires needles all the time, a strict wait there means 4 s without the boss's own attacks.
            // The hands start anyway, busy needles get their order later (GuardedSend).
            if (busy && GmsBrain.P6Hands && F.ActiveState != null && F.ActiveState.Name != "DashAttack Prepare") busy = false;
            if (busy && Time.frameCount == lastFrame && ++sameFrame > 2) busy = false;
            else if (Time.frameCount != lastFrame) sameFrame = 0;
            if (busy)
            {
                lastFrame = Time.frameCount;
                Plugin.Dbg("hands busy -> strict wait");
                HandsGate.StrictNext = true;
                bool dash = F.ActiveState != null && F.ActiveState.Name == "DashAttack Prepare";
                F.SetState("Wait For Hands Ready");
                // the rest of the dash-prepare state still ran and set Control.Attack Prepare=true: undo it so the body does not drift
                if (dash && GmsBrain.Cur != null) GmsBrain.Cur.StartCoroutine(GmsBrain.Cur.ClearAttackPrepare());
                return;
            }
            Finish();
        }
    }

    /// <summary>First action of Attack Choice: while the hands are busy, start the web attack if it is allowed
    /// (the web comes from above, the needles from the sides: two attacks at once).</summary>
    public sealed class PreferWeb : FsmStateAction
    {
        public Fsm F;

        public override void OnEnter()
        {
            try
            {
                if (!Needles.HandsFree(F))
                {
                    var can = F.Variables.FindFsmBool("Can Web Strand Attack");
                    var did = F.Variables.FindFsmBool("Did Web Strand Attack");
                    if (can != null && did != null && can.Value && !did.Value)
                    {
                        Plugin.Dbg("hands busy -> WEB ATTACK over the needles");
                        F.Event("WEB ATTACK");
                        return;
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogError("PreferWeb: " + e); }
            Finish();
        }
    }
}


namespace AnyGms
{
    /// <summary>Runs right before a vanilla "send event to Finger Blade" and rolls that needle's type (fast or slow).</summary>
    public sealed class StyleRoll : FsmStateAction
    {
        public PlayMakerFSM Blade;
        public Tune Tune;

        public override void OnEnter()
        {
            try { Needles.RollStyle(Blade, Tune); }
            catch (Exception e) { Plugin.Log.LogError("StyleRoll: " + e); }
            Finish();
        }
    }
}
