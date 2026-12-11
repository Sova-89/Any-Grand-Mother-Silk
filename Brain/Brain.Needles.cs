using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>The mod's own needle attacks: pair, series, dash trail, wave, aimed needle; the list of needles.</summary>
    public partial class GmsBrain
    {
        // a needle fired straight from our code must not inherit the rotation / height of its last (swipe) attack: vertical stab onto the floor
        static void PrepStomp(PlayMakerFSM b)
        {
            try
            {
                var ar = V.F(b, "Attack Rotation"); if (ar != null) ar.Value = 90f;
                var ay = V.F(b, "Attack Y"); if (ay != null && (ay.Value < 133f || ay.Value > 136.5f)) ay.Value = 134.3f;
            }
            catch { }
        }



        // ---- needle pair: one needle on the hero, a moment later a second one where he is running to ----
        float pairLast = -99f, pairCheck = -99f, pairSecondAt = -1f, pairX1;
        PlayMakerFSM FreeBlade()
        {
            EnsureAllBlades(); if (allBlades == null || allBlades.Length == 0) return null;
            int off = Random.Range(0, allBlades.Length);
            for (int i = 0; i < allBlades.Length; i++)
            {
                var b = allBlades[(i + off) % allBlades.Length]; if (b == null) continue;
                var r = V.B(b, "Ready"); if (r != null && r.Value && V.F(b, "Attack X") != null) return b;
            }
            return null;
        }
        void FireNeedleAt(PlayMakerFSM b, float x, bool track)
        {
            V.F(b, "Attack X").Value = Mathf.Clamp(x, 23f, 55f);
            try { Needles.SetStyle(b, true, tune); } catch { }
            if (track) { aimedId = b.GetInstanceID(); aimedT = Time.time; aimedTrackT = -1f; }
            PrepStomp(b); AimedFire = true; try { b.SendEvent("STOMP"); } finally { AimedFire = false; }
        }
        void NeedlePair()
        {
            if (Plugin.C == null || Plugin.C.PairChance.Value <= 0f || atk == null || ph == null) return;
            var hc = HeroController.instance; if (hc == null) return;
            float hx = hc.transform.position.x;
            if (pairSecondAt > 0f)
            {
                if (Time.time < pairSecondAt) return;
                if (Time.time - pairSecondAt > 0.5f) { pairSecondAt = -1f; Plugin.Dbg("needle pair: no free blade for the second needle"); return; }
                var b2 = FreeBlade(); if (b2 == null) return;
                // where is he going: his speed, else the side he stepped to since the first needle, else the side with more room
                float dir = Mathf.Abs(heroVx) > 1.5f ? Mathf.Sign(heroVx) : Mathf.Abs(hx - pairX1) > 0.4f ? Mathf.Sign(hx - pairX1) : ((55f - hx) > (hx - 23f) ? 1f : -1f);
                float tx = Mathf.Clamp(hx + dir * Plugin.C.PairLead.Value, 23f, 55f);
                FireNeedleAt(b2, tx, false);
                pairSecondAt = -1f;
                Plugin.Log.LogInfo($"Any GMS: needle pair 2/2 at x={tx:0.0} (hero x={hx:0.0} vx={heroVx:0.0}) via {b2.gameObject.name}");
                return;
            }
            if ((!p6Active && Time.time - pairCheck < 1f) || Time.time - pairLast < Plugin.C.PairCooldown.Value) return; pairCheck = Time.time;
            string ps = ph.ActiveStateName ?? "";
            if (!(ps.Length == 2 && ps[0] == 'P')) return;                                   // only inside a fight phase (not roars, breaks, death)
            if (waveNext > 0f || Time.time - waveLast < 3f) return;                           // not on top of a needle wave
            if (!p6Active && DashBusy) return;                                                 // not on top of a dash and its trail
            if (p6Active && !P6Turn(3)) return;                                                // last phase: only in the mod's turn, and only if this turn is the pair's
            if (seriesLeft > 0 || Time.time - seriesLastFire < 2f) return;                    // not on top of a needle series
            if (bellStage > 0) return;                                                         // not on top of the bell
            if (!p6Active)
            {
                string a = atk.ActiveStateName ?? "";
                if (kW || kR || kS || (a != "Idle" && a != "Wait For Hands Ready")) return;   // never together with web, rocks, spikes, dash
                if (ctl != null && !string.IsNullOrEmpty(ctl.ActiveStateName) && (FreeState(ctl.ActiveStateName) || ctl.ActiveStateName.Contains("Stun"))) return;
            }
            if (!p6Active && Random.value > Plugin.C.PairChance.Value) return;
            int free = 0; EnsureAllBlades();
            if (allBlades != null) foreach (var b in allBlades) { if (b == null) continue; var r = V.B(b, "Ready"); if (r != null && r.Value) free++; }
            if (free < 2) return;
            var b1 = FreeBlade(); if (b1 == null) return;
            FireNeedleAt(b1, hx, true);
            pairX1 = hx; pairLast = Time.time; pairSecondAt = Time.time + Plugin.C.PairDelay.Value; p6NeedleT = Time.time; p6TurnUsed = true;
            Plugin.Log.LogInfo($"Any GMS: needle pair 1/2 at hero x={hx:0.0} via {b1.gameObject.name}");
        }


        // ---- needle series (phases from SeriesPhases, never P6): single needles aimed exactly at the hero, each one from a new angle ----
        public static bool AimedSeries; public static float AimedTilt, AimedHx, AimedHy, AimedTiltUsed;
        bool seriesOver, seriesFromStart; float seriesStartT; int seriesTotal; int seriesLeft, seriesIdx, seriesDir = 1; float seriesNext = -1f, seriesLast = -99f, seriesLastFire = -99f, seriesHold = -99f; float[] seriesAngles;
        void NeedleSeries()
        {
            if (Plugin.C == null || Plugin.C.SeriesCount.Value <= 0 || atk == null || ph == null) return;
            var hc = HeroController.instance; if (hc == null) return;
            string ps = ph.ActiveStateName ?? "";
            bool okPhase = ps.Length == 2 && ps[0] == 'P' && ps != "P6" && Plugin.C.SeriesPhases.Value.Contains(ps.Substring(1));
            if (seriesLeft > 0)
            {
                if (!okPhase) { seriesLeft = 0; seriesLast = Time.time; return; }
                // the series is the attack: the dispatcher waits in Idle until it is over - except in the phases where it goes on top of the hands
                if (!seriesOver && atk.ActiveStateName == "Idle" && Time.time - seriesHold > 0.25f) { seriesHold = Time.time; atk.Fsm.SetState("Idle"); }
                if (Time.time < seriesNext) return;
                var b = FreeBlade();
                if (b == null)
                {
                    if (Time.time - seriesNext > 0.6f) { seriesNext = Time.time; seriesLeft--; Plugin.Dbg("needle series: no free blade, one needle skipped"); if (seriesLeft == 0) seriesLast = Time.time; }
                    return;
                }
                var hp = hc.transform.position; float tilt = seriesAngles[seriesIdx];
                V.F(b, "Attack X").Value = Mathf.Clamp(hp.x, 23f, 55f);
                try { Needles.SetStyle(b, true, tune); } catch { }
                AimedTilt = tilt; AimedTiltUsed = 0f; AimedHx = hp.x; AimedHy = hp.y; AimedSeries = true; AimedFire = true;
                try { b.SendEvent("STOMP"); } finally { AimedFire = false; AimedSeries = false; }
                int num = seriesTotal - seriesLeft + 1;
                Plugin.Log.LogInfo($"Any GMS: needle series {num}/{seriesTotal} tilt={AimedTiltUsed:0} (asked {tilt:0}) at hero ({hp.x:0.0},{hp.y:0.0}) from x={V.F(b, "Attack X").Value:0.0} via {b.gameObject.name}");
                int len = seriesAngles.Length;
                seriesIdx += seriesDir;
                if (seriesIdx >= len) { seriesIdx = Mathf.Max(0, len - 2); seriesDir = -1; } else if (seriesIdx < 0) { seriesIdx = Mathf.Min(1, len - 1); seriesDir = 1; }
                seriesLeft--; seriesLastFire = Time.time; seriesNext = Time.time + Plugin.C.SeriesStep.Value;
                if (seriesLeft == 0) seriesLast = seriesFromStart ? seriesStartT : Time.time;
                return;
            }
            if (!okPhase || Time.time - seriesLast < (p5Mode || (ph != null && ph.ActiveStateName == "P5") ? Plugin.C.SeriesCooldownP5.Value : Plugin.C.SeriesCooldown.Value)) return;
            if (waveNext > 0f || pairSecondAt > 0f || bellStage > 0 || DashBusy) return;
            // phase 1: it starts together with a hand volley and goes on top of it; elsewhere only from a clean pause between attacks
            string a1 = atk.ActiveStateName ?? "";
            bool over = ps == "P1" && Plugin.C.SeriesOverHands.Value;
            if (over) { if (!(a1 == "Wait For Hands Ready" || a1 == "Set Primary Hand") || kW || kR || kS) return; }
            else if (a1 != "Idle" || kH || kW || kR || (kS && !p5Mode)) return;
            seriesOver = over;
            if (ctl != null && !string.IsNullOrEmpty(ctl.ActiveStateName) && (FreeState(ctl.ActiveStateName) || ctl.ActiveStateName.Contains("Stun"))) return;
            var la = new System.Collections.Generic.List<float>();
            foreach (var t in Plugin.C.SeriesAngles.Value.Split(new[] { ',', ';', ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            { float v; if (float.TryParse(t.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) la.Add(Mathf.Clamp(v, -60f, 60f)); }
            if (la.Count == 0) la.Add(0f);
            seriesAngles = la.ToArray(); if (seriesIdx >= seriesAngles.Length || seriesIdx < 0) seriesIdx = 0;
            seriesLeft = ps == "P1" ? Plugin.C.SeriesCountP1.Value : Plugin.C.SeriesCount.Value; seriesNext = Time.time; seriesLast = Time.time;
            seriesStartT = Time.time; seriesFromStart = ps == "P1"; seriesTotal = seriesLeft;     // phase 1: the pause runs from the start of the series, not its end
            Plugin.Log.LogInfo($"Any GMS: needle series start ({seriesLeft} needles, phase {ps}{(seriesOver ? ", on top of the hands" : "")})");
        }



        // ---- dash trail: while the boss flies across the arena in its dash, the needles stab down one after another along its path,
        //      each at the spot it has just passed (they land about half a second behind it, with gaps to stand in). Every dash has it;
        //      the mod's own random needle attacks do not start during a dash, so nothing doubles up. ----
        // the path is recorded as points every DashTrailStep units; a needle goes to the oldest point not yet covered as soon as one is free,
        // so after a hand volley (needles still out) the trail catches up along the path already flown instead of staying one needle short
        float trailLastX, dashTrailLast = -99f, trailEndT = -1f; int trailCount, trailPoints; bool trailOn;
        readonly System.Collections.Generic.Queue<float> trailQueue = new System.Collections.Generic.Queue<float>();
        bool DashBusy { get { return (atk != null && (atk.ActiveStateName ?? "").StartsWith("Dash")) || trailQueue.Count > 0 || Time.time - dashTrailLast < 1.0f; } }
        void DashTrail()
        {
            if (Plugin.C == null || !Plugin.C.DashTrail.Value || atk == null) return;
            bool flying = (atk.ActiveStateName ?? "") == "Dash Attack";
            if (flying)
            {
                float x = transform.position.x;
                if (!trailOn) { trailOn = true; trailCount = 0; trailPoints = 0; trailQueue.Clear(); trailLastX = x - 1000f; trailEndT = -1f; }
                if (trailPoints < Plugin.C.DashTrailMax.Value && Mathf.Abs(x - trailLastX) >= Plugin.C.DashTrailStep.Value && x >= 22f && x <= 56f)
                { trailQueue.Enqueue(x); trailLastX = x; trailPoints++; }
            }
            else if (trailOn)
            {
                if (trailEndT < 0f) trailEndT = Time.time;
                // the dash is over: what is still in the queue may land for up to DashTrailCatchUp seconds, the rest is dropped
                if (trailQueue.Count == 0 || Time.time - trailEndT > Plugin.C.DashTrailCatchUp.Value)
                {
                    Plugin.Log.LogInfo($"Any GMS: dash trail: {trailCount} needles" + (trailQueue.Count > 0 ? $" ({trailQueue.Count} dropped, no free needle)" : ""));
                    trailQueue.Clear(); trailOn = false; return;
                }
            }
            else return;
            // one needle per frame at most, to the oldest uncovered point
            if (trailQueue.Count == 0) return;
            var b = FreeBlade(); if (b == null) return;
            float tx = trailQueue.Dequeue();
            FireNeedleAt(b, tx, false);
            trailCount++; dashTrailLast = Time.time;
            Plugin.Dbg($"dash trail needle {trailCount} at x={tx:0.0} via {b.gameObject.name}{(flying ? "" : " (catching up)")}");
        }

        // ---- needle wave: three needles drop in a chain left-to-right (or right-to-left) with a fixed rhythm ----
        float forceWaveAt = -1f; float waveNext = -1f, waveCheck = -99f, waveLast = -99f; int waveI; float waveDir, waveX0; PlayMakerFSM[] waveB;
        void NeedleWave()
        {
            if (Plugin.C == null || Plugin.C.WaveChance.Value <= 0f || atk == null) return;
            EnsureAllBlades(); if (blades == null || blades.Length == 0) return;
            var hc = HeroController.instance; if (hc == null) return;
            if (waveNext > 0f)
            {
                if (Time.time < waveNext) return;
                var b = waveB[waveI];
                var ready = b != null ? V.B(b, "Ready") : null; var ax = b != null ? V.F(b, "Attack X") : null;
                if (ready != null && ax != null && ready.Value)
                { ax.Value = Mathf.Clamp(hc.transform.position.x + waveDir * Plugin.C.WaveStep.Value * (waveB.Length - 1 - waveI), 23f, 55f); PrepStomp(b); b.SendEvent("STOMP"); }
                waveI++; waveNext = waveI >= waveB.Length ? -1f : Time.time + Plugin.C.WaveDelay.Value;
                return;
            }
            bool forced = p6Active && forceWaveAt > 0f && Time.time >= forceWaveAt;
            bool turnMode = p6Active;
            if (turnMode && !forced && !P6Turn(2)) return;
            if (!forced && ((!turnMode && Time.time - waveCheck < 1f) || Time.time - waveLast < (p6Active ? Plugin.C.LastWaveCooldown.Value : Plugin.C.WaveCooldown.Value))) return; waveCheck = Time.time;
            if (!forced && (pairSecondAt > 0f || Time.time - pairLast < 3f)) return;          // not on top of a needle pair
            if (!p6Active && DashBusy) return;                                                 // not on top of a dash and its trail
            if (p6Active && !forced && !P6Turn(2)) return;           // last phase: in the mod's turn - except the wave that answers the dash wind-up sound, which always comes
            if (seriesLeft > 0 || Time.time - seriesLastFire < 2f) return;                    // not on top of a needle series
            if (bellStage > 0) return;                                                         // not on top of the bell
            if (!p6Active && (kH || kW || kR || kS || atk.ActiveStateName != "Idle")) return;
            if (ph != null && System.Array.IndexOf(BreakStates, ph.ActiveStateName) >= 0) return;
            if (!forced && !p6Active && Random.value > Plugin.C.WaveChance.Value) return;
            var free = new System.Collections.Generic.List<PlayMakerFSM>();
            foreach (var b in blades) { if (b == null) continue; var r = V.B(b, "Ready"); if (r != null && r.Value) free.Add(b); }
            if (forced)
            {
                // the sound has played: the wave comes with whatever needles are free; no free needle yet - wait for one, up to 1.5 s
                if (free.Count == 0) { if (Time.time - forceWaveAt > 1.5f) { forceWaveAt = -1f; Plugin.Dbg("last phase: wave after the dash sound dropped, no free needle"); } return; }
                forceWaveAt = -1f;
            }
            else if (free.Count < 3) return;
            waveB = free.ToArray(); waveI = 0; waveLast = Time.time; if (p6Active) { p6TurnUsed = true; p6NeedleT = Time.time; }
            float hx = hc.transform.position.x;
            waveDir = (55f - hx) > (hx - 23f) ? 1f : -1f; if (Random.value < 0.25f) waveDir = -waveDir;
            waveX0 = hx + waveDir * 5f;
            if (hx + waveDir * Plugin.C.WaveStep.Value * 2 > 55f || hx + waveDir * Plugin.C.WaveStep.Value * 2 < 23f) waveDir = -waveDir;
            waveNext = Time.time + 0.01f;
            Plugin.Log.LogInfo($"Any GMS: needle wave dir={waveDir:0} x0={waveX0:0.0}");
        }
        // ---- aimed needle: a hero hovering far from the boss gets one needle dropped right on him ----
        float aimT = -1f, lastAim = -99f, aimDiag = -99f, aimOff = -99f, noBladeLog = -99f; PlayMakerFSM[] blades;
        public static bool AimedFire; int aimedId; float aimedT, aimedTrackT = -1f, prevHx, prevHt, heroVx;
        void AimedNeedle()
        {
            if (Plugin.C == null || !Plugin.C.AimNeedle.Value) return;
            if (p6Active) return;                                                  // last phase: the turns already aim a needle at the hero
            if (DashBusy) return;                                                              // the dash has its own needles (the trail)
            if (Time.frameCount % 4 != 2) return;
            var hc = HeroController.instance; if (hc == null) return;
            var hp0 = hc.transform.position;
            if (hp0.y > Plugin.C.AirY.Value - 1f && Time.time - aimDiag > 3f) { aimDiag = Time.time; Plugin.Dbg($"aim check: hero x={hp0.x:0.0} y={hp0.y:0.0} boss x={transform.position.x:0.0} cheese={CheeseAir(hp0)} timer={(aimT < 0f ? -1f : Time.time - aimT):0.0}"); }
            if (!CheeseAir(hp0)) { if (aimT >= 0f && Time.time - aimOff > 0.5f) aimT = -1f; if (aimT < 0f) aimOff = Time.time; return; }
            aimOff = Time.time;
            if (aimT < 0f) { aimT = Time.time; return; }
            if (Time.time - aimT < Plugin.C.AirTime.Value || Time.time - lastAim < Plugin.C.AimCooldown.Value) return;
            if (ph != null && System.Array.IndexOf(BreakStates, ph.ActiveStateName) >= 0) return;
            EnsureAllBlades();
            foreach (var b in blades)
            {
                if (b == null) continue;
                var ready = V.B(b, "Ready"); var ax = V.F(b, "Attack X");
                if (ready == null || ax == null || !ready.Value) continue;
                ax.Value = Mathf.Clamp(hc.transform.position.x, 23f, 55f);
                lastAim = Time.time; aimT = -1f;
                Plugin.Log.LogInfo($"Any GMS: aimed needle at hero (x={hc.transform.position.x:0.0} y={hc.transform.position.y:0.0}) via {b.gameObject.name}");
                try { Needles.SetStyle(b, true, tune); } catch { }
                aimedId = b.GetInstanceID(); aimedT = Time.time; aimedTrackT = -1f;
                PrepStomp(b); AimedFire = true; try { b.SendEvent("STOMP"); } finally { AimedFire = false; }
                return;
            }
            if (Time.time - noBladeLog > 3f) { noBladeLog = Time.time; string sb = ""; foreach (var b in blades) if (b != null) sb += b.gameObject.name + ":" + b.ActiveStateName + " "; Plugin.Dbg("aimed needle: no free blade -> " + sb); }
        }

        void EnsureAllBlades()
        {
            // the needles (the game's and the mod's clones) exist from the start of the scene: scan often in the first seconds, then rarely;
            // right away if one of them is gone
            bool lost = allBlades != null && System.Array.IndexOf(allBlades, null) >= 0;
            if (allBlades != null && !lost && Time.time < bladeScanAt) return;
            bladeScanAt = Time.time + (Time.time - setupT < 10f ? 2f : 10f);
            var l = new System.Collections.Generic.List<PlayMakerFSM>(); var lm = new System.Collections.Generic.List<PlayMakerFSM>();
            foreach (var f in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None))
            {
                if (f.FsmName != "Control") continue; string n = f.gameObject.name;
                if (!n.StartsWith("Finger Blade")) continue;
                l.Add(f); if (n == "Finger Blade M" || n == "Finger Blade L" || n == "Finger Blade R") lm.Add(f);
            }
            allBlades = l.ToArray(); blades = lm.ToArray();
        }
        // needles that are stuck in the wall / returning are not interactive: no pogo, no harpoon, no tink, no contact damage
        readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Collider2D>> offCols = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Collider2D>>();
        bool inactiveLogged;
        void NoStuckInteract()
        {
            if (Plugin.C == null || !Plugin.C.NoStuckInteract.Value || Time.frameCount % 2 != 0) return;
            EnsureAllBlades();
            foreach (var b in allBlades)
            {
                if (b == null) continue;
                string s = b.ActiveStateName ?? "";
                bool inactive = s == "Thunk" || s == "Thunk Tink" || s == "Pull Out" || s == "Return";
                int id = b.GetInstanceID();
                System.Collections.Generic.List<Collider2D> mine;
                offCols.TryGetValue(id, out mine);
                if (inactive)
                {
                    if (mine != null) continue;
                    mine = new System.Collections.Generic.List<Collider2D>();
                    foreach (var c in b.GetComponentsInChildren<Collider2D>(false))
                        if (c != null && c.enabled) { c.enabled = false; mine.Add(c); if (!inactiveLogged) Plugin.Dbg($"needle collider off: {c.gameObject.name} layer={LayerMask.LayerToName(c.gameObject.layer)} trigger={c.isTrigger} state={s}"); }
                    inactiveLogged = true;
                    offCols[id] = mine;
                }
                else if (mine != null)
                {
                    foreach (var c in mine) if (c != null) c.enabled = true;
                    offCols.Remove(id);
                }
            }
        }
        PlayMakerFSM[] allBlades; float bladeScanAt = -1f, setupT;
        // a needle the mod aimed at the hero follows him for the first part of its wind-up, then locks (readable and fair)
        void AimTrack()
        {
            var hc = HeroController.instance; if (hc == null) return;
            EnsureAllBlades();
            { float dtv = Time.time - prevHt; if (dtv > 0.001f) { float v = (hc.transform.position.x - prevHx) / dtv; heroVx = Mathf.Lerp(heroVx, Mathf.Clamp(v, -14f, 14f), 0.3f); prevHx = hc.transform.position.x; prevHt = Time.time; } }
            if (aimedId == 0 || Time.time - aimedT >= 1.5f) return;
            foreach (var ab in allBlades)
            {
                if (ab == null || ab.GetInstanceID() != aimedId) continue;
                string st = ab.ActiveStateName ?? "";
                if (st == "Antic Pause" || st == "Antic Pull")
                {
                    if (aimedTrackT < 0f) aimedTrackT = Time.time;
                    if (Time.time - aimedTrackT < Plugin.C.AimTrackTime.Value)
                    {
                        float tgt = Mathf.Clamp(hc.transform.position.x + heroVx * Plugin.C.AimLead.Value, 23f, 55f);
                        var tr0 = ab.transform; var q = tr0.position;
                        float nx0 = Mathf.MoveTowards(q.x, tgt, Plugin.C.AimTrackSpeed.Value * Time.deltaTime);
                        tr0.position = new Vector3(nx0, q.y, q.z);
                        var ax0 = V.F(ab, "Attack X"); if (ax0 != null) ax0.Value = nx0;
                    }
                }
                return;
            }
        }
    }
}
