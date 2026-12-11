using System.Collections.Generic;
using HutongGames.PlayMaker;

namespace AnyGms
{
    /// <summary>FSM variables by name, looked up once per FSM and remembered (PlayMaker searches its arrays by string every time).</summary>
    static class V
    {
        static readonly Dictionary<FsmVariables, Dictionary<string, NamedVariable>> cache = new Dictionary<FsmVariables, Dictionary<string, NamedVariable>>();
        public static void Clear() { cache.Clear(); }
        static NamedVariable Get(PlayMakerFSM f, string name, bool isFloat)
        {
            var vars = f.FsmVariables; Dictionary<string, NamedVariable> d;
            if (!cache.TryGetValue(vars, out d)) { d = new Dictionary<string, NamedVariable>(); cache[vars] = d; }
            NamedVariable v;
            if (!d.TryGetValue(name, out v)) { v = isFloat ? (NamedVariable)vars.FindFsmFloat(name) : vars.FindFsmBool(name); if (v != null) d[name] = v; }   // a missing one is looked up again next time
            return v;
        }
        public static FsmFloat F(PlayMakerFSM f, string name) { return Get(f, name, true) as FsmFloat; }
        public static FsmBool B(PlayMakerFSM f, string name) { return Get(f, name, false) as FsmBool; }
    }
}
