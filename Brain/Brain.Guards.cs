using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Watchdogs that keep the fight from stalling: death hang, long phase breaks, height, stuck dash / roar / intro.</summary>
    public partial class GmsBrain
    {
        // ---- death hang: dump what the boss FSMs are waiting for when the fight does not end ----
        float disT = -1f; bool disDumped; float deadAtkT = -1f;
        void DeathWatch()
        {
            if (ph == null || Time.frameCount % 10 != 3) return;
            string s = ph.ActiveStateName;
            // watchdog: the Attack Control FSM must never sit with no active state (PlayMaker stops an FSM after a 1000-step loop) -> restart it
            if (atk != null && s != "Disappear" && s != "Start Death Sequence" && s != "Death Hit" && s != "Dormant" && s != "Init" && string.IsNullOrEmpty(atk.ActiveStateName))
            {
                if (deadAtkT < 0f) deadAtkT = Time.time;
                else if (Time.time - deadAtkT > 1.5f)
                {
                    deadAtkT = -1f;
                    try { atk.enabled = true; atk.Fsm.SetState("Idle"); Plugin.Log.LogWarning("Any GMS: Attack Control had no active state -> restarted in Idle"); }
                    catch (System.Exception e) { Plugin.Log.LogError("atk restart: " + e); }
                }
            }
            else deadAtkT = -1f;
            if (s != "Disappear" && s != "Start Death Sequence") { disT = -1f; return; }
            if (disT < 0f) disT = Time.time;
            if (disDumped || Time.time - disT < 3f) return;
            disDumped = true;
            try
            {
                var sb = new System.Text.StringBuilder("Any GMS death hang dump (" + s + " for " + (Time.time - disT).ToString("0.0") + "s)\n");
                foreach (var f in ph.gameObject.GetComponentsInChildren<PlayMakerFSM>(true))
                    sb.Append("  FSM ").Append(f.gameObject.name).Append("/").Append(f.FsmName).Append(" state=").Append(f.ActiveStateName).Append("\n");
                foreach (var name in new[] { "Start Death Sequence", "Disappear", "Death Hit" })
                {
                    var st = ph.Fsm.GetState(name); if (st == null) continue;
                    sb.Append("  STATE ").Append(name).Append("\n");
                    foreach (var a in st.Actions)
                    {
                        sb.Append("    ").Append(a.GetType().Name).Append(a.Enabled ? "" : " (off)");
                        foreach (var fi in a.GetType().GetFields())
                        {
                            object v; try { v = fi.GetValue(a); } catch { continue; }
                            if (v == null) continue; var fv = v as NamedVariable; string t = fv != null ? fv.Name + "=" + fv.RawValue : (v is FsmEvent ev ? ev.Name : (v.GetType().IsPrimitive || v is string ? v.ToString() : null));
                            if (!string.IsNullOrEmpty(t)) sb.Append(" ").Append(fi.Name).Append("=").Append(t);
                        }
                        sb.Append("\n");
                    }
                    foreach (var tr in st.Transitions) sb.Append("    -> ").Append(tr.EventName).Append(" => ").Append(tr.ToState).Append("\n");
                }
                Plugin.Log.LogInfo(sb.ToString());
            }
            catch (System.Exception e) { Plugin.Log.LogError("DeathWatch: " + e); }
        }

        float breakT = -1f;
        static readonly string[] BreakStates = { "Stagger Hit", "Stagger Fall", "Stagger Pause", "BG Break Sequence", "Rubble M", "Rubble Sides" };
        // Vanilla phase break lasts ~13 s with the boss far below the arena. Cut it short: jump to the next phase setup.
        void BreakGuard()
        {
            float max = Plugin.C != null ? Plugin.C.BreakMax.Value : 0f;
            if (max <= 0.1f) return;
            if (ph == null) return;
            string st = ph.ActiveStateName;
            if (System.Array.IndexOf(BreakStates, st) < 0) { breakT = -1f; return; }
            if (breakT < 0f) { breakT = Time.time; return; }
            if (Time.time - breakT < max || st == "Stagger Hit") return;
            string next = null;
            foreach (var n in new[] { "Set P2", "Set P3", "Set P4", "Set P5", "Set P6" })
            {
                // the "Set Px" state that follows this break: the one the FSM would reach through Rubble Sides
                var rs = ph.Fsm.GetState("Rubble Sides");
                if (rs != null) foreach (var tr in rs.Transitions) if (!string.IsNullOrEmpty(tr.ToState) && tr.ToState.StartsWith("Set P")) next = tr.ToState;
                break;
            }
            if (next == null) next = "Set P4";
            Plugin.Log.LogInfo($"Any GMS: break too long in [{st}], jump to [{next}]");
            breakT = -1f;
            ph.Fsm.SetState(next);
        }

        static bool FreeState(string c)
        {
            if (string.IsNullOrEmpty(c)) return true;
            return c.StartsWith("Rerise") || c.StartsWith("Intro") || c.StartsWith("Move Stop") || c.StartsWith("Dormant")
                || c.StartsWith("Ready") || c.StartsWith("Title") || c.StartsWith("Bound") || c.StartsWith("Begin") || c.StartsWith("Init")
                || c.StartsWith("Stagger") || c.StartsWith("Death") || c.StartsWith("Stun");
        }
        // Keeps the boss from sinking mid-fight (vanilla Drift B / Juke / Attack Prepare go ~7 units down). Not applied to phase breaks, intro, death.
        void KeepHeight()
        {
            float minY = Plugin.C != null ? Plugin.C.MinY.Value : 0f;
            float maxY = Plugin.C != null ? Plugin.C.MaxY.Value : 0f;
            if (minY <= 1f && maxY <= 1f) return;
            if (ctl == null || ph == null) return;
            if (FreeState(ctl.ActiveStateName) || System.Array.IndexOf(BreakStates, ph.ActiveStateName) >= 0) return;
            var p = transform.position;
            if (minY > 1f && p.y < minY && p.y > 125f) transform.position = new Vector3(p.x, minY, p.z);
            else if (maxY > 1f && p.y > maxY && p.y < 200f) transform.position = new Vector3(p.x, maxY, p.z);
        }

        // the boss can sit in a corner for tens of seconds (P4+): glide it back towards the hero
        float lastUnst = -99f;
        public System.Collections.IEnumerator ClearAttackPrepare()
        {
            for (int i = 0; i < 2; i++)
            {
                yield return null;
                if (ctl == null) yield break;
                // only while the dispatcher is still in the hand part it was redirected to: if it has meanwhile started a real dash / roar / web
                // (they need Control in [Attack Prepare]), pulling Control back to Idle would leave the dash hanging in mid-air for good
                if (atk != null && !HandPart(atk.ActiveStateName)) { Plugin.Dbg("cancelled dash: skipped, dispatcher is in [" + atk.ActiveStateName + "]"); yield break; }
                var b = V.B(ctl, "Attack Prepare"); if (b != null) b.Value = false;
                if (ctl.ActiveStateName == "Attack Prepare") { ctl.SendEvent("MOVE START"); Plugin.Dbg("cancelled dash: Control Attack Prepare -> Idle"); }
            }
        }

        static bool HandPart(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s == "Wait For Hands Ready" || s == "Idle" || s == "Set Primary Hand" || s == "Hand Ptn Choice" || s == "Attack Choice" || s == "Rubble Attack?"
                || s == "Stomp Swipe" || s == "Swipe Stomp" || s == "Swp Stomp Swp" || s == "Stomp Swp Stomp" || s == "Swipe Claw" || s == "Claw Swipe" || s.StartsWith("Pincer");
        }


        // ---- dash watchdog. [Dash Attack] ends only when the body passes the arena edge it was flying to. If Control is not in [Attack Prepare]
        //      at that moment (it idles, turns to the hero, keeps its distance), the body never gets there: the boss stands upright with the
        //      slash effect on and does not attack until the next phase. Same for a [DashAttack Prepare] nobody answers. ----
        // the phase roar waits for animation events of the Roar clip; if something replaced the clip it would wait forever
        float roarSince = -1f; string roarWatchState;
        void RoarWatch()
        {
            if (atk == null) return;
            string a = atk.ActiveStateName ?? "";
            if (!a.StartsWith("Roar")) { roarSince = -1f; roarWatchState = null; return; }
            if (a != roarWatchState) { roarWatchState = a; roarSince = Time.time; return; }
            if (Time.time - roarSince < 4f) return;
            roarSince = Time.time;
            Plugin.Log.LogWarning($"Any GMS: roar watchdog: Attack Control sat in [{a}] for 4 s (Control in [{(ctl != null ? ctl.ActiveStateName : "?")}]) - released");
            var dr = V.B(atk, "Do Phase Roar"); if (dr != null) dr.Value = false;
            if (atk.Fsm.GetState("Move Restart 2") != null) atk.Fsm.SetState("Move Restart 2");
            else { if (ctl != null) { var b = V.B(ctl, "Attack Prepare"); if (b != null) b.Value = false; ctl.SendEvent("MOVE START"); } atk.Fsm.SetState("Idle"); }
        }
        float dashSince = -1f; string dashWatchState;
        void DashWatch()
        {
            if (atk == null) return;
            string a = atk.ActiveStateName ?? "";
            if (a != "Dash Attack" && a != "DashAttack Prepare") { dashSince = -1f; dashWatchState = null; return; }
            if (a != dashWatchState) { dashWatchState = a; dashSince = Time.time; return; }
            float lim = a == "Dash Attack" ? 2f : 4f;
            if (Time.time - dashSince < lim) return;
            dashSince = Time.time;
            string cs = ctl != null ? ctl.ActiveStateName : "?";
            Plugin.Log.LogWarning($"Any GMS: dash watchdog: Attack Control sat in [{a}] for {lim:0.#} s (Control in [{cs}], x={transform.position.x:0.0}) - released");
            if (a == "Dash Attack")
            {
                var fx = transform.Find("DashSlash Effect"); if (fx != null) fx.gameObject.SetActive(false);
                atk.SendEvent("END");                                   // -> Dash Attack End -> Move Restart 3 -> Idle
                if (atk.ActiveStateName == "Dash Attack") atk.Fsm.SetState("Dash Attack End");
            }
            else
            {
                if (ctl != null)
                {
                    var b = V.B(ctl, "Attack Prepare"); if (b != null) b.Value = false;
                    if (ctl.ActiveStateName == "Attack Prepare") ctl.SendEvent("MOVE START");
                }
                atk.Fsm.SetState("Idle");
            }
        }
        float wanderT = -1f, wander;
        bool p6Active; public static bool P6Hands; public static bool SideRubble; public static float SideLX, SideRX, SideHw;
        void Unstick()
        {
            if (p6Active) return;
            float sp = Plugin.C != null ? Plugin.C.UnstickSpeed.Value : 0f;
            if (sp <= 0.1f) return;
            if (ctl == null || ph == null) return;
            if (ctl.ActiveStateName != "Attack Prepare" || System.Array.IndexOf(BreakStates, ph.ActiveStateName) >= 0) return;
            var hc = HeroController.instance; if (hc == null) return;
            var p = transform.position;
            if (p.y < 125f || p.y > 200f) return;
            if (Time.time > wanderT) { wanderT = Time.time + Random.Range(2.5f, 4f); wander = Random.Range(-7f, 7f); }
            float tx = Mathf.Clamp(hc.transform.position.x + wander, 31f, 49f);
            if (Mathf.Abs(p.x - tx) < 1f) return;
            float nx = Mathf.MoveTowards(p.x, tx, sp * Time.deltaTime);
            transform.position = new Vector3(nx, p.y, p.z);
            if (Time.time - lastUnst > 5f) { Plugin.Dbg($"unstick: x {p.x:0.0} -> {tx:0.0}"); }
            lastUnst = Time.time;
        }

        // vanilla "Spike Lift Intro" waits 5 s, but in the log it sat for ~15 s: cap it
        float introT = -1f;
        void IntroGuard()
        {
            if (Plugin.C == null || Plugin.C.IntroMax.Value <= 0.5f) return;
            if (atk == null) return;
            string st = atk.ActiveStateName;
            if (st != "Spike Lift Intro") { introT = -1f; return; }
            if (introT < 0f) introT = Time.time;
            if (Time.time - introT > Plugin.C.IntroMax.Value && atk.Fsm.GetState("Set Primary Hand") != null)
            {
                Plugin.Log.LogInfo($"Any GMS: Spike Lift Intro too long ({Time.time - introT:0.0}s) -> Set Primary Hand");
                introT = -1f; atk.Fsm.SetState("Set Primary Hand");
            }
        }
    }
}
