using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // 0.6.1 : la Salle. Le monde est déjà en Tutorial (WorldDebugPatch, sans la clé « tutorial »).
    // Le TutorialHandler naît avec le décor du tutoriel, PENDANT la génération (WorldGeneration.cs:3201-3205) :
    //   1. on cache tout de suite l'écran de choix des cours (aucun vrai cours possible ; tant qu'il est
    //      ouvert, Échap renvoie au menu, TutorialHandler.cs:214) ;
    //   2. on attend la fin de la génération et l'apparition du joueur sur TUTORIALSPAWN, sinon cette
    //      apparition écraserait la téléportation du cours ;
    //   3. on lance le cours « bac à sable » du jeu (SandboxCourse) : salle, pince, terminal.
    // Hors session Salle, rien : le vrai tutoriel (la radio) reste intact.
    [HarmonyPatch(typeof(TutorialHandler), "Start")]
    internal static class SandboxRoom
    {
        private const float MaxWait = 60f;

        private static void Postfix(TutorialHandler __instance)
        {
            if (!SandboxSession.Protecting || !SandboxSession.Room) return;
            try
            {
                if (__instance.courseSelectScreen != null)
                {
                    __instance.courseSelectScreen.SetActive(false);
                    Plugin.Diag("Salle : écran de choix des cours caché.");
                }
                else
                {
                    Plugin.Diag("Salle : écran de choix des cours introuvable (rien à cacher).");
                }
                __instance.StartCoroutine(StartWhenReady(__instance));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] Salle : échec de la préparation : " + e);
            }
        }

        private static IEnumerator StartWhenReady(TutorialHandler handler)
        {
            float start = Time.realtimeSinceStartup;
            while (!Ready())
            {
                if (Time.realtimeSinceStartup - start > MaxWait)
                {
                    Plugin.Log.LogError("[CU Sandbox] Salle : génération pas finie après " + MaxWait +
                                        " s, cours non lancé (quitter par la pause).");
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f); // laisse PlaceBody et ses Postfix finir

            try
            {
                handler.StartCourse<SandboxCourse>();
                Plugin.Diag("Salle : cours bac à sable lancé (après " +
                            (Time.realtimeSinceStartup - start).ToString("0.0") + " s ; position de départ " +
                            PlayerCamera.main.body.transform.position + ").");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] Salle : échec du lancement du cours : " + e);
                yield break;
            }

            yield return new WaitForSecondsRealtime(5f);
            Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (body != null)
                Plugin.Diag("Salle : position " + body.transform.position + " (salle attendue vers y = -106).");
        }

        private static bool Ready()
        {
            WorldGeneration world = WorldGeneration.world;
            return world != null && !world.generatingWorld && world.worldExists &&
                   PlayerCamera.main != null && PlayerCamera.main.body != null;
        }
    }
}
