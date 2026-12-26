using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CUSandbox
{
    // 1.2.0 : partie « jeu » de l'entraînement dans la vraie partie (la partie fichiers, testée hors jeu, est dans
    // Entrainement.cs). Jeu 1.1.0 complet seulement : le chargement d'un emplacement par son chemin
    // (SaveSystem.runToLoad) n'existe ni dans la démo ni dans le jeu 1.0.2 ; il est lu par réflexion (absent = bouton absent).
    internal static class EntrainementJeu
    {
        internal const int MaxEmplacements = 6;

        internal struct Emplacement
        {
            internal string Chemin;   // original, dans le dossier de sauvegarde (jamais donné au jeu)
            internal int Couche;      // numéro affiché (biome + 1)
            internal int Personnage;  // 0 Experiment, 1 Milky, 2 Dune
            internal int CId;         // numéro du personnage (#), comme la liste du jeu
            internal TimeSpan Duree;
        }

        private static readonly System.Reflection.FieldInfo champ = LireChamp();

        private static System.Reflection.FieldInfo LireChamp()
        {
            try
            {
                var f = AccessTools.Field(typeof(SaveSystem), "runToLoad");
                return f != null && f.IsStatic && f.FieldType == typeof(string) ? f : null;
            }
            catch { return null; }
        }

        internal static bool AChamp => champ != null;

        // Bouton présent : jeu complet ET chargement par chemin (jeu 1.1.0).
        internal static bool Disponible => !Edition.Demo && champ != null;

        internal static string RunToLoad
        {
            get { try { return champ?.GetValue(null) as string; } catch { return null; } }
        }

        // Emplacements de la vraie partie, comme la liste « Continuer » du jeu (fichiers *.sv du dossier de sauvegarde,
        // sans sous-dossier, du plus récent au plus ancien), lus en LECTURE SEULE. Illisible = laissé de côté.
        internal static List<Emplacement> Emplacements()
        {
            var liste = new List<Emplacement>();
            try
            {
                string dossier = SauvegardeCopie.DossierSave;
                if (!Directory.Exists(dossier)) return liste;
                var fichiers = Directory.GetFiles(dossier, "*.sv")
                                        .Where(f => f.IndexOf(".cusandbox_", StringComparison.OrdinalIgnoreCase) < 0)
                                        .OrderByDescending(File.GetLastWriteTime).ToList();
                foreach (string f in fichiers)
                {
                    if (liste.Count >= MaxEmplacements) break;
                    if (Lire(f, out Emplacement e, out string erreur)) liste.Add(e);
                    else Plugin.Diag("entraînement : emplacement " + Path.GetFileName(f) + " illisible, pas proposé (" + erreur + ").");
                }
                Plugin.Diag("entraînement : " + liste.Count + " emplacement(s) proposé(s) sur " + fichiers.Count + " (lecture seule).");
            }
            catch (Exception e) { Plugin.Warn("entraînement : liste des emplacements illisible (" + e.Message + ")."); }
            return liste;
        }

        // Lecture seule (FileAccess.Read) : personnage, couche, durée, numéro.
        internal static bool Lire(string chemin, out Emplacement e, out string erreur)
        {
            e = default;
            erreur = null;
            try
            {
                byte[] octets;
                using (var s = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    octets = m.ToArray();
                }
                JObject o = JObject.Parse(SaveSystem.Unzip(octets));
                e = new Emplacement
                {
                    Chemin = chemin,
                    Couche = (int)o["biome"] + 1,
                    Personnage = (int)o["character"],
                    CId = o["cId"] != null ? (int)o["cId"] : 0,
                    Duree = TimeSpan.FromSeconds((float)o["runTime"]),
                };
                if (e.Personnage < 0 || e.Personnage > 2) { erreur = "personnage inconnu : " + e.Personnage; return false; }
                if (e.Couche < 1) { erreur = "couche inconnue : " + e.Couche; return false; }
                return true;
            }
            catch (Exception ex) { erreur = ex.Message; return false; }
        }

        // Ligne de la liste : « Couche 3 · Milky-#12 · 01:23:45 ».
        internal static string Texte(Emplacement e) =>
            Textes.T("practice_slot", e.Couche, SandboxContent.CharacterName(e.Personnage) + "-#" + e.CId, e.Duree.ToString("hh\\:mm\\:ss"));

        // Donne la copie au jeu (chargée par TryLoadGame au WorldGeneration.Start de la session).
        internal static void DonnerAuJeu(string copie)
        {
            if (champ == null) throw new MissingFieldException("SaveSystem.runToLoad");
            champ.SetValue(null, copie);
            SaveSystem.loadedRun = true;
        }

        // Après un échec : rien en attente.
        internal static void Vider()
        {
            try { champ?.SetValue(null, ""); } catch { }
            SaveSystem.loadedRun = false;
        }
    }

    // 1.2.0 : filet sur le chargement d'une partie. En session sandbox, le jeu ne charge qu'une copie de
    // l'entraînement (entrainement\<GUID>.sv) demandée par le mod ; tout autre chemin est vidé et rien n'est chargé
    // (doute = refus). Jeu 1.0.2 et démo (pas de chemin : ils chargeraient save.sv, puis l'effaceraient) : loadedRun
    // remis à faux, rien n'est chargé. Hors session : rien.
    [HarmonyPatch(typeof(SaveSystem), "TryLoadGame")]
    internal static class PracticeLoadFilterPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix()
        {
            if (!SandboxSession.Protecting) return;
            try
            {
                if (EntrainementJeu.AChamp)
                {
                    string chemin = EntrainementJeu.RunToLoad;
                    if (string.IsNullOrEmpty(chemin)) return; // jeu 1.1.0 : rien à charger
                    if (SandboxSession.Practice && SaveSystem.loadedRun && Entrainement.CheminAutorise(chemin))
                    {
                        Plugin.Note("entraînement : chargement de la copie " + chemin + " (le jeu l'efface ensuite).");
                        return;
                    }
                    EntrainementJeu.Vider();
                    Plugin.Warn("sauvegarde : chargement refusé en session sandbox, chemin hors de " + Entrainement.Dossier +
                                " ou pas demandé par le mod : " + chemin + " ; vidé, rien n'est chargé.");
                    return;
                }
                if (SaveSystem.loadedRun)
                {
                    SaveSystem.loadedRun = false;
                    Plugin.Warn("sauvegarde : chargement de save.sv refusé en session sandbox (loadedRun remis à faux) ; rien n'est chargé.");
                }
            }
            catch (Exception e)
            {
                // Doute = refus : rien n'est chargé.
                try { EntrainementJeu.Vider(); } catch { }
                Plugin.Warn("sauvegarde : filet du chargement en erreur (" + e.Message + ") ; rien n'est chargé.");
            }
        }
    }
}
