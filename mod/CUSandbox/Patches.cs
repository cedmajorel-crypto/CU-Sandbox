using System;
using System.Linq;
using HarmonyLib;

// Ces patchs sont posés à chaque lancement du jeu, mais chacun ne fait quelque chose que pendant
// une session sandbox (SandboxSession.Protecting). Hors session, le jeu se comporte comme sans le mod.
namespace CUSandbox
{
    // 0. Le menu efface la session : tout retour au menu charge la scène PreGen, donc ce Awake.
    [HarmonyPatch(typeof(PreRunScript), "Awake")]
    internal static class MenuAwakeClosePatch
    {
        private static void Prefix()
        {
            // 0.8.2e : avant que le menu lise la sauvegarde et propose une partie (1.1.0 : liste des emplacements *.sv,
            // PreRunScript.RefreshSaves appelé par Start, donc après cet Awake).
            SauvegardeCopie.RemettreEnPlace(false, "retour au menu");
            SandboxSession.Close("retour au menu");
            Entrainement.Nettoyer("retour au menu"); // 1.2.0 : copie d'entraînement restée (chargement annulé), dossier du mod seulement
            MenuEntry.ResetLaunching();
            SandboxScreen.Reset();
            RappelEndorsement.Reset(); // 1.2.0
        }
    }

