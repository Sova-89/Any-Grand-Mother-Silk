using HutongGames.PlayMaker;
using UnityEngine;

namespace AnyGms
{
    /// <summary>Which attacks may overlap: the rockfall limit and the complexity table (Matrix).</summary>
    public partial class GmsBrain
    {
        // ---- rubble: log how many fields are active and keep the boss from stacking new ones ----
        PlayMakerFSM[] rf; PlayMakerFSM atk; FsmBool canRub; bool rubSaved, rubBlocked; string lastRubKey = "";
        void FindRubble()
        {
            if (rf != null && rf[0] != null) return;
            var fields = new PlayMakerFSM[3]; int ok = 0;
            string[] names = { "Rubble Field L", "Rubble Field M", "Rubble Field R" };
            for (int i = 0; i < 3; i++)
            {
                var go = GameObject.Find(names[i]);
                if (go == null) continue;
                foreach (var f in go.GetComponents<PlayMakerFSM>()) if (f.FsmName == "FSM") { fields[i] = f; ok++; break; }
            }
            if (ok == 3) rf = fields;
        }
        int RubbleBusy(out string key)
        {
            int n = 0; key = "";
            if (rf == null) return 0;
            for (int i = 0; i < 3; i++)
            {
                var st = rf[i] != null ? rf[i].ActiveStateName : "";
                bool busy = !string.IsNullOrEmpty(st) && st != "Idle" && st != "Init";
                if (busy) n++;
                key += "LMR"[i] + (busy ? "*" : "-");
            }
            return n;
        }
        void RubbleGuard()
        {
            if (SideRubble) return;                                                        // side columns (phase 6, and phase 5 when P5SideRubbleWidth > 0) run both fields on purpose
            if (Time.frameCount % 3 != 0) return;
            FindRubble();
            if (rf == null) return;
            string key; int n = RubbleBusy(out key);
            if (key != lastRubKey) { lastRubKey = key; if (tune != null && tune.Debug) Plugin.Log.LogInfo($"Any GMS rubble: t={Time.time:0.0} active={n} {key}"); }
            if (atk == null) return;
            if (canRub == null) canRub = V.B(atk, "Can Rubble Attack");
            if (canRub == null) return;
            int max = Plugin.C != null ? Plugin.C.RubbleMax.Value : 3;
            // vanilla "pincer" starts the left and right field together: cancel the extra ones while they are still winding up
            if (max < 3 && n > max)
            {
                int keep = 0;
                for (int i = 0; i < 3; i++)
                {
                    string st = rf[i] != null ? rf[i].ActiveStateName : "";
                    bool busy = !string.IsNullOrEmpty(st) && st != "Idle" && st != "Init";
                    if (!busy) continue;
                    if (keep < max) { keep++; continue; }
                    if (st == "Silk Yank" || st == "Antic") { rf[i].Fsm.SetState("Idle"); Plugin.Dbg("rubble: cancelled extra field " + "LMR"[i] + " (pincer)"); }
                }
            }
            if (max >= 3) { if (rubBlocked) { canRub.Value = rubSaved; rubBlocked = false; } return; }
            bool handsBusy = false; try { handsBusy = !Needles.HandsFree(atk.Fsm) && !Allowed('H', 'R'); } catch { }
            if (matrixNoR) handsBusy = true;
            if ((n >= max || handsBusy) && !rubBlocked && canRub.Value) { rubSaved = true; canRub.Value = false; rubBlocked = true; }
            else if (n < max && !handsBusy && rubBlocked) { canRub.Value = rubSaved; rubBlocked = false; }
        }

