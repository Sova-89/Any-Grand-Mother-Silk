using System.Collections.Generic;
using UnityEngine;

namespace AnyGms
{
    /// <summary>New web patterns: before a vanilla pattern (Pattern 1 / 2) is fired, its strands are re-arranged
    /// (shuffled between their own spots, a few dropped low, tilted). The strands keep their vanilla shape and telegraph.</summary>
    public static class WebVariants
    {
        struct Orig { public Vector3 Pos; public Quaternion Rot; }
        static readonly Dictionary<Transform, Orig> orig = new Dictionary<Transform, Orig>();

        public static void Apply(GameObject pattern)
        {
            if (pattern == null) return;
            var strands = new List<Transform>();
            foreach (Transform c in pattern.transform)
                if (c.name.StartsWith("Silk Boss WebStrand")) strands.Add(c);
            if (strands.Count < 3) return;
            foreach (var s in strands) { if (!orig.ContainsKey(s)) orig[s] = new Orig { Pos = s.localPosition, Rot = s.localRotation }; }
            // always start from the vanilla layout
            foreach (var s in strands) { var o = orig[s]; s.localPosition = o.Pos; s.localRotation = o.Rot; }
            if (Random.value > Plugin.C.WebVariantChance.Value) return;

            var names = new List<string>();
            bool shuffle = Random.value < 0.6f, low = Random.value < 0.6f, tilt = Random.value < 0.5f;
            if (!shuffle && !low && !tilt) shuffle = true;
            if (shuffle)
            {
                var pos = new List<Vector3>(); foreach (var s in strands) pos.Add(s.localPosition);
                for (int i = pos.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = pos[i]; pos[i] = pos[j]; pos[j] = t; }
                for (int i = 0; i < strands.Count; i++) strands[i].localPosition = pos[i];
                names.Add("shuffle");
            }
            if (low)
            {
                int n = Random.Range(3, 6);
                for (int k = 0; k < n; k++)
                {
                    var s = strands[Random.Range(0, strands.Count)];
                    var p = s.localPosition; s.localPosition = new Vector3(p.x, p.y - Random.Range(3f, 5f), p.z);
                }
                names.Add("low");
            }
            if (tilt)
            {
                float a = Plugin.C.WebTilt.Value;
                foreach (var s in strands) s.localRotation = s.localRotation * Quaternion.Euler(0f, 0f, Random.Range(-a, a));
                names.Add("tilt");
            }
            Plugin.Dbg("web variant: " + string.Join("+", names.ToArray()));
        }
    }
}
