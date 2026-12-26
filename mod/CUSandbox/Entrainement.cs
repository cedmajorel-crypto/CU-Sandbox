using System;
using System.Collections.Generic;
using System.IO;

namespace CUSandbox
{
    // 1.2.0 : « S'entraîner dans sa vraie partie » (jeu 1.1.0 complet seulement, décisions de Ced du 22/12).
    // Le sandbox charge une COPIE d'un emplacement de la vraie partie, jamais l'original.
    //  - l'original n'est jamais ouvert en écriture, chargé, déplacé ni supprimé : il est seulement lu (copie et
    //    empreinte), et son empreinte, sa taille et sa date sont vérifiées avant et après la copie ;
    //  - la copie va dans AppData\LocalLow\Orsoniks\CUSandbox\entrainement\<GUID>.sv, HORS du dossier de sauvegarde
    //    (le menu du jeu ne la liste donc jamais) ; le jeu l'efface lui-même après l'avoir chargée ;
    //  - filet (PracticeLoadFilterPatch) : en session, le jeu ne charge qu'un fichier de ce dossier, rien d'autre ;
    //  - nettoyage de ce dossier au retour au menu et au lancement du jeu, et rien d'autre.
    // Ce fichier n'utilise que System.IO (pas d'API Unity ni du jeu) : il est testé hors jeu (outils\test_sauvegarde).
    internal static class Entrainement
    {
        internal const string NomDossier = "entrainement";
        internal static string Dossier => Path.Combine(SauvegardeCopie.Base, NomDossier);

        // Copie de l'emplacement original dans entrainement\. Rend le chemin de la copie, ou null (raison donnée,
        // rien laissé dans entrainement\, original jamais touché).
        internal static string Preparer(string original, out string raison)
        {
            raison = null;
            string copie = null;
            try
            {
                if (!EmplacementValide(original, out string plein, out raison))
                {
                    Plugin.Warn("entraînement : " + raison + " ; pas de session.");
                    return null;
                }
                Nettoyer("avant la copie");

                var avant = new FileInfo(plein);
                long tailleAvant = avant.Length;
                DateTime dateAvant = avant.LastWriteTimeUtc;
                string hAvant = SauvegardeCopie.Empreinte(plein);

                Directory.CreateDirectory(Dossier);
                copie = Path.Combine(Dossier, Guid.NewGuid().ToString() + ".sv");
                File.Copy(plein, copie, false); // lecture seule de l'original ; jamais d'écrasement de la copie

                string hCopie = SauvegardeCopie.Empreinte(copie);
                var apres = new FileInfo(plein);
                string hApres = SauvegardeCopie.Empreinte(plein);
                if (hApres != hAvant || apres.Length != tailleAvant || apres.LastWriteTimeUtc != dateAvant)
                    throw new IOException("l'emplacement original a changé pendant la copie (empreinte, taille ou date)");
                if (hCopie != hAvant) throw new IOException("copie différente de l'original");

                Plugin.Note("entraînement : emplacement " + Path.GetFileName(plein) + " copié vers " + copie + " ; empreinte " +
                            hAvant.Substring(0, 12) + "…, identique avant et après la copie (original lu seulement).");
                return copie;
            }
            catch (Exception e)
            {
                raison = raison ?? e.Message;
                if (copie != null) try { if (File.Exists(copie)) File.Delete(copie); } catch { } // notre copie seulement
                Plugin.Warn("entraînement : copie de l'emplacement impossible (" + raison + ") ; pas de session.");
                return null;
            }
        }

        // Emplacement de la vraie partie : fichier *.sv directement dans le dossier de sauvegarde (comme la liste
        // « Continuer » du jeu), présent, pas un lien, pas un fichier temporaire du mod.
        internal static bool EmplacementValide(string chemin, out string plein, out string raison)
        {
            plein = null;
            raison = null;
            try
            {
                if (string.IsNullOrEmpty(chemin)) { raison = "aucun emplacement choisi"; return false; }
                plein = Path.GetFullPath(chemin);
                string dossier = Path.GetDirectoryName(plein);
                if (!string.Equals(dossier, SauvegardeCopie.DossierSave, StringComparison.OrdinalIgnoreCase))
                { raison = "emplacement hors du dossier de sauvegarde : " + plein; return false; }
                string nom = Path.GetFileName(plein);
                if (!string.Equals(Path.GetExtension(nom), ".sv", StringComparison.OrdinalIgnoreCase) ||
                    nom.IndexOf(".cusandbox_", StringComparison.OrdinalIgnoreCase) >= 0)
                { raison = "pas un fichier d'emplacement (*.sv) : " + nom; return false; }
                if (!File.Exists(plein)) { raison = "emplacement introuvable : " + nom; return false; }
                if ((File.GetAttributes(plein) & FileAttributes.ReparsePoint) != 0) { raison = "emplacement en lien : " + nom; return false; }
                return true;
            }
            catch (Exception e) { raison = "emplacement illisible (" + e.Message + ")"; return false; }
        }

        // Seul fichier que le filet laisse charger en session : <GUID>.sv directement dans entrainement\, présent, pas un lien.
        internal static bool CheminAutorise(string chemin)
        {
            try
            {
                if (string.IsNullOrEmpty(chemin)) return false;
                string plein = Path.GetFullPath(chemin);
                if (!string.Equals(Path.GetDirectoryName(plein), Path.GetFullPath(Dossier), StringComparison.OrdinalIgnoreCase)) return false;
                if (!NomDeCopie(Path.GetFileName(plein))) return false;
                return File.Exists(plein) && (File.GetAttributes(plein) & FileAttributes.ReparsePoint) == 0;
            }
            catch { return false; } // doute = refus
        }

        // Nom d'une copie du mod : <GUID>.sv.
        internal static bool NomDeCopie(string nom) =>
            string.Equals(Path.GetExtension(nom), ".sv", StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParse(Path.GetFileNameWithoutExtension(nom), out _);

        // Retour au menu, lancement du jeu, avant une copie : efface les copies (<GUID>.sv) restées dans entrainement\
        // (plantage, chargement annulé par le jeu). Rien d'autre n'est effacé : un autre fichier ou un sous-dossier est
        // seulement signalé. Rend le nombre de copies effacées.
        internal static int Nettoyer(string quand)
        {
            int effaces = 0;
            try
            {
                string d = Dossier;
                if (!Directory.Exists(d)) return 0;
                var laisses = new List<string>();
                foreach (string f in Directory.GetFiles(d))
                {
                    string nom = Path.GetFileName(f);
                    if (!NomDeCopie(nom)) { laisses.Add(nom); continue; }
                    try
                    {
                        File.Delete(f);
                        effaces++;
                    }
                    catch (Exception e) { laisses.Add(nom + " (" + e.Message + ")"); }
                }
                foreach (string sd in Directory.GetDirectories(d)) laisses.Add(Path.GetFileName(sd) + "\\");
                if (effaces > 0) Plugin.Note("entraînement (" + quand + ") : " + effaces + " copie(s) d'emplacement restée(s) effacée(s) dans " + d + ".");
                if (laisses.Count > 0)
                    Plugin.Warn("entraînement (" + quand + ") : laissé(s) dans " + d + " (pas une copie du mod, ou effacement impossible) : " +
                                string.Join(", ", laisses.ToArray()) + ".");
            }
            catch (Exception e) { Plugin.Warn("entraînement (" + quand + ") : nettoyage impossible (" + e.Message + ")."); }
            return effaces;
        }
    }
}