        // ---- complexity table: which attack kinds (H hands/needles/dash, W web, R rubble, S spikes) may overlap ----
        float lastWebT = -99f; bool matrixNoR; bool kH, kW, kR, kS; float endH = -99f, endW = -99f, endR = -99f, endS = -99f; PlayMakerFSM[] patFsm, spikeFsm; float findT = -99f, holdT = -1f, holdLast = -99f;
        bool wSaved, sSaved, wBlocked, sBlocked;
        static string matrixSrc; static readonly System.Collections.Generic.HashSet<int> matrixPairs = new System.Collections.Generic.HashSet<int>();
        public static bool Allowed(char a, char b)
        {
            if (a == b) return true;
            string m = Plugin.C != null ? Plugin.C.Matrix.Value : "";
            if (!ReferenceEquals(m, matrixSrc))
            {
                matrixSrc = m; matrixPairs.Clear();
                foreach (var p in m.Split(new[] { ',', ';', ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var q = p.Trim().ToUpperInvariant().Split('+');
                    if (q.Length == 2 && q[0].Length == 1 && q[1].Length == 1) { matrixPairs.Add(q[0][0] * 256 + q[1][0]); matrixPairs.Add(q[1][0] * 256 + q[0][0]); }
                }
            }
            return matrixPairs.Contains(a * 256 + b);
        }
        void FindMatrixFsms()
        {
            if (patFsm != null || Time.time - findT < 2f) return; findT = Time.time;
            var pl = new System.Collections.Generic.List<PlayMakerFSM>(); var sl = new System.Collections.Generic.List<PlayMakerFSM>();
            foreach (var f in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None))
            {
                if (f.FsmName == "silk_boss_pattern_control" && f.gameObject.name.StartsWith("Pattern ")) pl.Add(f);
                else if (f.FsmName == "Control" && f.gameObject.name.StartsWith("Spike Floor ")) sl.Add(f);
            }
            if (pl.Count > 0) { patFsm = pl.ToArray(); spikeFsm = sl.ToArray(); }
        }
        void MatrixGuard()
        {
            if (Plugin.C == null) return;
            bool um = Plugin.C.UseMatrix.Value;
            if (Time.frameCount % 3 != 1) return;
            if (atk == null) return;
            FindMatrixFsms(); if (patFsm == null) return;
            bool W = false, S = false, R = false, H = false;
            foreach (var p in patFsm) if (p != null) { var s = p.ActiveStateName; if (s != "Idle" && s != "Init" && s != "Reparent") W = true; }
            foreach (var p in spikeFsm) if (p != null) { var s = p.ActiveStateName; if (s != "Idle" && s != "Init" && s != "Spike Deactivate") S = true; }
            string k; R = RubbleBusy(out k) > 0;
            try { H = !Needles.HandsFree(atk.Fsm); } catch { }
            // dodge window: after one kind of attack ends, a different kind may not start for ComboGap seconds
            float now = Time.time;
            if (kH && !H) endH = now; if (kW && !W) endW = now; if (kR && !R) endR = now; if (kS && !S) endS = now;
            kH = H; kW = W; kR = R; kS = S;
            float gap = Plugin.C.ComboGap.Value;
            bool gapNow = gap > 0f && !H && !W && !R && !S;
            bool gH = gapNow && now - endH < gap, gW = gapNow && now - endW < gap, gR = gapNow && now - endR < gap, gS = gapNow && now - endS < gap;
            string ast = atk.ActiveStateName;
            if (ast == "Web Prepare" || ast == "Web Cast" || ast == "Web Lift" || ast == "Activate Strands" || ast == "Double Web?" || ast == "Double" || ast == "Web Recover") lastWebT = Time.time;
            bool webCd = Time.time - lastWebT < Plugin.C.WebCooldown.Value;
            bool noW = webCd || gH || gR || gS || (um && ((H && !Allowed('H', 'W')) || (R && !Allowed('R', 'W')) || (S && !Allowed('S', 'W'))));
            bool noS = gH || gW || gR || (um && ((H && !Allowed('H', 'S')) || (R && !Allowed('R', 'S')) || (W && !Allowed('W', 'S'))));
            matrixNoR = gH || gW || gS || um && ((H && !Allowed('H', 'R')) || (W && !Allowed('W', 'R')) || (S && !Allowed('S', 'R')));
            bool noH = gW || gR || gS || um && ((R && !Allowed('H', 'R')) || (W && !Allowed('H', 'W')) || (S && !Allowed('H', 'S')));
            var cw = V.B(atk, "Can Web Strand Attack"); var cs = V.B(atk, "Can Spike Pull");
            if (cw != null) { if (noW && !wBlocked && cw.Value) { wSaved = true; cw.Value = false; wBlocked = true; } else if (!noW && wBlocked) { cw.Value = wSaved; wBlocked = false; } }
            if (cs != null) { if (noS && !sBlocked && cs.Value) { sSaved = true; cs.Value = false; sBlocked = true; } else if (!noS && sBlocked) { cs.Value = sSaved; sBlocked = false; } }
            // hand attacks cannot be switched off: keep the boss in Idle (at most 3 s)
            if (noH && atk.ActiveStateName == "Idle")
            {
                if (holdT < 0f) holdT = Time.time;
                if (Time.time - holdT < 3f && Time.time - holdLast > 0.3f) { holdLast = Time.time; atk.Fsm.SetState("Idle"); }
            }
            else if (!noH) holdT = -1f;
        }
    }
}
