using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using TMPro;

namespace CUSandbox
{
    // 0.8.1 : textes affichés au joueur en anglais, français ou chinois simplifié, selon la langue du jeu
    // (Locale.currentLangName : « EN », « fr-FR », « zh-CN » ; anglais par défaut). Méthode reprise de CU Emotes
    // (fichiers « <langue>-<GUID>.json », section « other », clés « cusandbox_… »), mais lus par le mod lui-même :
    // pas de dépendance à CUCoreLib.
    //  1. Les 3 fichiers sont intégrés à la DLL (ressources) : une DLL seule affiche toujours de vrais textes.
    //  2. S'ils existent, les fichiers de BepInEx\plugins\CUSandbox\Locales\ les remplacent clé par clé (correction
    //     sans recompiler ; depuis la 0.8.2, une clé absente du dossier garde le texte de la DLL).
    //  3. Une clé absente de la langue active est prise en anglais ; la clé elle-même n'est jamais affichée
    //     (en dernier recours, le texte de secours donné par le code).
    // Les journaux restent en français (ils servent aux rapports de bug).
    internal static class Textes
    {
        internal static readonly string[] Langues = { "EN", "fr-FR", "zh-CN" };
        private static readonly Dictionary<string, Dictionary<string, string>> textes = new Dictionary<string, Dictionary<string, string>>();
        private static readonly Dictionary<string, string> sources = new Dictionary<string, string>();

        internal static void Charger()
        {
            string dossier = null;
            try { dossier = Path.Combine(Path.GetDirectoryName(typeof(Textes).Assembly.Location), "Locales"); }
            catch { }
            var resume = new List<string>();
            foreach (string langue in Langues)
            {
                // 0.8.2 : la DLL d'abord, puis le dossier Locales remplace clé par clé. Un dossier plus ancien que la
                // DLL (clés manquantes) ne fait donc plus disparaître les nouveaux textes.
                Dictionary<string, string> d;
                string source;
                try
                {
                    using (Stream s = typeof(Textes).Assembly.GetManifestResourceStream("CUSandbox.Locales." + langue + "-" + Plugin.Guid + ".json"))
                    using (var r = new StreamReader(s))
                        d = Lire(r.ReadToEnd());
                    source = "DLL";
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("[CU Sandbox] textes " + langue + " : ressource de la DLL illisible (" + e.Message + ").");
                    d = new Dictionary<string, string>();
                    source = "aucune";
                }
                string fichier = dossier == null ? null : Path.Combine(dossier, langue + "-" + Plugin.Guid + ".json");
                if (fichier != null && File.Exists(fichier))
                {
                    try
                    {
                        Dictionary<string, string> f = Lire(File.ReadAllText(fichier));
                        foreach (var kv in f) d[kv.Key] = kv.Value;
                        int seulDll = d.Count - f.Count;
                        source = "dossier Locales" + (seulDll > 0 ? ", " + seulDll + " de la DLL" : "");
                    }
                    catch (Exception e) { Plugin.Warn("textes " + langue + " : fichier du dossier Locales illisible (" + e.Message + ") ; textes de la DLL utilisés."); }
                }
                textes[langue] = d;
                sources[langue] = source;
                resume.Add(langue + " " + d.Count + " (" + source + ")");
            }
            Plugin.Note("textes : " + string.Join(", ", resume) + ".");
            // Clés de l'anglais absentes d'une autre langue : elles s'afficheront en anglais.
            foreach (string langue in Langues.Skip(1))
            {
                var manque = textes["EN"].Keys.Where(k => !textes[langue].ContainsKey(k)).ToList();
                if (manque.Count > 0)
                    Plugin.Warn("textes " + langue + " : " + manque.Count + " clé(s) absente(s), affichée(s) en anglais : " +
                                string.Join(", ", manque.Take(10)) + (manque.Count > 10 ? "…" : "") + ".");
            }
        }

        private static Dictionary<string, string> Lire(string json)
        {
            var d = new Dictionary<string, string>();
            if (JObject.Parse(json)["other"] is JObject other)
                foreach (JProperty p in other.Properties())
                    if (p.Value.Type == JTokenType.String) d[p.Name] = (string)p.Value;
            return d;
        }

        // Langue du jeu ramenée à l'une des 3 : « fr… » → fr-FR, « zh… » → zh-CN, le reste → EN.
        internal static string Langue
        {
            get
            {
                string l = null;
                try { l = Locale.currentLangName; } catch { }
                if (string.IsNullOrEmpty(l)) return "EN";
                l = l.ToLowerInvariant();
                return l.StartsWith("fr") ? "fr-FR" : l.StartsWith("zh") ? "zh-CN" : "EN";
            }
        }

        internal static bool Existe(string cle) =>
            (textes.TryGetValue(Langue, out var d) && d.ContainsKey(cle)) || (textes.TryGetValue("EN", out var en) && en.ContainsKey(cle));

        // Texte de la clé (sans le préfixe « cusandbox_ ») dans la langue du jeu, avec {0}, {1}… (string.Format).
        internal static string T(string cle, params object[] args)
        {
            string complete = "cusandbox_" + cle;
            string t = null;
            if (textes.TryGetValue(Langue, out var d)) d.TryGetValue(complete, out t);
            if (t == null && textes.TryGetValue("EN", out var en)) en.TryGetValue(complete, out t);
            if (t == null) { Plugin.Warn("texte introuvable : " + complete + "."); return "?"; }
            if (args == null || args.Length == 0) return t;
            try { return string.Format(t, args); }
            catch { return t; }
        }

        // Tous nos textes de la langue active (pour l'essai de la police).
        internal static IEnumerable<string> TousActifs()
        {
            if (textes.TryGetValue(Langue, out var d)) return d.Values;
            return Enumerable.Empty<string>();
        }

        // 0.8.1 : la police (et ses polices de secours) a-t-elle tous les caractères de nos textes dans la langue active ?
        internal static void EssayerPolice(TMP_FontAsset police, string ou)
        {
            if (police == null) return;
            try
            {
                string tout = string.Concat(TousActifs());
                var manquants = new HashSet<char>();
                if (!police.HasCharacters(tout, out uint[] absents, true, true) && absents != null)
                    foreach (uint u in absents) { char c = (char)u; if (!char.IsWhiteSpace(c) && !char.IsControl(c)) manquants.Add(c); }
                // Polices de secours générales de TextMeshPro (en plus de celles de la police elle-même).
                if (manquants.Count > 0 && TMP_Settings.fallbackFontAssets != null)
                    foreach (TMP_FontAsset f in TMP_Settings.fallbackFontAssets)
                    {
                        if (f == null || manquants.Count == 0) continue;
                        f.HasCharacters(new string(manquants.ToArray()), out uint[] encore, true, true);
                        manquants = new HashSet<char>((encore ?? new uint[0]).Select(u => (char)u));
                    }
                if (manquants.Count == 0)
                    Plugin.Diag("police (" + ou + ", " + Langue + ") : " + police.name + ", tous les caractères de nos textes sont présents.");
                else
                    Plugin.Warn("police (" + ou + ", " + Langue + ") : " + police.name + ", " + manquants.Count + " caractère(s) absent(s) : " +
                                new string(manquants.Take(40).ToArray()) + (manquants.Count > 40 ? "…" : "") + ".");
            }
            catch (Exception e)
            {
                Plugin.Diag("police (" + ou + ") : essai impossible (" + e.Message + ").");
            }
        }
    }
}
