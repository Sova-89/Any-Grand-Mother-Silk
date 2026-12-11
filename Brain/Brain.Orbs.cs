using System.Collections.Generic;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Silk orbs: slow glowing balls that cannot be struck, only dodged.
    /// Phase 5 - a chaser with inertia (it overshoots, and dies on the floor and the walls). Phase 6 - a ring with a gap, as one of the mod's turns.</summary>
    public partial class GmsBrain
    {
        class Orb
        {
            public GameObject go, dmg, fx; public SpriteRenderer sr, fxSr; public float fxFrom;
            public Vector2 dir, vel, home; public float born, armAt, dieAt, fadeAt = -1f, size, speed, closest = 99f; public int kind;   // 0 ring, 1 chaser, 2 stream
        }
        readonly List<Orb> orbs = new List<Orb>();
        static Sprite orbSprite; GameObject orbTemplate; float orbTriedT = -99f;
        float orbHomingNext = -1f, orbRingLast = -99f; string orbPhase;
        const float OrbHit = 0.15f;      // collider radius in the orb's own scale: the hit circle is smaller than the white ball (0.18)

        const float OrbCore = 0.36f;     // radius of the solid white ball as a share of the sprite's half-size; the rest is glow
        static Sprite OrbSprite()
        {
            if (orbSprite != null) return orbSprite;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) / 63.5f;     // 0 centre .. 1 edge
                // a white ball of light: solid core, soft edge, wide white glow - no outline, no colour
                float core = Mathf.Clamp01((OrbCore + 0.03f - d) / 0.06f);
                float g = Mathf.Clamp01(1f - d), halo = 0.6f * g * g;
                float a = Mathf.Clamp01(Mathf.Max(core, halo));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp;
            orbSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            return orbSprite;
        }

        // one inactive template: our sprite + a copy of a needle's "Damager" (the game's own DamageHero, layer and all) with a round collider
        bool OrbTemplate()
        {
            if (orbTemplate != null) return true;
            if (Time.time - orbTriedT < 3f) return false;
            orbTriedT = Time.time;
            try
            {
                EnsureAllBlades();
                Transform src = null;
                if (allBlades != null)
                    foreach (var b in allBlades) { if (b == null) continue; var d0 = b.transform.Find("Damager"); if (d0 != null && d0.GetComponent<DamageHero>() != null) { src = d0; break; } }
                if (src == null) { var any = GetComponentInChildren<DamageHero>(true); if (any != null) src = any.transform; }
                var root = new GameObject("GmsOrbTemplate"); root.SetActive(false);
                var sr = root.AddComponent<SpriteRenderer>(); sr.sprite = OrbSprite(); sr.sortingOrder = 41;
                var hc = HeroController.instance;
                var hr = hc != null ? hc.GetComponent<Renderer>() : null;
                if (hr != null) { sr.sortingLayerID = hr.sortingLayerID; sr.sortingOrder = hr.sortingOrder + 2; }     // drawn wherever the hero is drawn, just in front
                if (src != null)
                {
                    var d = Object.Instantiate(src.gameObject, root.transform);     // the parent is inactive: nothing in the copy wakes up yet
                    d.name = "Damager"; d.transform.localPosition = Vector3.zero; d.transform.localRotation = Quaternion.identity; d.transform.localScale = Vector3.one;
                    var old = d.GetComponents<Collider2D>();
                    var cc = d.AddComponent<CircleCollider2D>(); cc.isTrigger = true; cc.radius = OrbHit;      // added first: DamageHero may require a collider
                    foreach (var c in old) { c.enabled = false; Object.DestroyImmediate(c); }
                    for (int i = d.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(d.transform.GetChild(i).gameObject);
                    var dh = d.GetComponent<DamageHero>(); if (dh != null && dh.damageDealt < 1) dh.damageDealt = 1;
                    d.SetActive(true);
                    Plugin.Log.LogInfo($"Any GMS: orb damager copied from {src.parent?.name}/{src.name} (layer {d.layer}, damage {(dh != null ? dh.damageDealt : -1)}, hazard {(dh != null ? dh.hazardType.ToString() : "?")})");
                }
                else Plugin.Log.LogError("Any GMS: orb damager NOT found - the orbs will be drawn but will not hurt");
                orbTemplate = root;
                return true;
            }
            catch (System.Exception e) { Plugin.Log.LogError("orb template: " + e); return false; }
        }

        Orb NewOrb(Vector2 pos, float size, int kind)
        {
            if (!OrbTemplate()) return null;
            var go = Object.Instantiate(orbTemplate); go.name = kind == 1 ? "GmsOrbHoming" : "GmsOrb";
            var o = new Orb { go = go, sr = go.GetComponent<SpriteRenderer>(), kind = kind, size = size, born = Time.time };
            var d = go.transform.Find("Damager"); o.dmg = d != null ? d.gameObject : null;
            if (o.dmg != null) o.dmg.SetActive(false);                                  // harmless while it forms
            go.transform.position = new Vector3(pos.x, pos.y, OrbZ()); go.transform.localScale = Vector3.one * (size * 0.2f);
            go.SetActive(true);
            orbs.Add(o); return o;
        }
        float OrbZ() { var hc = HeroController.instance; float hz = hc != null ? hc.transform.position.z : 0f; return Mathf.Min(hz, transform.position.z) - 0.02f; }
        void OrbKill(Orb o) { if (o.go != null) Object.Destroy(o.go); if (o.fx != null) Object.Destroy(o.fx); }
        // the appearance of an orb: a thin ring of light closes onto the spot and the ball lights up inside it
        static Sprite gatherSprite;
        void OrbGather(Orb o, float from)
        {
            if (o == null || orbTemplate == null) return;
            if (gatherSprite == null)
            {
                const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color32[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) / 63.5f;
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.07f) + 0.25f * Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.12f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
                tex.SetPixels32(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp;
                gatherSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);      // 1 unit across at scale 1
            }
            var tsr = orbTemplate.GetComponent<SpriteRenderer>();
            o.fx = new GameObject("GmsOrbGather"); o.fxSr = o.fx.AddComponent<SpriteRenderer>(); o.fxSr.sprite = gatherSprite;
            if (tsr != null) { o.fxSr.sortingLayerID = tsr.sortingLayerID; o.fxSr.sortingOrder = tsr.sortingOrder + 1; }
            o.fxFrom = from; o.fxSr.color = new Color(1f, 1f, 1f, 0f);
            o.fx.transform.position = o.go.transform.position;
        }
        void OrbsClear() { foreach (var o in orbs) OrbKill(o); orbs.Clear(); foreach (var f in flecks) if (f.go != null) Object.Destroy(f.go); flecks.Clear(); streamLeft = 0; ringBeamUntil = -1f; ringNeedleAt = -1f; if (ringBeam != null && ringBeam.activeSelf) ringBeam.SetActive(false); }
        bool OrbAlive(int kind) { foreach (var o in orbs) if (o.kind == kind && o.fadeAt < 0f) return true; return false; }
        /// <summary>Is a live orb next to the hero right now (for the hit statistics).</summary>
        bool OrbNear(float dist)
        {
            var hc = HeroController.instance; if (hc == null) return false;
            Vector2 h = hc.transform.position;
            foreach (var o in orbs) if (o.go != null && Time.time >= o.armAt && Vector2.Distance(h, o.go.transform.position) < dist + o.size * OrbHit) return true;
            return false;
        }

        // ---- phase 6: a ring of orbs forms wide around the boss and CLOSES IN on it; one gap, shown by a beam of light from the boss.
        //      The answer is an angle, not a distance: stand on the side of the boss the beam points to. Hanging on the boss does not help ----
        static Sprite beamSprite; GameObject ringBeam; SpriteRenderer ringBeamSr; float ringBeamFrom, ringBeamUntil = -1f, ringBeamAng, ringRadius, ringNeedleAt = -1f;
        bool FireOrbRing()
        {
            var hc = HeroController.instance; if (hc == null || !OrbTemplate()) return false;
            int n = Mathf.Clamp(Plugin.C.OrbRingCount.Value, 6, 24), gap = Mathf.Clamp(Plugin.C.OrbRingGap.Value, 1, n / 3);
            Vector2 c = transform.position, h = hc.transform.position;
            float toHero = Mathf.Atan2(h.y - c.y, h.x - c.x) * Mathf.Rad2Deg, step = 360f / n, half = step * (gap + 1) * 0.5f;
            // the gap opens beside the hero, 15-45 degrees past its own edge: he always has to move, never far. Never under the boss (spikes)
            float off = half + Random.Range(15f, 45f), sgn = Random.value < 0.5f ? -1f : 1f;
            float gapMid = toHero + sgn * off;
            if (Mathf.Sin(gapMid * Mathf.Deg2Rad) < -0.3f) gapMid = toHero - sgn * off;
            if (Mathf.Sin(gapMid * Mathf.Deg2Rad) < -0.3f) gapMid = Mathf.Cos(gapMid * Mathf.Deg2Rad) >= 0f ? -15f : 195f;
            float antic = Plugin.C.OrbRingAntic.Value, R = Plugin.C.OrbRingRadius.Value, speed = Plugin.C.OrbRingSpeed.Value;
            for (int j = 0; j < n - gap; j++)
            {
                float a = (gapMid + step * ((gap + 1) * 0.5f + j)) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var o = NewOrb(c + dir * R, 2.2f, 0); if (o == null) return false;
                OrbGather(o, 3.2f);
                o.dir = dir; o.speed = speed; o.armAt = Time.time + antic; o.dieAt = o.armAt + R / Mathf.Max(1f, speed) + 0.5f;
            }
            orbRingLast = Time.time; ringRadius = R;
            ringBeamFrom = Time.time; ringBeamUntil = Time.time + antic + (R - 0.6f) / Mathf.Max(1f, speed); ringBeamAng = gapMid;
            ringNeedleAt = Plugin.C.OrbRingNeedle.Value ? Time.time + antic + 0.3f : -1f;
            Plugin.Log.LogInfo($"Any GMS: orb ring (closing): {n - gap} orbs, radius {R:0.0}, gap {half * 2f:0}° at {Mathf.DeltaAngle(0f, gapMid):0}° (hero at {toHero:0}°, {Vector2.Distance(c, h):0.0} away), speed {speed:0.0}");
            return true;
        }
        void RingBeam()
        {
            bool on = ringBeamUntil > 0f && Time.time < ringBeamUntil && p6Active;
            if (!on) { if (ringBeam != null && ringBeam.activeSelf) ringBeam.SetActive(false); if (!p6Active) ringNeedleAt = -1f; return; }
            if (ringBeam == null)
            {
                if (beamSprite == null)
                {
                    const int W = 128, H = 32; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color32[W * H];
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                    {
                        float v = 1f - Mathf.Abs(y - 15.5f) / 15.5f, u = x / (W - 1f);                 // soft edges across, brighter away from the boss
                        float a = Mathf.Clamp01(v * 1.6f) * Mathf.Lerp(0.35f, 1f, u) * (u > 0.96f ? (1f - u) / 0.04f : 1f);
                        px[y * W + x] = new Color32(255, 240, 200, (byte)(Mathf.Clamp01(a) * 255f));
                    }
                    tex.SetPixels32(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp;
                    beamSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0f, 0.5f), W);      // pivot at the boss end; 1 unit long, 0.25 wide
                }
                ringBeam = new GameObject("GmsOrbBeam"); ringBeamSr = ringBeam.AddComponent<SpriteRenderer>(); ringBeamSr.sprite = beamSprite; ringBeamSr.sortingOrder = 40;
                var hc = HeroController.instance; var hr = hc != null ? hc.GetComponent<Renderer>() : null;
                if (hr != null) { ringBeamSr.sortingLayerID = hr.sortingLayerID; ringBeamSr.sortingOrder = hr.sortingOrder + 1; }
            }
            if (!ringBeam.activeSelf) ringBeam.SetActive(true);
            var bp = transform.position; float t = Time.time - ringBeamFrom, left = ringBeamUntil - Time.time;
            ringBeam.transform.position = new Vector3(bp.x, bp.y, OrbZ() + 0.005f);
            ringBeam.transform.rotation = Quaternion.Euler(0f, 0f, ringBeamAng);
            ringBeam.transform.localScale = new Vector3(ringRadius + 1.5f, 7f, 1f);                       // about 1.7 units wide
            float al = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01(left / 0.3f) * (0.55f + 0.2f * Mathf.Sin(t * 14f));
            ringBeamSr.color = new Color(1f, 1f, 1f, al);
        }

        // ---- phase 6: a stream of orbs - a string of white balls shot one after another along one line at the hero.
        //      The first ball swells beside the boss and turns towards the hero (the warning), then the line is locked and the rest follow it.
        //      They fly fast and burst on the floor and the walls: step off the line once and do not step back ----
        int streamLeft; float streamNextT, orbStreamLast = -99f; bool streamLocked; Vector2 streamDir;
        Vector2 StreamMouth(Vector2 boss, Vector2 hero) { Vector2 c = boss + Vector2.up * 0.5f, d = hero - c; return c + (d.sqrMagnitude > 0.01f ? d.normalized : Vector2.down) * 1.3f; }
        bool FireOrbStream()
        {
            var hc = HeroController.instance; if (hc == null || !OrbTemplate() || streamLeft > 0) return false;
            Vector2 c = transform.position, h = hc.transform.position;
            var o = NewOrb(StreamMouth(c, h), 2.2f, 2); if (o == null) return false;
            OrbGather(o, 5f);
            o.speed = Plugin.C.OrbStreamSpeed.Value; o.armAt = Time.time + Plugin.C.OrbStreamAntic.Value; o.dieAt = o.armAt + 3f;
            streamLeft = Mathf.Clamp(Plugin.C.OrbStreamCount.Value, 1, 12) - 1; streamLocked = false; streamNextT = o.armAt + Plugin.C.OrbStreamGap.Value;
            orbStreamLast = Time.time;
            Plugin.Log.LogInfo($"Any GMS: orb stream: {streamLeft + 1} orbs, speed {o.speed:0.0}, hero ({h.x:0.0},{h.y:0.0}), {Vector2.Distance(c, h):0.0} away");
            return true;
        }
        void StreamFeed()
        {
            if (streamLeft <= 0) return;
            if (!p6Active) { streamLeft = 0; return; }
            if (!streamLocked) { if (Time.time > streamNextT + 1f) streamLeft = 0; return; }      // the first ball never flew
            if (Time.time < streamNextT) return;
            Vector2 c = (Vector2)transform.position + Vector2.up * 0.5f;
            var o = NewOrb(c + streamDir * 1.3f, 2.2f, 2); streamLeft--; streamNextT += Plugin.C.OrbStreamGap.Value;
            if (o == null) { streamLeft = 0; return; }
            o.born = Time.time - 1f; o.armAt = Time.time; o.dieAt = Time.time + 3f; o.speed = Plugin.C.OrbStreamSpeed.Value; o.dir = streamDir; o.vel = streamDir * o.speed;
        }

        // ---- a ball that hits the floor or a wall bursts into a few white flecks ----
        class Fleck { public GameObject go; public SpriteRenderer sr; public Vector2 vel; public float born; }
        readonly List<Fleck> flecks = new List<Fleck>();
        void OrbBurst(Vector2 pos)
        {
            if (orbTemplate == null) return;
            var tsr = orbTemplate.GetComponent<SpriteRenderer>();
            for (int k = 0; k < 7; k++)
            {
                var go = new GameObject("GmsOrbFleck"); var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = OrbSprite();
                if (tsr != null) { sr.sortingLayerID = tsr.sortingLayerID; sr.sortingOrder = tsr.sortingOrder; }
                float a = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                go.transform.position = new Vector3(pos.x, pos.y, OrbZ()); go.transform.localScale = Vector3.one * Random.Range(0.45f, 0.8f);
                flecks.Add(new Fleck { go = go, sr = sr, vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(3f, 8f), born = Time.time });
            }
        }
        void FlecksUpdate()
        {
            for (int i = flecks.Count - 1; i >= 0; i--)
            {
                var f = flecks[i]; float t = (Time.time - f.born) / 0.35f;
                if (f.go == null || t >= 1f) { if (f.go != null) Object.Destroy(f.go); flecks.RemoveAt(i); continue; }
                f.vel.y -= 18f * Time.deltaTime; f.go.transform.position += (Vector3)(f.vel * Time.deltaTime);
                f.sr.color = new Color(1f, 1f, 1f, 1f - t);
            }
        }

        void Orbs()
        {
            if (Plugin.C == null || ph == null || !Plugin.C.Orbs.Value) { if (orbs.Count > 0) OrbsClear(); return; }
            var hc = HeroController.instance;
            string ps = ph.ActiveStateName ?? "";
            bool dead = false; try { dead = PlayerData.instance.health <= 0; } catch { }
            if (hc == null || dead || ps.StartsWith("Death") || ps.StartsWith("Start Death") || ps == "Disappear") { if (orbs.Count > 0) OrbsClear(); return; }
            if (ps != orbPhase)
            {
                orbPhase = ps; orbHomingNext = Time.time + Plugin.C.OrbChaseFirst.Value;
                foreach (var o in orbs) if (o.kind == 1 && o.fadeAt < 0f) o.dieAt = Mathf.Min(o.dieAt, Time.time);       // the phase changed: the following orb fades out
            }
            // ---- phase 5: a chaser. It flashes up beside the hero, then rushes at him with inertia: it cannot turn sharply, overshoots,
            //      and goes out on the floor, the walls, the ceiling or after a few seconds - it can be led into them ----
            if (ps == "P5" && Plugin.C.OrbHoming.Value && Time.time >= orbHomingNext && !DashBusy && !OrbAlive(1))
            {
                Vector2 h = hc.transform.position, pos = h + Vector2.up * 5f; float want = Plugin.C.OrbChaseDist.Value;
                for (int k = 0; k < 8; k++)
                {
                    float a = Random.Range(15f, 165f) * Mathf.Deg2Rad;                     // beside or above the hero, never below
                    var c = h + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * want;
                    c.x = Mathf.Clamp(c.x, 21.5f, 56.5f); c.y = Mathf.Clamp(c.y, 135.5f, 147f);
                    pos = c; if (Vector2.Distance(c, h) >= want * 0.75f) break;
                }
                var o = NewOrb(pos, 2.8f, 1);
                orbHomingNext = Time.time + Plugin.C.OrbChaseEvery.Value;
                if (o != null)
                {
                    o.home = pos; o.dir = (h - pos).normalized; o.speed = Plugin.C.OrbChaseSpeed.Value;
                    o.armAt = Time.time + Plugin.C.OrbChaseAntic.Value; o.dieAt = o.armAt + Plugin.C.OrbChaseLife.Value;
                    Plugin.Log.LogInfo($"Any GMS: chase orb at ({pos.x:0.0},{pos.y:0.0}), hero ({h.x:0.0},{h.y:0.0}), {Vector2.Distance(pos, h):0.0} away");
                }
            }
            RingBeam(); StreamFeed(); FlecksUpdate();
            // the ring's turn keeps the pressure of a needle turn: one needle from above while the ring closes
            if (ringNeedleAt > 0f && Time.time >= ringNeedleAt)
            {
                if (!p6Active || Time.time - ringNeedleAt > 0.6f) ringNeedleAt = -1f;
                else if (FireP6Needle()) { ringNeedleAt = -1f; Plugin.Dbg("orb ring: needle from above"); }
            }
            if (orbs.Count == 0) return;
            Vector2 boss = transform.position, hero = hc.transform.position; float now = Time.time, dt = Time.deltaTime, z = OrbZ();
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                var o = orbs[i];
                if (o.go == null) { orbs.RemoveAt(i); continue; }
                var tr = o.go.transform; Vector2 p = tr.position; float scale = o.size, alpha = 1f;
                if (o.fadeAt >= 0f)
                {
                    float f = (now - o.fadeAt) / 0.25f;
                    if (f >= 1f) { OrbKill(o); orbs.RemoveAt(i); continue; }
                    scale *= 1f - 0.5f * f; alpha = 1f - f;
                    p += o.dir * o.speed * 0.5f * dt;
                }
                else if (now < o.armAt && now >= o.dieAt) { o.fadeAt = now; if (o.fx != null) { Object.Destroy(o.fx); o.fx = null; } }
                else if (now < o.armAt)
                {
                    // forming: grows next to the boss (the ring is already laid out, the gap is visible), harmless
                    float t = Mathf.Clamp01((now - o.born) / Mathf.Max(0.05f, o.armAt - o.born));
                    scale *= Mathf.Lerp(0.2f, 1f, t); alpha = Mathf.Lerp(0.4f, 1f, t);
                    p = o.kind == 0 ? boss + o.dir * ringRadius : o.kind == 2 ? StreamMouth(boss, hero) : o.home;
                    if (o.kind == 1) alpha *= 0.6f + 0.4f * Mathf.Sin((now - o.born) * 40f);          // the warning flash
                    if (o.fx != null)
                    {
                        // the ring closes from fxFrom units across down to the ball; the ball itself lights up in the second half
                        float e = t * t;
                        o.fx.transform.position = new Vector3(p.x, p.y, z);
                        o.fx.transform.localScale = Vector3.one * Mathf.Lerp(o.fxFrom, o.size * OrbCore, e);
                        o.fxSr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.2f) * 0.9f);
                        scale = o.size * Mathf.Lerp(0.05f, 1f, Mathf.Clamp01((t - 0.4f) / 0.6f)); alpha = Mathf.Clamp01((t - 0.3f) / 0.4f);
                    }
                }
                else
                {
                    if (o.fx != null) { Object.Destroy(o.fx); o.fx = null; }
                    if (o.dmg != null && !o.dmg.activeSelf && (o.kind != 0 || o.go.transform.position.y >= 132.4f)) o.dmg.SetActive(true);
                    if (o.kind == 1)
                    {
                        if (o.vel == Vector2.zero) o.vel = o.dir * o.speed * 0.4f;                      // launch: straight at the hero, then it steers
                        Vector2 want = hero + Vector2.up * 0.3f - p; float dist = want.magnitude;
                        if (dist < o.closest) o.closest = dist;
                        if (dist > 0.05f) o.vel += want / dist * Plugin.C.OrbChaseAccel.Value * dt;
                        if (o.vel.magnitude > o.speed) o.vel = o.vel.normalized * o.speed;
                        p += o.vel * dt; o.dir = o.vel.sqrMagnitude > 0.001f ? o.vel.normalized : o.dir;
                        scale *= 1f + 0.06f * Mathf.Sin((now - o.born) * 9f);
                        if (o.dieAt - now < 0.6f) alpha = 0.55f + 0.45f * Mathf.Sin((now - o.born) * 30f);     // about to go out: it flickers
                        bool floor = p.y < 132.7f, wall = p.x < 19.7f || p.x > 58.3f || p.y > 148.8f;
                        if (now >= o.dieAt || floor || wall)
                        {
                            o.fadeAt = now; if (o.dmg != null) o.dmg.SetActive(false);
                            if (floor || wall) { o.speed = 0f; OrbBurst(p); }
                            Plugin.Log.LogInfo($"Any GMS: chase orb gone ({(floor ? "floor" : wall ? "wall" : "time")}) after {now - o.armAt:0.0} s, closest to the hero {o.closest:0.0}");
                        }
                    }
                    else if (o.kind == 2)
                    {
                        if (o.vel == Vector2.zero)
                        {
                            // the first ball of the stream: the line is locked now, at the hero
                            Vector2 d = hero + Vector2.up * 0.3f - p; o.dir = d.sqrMagnitude > 0.01f ? d.normalized : Vector2.down; o.vel = o.dir * o.speed;
                            streamDir = o.dir; streamLocked = true;
                        }
                        p += o.vel * dt;
                        bool hitWall = p.y < 132.7f || p.x < 19.7f || p.x > 58.3f || p.y > 148.8f;
                        if (hitWall || now >= o.dieAt) { o.fadeAt = now; o.speed = 0f; if (o.dmg != null) o.dmg.SetActive(false); if (hitWall) OrbBurst(p); }
                    }
                    else
                    {
                        // the ring closes in on the boss (wherever the boss is now) and goes out at its body
                        float r = ringRadius - o.speed * (now - o.armAt);
                        p = boss + o.dir * Mathf.Max(r, 0f);
                        if (r <= 0.6f || now >= o.dieAt) { o.fadeAt = now; o.speed = 0f; if (o.dmg != null) o.dmg.SetActive(false); }
                    }
                }
                // under the floor line an orb is neither seen nor felt
                if (o.kind == 0 && p.y < 132.4f) { alpha = 0f; if (o.dmg != null && o.dmg.activeSelf) o.dmg.SetActive(false); }
                tr.position = new Vector3(p.x, p.y, z); tr.localScale = Vector3.one * scale;
                if (o.sr != null) o.sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }
}
