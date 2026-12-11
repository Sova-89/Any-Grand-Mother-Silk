using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>The bell: ring, wave, stun and silk drain.</summary>
    public partial class GmsBrain
    {
        // ---- bell (phases from BellPhases, never P6): the bell glows and rings around the boss, a moment later the wave hits.
        //      A hero standing on the ground is stunned and loses silk; in the air the wave misses. Then one needle on the hero. ----
        int bellStage; float bellT0, bellLast = -99f, bellLockUntil = -1f, bellNeedleAt = -1f, bellPulseT = -99f; string bellPhaseSeen; GameObject bellFx; bool bellFxMissing, bellDumped;
        float atkTimeSaved = -1f, atkTimeTemp;
        // the dispatcher waits in [Idle] for "Attack Time" seconds: stretch that pause while a mod attack plays (works even where the pause is 0)
        void HoldDispatcher(float seconds)
        {
            var v = V.F(atk, "Attack Time"); if (v == null) return;
            if (atkTimeSaved < 0f) atkTimeSaved = v.Value;
            atkTimeTemp = seconds; v.Value = seconds;
            if (atk.ActiveStateName == "Idle") atk.Fsm.SetState("Idle");
        }
        void ReleaseDispatcher()
        {
            if (atkTimeSaved < 0f) return;
            var v = V.F(atk, "Attack Time");
            if (v != null && Mathf.Abs(v.Value - atkTimeTemp) < 0.0001f) v.Value = atkTimeSaved;     // a phase change may have set its own value meanwhile
            atkTimeSaved = -1f;
            if (atk.ActiveStateName == "Idle") atk.Fsm.SetState("Idle");
        }
        static Sprite ringSprite; GameObject bellRing; SpriteRenderer bellRingSr;
        void BellRing(float diameter, float alpha)
        {
            if (bellRing == null)
            {
                if (ringSprite == null)
                {
                    const int N = 256; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color32[N * N];
                    for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        float d = Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f)) / 127.5f;          // 0 centre .. 1 edge
                        float a = d > 1f ? 0f : Mathf.Clamp01(1f - Mathf.Abs(d - 0.93f) / 0.06f) + 0.10f * Mathf.Clamp01(d);  // bright rim, faint fill
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                    }
                    tex.SetPixels32(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp;
                    ringSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
                }
                bellRing = new GameObject("GmsBellRing"); bellRingSr = bellRing.AddComponent<SpriteRenderer>(); bellRingSr.sprite = ringSprite; bellRingSr.sortingOrder = 40;
            }
            if (alpha <= 0.001f) { if (bellRing.activeSelf) bellRing.SetActive(false); return; }
            if (!bellRing.activeSelf) bellRing.SetActive(true);
            var bp = transform.position; bellRing.transform.position = new Vector3(bp.x, bp.y, bp.z - 0.01f);
            bellRing.transform.localScale = new Vector3(diameter, diameter, 1f);
            bellRingSr.color = new Color(1f, 1f, 1f, alpha);
        }
        float bellFxOffAt = -1f;
        void BellFxOff()
        {
            try
            {
                foreach (var f in bellFx.GetComponents<PlayMakerFSM>()) if (f.FsmName == "Control") f.enabled = false;
                bellFx.SetActive(false);
            }
            catch { }
        }
        void BellFxStart()
        {
            bellFxOffAt = Time.time + 3.6f;                 // Pulse Up 2 s + fade out 1 s
            PlayMakerFSM fsm = null;
            foreach (var f in bellFx.GetComponents<PlayMakerFSM>()) if (f.FsmName == "Control") fsm = f;
            foreach (Transform ch in bellFx.transform) if (!ch.gameObject.activeSelf) ch.gameObject.SetActive(true);
            if (!bellDumped)
            {
                bellDumped = true;
                var sb = new System.Text.StringBuilder();
                foreach (var c in bellFx.GetComponentsInChildren<Component>(true)) if (c != null && !(c is Transform)) sb.Append(c.gameObject.name).Append(':').Append(c.GetType().Name).Append((c is Behaviour) && !((Behaviour)c).enabled ? "(off)" : "").Append("; ");
                Plugin.Log.LogInfo("Any GMS: bell fx: active=" + bellFx.activeInHierarchy + " pos=" + bellFx.transform.position + " fsm=" + (fsm != null ? (fsm.enabled ? "on" : "OFF") + " [" + fsm.ActiveStateName + "]" : "none") + " | " + sb);
            }
            string before = fsm != null ? fsm.ActiveStateName : "-", after = before;
            if (fsm != null)
            {
                if (!fsm.enabled) fsm.enabled = true;
                fsm.SendEvent("ATTACK PULSE STUN"); after = fsm.ActiveStateName;
                if (after != "Pulse Up") { try { fsm.Fsm.SetState("Pulse Up"); } catch { } after = fsm.ActiveStateName; }
            }
            bool manual = after != "Pulse Up";
            if (manual)
            {   // the effect's own FSM did not take the order: start its parts by hand
                foreach (var ps in bellFx.GetComponentsInChildren<ParticleSystem>(true)) { try { ps.Play(); } catch { } }
                try
                {
                    var st = fsm != null ? fsm.Fsm.GetState("Pulse Up") : null; AudioClip clip = null;
                    if (st != null) foreach (var a in st.Actions)
                    {
                        var fi = a.GetType().GetField("audioClip"); if (fi == null) continue;
                        var v = fi.GetValue(a); clip = v as AudioClip; if (clip == null && v is FsmObject) clip = ((FsmObject)v).Value as AudioClip;
                        if (clip != null) break;
                    }
                    if (clip != null && Camera.main != null) AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, 1f);
                }
                catch (System.Exception e) { Plugin.Dbg("bell sound: " + e.Message); }
            }
            Plugin.Log.LogInfo($"Any GMS: bell fx: [{before}] -> [{after}]{(manual ? " (started by hand)" : "")}");
        }
        void Bell()
        {
            if (Plugin.C == null || !Plugin.C.Bell.Value || atk == null || ph == null) return;
            var hc = HeroController.instance; if (hc == null) return;
            if (bellLockUntil > 0f && ph != null && (ph.ActiveStateName ?? "") != bellPhaseSeen) bellLockUntil = Time.time;   // the phase changed: no stun across the transition
            if (bellLockUntil > 0f && Time.time >= bellLockUntil) { bellLockUntil = -1f; try { hc.StopRoarLock(); } catch (System.Exception e) { Plugin.Log.LogError("bell unlock: " + e); } }
            string ps = ph.ActiveStateName ?? "";
            bool okPhase = ps.Length == 2 && ps[0] == 'P' && ps != "P6" && Plugin.C.BellPhases.Value.Contains(ps.Substring(1));
            // the effect object is switched off in the game for a reason: left on, its FSM answers the boss's death with a glow over the whole screen
            bool fightOver = ps.StartsWith("Death") || ps.StartsWith("Start Death") || ps == "Disappear";
            if (bellFx != null && bellFx.activeSelf && (fightOver || (bellStage == 0 && Time.time >= bellFxOffAt))) BellFxOff();
            if (fightOver) { if (bellStage > 0) { bellStage = 0; BellRing(0f, 0f); ReleaseDispatcher(); } return; }
            // the phase changed (stagger, break, next phase) before the wave: the bell is cancelled - no wave, no stun, no silk taken
            if (bellStage > 0 && bellStage < 3 && (ps != bellPhaseSeen || !okPhase))
            {
                bellStage = 0; BellRing(0f, 0f); ReleaseDispatcher();
                try { if (bellFx != null && bellFx.activeSelf) BellFxOff(); } catch { }
                Plugin.Log.LogInfo($"Any GMS: bell cancelled - the phase changed to [{ps}] before the wave");
                return;
            }
            if (bellStage > 0)
            {
                float el = Time.time - bellT0, delay = Plugin.C.BellDelay.Value;
                if (bellStage == 1 && el >= 0.05f) { bellStage = 2; try { BellFxStart(); } catch (System.Exception e) { Plugin.Log.LogError("bell fx: " + e); } }
                float R = Plugin.C.BellRadius.Value;
                if (bellStage <= 2) BellRing(Mathf.Lerp(1.5f, 2f * R, Mathf.Clamp01(el / delay)), 0.6f);        // the ring grows to the reach of the wave and gets there exactly when it hits
                if (bellStage == 2 && el >= delay)
                {
                    bellStage = 3; bellPulseT = Time.time;
                    var hp0 = hc.transform.position; var bp0 = transform.position;
                    float dist = Vector2.Distance(new Vector2(hp0.x, hp0.y), new Vector2(bp0.x, bp0.y));
                    bool ground = dist <= R; int took = 0;                 // "ground" = caught by the wave: inside the ring, on the floor or in the air
                    try
                    {   // the wave itself: the ring burst of the cut [Stun Bell Hit] state
                        var st = ctl != null ? ctl.Fsm.GetState("Stun Bell Hit") : null;
                        if (st != null) foreach (var a in st.Actions) if (a.GetType().Name == "StartRoarEmitter") { a.OnEnter(); break; }
                    }
                    catch (System.Exception e) { Plugin.Dbg("bell burst: " + e.Message); }
                    if (ground)
                    {
                        try
                        {
                            took = Mathf.Min(PlayerData.instance.silk, Plugin.C.BellSilk.Value);
                            if (took > 0) hc.TakeSilk(took);
                            if (Plugin.C.BellStun.Value > 0f) { hc.StartRoarLock(); bellLockUntil = Time.time + Plugin.C.BellStun.Value; }
                        }
                        catch (System.Exception e) { Plugin.Log.LogError("bell stun: " + e); }
                    }
                    Plugin.Log.LogInfo($"Any GMS: bell wave: hero {dist:0.0} from the boss, reach {R:0.0}: {(ground ? "caught - stunned " + Plugin.C.BellStun.Value.ToString("0.0") + " s, silk -" + took + " (had " + (PlayerData.instance.silk + took) + ")" : "out of reach")}");
                    if (Plugin.C.BellNeedle.Value) bellNeedleAt = Time.time;
                }
                else if (bellStage == 3)
                {
                    float fl = el - delay;                                                                      // flash, then gone
                    BellRing(2f * R * (1f + 0.15f * Mathf.Clamp01(fl / 0.3f)), fl < 0.3f ? 0.95f * (1f - fl / 0.3f) : 0f);
                    if (bellNeedleAt > 0f)
                    {
                        var b = FreeBlade();
                        if (b != null) { FireNeedleAt(b, hc.transform.position.x, bellLockUntil < 0f); bellNeedleAt = -1f; }
                        else if (Time.time - bellNeedleAt > 0.6f) bellNeedleAt = -1f;
                    }
                    if (fl >= 0.5f) { bellStage = 0; bellLast = Time.time; BellRing(0f, 0f); ReleaseDispatcher(); }
                }
                return;
            }
            if (!okPhase) return;
            if (bellPhaseSeen != ps) { bellPhaseSeen = ps; bellLast = Mathf.Max(bellLast, Time.time - Plugin.C.BellCooldown.Value + 5f); }   // first bell 5 s into the phase
            if (Time.time - bellLast < Plugin.C.BellCooldown.Value || bellFxMissing) return;
            if (seriesLeft > 0 || waveNext > 0f || pairSecondAt > 0f || Time.time - pairLast < 1.5f) return;
            string a0 = atk.ActiveStateName ?? "";
            bool withHands = Plugin.C.BellWithHands.Value;
            if (withHands) { if (!(a0 == "Wait For Hands Ready" || a0 == "Set Primary Hand") || kW || kR || kS) return; }   // with a hand volley: the ring drives the hero out, the hands strike where he goes
            else if ((a0 != "Idle" && !a0.StartsWith("Move Restart")) || kW || kR || kS) return;          // from the pause after an attack
            if (Time.time - dashTrailLast < 1.0f) return;                                                // the dash trail is still landing
            if (ctl != null && !string.IsNullOrEmpty(ctl.ActiveStateName) && (FreeState(ctl.ActiveStateName) || ctl.ActiveStateName.Contains("Stun"))) return;
            if (bellFx == null)
            {
                var t = transform.parent != null ? transform.parent.Find("Bell_Hub_Attack_Effect") : null;
                if (t == null) { bellFxMissing = true; Plugin.Log.LogWarning("Any GMS: bell: Bell_Hub_Attack_Effect not found in this arena, the bell attack is off"); return; }
                bellFx = t.gameObject;
            }
            var bp = transform.position; var fp = bellFx.transform.position;
            bellFx.transform.position = new Vector3(bp.x, bp.y, fp.z);
            if (!bellFx.activeSelf) bellFx.SetActive(true);
            bellStage = 1; bellT0 = Time.time; bellNeedleAt = -1f;
            if (!withHands) HoldDispatcher(Plugin.C.BellDelay.Value + 0.5f);                               // alone, the bell is the attack: nothing else starts meanwhile
            Plugin.Log.LogInfo($"Any GMS: bell start (phase {ps}, dispatcher in [{a0}]), wave in {Plugin.C.BellDelay.Value:0.0} s");
        }
    }
}
