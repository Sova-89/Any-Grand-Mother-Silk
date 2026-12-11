using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Lives on Silk Boss. Speeds up the body animations (dash wind-up, web cast, drifts) per clip.
    /// The FSM waits for the animation to finish, so everything that follows speeds up with it.</summary>
    public partial class GmsBrain : MonoBehaviour
    {
        Tune tune;
        tk2dSpriteAnimator anim;

        public static GmsBrain Cur;
        // hero in the air AND away from the boss body: pogo on the boss itself (up to y~145 in the last phase) is legit
        public static bool CheeseAir(Vector3 hero)
        {
            if (Plugin.C == null || hero.y <= Plugin.C.AirY.Value) return false;
            if (Cur == null) return true;
            // phases 5-6 force the hero into the air (the whole floor is spikes): the wide zone stays there
            string s = Cur.ph != null ? (Cur.ph.ActiveStateName ?? "") : "";
            bool late = Cur.p6Active || Cur.p5Mode || s == "P5" || s == "P6" || s == "Set P5" || s == "Set P6" || s == "HP Check 5" || s == "HP Check 6";
            return Mathf.Abs(hero.x - Cur.transform.position.x) > (late ? Plugin.C.NearBoss.Value : Plugin.C.NearBossEarly.Value);
        }

        public void Setup(Tune t)
        {
            tune = t; Cur = this; setupT = Time.time; V.Clear();
            SpriteDump.Run(this);
            InP6 = false;
            anim = GetComponent<tk2dSpriteAnimator>();
        }

        HealthManager hm; int lastHp = int.MinValue; bool hmSearched, p1Buffed;
        // Boss HP buff: every time the boss's HP goes UP (start of the fight, new HP bar at a phase change) multiply the new value.
        void HpBuff()
        {
            float mult = Plugin.C != null ? Plugin.C.HpMult.Value : 1f;
            if (mult <= 1.01f) return;
            if (hm == null)
            {
                if (hmSearched && Time.frameCount % 120 != 0) return;
                hmSearched = true;
                hm = GetComponent<HealthManager>();
                if (hm == null) return;
            }
            int hp = hm.hp;
            // the first HP bar is set before we ever read it, so the "HP went up" rule below never saw it: buff it once when P1 starts
            if (!p1Buffed && ph != null && ph.ActiveStateName == "P1" && hp > 0)
            {
                p1Buffed = true;
                int nv1 = Mathf.RoundToInt(hp * mult);
                hm.hp = nv1; lastHp = nv1;
                Plugin.Log.LogInfo($"Any GMS: boss HP {hp} -> {nv1} (x{mult}, first bar)");
                return;
            }
            if (lastHp == int.MinValue) { lastHp = hp; return; }
            // a new HP bar is the fight RAISING the HP (the old bar is spent, the next phase sets a fresh one). Any drop is damage,
            // however big: a strong hit of 200-500 used to be taken for a new bar and multiplied the HP again and again
            if (hp > lastHp && hp > 0)
            {
                int nv = (int)Mathf.Min(hp * mult, 5000000f);
                hm.hp = nv; lastHp = nv;
                Plugin.Log.LogInfo($"Any GMS: boss HP {hp} -> {nv} (x{mult})");
            }
            else lastHp = hp;
        }

        float logT; string logC, logP, logA;
        PlayMakerFSM ctl, ph;
        // the boss's own three FSMs, looked up once
        void Bind()
        {
            if (ctl != null && ph != null && atk != null) return;
            foreach (var f in GetComponents<PlayMakerFSM>())
            { if (f.FsmName == "Control") ctl = f; else if (f.FsmName == "Phase Control") ph = f; else if (f.FsmName == "Attack Control") atk = f; }
        }
        void LogPos()
        {
            if (tune == null || !tune.Debug) return;
            string c0 = ctl != null ? ctl.ActiveStateName : "?", p0 = ph != null ? ph.ActiveStateName : "?", a0 = atk != null ? atk.ActiveStateName : "?";
            if (c0 == logC && p0 == logP && a0 == logA && Time.time - logT < 0.5f) return;
            logC = c0; logP = p0; logA = a0; logT = Time.time;
            string key = c0 + "/" + p0 + "/atk=" + a0;
            var p = transform.position;
            Plugin.Log.LogInfo($"Any GMS pos: t={Time.time:0.0} y={p.y:0.0} x={p.x:0.0} control/phase={key} clip={(anim != null && anim.CurrentClip != null ? anim.CurrentClip.name : "-")}");
        }

        void OnDestroy() { P6Hands = false; try { OrbsClear(); if (orbTemplate != null) Destroy(orbTemplate); if (ringBeam != null) Destroy(ringBeam); } catch { } try { if (stHooked != null) stHooked.OnTakenDamage -= OnHeroDamage; } catch { } try { if (bellFx != null && bellFx.activeSelf) BellFxOff(); } catch { } try { if (bellRing != null) Destroy(bellRing); } catch { } try { StatsFightEnd("scene left"); } catch { } try { if (bellLockUntil > 0f && HeroController.instance != null) HeroController.instance.StopRoarLock(); } catch { } }


        void LateUpdate()
        {
            Bind();
            BreakGuard();
            IntroGuard();
            Unstick();
            KeepHeight();
            MatrixGuard();
            RubbleGuard();
            LastPhase(); InP6 = p6Active;
            SpikeFloorMode();
            SpikePattern();
            DashTrail();
            AimedNeedle();
            NeedleWave();
            NeedlePair();
            NeedleSeries();
            Bell();
            Orbs();
            AirSwipeTrack();
            AimTrack();
            NoStuckInteract();
            DeathWatch();
            DashWatch();
            RoarWatch();
            LogPos();
            HpBuff();
            FightStats();
            if (anim == null || tune == null) return;
            var clip = anim.CurrentClip;
            if (clip == null || clip.fps <= 0f) return;
            float mult = 1f;
            System.Collections.Generic.KeyValuePair<float, float> e;
            if (Tune.Clips.TryGetValue(clip.name, out e))
            {
                float secs = clip.frames != null ? clip.frames.Length / clip.fps : 0f;
                mult = tune.ClipMult(e.Key, secs, e.Value);
            }
            float target = clip.fps * mult;
            if (Mathf.Abs(anim.ClipFps - target) > 0.01f) anim.ClipFps = target;
        }
    }
}
