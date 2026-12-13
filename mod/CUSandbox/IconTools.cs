using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CUSandbox
{
    // 0.7.5c : icônes construites à partir des images du jeu, quand le prefab n'a pas d'image simple et visible.
    // Rien n'est modifié dans le jeu : on lit ses textures et on crée nos propres sprites.
    internal static class IconTools
    {
        private static readonly Dictionary<string, (Sprite sprite, string from)> cache = new Dictionary<string, (Sprite, string)>();

        // null = pas d'icône spéciale pour cet id (on garde l'icône habituelle).
        internal static Sprite Special(string id, out string from)
        {
            from = null;
            if (cache.TryGetValue(id, out var c)) { from = c.from; return c.sprite; }
            Sprite s = null;
            try
            {
                switch (id)
                {
                    // Toutes les images du garde sont des silhouettes noires : on recompose la sienne (corps, tête,
                    // arme) en gris clair, sans la ligne et le point de visée.
                    case "guard":
                        s = Silhouette(id, new Color32(215, 215, 215, 255), new[] { "guardline", "guarddot" }, out from);
                        break;
                    // Plantes dessinées par un LineRenderer : un morceau de leur texture.
                    case "grabbershroom":
                        s = LineStrip(id, 288, 319, out from); // le chapeau, au bout de la tige
                        break;
                    case "grabberplant":
                        s = LineStrip(id, 16, 72, out from); // la base feuillue
                        break;
                    default:
                        return null;
                }
            }
            catch (Exception e)
            {
                from = "échec (" + e.GetType().Name + " : " + e.Message + ")";
                s = null;
            }
            cache[id] = (s, from);
            return s;
        }

        // 0.8.2c : image du jeu faite de traits clairs sur un halo sombre (« wings ») : le sombre devient transparent
        // (opacité = clarté du pixel), les traits passent en gris clair, comme le garde (choix de heuryus, 05/12).
        internal static Sprite Eclaircie(Sprite s, out string from)
        {
            from = null;
            if (s == null) { from = "image introuvable"; return null; }
            string cle = "eclaircie_" + s.name;
            if (cache.TryGetValue(cle, out var c)) { from = c.from; return c.sprite; }
            Sprite r = null;
            try
            {
                Rect tr = s.textureRect;
                int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
                Color32[] px = Read(s.texture, tr);
                for (int i = 0; i < px.Length; i++)
                {
                    Color32 p = px[i];
                    int clarte = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                    px[i] = new Color32(215, 215, 215, (byte)(p.a * clarte / 255));
                }
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CUSandbox_" + cle };
                t.SetPixels32(px);
                t.Apply(false, false);
                r = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 8f);
                from = "« " + s.name + " » éclaircie (fond sombre transparent, traits gris clair), " + w + " x " + h + " px";
            }
            catch (Exception e) { from = "échec (" + e.Message + ")"; }
            cache[cle] = (r, from);
            return r;
        }

        private static Sprite LineStrip(string id, int x0, int x1, out string from)
        {
            GameObject p = Resources.Load<GameObject>(id);
            LineRenderer lr = p != null ? p.GetComponent<LineRenderer>() : null;
            Texture2D tex = lr != null && lr.sharedMaterial != null ? lr.sharedMaterial.mainTexture as Texture2D : null;
            if (tex == null) { from = "pas de texture de ligne"; return null; }
            x1 = Mathf.Min(x1, tex.width);
            x0 = Mathf.Clamp(x0, 0, x1 - 1);
            from = "texture de ligne « " + tex.name + " » (" + tex.width + " x " + tex.height + "), colonnes " + x0 + " à " + x1;
            return Sprite.Create(tex, new Rect(x0, 0, x1 - x0, tex.height), new Vector2(0.5f, 0.5f), 8f);
        }

        private static Sprite Silhouette(string id, Color32 tint, string[] skip, out string from)
        {
            GameObject p = Resources.Load<GameObject>(id);
            if (p == null) { from = "prefab introuvable"; return null; }
            var parts = new List<(int x, int y, int w, int h, Color32[] px, string name)>();
            foreach (SpriteRenderer sr in p.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Sprite s = sr.sprite;
                if (s == null || skip.Contains(s.name) || skip.Contains(sr.gameObject.name)) continue;
                Rect tr = s.textureRect;
                int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
                if (w <= 0 || h <= 0) continue;
                Vector3 off = p.transform.InverseTransformPoint(sr.transform.position);
                float ppu = s.pixelsPerUnit;
                int bx = Mathf.RoundToInt(off.x * ppu - s.pivot.x + s.textureRectOffset.x);
                int by = Mathf.RoundToInt(off.y * ppu - s.pivot.y + s.textureRectOffset.y);
                parts.Add((bx, by, w, h, Read(s.texture, tr), s.name));
            }
            if (parts.Count == 0) { from = "aucune image"; return null; }
            int minX = parts.Min(q => q.x), minY = parts.Min(q => q.y);
            int W = parts.Max(q => q.x + q.w) - minX, H = parts.Max(q => q.y + q.h) - minY;
            var outPx = new Color32[W * H];
            foreach (var q in parts)
                for (int y = 0; y < q.h; y++)
                    for (int x = 0; x < q.w; x++)
                    {
                        byte a = q.px[y * q.w + x].a;
                        if (a == 0) continue;
                        int i = (q.y - minY + y) * W + (q.x - minX + x);
                        if (a > outPx[i].a) outPx[i] = new Color32(tint.r, tint.g, tint.b, a);
                    }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CUSandbox_" + id };
            t.SetPixels32(outPx);
            t.Apply(false, false);
            from = "silhouette recomposée en gris clair (" + string.Join(", ", parts.Select(q => q.name)) + "), " + W + " x " + H + " px";
            return Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 8f);
        }

        // Les textures du jeu ne sont pas lisibles directement : copie par la carte graphique, puis lecture.
        internal static Color32[] Read(Texture tex, Rect r) // 0.8.2b : aussi pour le relevé des icônes
        {
            RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            Texture2D t = null;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                t = new Texture2D(Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height), TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
                t.Apply(false, false);
                return t.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                if (t != null) Object.Destroy(t);
            }
        }
    }
}
