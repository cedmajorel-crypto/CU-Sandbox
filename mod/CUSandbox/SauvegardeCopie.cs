using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx;
using UnityEngine;

namespace CUSandbox
{
    // 0.8.2e : copie du dossier de sauvegarde avant une session sandbox, remise en place après.
    // Pourquoi : un autre mod (QoL Unknown) écrit sa propre sauvegarde (autosave.sv) avec son propre code pendant
    // le sandbox ; le jeu n'a qu'une fonction d'écriture (SaveSystem.SaveGame : save.sv en 1.0.2, un nouveau <GUID>.sv
    // par sauvegarde en 1.1.0), bloquée par ses appelants pendant la session (Patches.cs).
    //
    // Règles (décision de heuryus, 05/12/2026) :
    //  - la marque est écrite APRÈS une copie vérifiée ; elle reste tant que la remise en place n'a pas réussi ;
    //  - remise en place au retour au menu et au lancement du jeu (avant tout chargement de partie) ;
    //  - la copie est effacée seulement après une remise en place réussie, la marque en dernier ;
    //  - fichiers apparus pendant la session : listés au journal, jamais supprimés ;
    //    1.1.1 : sauf un fichier de sauvegarde (*.sv), qui serait un nouvel emplacement de la vraie partie : doute, donc
    //    refus, et le fichier est rangé avec la copie refusée (emplacements_apparus\), déplacé, jamais supprimé ;
    //    seule exception : session en hôte de lobby (ligne « session » de la marque), *.sv sous mp_debug_save\ (monde
    //    Debug de Together) : laissé en place, ligne au journal, pas de refus ;
    //  - settings.json (réglages du joueur) et les journaux Unity ne sont ni copiés ni remis.
    //
    // 1.1.0b (rapports\2026-12-10_etude_demo.md §4, décisions de heuryus du 10/12) :
    //  - copie et marque dans un dossier COMMUN au jeu complet et à la démo (même sauvegarde) :
    //    AppData\LocalLow\Orsoniks\CUSandbox\, à côté du dossier de sauvegarde, pas dedans ;
    //  - battement de session (battement.txt, toutes les 10 s) : heure de la dernière preuve de vie de la session ;
    //  - marque laissée par un AUTRE processus (plantage) : si un fichier de sauvegarde a été modifié entre
    //    « dernier battement + 30 s » et le démarrage du jeu actuel (donc par une partie jouée sans CU Sandbox 1.1),
    //    la copie est REFUSÉE : rangée dans copie_refusee_<date>\, jamais remise ni effacée par le mod ;
    //  - marque laissée par CE processus (retour au menu, fermeture) : remise sans contrôle (autosave de QoL) ;
    //  - session encore vivante dans l'autre jeu : on n'y touche pas ;
    //  - anciennes copies (1.0.0, 1.1.0a, BepInEx\config\CUSandbox\ du jeu) : même contrôle, avec la date de la marque ;
    //    1.1.0c : les fichiers absents de la copie y sont ignorés (un mod a pu les écrire pendant la session), le message
    //    dit « ancienne version du mod », et l'ancien dossier vide est supprimé après un refus aussi.
    //
    // 1.1.0b, 2e relecture (10/12, décision de heuryus) : UN DOUTE DEVIENT IMMÉDIATEMENT UN REFUS.
    //  Dès qu'un doute apparaît (lancement, retour au menu, fermeture, clic Sandbox, vraie partie lancée, erreur,
    //  heure incohérente, autre jeu vu, remise échouée), la copie, sa marque, battement.txt et autre_jeu.txt sont
    //  rangés dans copie_refusee_<date>[_n] (jamais rien écrasé), rien n'est écrit dans la sauvegarde, le battement
    //  s'arrête et l'avis orange s'affiche tout de suite (Plugin.AvisSauvegarde). Le sandbox reste ensuite utilisable.
    //  - seule exception : processus de la marque vivant (session en cours dans l'autre jeu) : on n'y touche pas ;
    //  - rangement impossible : rien d'autre n'est écrit ni effacé, on prévient (nouvel essai au prochain lancement) ;
    //  - verrou exclusif (verrou.txt) pendant tout traitement et toute prise de copie ; s'il est pris, rien n'est fait ;
    //  - marque validée avant tout (nombre de fichiers, chemins dans le dossier de sauvegarde, ni fichier exclu ni
    //    fichier .cusandbox_*, dossier de copie = exactement les fichiers listés) ; écrite d'un bloc ;
    //  - remise en 3 temps : copie vérifiée, fichiers .cusandbox_tmp préparés, puis File.Replace avec fichier de
    //    secours .cusandbox_avant ; au premier échec, tout est remis comme avant, puis refus.
    //
    // 1.1.0b, 3e relecture (10/12, décision de heuryus) : refus pas encore rangé (rangement impossible, verrou pris pendant
    //  Abandonner) → RemiseInterdite (plus aucune remise ni session à ce lancement) + refus_en_attente.txt à côté de la
    //  marque (présent = refus, rangé avec elle), pour qu'une remise ou un plantage ultérieurs ne masquent rien.
    //
    // 1.1.0c, 2e version (10/12, décision de heuryus, test 110c A) : le battement tournait dans la boucle Unity, qui
    //  s'arrête quand le jeu est en pause hors focus ; une démo ouverte puis fermée pendant ce temps n'était jamais vue.
    //  - battement et recherche d'un autre jeu sur un minuteur d'arrière-plan (System.Threading.Timer), sans aucune
    //    API Unity ni journal : autre jeu vu = autre_jeu.txt écrit tout de suite, le refus suit au retour au menu ;
    //  - côté autre jeu (démo ou jeu complet avec le mod) : une session vivante vue dans l'autre jeu reçoit autre_jeu.txt.
    internal static class SauvegardeCopie
    {
        private static readonly string[] Exclus = { "settings.json", "Player.log", "Player-prev.log" };
        private const double MargeSecondes = 30;
        internal const float PeriodeBattement = 10f;
        private const string NomCopie = "copie_sauvegarde", NomMarque = "session_en_cours.txt", NomBattement = "battement.txt";
        private const string NomMarqueTmp = "session_en_cours.tmp", SuffixeTmp = ".cusandbox_tmp", PrefixeRefus = "copie_refusee_";
        private const string SuffixeAvant = ".cusandbox_avant", NomAutreJeu = "autre_jeu.txt", NomVerrou = "verrou.txt";
        private const string NomAttente = "refus_en_attente.txt";
        private const string NomApparus = "emplacements_apparus"; // 1.1.1, dans le dossier du refus
        private const string SessionLobby = "lobby", DossierDebug = "mp_debug_save"; // 1.1.1, exception du lobby

