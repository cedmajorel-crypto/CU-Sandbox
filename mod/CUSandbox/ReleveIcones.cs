using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CUSandbox
{
    // 0.8.2b : relevé des icônes candidates pour l'onglet Joueur (immortalité, vol libre, soigner tout, l'onglet).
    // Décision de heuryus (05/12) : seulement avec [Debug] VerboseLog = true, une seule fois par lancement du jeu,
    // dans BepInEx\plugins\CUSandbox\releve_icones\. Ce sont des images du jeu : usage local seulement, jamais dans
    // le dépôt ni dans le paquet publié ; le dossier est supprimé après le choix de heuryus.
    internal static class ReleveIcones
    {
        private static bool fait;
        private const int Max = 300;

        // Mots cherchés dans le nom des images (en plus de toutes les icônes d'état, Resources/Moodles).
        private static readonly string[] Mots =
        {
            "heart", "health", "heal", "med", "aid", "bandage", "syringe", "pill", "cross", "plus", "life",
            "wing", "feather", "fly", "flight", "bird", "angel", "halo", "cloud", "float", "levit", "jump",
            "shield", "skull", "immort", "ghost", "star", "player", "person", "head", "char", "icon",
        };

        internal static void Faire()
        {
            if (fait || Plugin.VerboseLog == null || !Plugin.VerboseLog.Value) return;
            fait = true;
            try
            {
                string dossier = Path.Combine(Path.GetDirectoryName(typeof(ReleveIcones).Assembly.Location), "releve_icones");
                Directory.CreateDirectory(dossier);
                var vues = new HashSet<string>();
                var liste = new List<(string prefixe, Sprite s)>();
                foreach (Sprite s in Resources.LoadAll<Sprite>("Moodles"))
                    if (s != null && vues.Add("etat_" + s.name)) liste.Add(("etat_", s));
                foreach (Sprite s in Resources.LoadAll<Sprite>(""))
                {
                    if (s == null) continue;
                    string n = s.name.ToLowerInvariant();
                    if (Mots.Any(m => n.Contains(m)) && vues.Add("jeu_" + s.name)) liste.Add(("jeu_", s));
                }
                int ecrites = 0, ratees = 0;
                foreach (var (prefixe, s) in liste.Take(Max))
                {
                    try
                    {
                        Rect r = s.textureRect;
                        int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
                        if (w <= 0 || h <= 0 || w > 512 || h > 512) { ratees++; continue; }
                        Color32[] px = IconTools.Read(s.texture, r);
                        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                        try
                        {
                            t.SetPixels32(px);
                            t.Apply(false, false);
                            File.WriteAllBytes(Path.Combine(dossier, prefixe + Propre(s.name) + ".png"), t.EncodeToPNG());
                            ecrites++;
                        }
                        finally { UnityEngine.Object.Destroy(t); }
                    }
                    catch { ratees++; }
                }
                Plugin.Diag("relevé des icônes : " + ecrites + " image(s) écrite(s) dans " + dossier + " (" + liste.Count +
                            " candidates, " + ratees + " ratée(s), " + Max + " au plus). Usage local seulement.");
            }
            catch (Exception e)
            {
                Plugin.Diag("relevé des icônes : impossible (" + e.Message + ").");
            }
        }

        private static string Propre(string n)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return n;
        }
    }
}
