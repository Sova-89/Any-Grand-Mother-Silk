using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Fight statistics in the log: every hit taken, totals per phase and per fight.</summary>
    public partial class GmsBrain
    {
        // ---- fight statistics: one line per hit taken, a summary per phase and for the whole fight (event-driven, nothing per frame beyond one health read) ----
        string stPhase; float stPhaseT, stFightT = -1f; int stHp = int.MinValue, stHits, stHeals, stPhHits, stPhHeals; bool stPrinted;
        readonly System.Collections.Generic.Dictionary<string, int> stCause = new System.Collections.Generic.Dictionary<string, int>(), stPhCause = new System.Collections.Generic.Dictionary<string, int>();
        readonly System.Collections.Generic.List<string> stPhLines = new System.Collections.Generic.List<string>();
        static string Fmt(System.Collections.Generic.Dictionary<string, int> d)
        { if (d.Count == 0) return "-"; var sb = new System.Text.StringBuilder(); foreach (var kv in d) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' '); return sb.ToString().TrimEnd(); }
        void FightStats()
        {
            if (Plugin.C == null || !Plugin.C.FightStats.Value || ph == null) return;
            string s = ph.ActiveStateName ?? "";
            bool inFight = s.Length == 2 && s[0] == 'P' && s[1] >= '1' && s[1] <= '6';
            if (inFight && s != stPhase)
            {
                if (stPhase != null) StatsPhaseEnd();
                if (stFightT < 0f) { stFightT = Time.time; stPrinted = false; }
                stPhase = s; stPhaseT = Time.time; stPhHits = 0; stPhHeals = 0; stPhCause.Clear();
                Plugin.Log.LogInfo("Any GMS STAT: phase " + s + " start, boss hp " + (hm != null ? hm.hp.ToString() : "?"));
            }
            HookDamage();
            if (stPhase == null) { stDamageEv = false; stEvAt = -1f; return; }
            int hp = -1; try { hp = PlayerData.instance.health; } catch { }
            if (hp < 0) return;
            if (stHp == int.MinValue) stHp = hp;
            // one hit = one "damage taken" event of the hero (the game raises it once per hit, also when a blue mask or infinite health
            // takes the damage and no mask is lost). A mask lost without that event still counts; the two never count the same hit twice.
            if (stDamageEv) { stDamageEv = false; if (stEvAt < 0f) stEvAt = Time.time; }
            bool drop = hp < stHp && stHp > 0, recent = Time.time - stLastHitT < 0.25f;
            if (drop) { if (!recent) StatHit(stHp + "->" + hp); stEvAt = -1f; }
            else if (stEvAt > 0f && Time.time - stEvAt > 0.1f) { if (!recent) StatHit("no mask lost"); stEvAt = -1f; }   // the masks had a moment to drop and did not
            if (hp != stHp)
            {
                if (drop && hp <= 0) StatsFightEnd("hero died");
                else if (hp > stHp) { stHeals++; stPhHeals++; }
                stHp = hp;
            }
            if ((s == "Death Hit" || s == "Start Death Sequence" || s == "Disappear") && !stPrinted) StatsFightEnd("boss died");
        }
        // one hit taken: classify by what was active and log it (hpText: "10->8", or "no mask lost" under infinite health)
        float stLastHitT = -99f, stEvAt = -1f; bool stDamageEv; HeroController stHooked;
        void OnHeroDamage() { stDamageEv = true; }
        void HookDamage()
        {
            var hc = HeroController.instance;
            if (hc == stHooked) return;
            try { if (stHooked != null) stHooked.OnTakenDamage -= OnHeroDamage; } catch { }
            stHooked = hc;
            try { if (hc != null) hc.OnTakenDamage += OnHeroDamage; } catch (System.Exception e) { Plugin.Log.LogError("damage hook: " + e); }
        }
        void StatHit(string hpText)
        {
            stLastHitT = Time.time;
            var k = new System.Text.StringBuilder();
            string as0 = atk != null ? (atk.ActiveStateName ?? "") : "";
            // the web's grab (Catch -> Fade Over -> Shift Hero -> Do Slash -> Slash End) is the web attack, not the hands
            bool grab = as0 == "Catch" || as0 == "Fade Over" || as0 == "Shift Hero" || as0 == "Do Slash" || as0 == "Slash End";
            bool slashAtk = !grab && (as0.Contains("Slash") || as0.Contains("Swp") || as0.Contains("Swipe") || as0.Contains("Stomp"));
            if (!grab && (kH || slashAtk)) k.Append("H"); if (as0.StartsWith("Dash") || Time.time - dashTrailLast < 1.2f) k.Append("D"); if (Time.time - seriesLastFire < 1.4f) k.Append("N"); if (Time.time - bellPulseT < 1.6f) k.Append("B"); if (kW || grab) k.Append("W"); if (kR) k.Append("R"); if (kS) k.Append("S"); if (OrbNear(1.2f)) k.Append("O"); if (k.Length == 0) k.Append("none");
            string cause = k.ToString();
            stHits++; stPhHits++;
            int c; stCause.TryGetValue(cause, out c); stCause[cause] = c + 1; stPhCause.TryGetValue(cause, out c); stPhCause[cause] = c + 1;
            var hc = HeroController.instance; var hpos = hc != null ? hc.transform.position : Vector3.zero;
            Plugin.Log.LogInfo($"Any GMS STAT: hit {hpText} phase={stPhase} t={Time.time - stFightT:0.0}s kinds={cause} atk={atk?.ActiveStateName} ctl={ctl?.ActiveStateName} hero=({hpos.x:0.0},{hpos.y:0.0}) boss hp={(hm != null ? hm.hp.ToString() : "?")}");
        }
        void StatsPhaseEnd()
        {
            string line = $"{stPhase}: {Time.time - stPhaseT:0.0}s, hits {stPhHits} [{Fmt(stPhCause)}], heals {stPhHeals}";
            stPhLines.Add(line); Plugin.Log.LogInfo("Any GMS STAT: " + line);
        }
        void StatsFightEnd(string why)
        {
            if (stPrinted || stPhase == null) return; stPrinted = true;
            StatsPhaseEnd();
            Plugin.Log.LogInfo($"Any GMS STAT: ===== fight over ({why}) in {Time.time - stFightT:0.0}s, last phase {stPhase}, boss hp {(hm != null ? hm.hp.ToString() : "?")}, hits {stHits} [{Fmt(stCause)}], heals {stHeals} =====");
            foreach (var l in stPhLines) Plugin.Log.LogInfo("Any GMS STAT:   " + l);
            stPhLines.Clear(); stCause.Clear(); stDamageEv = false; stEvAt = -1f; stHits = 0; stHeals = 0; stPhase = null; stFightT = -1f; stHp = int.MinValue;
        }
    }
}
