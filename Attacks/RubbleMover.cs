using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Narrow, moving rockfall: while the field is in "Rock Spawn" it is narrowed to RubbleHalfWidth (vanilla +-6.5 = 1/3 of the arena)
    /// and slowly follows the hero; in every other state it is put back where it was.</summary>
    public sealed class RubbleMover : MonoBehaviour
    {
        PlayMakerFSM f; float homeX, dir, startX, traveled; bool placed; Transform dmg, bf; Vector3 dmgS, bfS; bool inited, narrowed; float spawnT;

        void Init()
        {
            foreach (var x in GetComponents<PlayMakerFSM>()) if (x.FsmName == "FSM") f = x;
            if (f == null) return;
            homeX = transform.position.x;
            dmg = transform.Find("Field Damager"); bf = transform.Find("Boulder Field");
            if (dmg != null) dmgS = dmg.localScale; if (bf != null) bfS = bf.localScale;
            inited = true;
        }

        void Restore()
        {
            if (dmg != null) dmg.localScale = dmgS; if (bf != null) bf.localScale = bfS;
            var p = transform.position; if (Mathf.Abs(p.x - homeX) > 0.01f) transform.position = new Vector3(homeX, p.y, p.z);
            narrowed = false;
        }

        // ---- last phase: two permanent side columns leave only the centre free ----
        float nextStart = -1f; bool sideScaled; System.Collections.Generic.Dictionary<FsmFloat, float> origVar = new System.Collections.Generic.Dictionary<FsmFloat, float>();
        void SideUpdate()
        {
            string s = f.ActiveStateName ?? "";
            bool isL = name.EndsWith("L"), isR = name.EndsWith("R");
            if (!isL && !isR) return;                          // the middle field stays idle
            float sx = isL ? GmsBrain.SideLX : GmsBrain.SideRX, hw = GmsBrain.SideHw;
            var p = transform.position;
            if (s == "Idle")
            {
                if (nextStart < 0f) nextStart = Time.time + (isL ? 0.5f : 3.5f);
                sideScaled = false;
                if (Time.time >= nextStart)
                {
                    transform.position = new Vector3(sx, p.y, p.z);
                    // widen the spawn spread of the rocks to the side column
                    var st = f.Fsm.GetState("Rock Spawn");
                    if (st != null) foreach (var a in st.Actions)
                    {
                        var fi = a.GetType().GetField("originVariationX"); var fv = fi != null ? fi.GetValue(a) as FsmFloat : null; if (fv == null) continue;
                        float hwCfg = Mathf.Max(0.1f, Plugin.C.RubbleHalfWidth.Value);
                        if (!origVar.ContainsKey(fv)) origVar[fv] = fv.Value / (hwCfg / 6.5f);   // vanilla spread
                        fv.Value = origVar[fv] * (hw / 6.5f);
                    }
                    f.Fsm.SetState("Set Attack Long");
                    Plugin.Dbg($"side rubble: {name} starts at x={sx:0.0}, half-width {hw:0.0}");
                    nextStart = Time.time + 0.4f;
                }
                return;
            }
            nextStart = Time.time + 0.4f;
            if (s == "Silk Yank" || s == "Antic" || s == "Rock Spawn")
            {
                if (Mathf.Abs(p.x - sx) > 0.01f) transform.position = new Vector3(sx, p.y, p.z);
                if (s == "Rock Spawn" && !sideScaled)
                {
                    sideScaled = true; float rr = hw / 6.5f;
                    if (dmg != null) dmg.localScale = new Vector3(dmgS.x * rr, dmgS.y, dmgS.z);
                    if (bf != null) bf.localScale = new Vector3(bfS.x * rr, bfS.y, bfS.z);
                }
            }
        }

        void Update()
        {
            if (Plugin.C == null) return;
            if (GmsBrain.SideRubble)
            {
                if (!inited) { Init(); if (!inited) return; }
                SideUpdate();
                return;
            }
            if (nextStart >= 0f) { nextStart = -1f; if (inited) Restore(); }
            float hw = Plugin.C.RubbleHalfWidth.Value, chase = Plugin.C.RubbleChase.Value;
            if (hw <= 0.1f) return;
            if (!inited) { Init(); if (!inited) return; }
            string s = f.ActiveStateName ?? "";
            float sweep = Plugin.C.RubbleSweep.Value;
            if (sweep > 0.1f && (s == "Silk Yank" || s == "Antic") && !placed)
            {
                placed = true; traveled = 0f;
                dir = name.EndsWith("L") ? 1f : name.EndsWith("R") ? -1f : (Random.value < 0.5f ? 1f : -1f);
                startX = dir > 0 ? 23.5f : 54.5f;
                var p0 = transform.position; transform.position = new Vector3(startX, p0.y, p0.z);   // the wind-up (telegraph) already shows the start edge
            }
            if (s == "Rock Spawn" && sweep > 0.1f)
            {
                if (!narrowed) { narrowed = true; spawnT = Time.time; float r0 = hw / 6.5f;
                    if (dmg != null) dmg.localScale = new Vector3(dmgS.x * r0, dmgS.y, dmgS.z);
                    if (bf != null) bf.localScale = new Vector3(bfS.x * r0, bfS.y, bfS.z);
                    Plugin.Dbg($"rubble {name}: sweep {(dir > 0 ? "->" : "<-")} from x={startX:0.0}, speed {sweep:0.0}"); }
                float maxD = (55f - 23f) * Plugin.C.RubbleSweepEnd.Value;
                if (traveled < maxD)
                {
                    float d = Mathf.Min(sweep * Time.deltaTime, maxD - traveled); traveled += d;
                    var p = transform.position; transform.position = new Vector3(p.x + dir * d, p.y, p.z);
                }
                return;
            }
            if (sweep > 0.1f && s == "Idle") placed = false;
            if (s == "Rock Spawn")
            {
                if (!narrowed)
                {
                    narrowed = true; spawnT = Time.time;
                    float r = hw / 6.5f;
                    if (dmg != null) dmg.localScale = new Vector3(dmgS.x * r, dmgS.y, dmgS.z);
                    if (bf != null) bf.localScale = new Vector3(bfS.x * r, bfS.y, bfS.z);
                    Plugin.Dbg($"rubble {name}: narrow x{r:0.00}, chase {chase:0.0}");
                }
                if (chase > 0.1f && Time.time - spawnT > 0.3f)
                {
                    var hc = HeroController.instance;
                    if (hc != null)
                    {
                        var p = transform.position;
                        float tx = Mathf.Clamp(hc.transform.position.x, 23f, 55f);
                        transform.position = new Vector3(Mathf.MoveTowards(p.x, tx, chase * Time.deltaTime), p.y, p.z);
                    }
                }
            }
            else if (s == "Idle" || (sweep <= 0.1f && (s == "Silk Yank" || s == "Antic"))) { if (narrowed || Mathf.Abs(transform.position.x - homeX) > 0.01f) Restore(); }
        }
    }
}
