using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    [BepInPlugin(Guid, "CU Sandbox", "1.1.1.0")]
    // Chargé après Together s'il est présent, pour trouver ses méthodes par leur nom.
    [BepInDependency("CasualtiesMP", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "heuryus.cusandbox";

        internal static ManualLogSource Log;
        internal static ConfigEntry<KeyCode> OpenKey;
        internal static ConfigEntry<bool> VerboseLog;
        internal static ConfigEntry<string> SimulerFiletManquant;
        internal static ConfigEntry<bool> SimulerDemo;

        private void Awake()
        {
            Log = Logger;
            // 0.7.0 : seul réglage du mod (heuryus.cusandbox.cfg). Ce n'est pas une sauvegarde du jeu.
            OpenKey = Config.Bind("Menu", "OpenKey", KeyCode.F3,
                "Ouvre le menu d'apparition (session sandbox solo seulement). / Opens the spawn menu (solo sandbox session only).");
            // 0.8.0 : journal court par défaut ; true = tous les diagnostics (Diag). Lu au démarrage.
            VerboseLog = Config.Bind("Debug", "VerboseLog", false,
                "Écrit aussi les diagnostics (positions, relevés, prefabs...). / Also writes diagnostics (positions, surveys, prefabs...).");
            // 0.8.7 : réglages de test du « tout ou rien » et de la démo (inactifs par défaut).
            SimulerFiletManquant = Config.Bind("Debug", "SimulerFiletManquant", "false",
                "Pour les tests, ne pas activer. Nom d'un filet compté comme manquant (ex. AchievementBlockPatch) : le sandbox refuse alors de se lancer. false = inactif. / For tests only, do not enable.");
            SimulerDemo = Config.Bind("Debug", "SimulerDemo", false,
                "Pour les tests, ne pas activer. true = le jeu complet se comporte comme la démo (patchs de la démo, pas de bouton Sandbox). / For tests only, do not enable.");
            Textes.Charger(); // 0.8.1 : textes FR / EN / chinois (DLL, remplacés par le dossier Locales s'il existe)
            // 0.8.2e : session interrompue (Alt+F4, plantage, Gestionnaire des tâches) → sauvegarde remise en place
            // avant le menu. À la fermeture : essai aussi, mais la marque reste (un autre mod peut écrire après nous).
            // 0.8.7 : aussi dans la démo, qui partage la sauvegarde du jeu complet (copie de fichiers seulement).
            // 0.8.7 : démo détectée avant tout patch : rien n'est posé, message discret au menu.
            // 1.1.0a : l'édition est retenue pour tout le mod (JeuComplet.cs).
            // 1.1.0b : détectée avant la remise en place (l'avis de copie refusée se place au-dessus de celui de la démo).
            Edition.Demo = Filets.Demo(out string pourquoi);
            TogetherInfo.NoterSelfDestructAuLancement(); // 1.1.0d2 : état de Together lu dans le registre au lancement
            // 1.1.0b : copie commune au jeu complet et à la démo ; doute = refus (avis au menu tout de suite, AvisSauvegarde).
            SauvegardeCopie.RemettreEnPlace(false, "lancement du jeu", auLancement: true);
            SauvegardeCopie.SignalerRefusees();
            Application.quitting += () =>
            {
                SauvegardeCopie.ArreterMinuteur(pourDeBon: true); // 1.1.0c, 2e version : minuteur d'arrière-plan arrêté proprement
                SauvegardeCopie.RemettreEnPlace(true, "fermeture du jeu");
            };

            // 1.1.0c : la démo suit le même démarrage (patchs et filets de son édition, Filets.cs).
            // 1.1.0d : sessions possibles dans la démo (bouton texte, couches 1 à 5, F3 limité à l'onglet Joueur) ;
            // plus d'avis « démo pas encore prise en charge » (DemarrerDemo n'est plus appelé).
            if (Edition.Demo)
                Note("démo de Casualties: Unknown détectée (" + pourquoi + ") : édition démo (couches 1 à " + SandboxContent.MaxLayer +
                     ", menu d'apparition limité au contenu de la démo).");
            DemarrerNormal();
        }

        // Séparé d'Awake (et jamais mis en ligne) : dans la démo, ce code n'est même pas compilé à la volée, donc les
        // classes du jeu complet absentes de la démo ne sont jamais chargées.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void DemarrerDemo() => AvisMenu("demo_not_supported", false, 0);

        // Texte au menu principal, au-dessus du numéro de version (DemoNotice, Filets.cs). rang 1 = au-dessus du rang 0.
        private static DemoNotice AvisMenu(string cle, bool important, int rang, string arg = null)
        {
            var go = new GameObject("CUSandbox.Avis." + cle);
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            var avis = go.AddComponent<DemoNotice>();
            avis.Cle = cle;
            avis.Important = important;
            avis.Rang = rang;
            avis.Arg = arg;
            return avis;
        }

        // 1.1.0b : avis orange au menu dès qu'une copie de la sauvegarde est refusée (ou ne peut pas être rangée), tout de
        // suite et pas seulement au lancement suivant. Un avis par clé : un nouveau refus remplace le chemin affiché.
        // 1.1.0c : en haut de l'écran (DemoNotice), rang = place parmi les avis orange.
        private static readonly System.Collections.Generic.Dictionary<string, DemoNotice> avisSauvegarde =
            new System.Collections.Generic.Dictionary<string, DemoNotice>();

        internal static void AvisSauvegarde(string cle, string arg)
        {
            try
            {
                if (avisSauvegarde.TryGetValue(cle, out DemoNotice avis) && avis != null) { avis.Changer(arg); return; }
                avisSauvegarde[cle] = AvisMenu(cle, true, avisSauvegarde.Count, arg);
            }
            catch (System.Exception e) { Warn("avis au menu impossible (" + e.Message + ")."); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void DemarrerNormal()
        {
            // Patchs toujours posés ; chacun ne fait rien hors session sandbox (SandboxSession.Protecting).
            // 0.8.7 : posés un par un, filets notés (Filets.cs) ; le sandbox refuse de se lancer si un seul manque.
            var harmony = new Harmony(Guid);
            Filets.PoserPatchs(harmony);
            ProgressGuard.Apply(harmony);
            Filets.Bilan();

            var diag = new GameObject("CUSandbox.Diagnostic");
            DontDestroyOnLoad(diag);
            diag.hideFlags = HideFlags.HideAndDontSave;
            diag.AddComponent<DiagWatcher>();
            // Relevé de la 0.7.0-releve fait le 29/11 : ReleveWatcher n'est plus ajouté (Releve.cs gardé pour la 0.7).
            diag.AddComponent<QuitLabelWatcher>(); // 0.6.3 : « Quitter » au choix de fin de couche
            diag.AddComponent<SpawnMenuWatcher>(); // 0.7.0 : menu d'apparition
            diag.AddComponent<ItemErrorCounter>(); // 0.7.2 : comptage des erreurs Item.Update (lecture seule)
            diag.AddComponent<AlerteQoLWatcher>(); // 0.8.2e : alerte si QoL Unknown sauvegarde automatiquement
            diag.AddComponent<BattementSession>(); // 1.1.0b : battement de session (copie de sauvegarde commune)
            // Relevé de la démo de la 1.1.0e1 fait le 12/12 (test R) : ReleveDemoWatcher n'est plus ajouté (ReleveDemo.cs gardé).

            Note("sandbox par le bouton du menu (écran de choix) ; vraies parties intactes. " +
                 "(L'ancienne option DebugWorld du .cfg n'est plus lue.)");
            Note("menu d'apparition : touche " + OpenKey.Value + " (session sandbox solo seulement).");
        }

        internal static void Note(string message) => Log.LogInfo("[CU Sandbox] " + message);
        // 0.8.0 : diagnostic, écrit seulement si [Debug] VerboseLog = true.
        internal static void Diag(string message) { if (VerboseLog != null && VerboseLog.Value) Note(message); }
        internal static void Warn(string message) => Log.LogWarning("[CU Sandbox] " + message);
    }
}
