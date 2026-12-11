using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace AnyGms
{
    /// <summary>One-off helper for choosing a look for the orbs: saves the small sprites and particle textures of the boss scene as PNG files
    /// into BepInEx/anygms_sprites, with a list of where each one is used. Runs once per game start, a few pictures per frame.</summary>
    static class SpriteDump
    {
        static bool done;
        public static void Run(MonoBehaviour host)
        {
            if (done || Plugin.C == null || !Plugin.C.OrbSpriteDump.Value) return;
            done = true;
            try { host.StartCoroutine(Work(host.gameObject.scene.name)); } catch (System.Exception e) { Plugin.Log.LogError("sprite dump: " + e); }
        }
        static string Clean(string s) { var sb = new StringBuilder(); foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'); return sb.Length > 60 ? sb.ToString(0, 60) : sb.ToString(); }
        static string PathOf(Transform t) { string p = t.name; int n = 0; while (t.parent != null && n++ < 6) { t = t.parent; p = t.name + "/" + p; } return p; }

        static IEnumerator Work(string scene)
        {
            yield return new WaitForSeconds(1.5f);
            string dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "anygms_sprites");
            Directory.CreateDirectory(dir);
            var index = new StringBuilder("file;kind;object;pixels;colour;shader\n");
            var seen = new HashSet<string>(); int saved = 0, skipped = 0;
            // sprites
            foreach (var sr in Resources.FindObjectsOfTypeAll<SpriteRenderer>())
            {
                if (sr == null || sr.sprite == null || sr.gameObject.scene.name != scene) continue;
                var sp = sr.sprite; Rect r;
                try { r = sp.textureRect; } catch { r = sp.rect; }
                if (r.width < 8 || r.height < 8 || r.width > 700 || r.height > 700) { skipped++; continue; }
                string key = "S_" + Clean(sp.name) + "_" + (int)r.width + "x" + (int)r.height;
                if (!seen.Add(key)) continue;
                if (Save(sp.texture, r, Path.Combine(dir, key + ".png")))
                { saved++; index.Append(key).Append(";sprite;").Append(PathOf(sr.transform)).Append(';').Append((int)r.width).Append('x').Append((int)r.height).Append(';').Append(sr.color).Append(';').Append(sr.sharedMaterial != null && sr.sharedMaterial.shader != null ? sr.sharedMaterial.shader.name : "?").Append('\n'); }
                if (saved % 6 == 0) yield return null;
                if (saved > 500) break;
            }
            // particle textures (glows are usually here)
            foreach (var pr in Resources.FindObjectsOfTypeAll<ParticleSystemRenderer>())
            {
                if (pr == null || pr.gameObject.scene.name != scene || pr.sharedMaterial == null) continue;
                var tex = pr.sharedMaterial.mainTexture; if (tex == null) continue;
                if (tex.width > 1100 || tex.height > 1100) { skipped++; continue; }
                string key = "P_" + Clean(tex.name) + "_" + tex.width + "x" + tex.height;
                if (!seen.Add(key)) continue;
                if (Save(tex, new Rect(0, 0, tex.width, tex.height), Path.Combine(dir, key + ".png")))
                { saved++; index.Append(key).Append(";particle;").Append(PathOf(pr.transform)).Append(';').Append(tex.width).Append('x').Append(tex.height).Append(";;").Append(pr.sharedMaterial.shader != null ? pr.sharedMaterial.shader.name : "?").Append('\n'); }
                if (saved % 6 == 0) yield return null;
                if (saved > 700) break;
            }
            File.WriteAllText(Path.Combine(dir, "_index.txt"), index.ToString());
            Plugin.Log.LogInfo($"Any GMS: sprite dump: {saved} pictures saved to {dir} ({skipped} large ones skipped)");
        }

        // copies one rectangle of a texture (readable or not) through a render texture
        static bool Save(Texture tex, Rect r, string file)
        {
            if (tex == null) return false;
            RenderTexture rt = null; Texture2D t2 = null; var prev = RenderTexture.active;
            try
            {
                int w = Mathf.Max(1, (int)r.width), h = Mathf.Max(1, (int)r.height);
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(tex, rt, new Vector2(r.width / tex.width, r.height / tex.height), new Vector2(r.x / tex.width, r.y / tex.height));
                RenderTexture.active = rt;
                t2 = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t2.ReadPixels(new Rect(0, 0, w, h), 0, 0); t2.Apply();
                File.WriteAllBytes(file, t2.EncodeToPNG());
                return true;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("sprite dump: " + Path.GetFileName(file) + ": " + e.Message); return false; }
            finally { RenderTexture.active = prev; if (rt != null) RenderTexture.ReleaseTemporary(rt); if (t2 != null) Object.Destroy(t2); }
        }
    }
}
