using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // Diagnostic (0.6.0) pour préparer les cases à cocher de la 0.6.2 : classe chaque prefab que la génération
    // naturelle répand (WorldGeneration.DistributeEntities, :1735 ; aussi les modificateurs de couche).
    // Lecture seule : ne bloque jamais, n'agit qu'en session, une ligne par prefab et par lancement du jeu.
    [HarmonyPatch(typeof(WorldGeneration), "DistributeEntities")]
    internal static class PrefabDiagPatch
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        private static readonly string[] CreatureTypes =
        {
            "SpiderHandler", "SpiderHandlerTBE", "BloodSuckerScript", "LaserDroneScript", "DroneScript", "CaveTicks",
            "CaveTickSpawner", "ScrapEaterScript", "XalorisScript", "ElderThornbackBehaviour", "CrystalEnemy",
        };

        private static readonly string[] TrapTypes =
        {
            "BearTrap", "BarbedFence", "MineScript", "GunmineScript", "TurretScript", "CeilingTurret", "SawbladeScript",
            "SpikeStabberScript", "PistonScript", "FanTrap", "SoundCannon", "CoilScript", "JumpPadScript", "GrabberPlant",
        };

        private static void Prefix(GameObject basObj, bool isTrap)
        {
            try
            {
                if (!SandboxSession.Protecting || basObj == null) return;
                // 0.6.2 : décision des cases, lue dans SpawnFilter (indépendante de l'ordre des Prefix).
                // Elle fait partie de la clé : un prefab sauté puis gardé (autre lancement) est écrit les deux fois.
                bool skip = SpawnFilter.ShouldSkip(basObj, out SandboxContent.SpawnCategory table);
                string decision = skip
                    ? "sauté (" + SandboxContent.CategoryName(table) + ")"
                    : "gardé" + (table != SandboxContent.SpawnCategory.None ? " (" + SandboxContent.CategoryName(table) + ")" : "");
                string key = basObj.name + "|" + isTrap + "|" + skip;
                if (!Seen.Add(key)) return;

                string[] types = basObj.GetComponentsInChildren<MonoBehaviour>(true)
                                       .Where(c => c != null)
                                       .Select(c => c.GetType().Name)
                                       .Distinct()
                                       .ToArray();
                string category = types.Any(t => CreatureTypes.Contains(t)) ? "créature"
                                : types.Any(t => TrapTypes.Contains(t)) ? "piège"
                                : "autre";
                Plugin.Diag("prefab " + basObj.name + " : " + decision + " ; d'après les composants : " + category + " (couche " +
                            (WorldGeneration.world != null ? (WorldGeneration.world.biomeDepth + 1).ToString() : "?") +
                            ", isTrap " + (isTrap ? "oui" : "non") + " ; composants : " +
                            (types.Length > 0 ? string.Join(", ", types) : "aucun") + ").");
            }
            catch (Exception e)
            {
                Plugin.Diag("prefab : diagnostic illisible (" + e.Message + ").");
            }
        }
    }
}
