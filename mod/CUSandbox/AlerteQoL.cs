using System;
using System.Linq;
using BepInEx.Bootstrap;
using UnityEngine;

namespace CUSandbox
{
    // 0.8.2e (C) : alerte, une fois par session, si QoL Unknown est chargé avec son Autosave allumé.
    // Lecture seule : nom du mod (BepInEx) et clé qol_autosave (PlayerPrefs). Le code de QoL n'est pas lu.
    //
    // 0.8.2f : déplacée ici depuis SauvegardeCopie.cs. En 0.8.2e, elle partait pendant la génération du monde, derrière
    // l'écran de chargement, puis le titre de couche l'écrasait (WorldGeneration.cs:4630). Le jeu n'a qu'un emplacement
    // d'alerte (PlayerCamera.cs:3112-3117). Désormais : affichage 8 s après la fin de la génération (après le titre de
    // couche), vérification 1 s plus tard, et jusqu'à 3 nouvelles tentatives si une autre alerte l'a remplacée.
    // Une ligne Note à chaque affichage et à chaque tentative.
    internal class AlerteQoLWatcher : MonoBehaviour
    {
        private const float DelaiApresGeneration = 8f;
        private const int TentativesMax = 3;

        private bool fini;
        private int tentatives;
        private float verifierA = -1f;
        private string texte;
        private static bool? qolPresent;

        private void Update()
        {
            if (!SandboxSession.Active) { fini = false; tentatives = 0; verifierA = -1f; texte = null; return; }
            if (fini) return;
            PlayerCamera cam = PlayerCamera.main;
            WorldGeneration monde = WorldGeneration.world;
            if (cam == null || monde == null || monde.generatingWorld) return;
            // timeSinceFinishedGeneration vaut 1000 avant la première génération (WorldGeneration.cs:294).
            float t = monde.timeSinceFinishedGeneration;
            if (t < DelaiApresGeneration || t >= 900f) return;
            try
            {
                if (texte == null)
                {
                    if (qolPresent == null)
                        qolPresent = Chainloader.PluginInfos.Values.Any(p => p.Metadata != null && p.Metadata.Name == "QoL Unknown");
                    if (!qolPresent.Value || PlayerPrefs.GetInt("qol_autosave", 0) != 1) { fini = true; return; }
                    texte = Textes.T("qol_autosave");
                    Afficher(cam, "affichée");
                    return;
                }
                if (Time.unscaledTime < verifierA) return;
                if (cam.alertText != null && cam.alertText.text == texte)
                {
                    fini = true;
                    Plugin.Note("alerte QoL : toujours à l'écran 1 s après l'affichage.");
                    return;
                }
                if (tentatives >= TentativesMax)
                {
                    fini = true;
                    Plugin.Note("alerte QoL : remplacée par une autre alerte ; abandon après " + TentativesMax + " nouvelles tentatives.");
                    return;
                }
                if (cam.alertTime > 0f) return; // attendre la fin de l'alerte qui l'a remplacée
                tentatives++;
                Afficher(cam, "nouvelle tentative " + tentatives + "/" + TentativesMax);
            }
            catch (Exception e) { fini = true; Plugin.Diag("alerte QoL : " + e.Message); }
        }

        private void Afficher(PlayerCamera cam, string quoi)
        {
            Plugin.Note("alerte QoL " + quoi + " : Autosave allumé ; la sauvegarde sera remise en place à la fin de la session.");
            cam.DoAlert(texte);
            verifierA = Time.unscaledTime + 1f;
        }
    }
}