        // Lu une fois, sur le fil Unity (Application est une API Unity) : le minuteur n'utilise que la valeur gardée.
        private static string dossierSave;
        internal static string DossierSave => dossierSave ?? (dossierSave = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/'));
        internal static string Base => Path.Combine(Path.GetDirectoryName(DossierSave), "CUSandbox");
        private static string AncienneBase => Path.Combine(Paths.ConfigPath, "CUSandbox");

        // Une copie a été refusée et rangée pendant ce lancement.
        internal static bool Refusee { get; private set; }
        // Une copie refusée n'a pas pu être rangée (elle reste en place : pas de sandbox jusqu'au prochain lancement).
        internal static bool Douteuse { get; private set; }
        // 3e relecture : une copie refusée n'a pas pu être rangée (rangement impossible, verrou pris pendant Abandonner).
        // Jusqu'à la fin de ce lancement, plus AUCUNE remise en place ni nouvelle session : Traiter retente seulement le
        // rangement. Doublé sur disque par refus_en_attente.txt (à côté de la marque) pour survivre à un plantage.
        internal static bool RemiseInterdite { get; private set; }
        // Le dernier Prendre a refusé et rangé une ancienne copie (pas de session à ce clic : MenuEntry.Launch).
        internal static bool RefusAuClic { get; private set; }
        // La marque du dossier commun a été écrite par ce processus (le battement ne bat que pour elle).
        // 1.1.0c, 2e version : repasser à faux (remise faite, refus) arrête aussi le minuteur d'arrière-plan.
        private static volatile bool copieDeCeProcessus;
        internal static bool CopieDeCeProcessus
        {
            get => copieDeCeProcessus;
            private set { copieDeCeProcessus = value; if (!value) ArreterMinuteur(); }
        }

        private static int Pid => System.Diagnostics.Process.GetCurrentProcess().Id;

        // Démarrage du jeu actuel (UTC) : ce qui est écrit après vient de ce lancement, pas d'une autre partie.
        private static DateTime? demarrage;
        private static DateTime Demarrage
        {
            get
            {
                if (demarrage == null)
                {
                    try { demarrage = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime(); }
                    catch { demarrage = DateTime.UtcNow - TimeSpan.FromSeconds(Time.realtimeSinceStartup); }
                }
                return demarrage.Value;
            }
        }

        private static bool MarqueCommune => File.Exists(Path.Combine(Base, NomMarque));
        internal static bool MarqueExiste => MarqueCommune || File.Exists(Path.Combine(AncienneBase, NomMarque));

        // Au clic sur Sandbox (MenuEntry.Launch), AVANT la demande de session. Faux = pas de copie, donc pas de session.
        // lobby : session lancée en hôte de lobby Together (monde Debug de Together), écrit dans la marque (1.1.1).
        internal static bool Prendre(bool lobby = false)
        {
            RefusAuClic = false;
            if (!Verrouiller("clic Sandbox")) return false;
            try { return PrendreVerrouille(lobby); }
            finally { Deverrouiller(); }
        }

        private static bool PrendreVerrouille(bool lobby)
        {
            string copie = Path.Combine(Base, NomCopie), marquePath = Path.Combine(Base, NomMarque), tmp = Path.Combine(Base, NomMarqueTmp);
            // Une copie encore en place au clic : doute, donc refus (rangée), sauf session vivante dans l'autre jeu.
            // Décision de heuryus (10/12) : ce clic-là n'ouvre pas de session, pour que le joueur voie l'avis orange ;
            // le clic suivant l'ouvre normalement.
            RefusAuClic = RefuserToutes("clic Sandbox", "une copie de la sauvegarde était encore en place au clic sur Sandbox") > 0;
            if (RefusAuClic)
            {
                Plugin.Note("sauvegarde : ancienne copie refusée et rangée au clic Sandbox ; pas de session à ce clic (avis au menu), le suivant l'ouvrira.");
                return false;
            }
            if (RemiseInterdite)
            {
                Plugin.Warn("sauvegarde : une copie a été refusée à ce lancement sans pouvoir être rangée tout de suite ; " +
                            "pas de nouvelle session avant le prochain lancement du jeu.");
                return false;
            }
            if (MarqueExiste)
            {
                Plugin.Warn("sauvegarde : une copie est encore en place (session dans l'autre jeu, ou rangement impossible) ; pas de nouvelle copie, pas de session.");
                return false;
            }
            try
            {
                // Copie sans marque = copie interrompue (la sauvegarde n'a pas été touchée) : on la jette.
                if (Directory.Exists(copie)) Directory.Delete(copie, true);
                if (File.Exists(tmp)) File.Delete(tmp);
                foreach (string n in new[] { NomAutreJeu, NomAttente }) // sans marque, ils ne concernent plus aucune copie
                {
                    string f = Path.Combine(Base, n);
                    if (File.Exists(f)) File.Delete(f);
                }
                autreJeuVu = null;
                autreJeuSignale = false;
                Directory.CreateDirectory(copie);

                var lignes = new List<string>();
                foreach (string rel in Fichiers(DossierSave))
                {
                    string src = Path.Combine(DossierSave, rel);
                    string dst = Path.Combine(copie, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(src, dst, true);
                    string h = Empreinte(dst);
                    if (h != Empreinte(src)) throw new IOException("copie différente de l'original : " + rel);
                    lignes.Add(h + "\t" + rel);
                }
                var marque = new List<string>
                {
                    "CU Sandbox : session sandbox en cours. Ne pas supprimer : la sauvegarde sera remise en place au prochain retour au menu ou lancement du jeu (jeu complet ou démo).",
                    "date\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    "edition\t" + (Edition.Demo ? "démo" : "jeu complet"),
                    "jeu\t" + Paths.GameRootPath,
                    "processus\t" + Pid,
                    "demarrage\t" + Demarrage.Ticks,
                    "session\t" + (lobby ? SessionLobby : "solo"),
                    "fichiers\t" + lignes.Count
                };
                marque.AddRange(lignes);
                Battre(); // avant la marque : une marque a toujours un battement
                // Écrite à côté puis renommée : la marque est complète ou absente, jamais à moitié écrite.
                File.WriteAllLines(tmp, marque.ToArray());
                File.Move(tmp, marquePath);
                CopieDeCeProcessus = true;
                Plugin.Note("sauvegarde : copie de " + lignes.Count + " fichier(s) avant la session " + (lobby ? "en hôte de lobby" : "solo") +
                            " (" + copie + ").");
                DemarrerMinuteur();
                return true;
            }
            catch (Exception e)
            {
                Plugin.Warn("sauvegarde : copie impossible (" + e.Message + ") ; pas de session sandbox.");
                try { if (!MarqueCommune && Directory.Exists(copie)) Directory.Delete(copie, true); } catch { }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }

        // 1.1.0b : un autre Casualties Unknown ouvert (jeu complet ou démo : même exécutable) partage la sauvegarde.
        // Vrai aussi si la liste des processus est illisible (dans le doute, pas de session).
        internal static bool AutreJeuOuvert(out string quoi)
        {
            quoi = null;
            try
            {
                var moi = System.Diagnostics.Process.GetCurrentProcess();
                var noms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CasualtiesUnknown", moi.ProcessName };
                foreach (string nom in noms)
                    foreach (var p in System.Diagnostics.Process.GetProcessesByName(nom))
                        if (p.Id != moi.Id) { quoi = nom + ".exe, processus " + p.Id; return true; }
                return false;
            }
            catch (Exception e)
            {
                quoi = "liste des processus illisible : " + e.Message;
                return true;
            }
        }

        // ---- Battement ----

        private static bool battementEnPanne;

        internal static void Battre()
        {
            string erreur = BattreSansJournal();
            if (erreur == null) return;
            if (!battementEnPanne) Plugin.Warn("sauvegarde : battement de session impossible à écrire (" + erreur + ").");
            battementEnPanne = true;
        }

        // Fichier seulement (appelé aussi par le minuteur, hors du fil Unity) : rend l'erreur, ou null.
        private static string BattreSansJournal()
        {
            try
            {
                Directory.CreateDirectory(Base);
                File.WriteAllText(Path.Combine(Base, NomBattement), DateTime.UtcNow.Ticks.ToString());
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        // ---- Remise en place ----

        // Vrai si tout est remis, refusé et rangé, ou s'il n'y avait rien à faire. Faux = une copie reste en place
        // (session vivante dans l'autre jeu, verrou pris, rangement impossible). garderMarque : à la fermeture du jeu, un
        // autre mod peut encore écrire après nous ; le lancement suivant revérifie et nettoie. auLancement : seul moment
        // où la marque d'un AUTRE processus (mort) peut être remise ; ailleurs, c'est un doute, donc un refus.
        internal static bool RemettreEnPlace(bool garderMarque, string quand, bool auLancement = false)
        {
            if (!Verrouiller(quand)) return false;
            try
            {
                bool ok = true;
                // Ancienne copie (1.0.0, 1.1.0a), propre à cette installation.
                if (File.Exists(Path.Combine(AncienneBase, NomMarque)))
                    ok &= Traiter(AncienneBase, true, garderMarque, auLancement, quand + ", ancien emplacement");
                ok &= Traiter(Base, false, garderMarque, auLancement, quand);
                return ok;
            }
            finally { Deverrouiller(); }
        }

        // Doute hors d'une remise (vraie partie lancée, erreur au lancement de la sandbox, autre jeu vu pendant la
        // session) : toute copie encore en place est refusée et rangée, sauf session vivante dans l'autre jeu.
        // Verrou pris, ou copie pas rangée : plus aucune remise à ce lancement (RemiseInterdite + refus_en_attente.txt).
        internal static void Abandonner(string quand, string pourquoi)
        {
            if (!MarqueExiste) return;
            if (!Verrouiller(quand))
            {
                foreach (string b in new[] { AncienneBase, Base }) InterdireRemise(b, quand, pourquoi + " ; verrou pris par l'autre jeu");
                return;
            }
            try
            {
                RefuserToutes(quand, pourquoi);
                foreach (string b in new[] { AncienneBase, Base }) InterdireRemise(b, quand, pourquoi + " ; copie pas encore rangée");
            }
            finally { Deverrouiller(); }
        }

        // Pour une marque encore en place (hors session vivante dans l'autre jeu) : remise interdite à ce lancement, et
        // refus_en_attente.txt écrit à côté d'elle (présent = refus, même après un plantage). Rien d'autre n'est touché.
        private static void InterdireRemise(string b, string quand, string pourquoi)
        {
            if (!File.Exists(Path.Combine(b, NomMarque)) || AutreSessionVivante(b, out _)) return;
            RemiseInterdite = true;
            if (b == Base) CopieDeCeProcessus = false; // arrête le battement
            Plugin.Warn("sauvegarde (" + quand + ") : copie refusée mais pas encore rangée (" + pourquoi + ") ; plus aucune remise en place " +
                        "à ce lancement, " + NomAttente + " écrit à côté de la marque (le refus survit à un plantage).");
            try { File.WriteAllText(Path.Combine(b, NomAttente), DateTime.Now.ToString("dd/MM HH:mm:ss") + ", " + quand + " : " + pourquoi); }
            catch (Exception e) { Plugin.Warn("sauvegarde : " + NomAttente + " impossible à écrire (" + e.Message + ") ; le refus n'est gardé qu'en mémoire."); }
        }

        // Rend le nombre de copies refusées ET rangées.
        private static int RefuserToutes(string quand, string pourquoi)
        {
            int rangees = 0;
            foreach (string b in new[] { AncienneBase, Base })
                if (File.Exists(Path.Combine(b, NomMarque)) && !SessionVivanteAilleurs(b, quand) && Refuser(b, quand, pourquoi))
                    rangees++;
            return rangees;
        }

        private static bool Traiter(string b, bool ancien, bool garderMarque, bool auLancement, string quand)
        {
            string marquePath = Path.Combine(b, NomMarque), copie = Path.Combine(b, NomCopie);
            if (!File.Exists(marquePath)) return true;
            try
            {
                if (SessionVivanteAilleurs(b, quand)) return false; // seule exception : on n'y touche pas
                // 3e relecture : refus déjà décidé à ce lancement (en mémoire) ou avant un plantage (sur disque) : jamais de remise.
                if (RemiseInterdite)
                    return Refuser(b, quand, "une copie a déjà été refusée à ce lancement sans pouvoir être rangée : plus aucune remise en place avant le prochain lancement");
                string attente = Path.Combine(b, NomAttente);
                if (File.Exists(attente))
                    return Refuser(b, quand, "refus déjà décidé mais pas encore rangé (" + File.ReadAllText(attente).Trim() + ")");
                if (!LireMarque(b, ancien, out var meta, out var copies, out string defaut))
                    return Refuser(b, quand, defaut);

                bool deCeProcessus = DeCeProcessus(meta);
                // Un autre jeu (complet ou démo) ouvert pendant la session (vu par le battement, noté dans autre_jeu.txt)
                // ou ouvert en ce moment : il a pu écrire la sauvegarde commune.
                if (!ancien)
                {
                    string vu = Path.Combine(b, NomAutreJeu);
                    if (File.Exists(vu))
                        return Refuser(b, quand, "un autre Casualties Unknown a été ouvert pendant la session sandbox (" +
                                                 File.ReadAllText(vu).Trim() + ") : il a pu écrire ta sauvegarde");
                    if (deCeProcessus && AutreJeuOuvert(out string ouvert))
                    {
                        NoterAutreJeu(ouvert);
                        return Refuser(b, quand, "un autre Casualties Unknown est ouvert (" + ouvert + ") : il a pu écrire ta sauvegarde");
                    }
                }

                if (!deCeProcessus)
                {
                    if (!auLancement)
                        return Refuser(b, quand, "copie d'une session sandbox interrompue (" + Lire(meta, "edition") +
                                                 ") vue hors du lancement du jeu : impossible de savoir ce qui a été joué depuis");
                    string pourquoi = Controler(b, ancien, meta, copies, quand);
                    if (pourquoi != null) return Refuser(b, quand, pourquoi);
                }
                else if (garderMarque)
                {
                    Battre(); // fermeture du jeu : un autre mod peut écrire juste après nous (QoL) ; c'est encore la session
                }

                // 1.1.1 (décision de Ced, 18/12) : le jeu 1.1.0 crée un NOUVEAU fichier <GUID>.sv à chaque sauvegarde, au
                // lieu de réécrire save.sv. Un fichier de sauvegarde absent de la copie est donc apparu pendant la session
                // (après un plantage, ceux d'après la session ont déjà fait refuser plus haut, dans Controler) : il serait
                // devenu un nouvel emplacement de la vraie partie. Doute, donc refus. Ceux écrits depuis le début de la
                // session sont rangés à part avec la copie refusée (déplacés, jamais supprimés) ; un fichier plus ancien
                // que la session (recopié à la main avec sa date) n'a pas pu être écrit par elle : laissé en place.
                var svApparus = Fichiers(DossierSave).Where(rel => EstSauvegarde(rel) && !copies.ContainsKey(rel)).ToList();
                // 1.1.1 (décision de Ced, 19/12) : seule exception, une session lancée en hôte de lobby (ligne « session »
                // de la marque ; absente = solo) : le monde Debug de Together écrit ses .sv dans mp_debug_save\ (règle
                // DebugWorldSaveSystem, commande de point d'apparition ; Together 5.5.7 SavesystemPatch.cs:73-84,
                // PlayerCheckpoint.cs:151-258). Ce n'est pas un emplacement de la vraie partie : laissé en place, comme un
                // fichier qui n'est pas une sauvegarde, avec une ligne au journal, sans refus. Partout ailleurs (racine,
                // mp_save\, mp_host_save\...) et en solo : doute, donc refus, comme avant.
                if (Lire(meta, "session") == SessionLobby)
                {
                    var debug = svApparus.Where(EstMondeDebug).ToList();
                    if (debug.Count > 0)
                    {
                        Plugin.Note("sauvegarde : session en hôte de lobby, fichier(s) du monde Debug de Together apparu(s) dans " +
                                    DossierDebug + "\\ (laissés en place, pas un emplacement de la vraie partie) : " +
                                    string.Join(", ", debug.ToArray()) + ".");
                        svApparus = svApparus.Where(rel => !EstMondeDebug(rel)).ToList();
                    }
                }
                if (svApparus.Count > 0)
                {
                    DateTime debutSession = File.GetLastWriteTimeUtc(marquePath).AddSeconds(-MargeSecondes);
                    var aRanger = svApparus.Where(rel => File.GetLastWriteTimeUtc(Path.Combine(DossierSave, rel)) >= debutSession).ToList();
                    return Refuser(b, quand, "fichier(s) de sauvegarde apparu(s) pendant la session sandbox, absent(s) de la copie : " +
                                             string.Join(", ", svApparus.ToArray()) + " (le jeu crée un nouvel emplacement à chaque sauvegarde)",
                                   aRanger);
                }

                // 1. Toute la copie est vérifiée AVANT d'écrire un seul fichier : jamais de sauvegarde mélangée.
                foreach (var kv in copies)
                {
                    string src = Path.Combine(copie, kv.Key);
                    if (!File.Exists(src) || Empreinte(src) != kv.Value)
                        return Refuser(b, quand, "copie abîmée ou absente : " + kv.Key);
                }

                // 2. Préparation : chaque fichier à remettre est copié en .cusandbox_tmp à côté de lui, puis vérifié.
                //    La sauvegarde n'est pas touchée pendant cette étape.
                var aRemettre = new List<string>();
                int identiques = 0;
                foreach (var kv in copies)
                {
                    string dst = Path.Combine(DossierSave, kv.Key);
                    if (File.Exists(dst) && Empreinte(dst) == kv.Value) identiques++;
                    else aRemettre.Add(kv.Key);
                }
                var prepares = new List<string>();
                try
                {
                    foreach (string rel in aRemettre)
                    {
                        string dst = Path.Combine(DossierSave, rel);
                        if (File.Exists(dst + SuffixeAvant)) throw new IOException("fichier de secours déjà présent (jamais écrasé) : " + rel + SuffixeAvant);
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        prepares.Add(rel);
                        File.Copy(Path.Combine(copie, rel), dst + SuffixeTmp, true);
                        if (Empreinte(dst + SuffixeTmp) != copies[rel]) throw new IOException("fichier temporaire différent de la copie : " + rel);
                    }
                }
                catch (Exception e)
                {
                    EffacerTmp(prepares);
                    return Refuser(b, quand, "remise en place impossible à préparer (" + e.Message + ") ; ta sauvegarde n'a pas été touchée");
                }

                // 3. Substitution, avec un fichier de secours (.cusandbox_avant) : si Windows échoue au milieu, l'original
                //    est soit à sa place, soit dans le fichier de secours, jamais perdu. Au premier échec : tout ce qui a
                //    déjà été remplacé est remis comme avant (pas de sauvegarde mélangée), puis doute.
                var faits = new List<string>();
                var nouveaux = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // absents avant la remise
                foreach (string rel in aRemettre)
                {
                    string dst = Path.Combine(DossierSave, rel);
                    bool existait = File.Exists(dst);
                    if (!existait) nouveaux.Add(rel);
                    try
                    {
                        if (existait) Substituer(dst + SuffixeTmp, dst, dst + SuffixeAvant);
                        else File.Move(dst + SuffixeTmp, dst);
                        faits.Add(rel);
                        if (Empreinte(dst) != copies[rel]) throw new IOException("fichier remis différent de la copie : " + rel);
                    }
                    catch (Exception e)
                    {
                        if (!faits.Contains(rel) && existait) faits.Add(rel); // échec au milieu du remplacement : on vérifie aussi celui-là
                        string reste = Annuler(faits, nouveaux);
                        EffacerTmp(aRemettre);
                        return Refuser(b, quand, "remise en place interrompue sur " + rel + " (" + e.Message + ") ; " + reste);
                    }
                }
                // Tout est remis : les fichiers de secours (état juste avant la remise, écrit par la session) sont effacés.
                foreach (string rel in faits)
                    try { File.Delete(Path.Combine(DossierSave, rel) + SuffixeAvant); } catch { }
                foreach (string rel in faits) Plugin.Note("fichier remis en place : " + rel);
                int remis = faits.Count;

                foreach (string rel in Fichiers(DossierSave))
                    if (!copies.ContainsKey(rel)) Plugin.Note("apparu pendant la session (laissé) : " + rel);

                string bilan = "sauvegarde (" + quand + ") : " + remis + " fichier(s) remis en place, " + identiques + " identique(s)";
                if (garderMarque) { Plugin.Note(bilan + " ; copie gardée jusqu'au prochain lancement."); return true; }
                // Marque effacée d'abord : une copie sans marque n'est plus qu'un reste, jeté au prochain clic Sandbox.
                File.Delete(marquePath);
                if (!ancien) CopieDeCeProcessus = false;
                foreach (string n in new[] { NomBattement, NomAutreJeu, NomAttente })
                    try { string f = Path.Combine(b, n); if (File.Exists(f)) File.Delete(f); } catch { }
                try { if (Directory.Exists(copie)) Directory.Delete(copie, true); } catch { }
                if (ancien) try { if (!Directory.EnumerateFileSystemEntries(b).Any()) Directory.Delete(b); } catch { }
                Plugin.Note(bilan + " ; copie effacée.");
                return true;
            }
            catch (Exception e)
            {
                return Refuser(b, quand, "erreur pendant la remise en place (" + e.Message + ")");
            }
        }

        // Marque laissée par un autre processus (mort), au lancement seulement. Rend null (rien joué depuis : remise)
        // ou la raison du refus.
        private static string Controler(string b, bool ancien, Dictionary<string, string> meta,
                                        Dictionary<string, string> copies, string quand)
        {
            DateTime signe = DernierSigne(b, ancien, meta, out string source);
            DateTime limite = signe.AddSeconds(MargeSecondes), debut = Demarrage, maintenant = DateTime.UtcNow;
            // Heure du PC : la session est morte avant ce lancement. Un signe de vie (ou un démarrage de session) plus
            // récent que maintenant ou que ce lancement veut dire que l'heure a changé : les dates ne prouvent plus rien.
            long demarrageSession = 0;
            if (signe > maintenant || signe > debut ||
                (!ancien && long.TryParse(Lire(meta, "demarrage"), out demarrageSession) && demarrageSession > debut.Ticks))
                return "heure du PC incohérente (" + source + " le " + signe.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss") +
                       ", lancement actuel le " + debut.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss") +
                       ") : impossible de savoir si une vraie partie a été jouée depuis";
            var modifies = new List<string>();
            var ceLancement = new List<string>();
            var apparus = new List<string>();
            foreach (string rel in Fichiers(DossierSave))
            {
                string f = Path.Combine(DossierSave, rel);
                DateTime t = File.GetLastWriteTimeUtc(f);
                if (t <= limite) continue;
                // 1.1.0c : ancienne marque (sans battement, la date de la marque fait foi) : un fichier ABSENT de la copie
                // peut avoir été écrit par un mod pendant la session (monde Debug de Together, autosave de QoL : test 110b,
                // copie de 13:07). Il est ignoré : la remise ne touche jamais un fichier hors de la copie, il reste tel quel.
                // Un fichier de la copie modifié ou supprimé fait toujours refuser. Exception (décision de Ced, 10/12) : un
                // fichier de sauvegarde apparu (y compris mp_save\...\save.sv) est le signe d'une vraie partie : compté comme
                // modifié, refus. 1.1.1 : tout *.sv (le jeu 1.1.0 écrit <GUID>.sv à chaque sauvegarde), pas seulement save.sv.
                if (ancien && !copies.ContainsKey(rel) && !EstSauvegarde(rel))
                {
                    apparus.Add(rel + " (" + t.ToLocalTime().ToString("dd/MM HH:mm:ss") + ")");
                    continue;
                }
                bool change = !copies.TryGetValue(rel, out string h) || Empreinte(f) != h;
                if (!change) continue;
                if (t >= debut) ceLancement.Add(rel + " (" + t.ToLocalTime().ToString("dd/MM HH:mm:ss") + ")");
                else modifies.Add(rel + " (" + t.ToLocalTime().ToString("dd/MM HH:mm:ss") + ")");
            }
            // Fichier de la copie absent de la sauvegarde (ex. save.sv effacé par « Continuer ») : toujours compté comme
            // modifié, sans regarder la date du dossier (Player.log, écrit à chaque lancement, la change aussi).
            foreach (string rel in copies.Keys)
                if (!File.Exists(Path.Combine(DossierSave, rel))) modifies.Add(rel + " (absent de la sauvegarde)");

            string age = FormatAge(DateTime.UtcNow - signe);
            // 1.1.0c : une ancienne marque n'a ni édition ni jeu ; le message dit d'où elle vient et ce qu'on ne peut pas savoir.
            string origine = ancien ? "copie d'une ancienne version du mod, vérification moins précise (sans battement)"
                                    : Lire(meta, "edition") + ", " + Lire(meta, "jeu");
            if (ceLancement.Count > 0)
                Plugin.Note("sauvegarde : modifiés pendant ce lancement, avant la remise en place (ignorés) : " + string.Join(", ", ceLancement.ToArray()) + ".");
            if (apparus.Count > 0)
                Plugin.Note("sauvegarde : ancienne copie, fichiers absents de la copie apparus depuis (ignorés, jamais touchés par la remise) : " +
                            string.Join(", ", apparus.ToArray()) + ".");
            if (modifies.Count == 0)
            {
                Plugin.Note("sauvegarde (" + quand + ") : session interrompue (" + origine + ", " + source + " il y a " + age +
                            ") ; aucun fichier " + (ancien ? "de la copie " : "") + "modifié depuis par une autre partie : remise en place si la copie est intacte.");
                return null;
            }
            if (ancien)
                return "session sandbox interrompue le " + Lire(meta, "date") + " (" + origine + ", " + source + " il y a " + age +
                       "), puis fichiers de la copie modifiés ou supprimés depuis (par une vraie partie ou par un mod) : " +
                       string.Join(", ", modifies.ToArray());
            return "session sandbox interrompue le " + Lire(meta, "date") + " (" + origine + ", " + source + " il y a " + age +
                   "), puis modifiés par une vraie partie : " + string.Join(", ", modifies.ToArray());
        }

        // Marque lue et validée. Faux = doute (donc refus) :
        //  - nombre de fichiers annoncé = nombre d'empreintes (ligne « fichiers » facultative pour une ancienne marque) ;
        //  - chemins dans le dossier de sauvegarde, sans fichier exclu ni fichier .cusandbox_*, sans doublon ;
        //  - processus et démarrage lisibles (sauf ancienne marque 1.0.0 / 1.1.0a, qui ne les a pas) ;
        //  - dossier de copie = exactement les fichiers listés (ni plus, ni moins).
        private static bool LireMarque(string b, bool ancien, out Dictionary<string, string> meta,
                                       out Dictionary<string, string> copies, out string defaut)
        {
            meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            copies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            defaut = null;
            string[] lignes = File.ReadAllLines(Path.Combine(b, NomMarque));
            if (lignes.Length == 0) { defaut = "marque vide"; return false; }
            int empreintes = 0;
            foreach (string ligne in lignes.Skip(1))
            {
                int tab = ligne.IndexOf('\t');
                if (tab <= 0) continue;
                string k = ligne.Substring(0, tab), v = ligne.Substring(tab + 1);
                if (k.Length == 64 && k.All(Uri.IsHexDigit))
                {
                    empreintes++;
                    if (!CheminSur(v)) { defaut = "chemin hors du dossier de sauvegarde dans la marque : " + v; return false; }
                    if (NomInterdit(v)) { defaut = "fichier exclu ou temporaire dans la marque : " + v; return false; }
                    if (copies.ContainsKey(v)) { defaut = "fichier en double dans la marque : " + v; return false; }
                    copies[v] = k; // fichier → empreinte
                }
                else meta[k] = v;
            }
            bool annonce = int.TryParse(Lire(meta, "fichiers"), out int n);
            if (!annonce && !ancien) { defaut = "marque incomplète (nombre de fichiers absent)"; return false; }
            if (annonce && (n != empreintes || n != copies.Count))
            {
                defaut = "marque tronquée ou abîmée (" + copies.Count + " fichier(s) lisible(s) pour " + n + " annoncé(s))";
                return false;
            }
            if (!ancien && (!int.TryParse(Lire(meta, "processus"), out _) || !long.TryParse(Lire(meta, "demarrage"), out _)))
            {
                defaut = "marque incomplète (processus ou démarrage illisible)";
                return false;
            }
            string copie = Path.Combine(b, NomCopie);
            var presents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(copie))
                foreach (string f in Directory.GetFiles(copie, "*", SearchOption.AllDirectories))
                    presents.Add(f.Substring(copie.Length).TrimStart('\\', '/'));
            if (!presents.SetEquals(copies.Keys))
            {
                defaut = "dossier de copie différent de la marque (" + presents.Count + " fichier(s) dans le dossier, " +
                         copies.Count + " dans la marque)";
                return false;
            }
            return true;
        }

        // 1.1.1 : fichier de sauvegarde du jeu (un emplacement) : save.sv (jeu 1.0.2, Together) ou <GUID>.sv (jeu 1.1.0),
        // dans le dossier de sauvegarde ou un sous-dossier (mp_save\...).
        internal static bool EstSauvegarde(string rel) =>
            string.Equals(Path.GetExtension(rel), ".sv", StringComparison.OrdinalIgnoreCase);

        // 1.1.1 : fichier sous mp_debug_save\ (premier dossier du chemin, exactement), le monde Debug de Together.
        internal static bool EstMondeDebug(string rel)
        {
            string r = rel.Replace('/', '\\');
            int i = r.IndexOf('\\');
            return i > 0 && string.Equals(r.Substring(0, i), DossierDebug, StringComparison.OrdinalIgnoreCase);
        }

        // Nom qu'une copie ne doit jamais contenir : fichier exclu (réglages, journaux) ou fichier temporaire du mod.
        private static bool NomInterdit(string rel)
        {
            string nom = Path.GetFileName(rel);
            return Exclus.Any(x => string.Equals(x, nom, StringComparison.OrdinalIgnoreCase)) ||
                   nom.IndexOf(".cusandbox_", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Métadonnées seules, sans validation (pour savoir à qui est la marque). Illisible = vide.
        private static Dictionary<string, string> LireMeta(string marquePath)
        {
            var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string ligne in File.ReadAllLines(marquePath).Skip(1))
                {
                    int tab = ligne.IndexOf('\t');
                    if (tab > 0) meta[ligne.Substring(0, tab)] = ligne.Substring(tab + 1);
                }
            }
            catch { }
            return meta;
        }

        // Seule exception à « doute = refus » : la marque est à un processus vivant (session en cours dans l'autre jeu).
        private static bool AutreSessionVivante(string b, out Dictionary<string, string> meta)
        {
            meta = LireMeta(Path.Combine(b, NomMarque));
            return !DeCeProcessus(meta) && ProcessusVivant(meta);
        }

        private static bool SessionVivanteAilleurs(string b, string quand)
        {
            if (!AutreSessionVivante(b, out var meta)) return false;
            Plugin.Warn("sauvegarde (" + quand + ") : une session sandbox est en cours dans l'autre jeu (" + Lire(meta, "edition") +
                        ", processus " + Lire(meta, "processus") + ") ; sa copie n'est pas touchée.");
            // 1.1.0c, 2e version : ce jeu-ci partage la sauvegarde de cette session, donc doute pour elle. On le lui dit par
            // autre_jeu.txt (toujours sous verrou ici) : elle refusera sa copie à son retour au menu, même si son minuteur
            // ne nous a pas vus. Rien d'autre n'est touché ; ancien emplacement : sans objet (propre à une installation).
            string vu = Path.Combine(b, NomAutreJeu);
            if (b == Base && !File.Exists(vu))
            {
                try
                {
                    File.WriteAllText(vu, DateTime.Now.ToString("dd/MM HH:mm:ss") + ", " + (Edition.Demo ? "démo" : "jeu complet") +
                                          " ouvert(e) pendant la session, processus " + Pid + ", vu à son « " + quand + " »");
                    Plugin.Warn("sauvegarde : " + NomAutreJeu + " écrit à côté de sa copie : elle sera refusée à son retour au menu (doute = refus).");
                }
                catch (Exception e) { Plugin.Warn("sauvegarde : " + NomAutreJeu + " impossible à écrire pour l'autre jeu (" + e.Message + ")."); }
            }
            return true;
        }

        // Chemin relatif qui reste DANS le dossier de sauvegarde (ni absolu, ni « .. », ni flux « : »).
        private static bool CheminSur(string rel)
        {
            try
            {
                if (string.IsNullOrEmpty(rel) || Path.IsPathRooted(rel) || rel.IndexOf(':') >= 0) return false;
                if (rel.Split('\\', '/').Any(p => p.Length == 0 || p == "." || p == "..")) return false;
                string plein = Path.GetFullPath(Path.Combine(DossierSave, rel));
                return plein.StartsWith(DossierSave + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static DateTime DernierSigne(string b, bool ancien, Dictionary<string, string> meta, out string source)
        {
            if (!ancien)
            {
                try
                {
                    string battement = Path.Combine(b, NomBattement);
                    if (File.Exists(battement) && long.TryParse(File.ReadAllText(battement).Trim(), out long ticks))
                    {
                        source = "dernier battement";
                        return new DateTime(ticks, DateTimeKind.Utc);
                    }
                }
                catch { }
            }
            source = "marque posée";
            return File.GetLastWriteTimeUtc(Path.Combine(b, NomMarque));
        }

        // DOUTE = REFUS : copie, marque, battement.txt et autre_jeu.txt rangés dans copie_refusee_<date>[_n] (nom libre,
        // jamais rien écrasé), rien écrit dans la sauvegarde, battement arrêté, avis orange tout de suite.
        // Vrai = rangée ; faux = rangement impossible : rien d'autre n'est écrit ni effacé, on prévient.
        // 1.1.1 : svARanger = fichiers de sauvegarde apparus pendant la session (chemins relatifs) : déplacés dans
        // <dossier du refus>\emplacements_apparus\, APRÈS le rangement de la copie, jamais écrasés ni supprimés.
        private static bool Refuser(string b, string quand, string pourquoi, IList<string> svARanger = null)
        {
            string marquePath = Path.Combine(b, NomMarque);
            if (!File.Exists(marquePath)) return true; // plus rien en place
            if (b == Base) CopieDeCeProcessus = false; // arrête le battement
            Plugin.Warn("sauvegarde (" + quand + ") : DOUTE, " + pourquoi + ". La copie est refusée : rien n'est remis en place.");
            string nom = PrefixeRefus + DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            string dest = Path.Combine(Base, nom);
            for (int i = 2; Directory.Exists(dest) || File.Exists(dest); i++) dest = Path.Combine(Base, nom + "_" + i); // jamais écraser
            try
            {
                Directory.CreateDirectory(dest);
                Deplacer(Path.Combine(b, NomCopie), Path.Combine(dest, NomCopie));
                foreach (string n in new[] { NomBattement, NomAutreJeu, NomAttente })
                {
                    string f = Path.Combine(b, n);
                    if (File.Exists(f)) File.Move(f, Path.Combine(dest, n));
                }
                File.Move(marquePath, Path.Combine(dest, NomMarque)); // en dernier : jamais une copie sans sa marque
            }
            catch (Exception e)
            {
                try { if (Directory.Exists(dest) && !Directory.EnumerateFileSystemEntries(dest).Any()) Directory.Delete(dest); } catch { } // notre dossier vide
                Douteuse = true;
                InterdireRemise(b, quand, pourquoi); // 3e relecture : plus aucune remise à ce lancement
                Plugin.Warn("sauvegarde : copie refusée mais impossible à ranger (" + e.Message + ") : rien d'autre n'est écrit ni effacé ; " +
                            "elle reste dans " + b + (Directory.Exists(dest) ? " (en partie dans " + dest + ")" : "") +
                            ". Pas de sandbox tant qu'elle est là ; nouvel essai au prochain lancement du jeu." +
                            (svARanger != null && svARanger.Count > 0 ? " Fichier(s) de sauvegarde apparu(s) laissé(s) en place : " +
                                                                        string.Join(", ", svARanger.ToArray()) + "." : ""));
                Plugin.AvisSauvegarde("save_doubt", null);
                return false;
            }
            Refusee = true;
            if (b == Base) { autreJeuVu = null; autreJeuSignale = false; }
            // 1.1.0c : ancien emplacement (BepInEx\config\CUSandbox) vidé par le rangement : supprimé s'il est vide, comme
            // après une remise (test 110b : dossier vide laissé après le refus de la copie de 13:07).
            if (string.Equals(b, AncienneBase, StringComparison.OrdinalIgnoreCase))
                try { if (Directory.Exists(b) && !Directory.EnumerateFileSystemEntries(b).Any()) Directory.Delete(b); } catch { }
            if (svARanger != null && svARanger.Count > 0) RangerApparus(svARanger, dest);
            string copieRangee = Path.Combine(dest, NomCopie);
            Plugin.Warn("sauvegarde : rien n'a été remis en place, ta partie actuelle est gardée. La copie d'avant la session est dans " +
                        copieRangee + " : pour y revenir, jeu fermé, recopier son contenu dans " + DossierSave +
                        ". Sinon, tu peux supprimer le dossier " + dest + ".");
            Plugin.AvisSauvegarde("save_refused", copieRangee);
            return true;
        }

        // 1.1.1 : fichiers de sauvegarde apparus pendant la session, sortis du dossier de sauvegarde pour que le jeu ne
        // les propose pas comme emplacements. Un par un (même disque : déplacement atomique), sans jamais écraser ; un
        // échec laisse le fichier à sa place (jamais supprimé, jamais à moitié copié) et le dit au journal.
        private static void RangerApparus(IList<string> rels, string dest)
        {
            string dossier = Path.Combine(dest, NomApparus);
            var ranges = new List<string>();
            var laisses = new List<string>();
            foreach (string rel in rels)
            {
                string src = Path.Combine(DossierSave, rel), dst = Path.Combine(dossier, rel);
                try
                {
                    if (!CheminSur(rel)) throw new IOException("chemin hors du dossier de sauvegarde");
                    if (File.Exists(dst) || Directory.Exists(dst)) throw new IOException("destination déjà présente : " + dst);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Move(src, dst);
                    ranges.Add(rel);
                }
                catch (Exception e) { laisses.Add(rel + " (" + e.Message + ")"); }
            }
            // Rien n'a pu être rangé : notre dossier (et ses sous-dossiers) reste vide, il est retiré. Jamais un fichier.
            if (ranges.Count == 0)
                try { if (Directory.Exists(dossier) && !Directory.EnumerateFiles(dossier, "*", SearchOption.AllDirectories).Any()) Directory.Delete(dossier, true); }
                catch { }
            if (ranges.Count > 0)
                Plugin.Warn("sauvegarde : fichier(s) de sauvegarde apparu(s) pendant la session rangé(s) dans " + dossier +
                            " (pas supprimés) : " + string.Join(", ", ranges.ToArray()) + ". Pour en garder un comme emplacement : " +
                            "jeu fermé, le recopier dans " + DossierSave + ".");
            if (laisses.Count > 0)
                Plugin.Warn("sauvegarde : fichier(s) de sauvegarde apparu(s) impossible(s) à ranger, laissé(s) en place : " +
                            string.Join(", ", laisses.ToArray()) + ".");
        }

        // Au lancement : copies refusées encore présentes (une ligne).
        internal static void SignalerRefusees()
        {
            try
            {
                if (!Directory.Exists(Base)) return;
                int n = Directory.GetDirectories(Base, "copie_refusee_*").Length;
                if (n > 0) Plugin.Note("sauvegarde : " + n + " copie(s) refusée(s) gardée(s) dans " + Base + " (à supprimer si ta partie te convient).");
            }
            catch { }
        }

        // ---- Outils ----

        private static bool DeCeProcessus(Dictionary<string, string> meta) =>
            Lire(meta, "processus") == Pid.ToString() && long.TryParse(Lire(meta, "demarrage"), out long t) &&
            Math.Abs(t - Demarrage.Ticks) < TimeSpan.TicksPerSecond;

        private static bool ProcessusVivant(Dictionary<string, string> meta)
        {
            try
            {
                if (!int.TryParse(Lire(meta, "processus"), out int pid) || !long.TryParse(Lire(meta, "demarrage"), out long t)) return false;
                var p = System.Diagnostics.Process.GetProcessById(pid);
                return !p.HasExited && Math.Abs(p.StartTime.ToUniversalTime().Ticks - t) < TimeSpan.TicksPerSecond;
            }
            catch (ArgumentException) { return false; } // aucun processus de ce numéro : disparu
            catch { return true; } // illisible (accès refusé…) : dans le doute, vivant, donc on n'y touche pas
        }

        private static string Lire(Dictionary<string, string> meta, string cle) =>
            meta.TryGetValue(cle, out string v) ? v : "?";

        private static string FormatAge(TimeSpan d) =>
            d.TotalMinutes < 1 ? (int)d.TotalSeconds + " s" : d.TotalHours < 1 ? (int)d.TotalMinutes + " min" : d.TotalHours.ToString("0.0") + " h";

        // Jamais d'écrasement : destination déjà présente = erreur. Autre disque : copie vérifiée, puis effacement de la source.
        private static void Deplacer(string src, string dst)
        {
            if (!Directory.Exists(src)) return;
            if (Directory.Exists(dst) || File.Exists(dst)) throw new IOException("destination déjà présente : " + dst);
            bool memeDisque = string.Equals(Path.GetPathRoot(Path.GetFullPath(src)), Path.GetPathRoot(Path.GetFullPath(dst)),
                                            StringComparison.OrdinalIgnoreCase);
            if (memeDisque) { Directory.Move(src, dst); return; } // échec = erreur, jamais de copie à moitié faite
            // Autre disque (ancien emplacement BepInEx\config sur un autre disque que AppData) :
            foreach (string f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                string d = Path.Combine(dst, f.Substring(src.Length).TrimStart('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(d));
                File.Copy(f, d, false);
                if (Empreinte(d) != Empreinte(f)) throw new IOException("copie différente de l'original : " + d);
            }
            Directory.Delete(src, true);
        }

        // File.Replace à part (jamais mis en ligne) : s'il manquait sous Mono, l'erreur partirait ici, DANS le try de
        // l'appelant (doute), au lieu de faire échouer toute la remise en place. Il existe dans le mscorlib du jeu.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Substituer(string nouveau, string dst, string secours) => File.Replace(nouveau, dst, secours);

        // Nos fichiers temporaires seulement (jamais un fichier de la sauvegarde).
        private static void EffacerTmp(IEnumerable<string> rels)
        {
            foreach (string rel in rels)
                try { string t = Path.Combine(DossierSave, rel) + SuffixeTmp; if (File.Exists(t)) File.Delete(t); } catch { }
        }

        // Remet chaque original à sa place après une remise interrompue (du dernier au premier). Rien n'est perdu :
        // l'original est dans son fichier de secours (.cusandbox_avant) tant qu'il n'est pas revenu. Rend un bilan lisible.
        private static string Annuler(List<string> faits, HashSet<string> nouveaux)
        {
            var restes = new List<string>();
            for (int i = faits.Count - 1; i >= 0; i--)
            {
                string rel = faits[i], dst = Path.Combine(DossierSave, rel), avant = dst + SuffixeAvant;
                try
                {
                    if (nouveaux.Contains(rel)) { if (File.Exists(dst)) File.Delete(dst); continue; } // absent avant : contenu = la copie, gardée
                    if (!File.Exists(avant))
                    {
                        if (!File.Exists(dst)) restes.Add(rel + " (introuvable)");
                        continue; // remplacement jamais fait : l'original n'a pas bougé
                    }
                    if (File.Exists(dst)) Substituer(avant, dst, null);
                    else File.Move(avant, dst);
                }
                catch
                {
                    try { if (!File.Exists(dst) && File.Exists(avant)) File.Move(avant, dst); } catch { }
                }
                if (File.Exists(avant)) restes.Add(rel + " : l'original est dans " + avant);
            }
            return restes.Count == 0
                ? "ta sauvegarde est revenue exactement comme avant la tentative"
                : "ATTENTION, original pas encore à sa place : " + string.Join(" ; ", restes.ToArray()) + " (rien n'est perdu : le renommer à la main, jeu fermé)";
        }

        // ---- Autre jeu ouvert pendant la session (1.1.0b) ----

        private static string autreJeuVu;

        // Battement synchrone (outil hors jeu, et secours si le minuteur n'a pas pu démarrer) : un tic, puis sa suite.
        internal static void Pulsation()
        {
            if (!CopieDeCeProcessus) return;
            Tic();
            Suivre();
        }

        // Noté en mémoire ET dans autre_jeu.txt (à côté de la marque) : le doute survit à un plantage. Fil Unity.
        private static void NoterAutreJeu(string quoi)
        {
            if (autreJeuVu != null) return;
            string erreur = NoterAutreJeuSansJournal(quoi);
            autreJeuSignale = true;
            Plugin.Warn("sauvegarde : un autre Casualties Unknown s'est ouvert pendant la session sandbox (" + autreJeuVu + ").");
            if (erreur != null) Plugin.Warn("sauvegarde : " + NomAutreJeu + " impossible à écrire (" + erreur + ").");
        }

        // Fichier et mémoire seulement (appelé aussi par le minuteur) : rend l'erreur d'écriture, ou null.
        private static string NoterAutreJeuSansJournal(string quoi)
        {
            autreJeuVu = DateTime.Now.ToString("dd/MM HH:mm:ss") + ", " + quoi;
            try { File.WriteAllText(Path.Combine(Base, NomAutreJeu), autreJeuVu); return null; }
            catch (Exception e) { return e.Message; }
        }

        // ---- Minuteur d'arrière-plan (1.1.0c, 2e version) ----
        // Toutes les 10 s tant que la marque est à ce processus, même jeu en pause ou hors focus : battement.txt, puis
        // recherche d'un autre jeu (autre_jeu.txt écrit tout de suite). Sur un fil à part : AUCUNE API Unity ni journal
        // (chemins lus d'avance sur le fil Unity) ; le journal, l'avis et le refus viennent de Suivre, sur le fil Unity.
        // Arrêt : de lui-même dès que la marque n'est plus à ce processus (remise, refus), et à la fermeture du jeu.
        // Le verrou en mémoire (garde) est pris aussi par Verrouiller : un tic ne croise jamais une remise ou un refus.

        private static readonly object garde = new object();
        private static System.Threading.Timer minuteur;
        private static int ticEnCours;
        private static bool minuteurEnPanne;
        private static volatile bool aSignaler;     // autre jeu vu (ou toujours là) : Suivre écrit au journal et refuse
        private static volatile string erreurTic;  // erreur du dernier tic, écrite au journal par Suivre
        internal static int PeriodeMinuteurMs = (int)(PeriodeBattement * 1000);
        internal static bool MinuteurCoupe;         // outil hors jeu : pas de minuteur réel, sauf cas qui le testent

        // Mesure (point 4 de heuryus) : durée des tics, hors du fil Unity. Lue en fin de session par BattementSession.
        internal static int Tics;
        internal static double TicsMsTotal, TicsMsMax;

        internal static bool MinuteurEnMarche { get { lock (garde) return minuteur != null; } }
        internal static bool MinuteurEnPanne => minuteurEnPanne;

        // Fil Unity seulement (lit Base, donc Application, avant de lancer le fil).
        internal static void DemarrerMinuteur()
        {
            if (MinuteurCoupe || !CopieDeCeProcessus) return;
            _ = Base; // chemin gardé : le minuteur ne touchera plus à Application
            lock (garde)
            {
                if (minuteur != null) return;
                Tics = 0; TicsMsTotal = 0; TicsMsMax = 0;
                try { minuteur = new System.Threading.Timer(_ => Tic(), null, PeriodeMinuteurMs, PeriodeMinuteurMs); }
                catch (Exception e)
                {
                    minuteurEnPanne = true;
                    Plugin.Warn("sauvegarde : minuteur d'arrière-plan impossible à lancer (" + e.Message + ") ; battement dans la boucle du jeu, comme en 1.1.0b.");
                }
            }
        }

        // pourDeBon : fermeture du jeu, plus jamais relancé ensuite.
        internal static void ArreterMinuteur(bool pourDeBon = false)
        {
            lock (garde)
            {
                if (pourDeBon) MinuteurCoupe = true;
                minuteur?.Dispose();
                minuteur = null;
            }
        }

        // Un tic (fil du minuteur, ou fil Unity via Pulsation). Jamais deux à la fois.
        private static void Tic()
        {
            if (System.Threading.Interlocked.Exchange(ref ticEnCours, 1) == 1) return;
            var chrono = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                lock (garde)
                {
                    if (!CopieDeCeProcessus) { minuteur?.Dispose(); minuteur = null; return; } // fin de session : arrêt
                    string erreur = BattreSansJournal();
                    if (erreur != null) erreurTic = "battement de session impossible à écrire (" + erreur + ")";
                    if (autreJeuVu == null)
                    {
                        if (!AutreJeuOuvert(out string quoi)) return;
                        erreur = NoterAutreJeuSansJournal(quoi);
                        if (erreur != null) erreurTic = NomAutreJeu + " impossible à écrire (" + erreur + ")";
                    }
                    aSignaler = true; // vu maintenant, ou toujours en attente de refus (verrou pris) : nouvel essai
                }
            }
            catch (Exception e) { erreurTic = "tic du minuteur en erreur (" + e.Message + ")"; }
            finally
            {
                chrono.Stop();
                double ms = chrono.Elapsed.TotalMilliseconds;
                Tics++; TicsMsTotal += ms; if (ms > TicsMsMax) TicsMsMax = ms;
                System.Threading.Interlocked.Exchange(ref ticEnCours, 0);
            }
        }

        private static bool autreJeuSignale;

        // Fil Unity, à chaque image (BattementSession) : journal et refus pour ce que le minuteur a vu. Peu coûteux.
        internal static void Suivre()
        {
            string erreur = erreurTic;
            if (erreur != null)
            {
                erreurTic = null;
                if (!battementEnPanne) Plugin.Warn("sauvegarde : " + erreur + ".");
                battementEnPanne = true;
            }
            if (!aSignaler) return;
            aSignaler = false;
            if (!CopieDeCeProcessus) return;
            if (!autreJeuSignale)
            {
                autreJeuSignale = true;
                Plugin.Warn("sauvegarde : un autre Casualties Unknown s'est ouvert pendant la session sandbox (" + autreJeuVu + ").");
            }
            Abandonner("pendant la session", "un autre Casualties Unknown s'est ouvert pendant la session sandbox (" + autreJeuVu +
                                             ") : il a pu écrire ta sauvegarde");
        }

        // ---- Verrou (un seul jeu à la fois traite ou prend une copie) ----

        private static FileStream verrou;
        private static int verrous; // appels imbriqués du même processus

        private static bool Verrouiller(string quand)
        {
            if (verrous > 0) { verrous++; return true; }
            // 1.1.0c, 2e version : verrou en mémoire aussi, contre le minuteur (attente : un tic, quelques ms au plus).
            System.Threading.Monitor.Enter(garde);
            try
            {
                Directory.CreateDirectory(Base);
                verrou = new FileStream(Path.Combine(Base, NomVerrou), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                verrous = 1;
                return true;
            }
            catch (Exception e)
            {
                System.Threading.Monitor.Exit(garde);
                Plugin.Warn("sauvegarde (" + quand + ") : verrou de la copie pris par l'autre jeu, ou illisible (" + e.Message + ") : rien n'est fait.");
                return false;
            }
        }

        private static void Deverrouiller()
        {
            if (--verrous > 0) return;
            try { verrou?.Dispose(); } catch { }
            verrou = null;
            try { File.Delete(Path.Combine(Base, NomVerrou)); } catch { } // repris entre-temps par l'autre jeu : il le garde
            System.Threading.Monitor.Exit(garde);
        }

        // Chemins relatifs des fichiers du dossier de sauvegarde, sans les exclus ni nos fichiers temporaires.
        private static IEnumerable<string> Fichiers(string racine)
        {
            if (!Directory.Exists(racine)) yield break;
            foreach (string f in Directory.GetFiles(racine, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(racine.Length).TrimStart('\\', '/');
                if (NomInterdit(rel)) continue; // réglages, journaux, .cusandbox_tmp / .cusandbox_avant d'une remise
                yield return rel;
            }
        }

        internal static string Empreinte(string chemin)
        {
            using (var sha = SHA256.Create())
            using (var s = File.OpenRead(chemin))
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }
    }

    // 1.1.0b : battement de la session (SauvegardeCopie), toutes les 10 s tant que la marque est à ce processus :
    // signe de vie, et surveillance d'un autre jeu (complet ou démo) ouvert pendant la session.
    // 1.1.0c, 2e version : le battement lui-même tourne sur le minuteur d'arrière-plan ; ici, sur le fil Unity, le journal
    // et le refus (Suivre), le secours si le minuteur n'a pas pu démarrer, et la mesure des saccades (point 4 de heuryus).
    internal class BattementSession : MonoBehaviour
    {
        private float prochain;
        private bool enSession;
        private int ticsVus, imagesTic, imagesAutres;
        private double msTicMax, msAutresTotal, msAutresMax;

        private void Update()
        {
            bool session = SauvegardeCopie.CopieDeCeProcessus;
            if (session) Mesurer();
            else if (enSession) Bilan();
            enSession = session;
            if (!session) return;
            SauvegardeCopie.Suivre();
            if (!SauvegardeCopie.MinuteurEnPanne)
            {
                if (!SauvegardeCopie.MinuteurEnMarche) SauvegardeCopie.DemarrerMinuteur(); // relancé s'il s'est arrêté
                return;
            }
            if (Time.unscaledTime < prochain) return; // secours : battement dans la boucle du jeu, comme en 1.1.0b
            prochain = Time.unscaledTime + SauvegardeCopie.PeriodeBattement;
            SauvegardeCopie.Pulsation();
        }

        // Durée de chaque image de la session : celles où un tic a eu lieu, et les autres. Les images de plus de 0,5 s
        // (chargement, jeu en pause hors focus) ne comptent pas : elles ne disent rien du minuteur.
        private void Mesurer()
        {
            if (!enSession) { ticsVus = SauvegardeCopie.Tics; imagesTic = imagesAutres = 0; msTicMax = msAutresTotal = msAutresMax = 0; }
            double ms = Time.unscaledDeltaTime * 1000.0;
            int tics = SauvegardeCopie.Tics;
            bool tic = tics != ticsVus;
            ticsVus = tics;
            if (ms > 500) return;
            if (tic) { imagesTic++; if (ms > msTicMax) msTicMax = ms; }
            else { imagesAutres++; msAutresTotal += ms; if (ms > msAutresMax) msAutresMax = ms; }
        }

        private void Bilan()
        {
            int n = SauvegardeCopie.Tics;
            Plugin.Note("sauvegarde : minuteur d'arrière-plan, " + n + " tic(s), durée moyenne " +
                        (n > 0 ? (SauvegardeCopie.TicsMsTotal / n).ToString("0.0") : "-") + " ms, max " + SauvegardeCopie.TicsMsMax.ToString("0.0") +
                        " ms (hors boucle du jeu) ; images avec un tic : " + imagesTic + ", max " + msTicMax.ToString("0.0") +
                        " ms ; autres images : " + imagesAutres + ", moyenne " +
                        (imagesAutres > 0 ? (msAutresTotal / imagesAutres).ToString("0.0") : "-") + " ms, max " + msAutresMax.ToString("0.0") + " ms.");
        }
    }
}
