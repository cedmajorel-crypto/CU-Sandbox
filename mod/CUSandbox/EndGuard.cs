using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CUSandbox
{
    // Aucune fin du jeu en sandbox. Les couches 1 à 9 (index 0 à 8) n'en contiennent aucune : toutes sont à partir
    // de la couche 10 (Cœur bleu), puis surface (index 10) et labo de fin (index 11). Voir
    // rapports/2026-11-28_etude_vraies_couches.md §2.

    // 1. Barrière : « Continuer » en bas de la couche 9 ne mène pas à la couche 10 (WorldGeneration.cs:1438-1446).
    //    De la couche 1 à 8, la descente est libre (rien n'est sauvegardé, deepestlayer est bloqué).
    [HarmonyPatch(typeof(WorldGeneration), "ContinueRun")]
    internal static class LayerNineBarrierPatch
    {
        private static bool Prefix(WorldGeneration __instance)
        {
            // 1.1.0d : barrière à la dernière couche de l'édition (jeu complet 9, démo 5 : SandboxContent.MaxLayer).
            if (!SandboxSession.Protecting || __instance.biomeDepth < SandboxContent.MaxLayer - 1) return true;
            Plugin.Note("barrière : « Continuer » refusé en couche " + (__instance.biomeDepth + 1) + " (fond de la sandbox).");
            try
            {
                PlayerCamera.main?.DoAlert(Textes.T("alert_layer9", SandboxContent.MaxLayer),
                                           important: true);
            }
            catch
            {
                // le message n'est qu'un confort
            }
            return false;
        }
    }

    // 2. Filet : si un chemin oublié appelait une fin, ou une régénération vers l'index 9 ou plus, on renvoie une
    //    coroutine vide. Ne devrait jamais servir (journal : « fin bloquée »). Les écritures de ces méthodes sont
    //    déjà bloquées par ProgressGuard (transpiler sur MoveNext) : les deux se cumulent sans gêne.
    [HarmonyPatch]
    internal static class EndingNetPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "MercEnding", "BiopodEnding", "BiopodEndingAlt", "BiopodEndingAlt2",
                                            "EscapeEnding", "SurfaceBreachCutscene", "RegenerateWorld" })
            {
                MethodInfo m = AccessTools.Method(typeof(WorldGeneration), name);
                if (m != null) yield return m;
                else Plugin.Note("filet des fins : WorldGeneration." + name + " introuvable, ignoré.");
            }
        }

        private static bool Prefix(MethodBase __originalMethod, WorldGeneration __instance, object[] __args,
                                   ref IEnumerator __result)
        {
            if (!SandboxSession.Protecting) return true;
            if (__originalMethod.Name == "RegenerateWorld")
            {
                bool twice = __args != null && __args.Length > 0 && __args[0] is bool b && b;
                int target = __instance.biomeDepth + (twice ? 2 : 1);
                if (target < 9) return true; // couches 1 à 9 : descente normale
                Plugin.Note("fin bloquée : RegenerateWorld vers la couche " + (target + 1) + ".");
            }
            else
            {
                Plugin.Note("fin bloquée : " + __originalMethod.Name + ".");
            }
            __result = Empty();
            return false;
        }

        private static IEnumerator Empty()
        {
            yield break;
        }
    }
}
