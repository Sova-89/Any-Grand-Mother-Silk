using System;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;

namespace AnyGms
{
    /// <summary>Runs C# code when its state is entered. Finishes immediately.</summary>
    public sealed class CodeAction : FsmStateAction
    {
        public Action<CodeAction> Run;

        public override void OnEnter()
        {
            try { Run?.Invoke(this); }
            catch (Exception e) { Plugin.Log.LogError("CodeAction in [" + (State != null ? State.Name : "?") + "]: " + e); }
            Finish();
        }
    }

    public static class FsmUtil
    {
        const BindingFlags BF = BindingFlags.Public | BindingFlags.Instance;

        public static CodeAction Code(Action<CodeAction> run) => new CodeAction { Run = run, Enabled = true };

        public static void Append(this FsmState s, params FsmStateAction[] a)
        {
            s.Actions = s.Actions.Concat(a).ToArray();
        }

        /// <summary>Applies fn to a public FsmFloat field of every action of the given type in the state.
        /// Named (shared) variables are skipped: only literals owned by the action are changed.
        /// Returns how many numbers were changed.</summary>
        public static int Scale(this FsmState st, string actionType, string field, Func<float, float> fn)
        {
            if (st == null) return 0;
            int n = 0;
            foreach (var a in st.Actions)
            {
                if (a == null || a.GetType().Name != actionType) continue;
                var fi = a.GetType().GetField(field, BF);
                if (fi == null) continue;
                var f = fi.GetValue(a) as FsmFloat;
                if (f == null || !string.IsNullOrEmpty(f.Name)) continue;
                float nv = fn(f.Value);
                if (Math.Abs(nv - f.Value) > 1e-5f) { f.Value = nv; n++; }
            }
            return n;
        }
    }
}