    // 0 bis. Un lancement du jeu (vraie partie, continuer, tutoriel) annule une demande de session en attente.
    //        Pas de return false : Together et le jeu font leur travail normalement.
    [HarmonyPatch]
    internal static class RealLaunchCancelPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PreRunScript), "StartRun");
            yield return AccessTools.Method(typeof(PreRunScript), "LoadRun");
            yield return AccessTools.Method(typeof(PreRunScript), "StartTutorial");
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(System.Reflection.MethodBase __originalMethod)
        {
            SandboxSession.CancelPending("bouton " + __originalMethod.Name + " du jeu");
            // 1.1.0b : vraie partie lancée alors qu'une copie est encore en place (après l'annulation ci-dessus, qui
            // remet normalement la sienne) : doute, donc refus (rangée) avant que la vraie partie écrive.
            SauvegardeCopie.Abandonner("bouton " + __originalMethod.Name + " du jeu",
                                       "vraie partie lancée alors qu'une copie de la sauvegarde était encore en place");
        }
    }

    // 1. Monde de la session. Awake ne lance pas la génération (elle part de Start → InstantiateWorld),
    //    donc un Postfix suffit.
    //    0.6 : vraie couche = génération normale (None) ; seule la couche de départ change (debugStartDepth,
    //    recopié par Start dans biomeDepth pour TOUS les mondes, WorldGeneration.cs:399).
    //    Sol plat Debug seulement si SandboxSession.Flat (lobby, chemin validé en 0.5). Le tutoriel reste intact.
    //    Chez un invité réseau, on ne force rien : le mode vient de l'hôte (Together).
    [HarmonyPatch(typeof(WorldGeneration), "Awake")]
    internal static class WorldDebugPatch
    {
        private static void Postfix(WorldGeneration __instance)
        {
            if (!SandboxSession.PromoteOnWorldAwake()) return; // vraie partie : on ne touche à rien

            if (TogetherInfo.Role() == "invité")
            {
                Plugin.Diag("invité réseau : mode du monde laissé à l'hôte (" + __instance.biomeOverride + ").");
                return;
            }
            UnlockRecipes();
            if (SandboxSession.Room)
            {
                // La Salle : monde Tutorial posé ici, sans la clé « tutorial » (que le jeu lit plus haut dans
                // ce même Awake, WorldGeneration.cs:286-290). Pas de couche de départ. Suite : SandboxRoom.cs.
                __instance.biomeOverride = WorldGeneration.OverrideSceneType.Tutorial;
                Plugin.Diag("monde passé en mode Tutorial (Salle) ; clé tutorial non écrite.");
                return;
            }
            if (SandboxSession.Flat)
            {
                if (__instance.biomeOverride == WorldGeneration.OverrideSceneType.None)
                {
                    __instance.biomeOverride = WorldGeneration.OverrideSceneType.Debug;
                    Plugin.Diag("monde passé en mode Debug, sol plat (rôle : " + TogetherInfo.Role() + ").");
                }
            }
            else
            {
                Plugin.Diag("monde laissé en génération normale (" + __instance.biomeOverride + ", rôle : " +
                            TogetherInfo.Role() + ").");
            }
            // Couche choisie : Start recopie debugStartDepth dans biomeDepth (WorldGeneration.cs:399).
            if (SandboxSession.Layer >= 0)
            {
                // 1.1.0d : ceinture, couche de départ jamais au-delà de la dernière couche de l'édition (démo : 5).
                if (SandboxSession.Layer > SandboxContent.MaxLayer - 1)
                {
                    Plugin.Warn("couche de départ " + (SandboxSession.Layer + 1) + " hors édition, ramenée à 1.");
                    __instance.debugStartDepth = 0;
                }
                else __instance.debugStartDepth = SandboxSession.Layer;
                Plugin.Diag("couche de départ : " + (SandboxSession.Layer + 1) + ".");
            }
        }

        // 0.8.4 (décision de heuryus, 06/12) : toutes les recettes « connues » dans le sandbox, sans case à cocher.
        // Recipe.visible = specialKnown ou INT du joueur ≥ INT de la recette − 3 (Recipe.cs:102-111) ; TryMake ne
        // revérifie pas l'INT (:176). Pas de remise à l'état d'origine : la liste est recréée à chaque monde
        // (WorldGeneration.Awake → Recipes.SetUpRecipes, WorldGeneration.cs:293 et Recipes.cs:51, nouveaux objets
        // Recipe avec specialKnown = false), chaque partie charge une nouvelle scène (PreRunScript.cs:453,
        // WorldGeneration.cs:1463), et WorldGeneration n'est pas gardé entre les scènes. Le niveau INT de chaque
        // recette n'est pas changé (qualité de fabrication du jeu). Rien n'est écrit (sauvegarde seulement par
        // SaveSystem.SaveGame : save.sv en 1.0.2, nouveau <GUID>.sv en 1.1.0 ; ses appelants sont bloqués en sandbox).
        private static void UnlockRecipes()
        {
            try
            {
                if (Recipes.recipes == null) { Plugin.Warn("recettes : liste introuvable ; rien n'est débloqué."); return; }
                int n = 0;
                foreach (Recipe r in Recipes.recipes)
                {
                    if (r == null || r.specialKnown) continue;
                    r.specialKnown = true;
                    n++;
                }
                Plugin.Note("recettes : " + n + " débloquées sur " + Recipes.recipes.Count + " (sandbox).");
            }
            catch (Exception e)
            {
                Plugin.Warn("recettes : erreur (" + e.Message + ") ; rien n'est garanti.");
            }
        }
    }

    // 2. Succès Steam : seul endroit du jeu qui appelle SteamUserStats.SetAchievement.
    [HarmonyPatch(typeof(SteamManager), "UnlockAchievement")]
    internal static class AchievementBlockPatch
    {
        private static bool Prefix(string type)
        {
            if (!SandboxSession.Protecting) return true;
            Plugin.Note("succès bloqué : " + type);
            return false;
        }
    }

    // 3. Bouton « Sauvegarder et quitter ».
    //    On bloque l'appelant et non SaveSystem.SaveGame : sinon le Postfix de CUCoreLib
    //    réécrirait quand même le save.sv existant (CUCoreLib 1.2 vise toujours save.sv, même avec le jeu 1.1.0).
    //    0.6.3 : en solo, le bouton devient « Quitter » (QuitLabel.cs) et ramène au menu, comme le tutoriel :
    //    ni sauvegarde (save.sv en 1.0.2, <GUID>.sv en 1.1.0), ni deepestlayer, ni XP de couche (WorldGeneration.cs:1448-1457 sauté). La session se ferme
    //    au chargement du menu (MenuAwakeClosePatch). En lobby : bloqué sans effet jusqu'à la 0.8.
    [HarmonyPatch(typeof(WorldGeneration), "SaveAndExit")]
    internal static class SaveAndExitBlockPatch
    {
        private static bool Prefix(WorldGeneration __instance)
        {
            if (!SandboxSession.Protecting) return true;
            if (!QuitHelper.Solo())
            {
                Plugin.Note("sauvegarde bloquée (SaveAndExit), lobby : sans effet jusqu'à la 0.8.");
                return false;
            }
            Plugin.Note("fin de couche : « Quitter » (couche " + (__instance.biomeDepth + 1) + ") → menu principal, sans sauvegarde.");
            if (__instance.body != null) __instance.body.forceWalk = false;
            PlayerCamera.main.ToMainMenu();
            return false;
        }
    }

    // 3 bis (0.6.3). Menu pause : en solo, « Abandonner » (4 clics puis autodestruction, PauseHandler.cs:92-131)
    //    devient le « Quitter » du tutoriel (PauseHandler.cs:87-90) : retour immédiat au menu, sans mort.
    [HarmonyPatch(typeof(PauseHandler), "TryQuit")]
    internal static class PauseQuitPatch
    {
        private static bool Prefix()
        {
            if (!SandboxSession.Protecting || !QuitHelper.Solo()) return true;
            if (WorldGeneration.world != null && WorldGeneration.world.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial)
                return true; // la Salle : le jeu fait déjà exactement ça
            Plugin.Note("menu pause : « Quitter » → menu principal, sans mort ni sauvegarde.");
            PlayerCamera.main.ToMainMenu();
            return false;
        }
    }

    // Même icône et même bulle que le tutoriel (PauseHandler.cs:141-147), posées au démarrage du menu pause
    // et reposées après ResetQuitPressed (qui remet la bulle « Abandonner », :77-83).
    [HarmonyPatch]
    internal static class PauseQuitLookPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PauseHandler), "Start");
            yield return AccessTools.Method(typeof(PauseHandler), "ResetQuitPressed");
        }

        private static void Postfix(PauseHandler __instance)
        {
            try
            {
                if (!SandboxSession.Protecting || !QuitHelper.Solo() || __instance.quitButton == null) return;
                if (WorldGeneration.world == null || WorldGeneration.world.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial) return;
                __instance.quitButton.sprite = __instance.exitSprite;
                UITooltip tip = __instance.quitButton.GetComponent<UITooltip>();
                if (tip != null)
                {
                    tip.tipName = Locale.GetOther("pauseexit");
                    tip.tipDesc = "";
                    tip.skipLocale = true;
                }
            }
            catch (Exception e)
            {
                Plugin.Note("menu pause : bouton Quitter non restylé (" + e.Message + ").");
            }
        }
    }

    // 4. Commandes qui sauvegardent ou effacent la progression, quelle que soit leur origine
    //    (saisie, bind, repeat, console de Together).
    [HarmonyPatch(typeof(ConsoleScript), "TryExecuteCommand")]
    internal static class CommandBlockPatch
    {
        private static bool Prefix(ConsoleScript __instance, string[] args, bool addToLog)
        {
            if (!SandboxSession.Protecting || args == null || args.Length == 0) return true;
            string cmd = args[0];

            string reason = null;
            if (Is(cmd, "saveandquit"))
                reason = "sauvegarde bloquée (saveandquit).";
            else if (Is(cmd, "nukeplayerprefs"))
                reason = "progression bloquée : nukeplayerprefs " + (args.Length > 1 ? args[1] : "(toutes les clés)");
            else if (Is(cmd, "map") && args.Any(a => Is(a, "loadsave")))
                reason = "progression bloquée : didbasiccourse (map … loadsave de Together, qui charge aussi save.sv)";
            else if (Is(cmd, "skiplayer"))
                reason = SkipLayerRefusal(args);

            if (reason == null) return true;
            Plugin.Note(reason);
            __instance.LogToConsole("<color=orange>[CU Sandbox] " + Textes.T("console_blocked", cmd) + "</color>");
            // Comme le jeu à la fin de TryExecuteCommand (ConsoleScript.cs:222) : historique + ligne vidée.
            if (addToLog) __instance.AddCommandToLogAndClearInput();
            return false;
        }

        // skiplayer [n] : n = index de couche visé (0 = couche 1), par défaut biomeDepth + 1. La commande écrit
        // biomeDepth = n - 1 AVANT RegenerateWorld (ConsoleScript.cs:622-633) : on refuse ici, avant exécution.
        // Les fins sont à partir de l'index 9 (couche 10) : on limite aux couches 1 à 9 (index 0 à 8).
        private static string SkipLayerRefusal(string[] args)
        {
            WorldGeneration world = WorldGeneration.world;
            if (world == null) return null; // le jeu dira lui-même qu'aucun monde n'est chargé
            if (world.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial)
                return "skiplayer refusé : pas de couches dans la Salle.";
            int target = world.biomeDepth + 1;
            if (args.Length > 1 && !int.TryParse(args[1], out target)) return null; // le jeu affichera son erreur
            // 1.1.0d : démo limitée aux couches 1 à 5 (index 0 à 4), SandboxContent.MaxLayer.
            if (target >= 0 && target <= SandboxContent.MaxLayer - 1) return null;
            return "skiplayer refusé : couche " + (target + 1) + " demandée, la sandbox est limitée aux couches 1 à " +
                   SandboxContent.MaxLayer + ".";
        }

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    // 6. Apparition trop haute quand Together héberge (même seul) : sa recherche de sol (5.5.1, TopRowSpawn)
    //    ne regarde que la rangée du haut, vide en Debug → y = 509,5. Priority.First : avant le Postfix de
    //    Together, qui recopie ensuite la position corrigée (SpawnLocation, autres joueurs).
    [HarmonyPatch(typeof(Body), "PlaceBody")]
    internal static class SpawnHeightFixPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Postfix(Body __instance)
        {
            if (!SandboxSession.Protecting) return;
            WorldGeneration world = WorldGeneration.world;
            PlayerCamera cam = PlayerCamera.main;
            if (world == null || cam == null || cam.body != __instance) return;
            if (world.biomeOverride != WorldGeneration.OverrideSceneType.Debug) return;
            if (TogetherInfo.Role() == "invité") return;

            float y = __instance.transform.position.y;
            if (y <= world.halfHeight * 0.75f) return; // pas « tout en haut » : rien à faire

            // Même recherche que le jeu (Body.cs:2200-2212), à la x actuelle : premier sol sous de l'air.
            float x = __instance.transform.position.x;
            int ground = UnityEngine.LayerMask.GetMask("Ground");
            bool air = false;
            for (int i = 0; i < world.height; i++)
            {
                var p = new UnityEngine.Vector2(x, world.halfHeight - i);
                if (!UnityEngine.Physics2D.OverlapBox(p, __instance.origColSize, 0f, ground))
                {
                    air = true;
                }
                else if (air)
                {
                    __instance.transform.position = p;
                    cam.transform.position = p;
                    Plugin.Diag("apparition corrigée : y=" + y.ToString("0.0") + " → " + p.y.ToString("0.0"));
                    return;
                }
            }
            Plugin.Diag("apparition trop haute (y=" + y.ToString("0.0") + ") mais aucun sol trouvé : position laissée.");
        }
    }

    // 5. Diagnostic : position du perso local juste après PlaceBody (après les autres Postfix, dont Together).
    [HarmonyPatch(typeof(Body), "PlaceBody")]
    internal static class PlaceBodyDiagPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Body __instance)
        {
            if (!SandboxSession.Protecting) return;
            var cam = PlayerCamera.main;
            if (cam == null || cam.body != __instance) return;
            Plugin.Diag("diag après PlaceBody : position " + __instance.transform.position +
                        ", biomeOverride " + WorldGeneration.world.biomeOverride +
                        ", rôle " + TogetherInfo.Role());
        }
    }
}
