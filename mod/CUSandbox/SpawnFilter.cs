using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // 0.6.2 : cases d'apparition naturelle (Créatures, Pièges, Objets au sol). Plan : rapports\2026-11-29_plan_0.6.2.md.
    // Filtre PAR NOM (table SandboxContent.CategoryOf) : les densités du jeu ne sont pas touchées
    // (baselootdensity compte aussi les structures et les capsules, basetrapdensity mélange créatures et pièges).
    // N'agit qu'en session (SandboxSession.Protecting) ; tout coché = rien n'est filtré. En cas d'erreur : le jeu fait.
    // Le futur menu d'apparition (Utils.Create) ne passe par aucun de ces patchs.
    internal static class SpawnFilter
    {
        // Objets posés directement par WorldPlaceEntities, hors DistributeEntities (plan §1) : retirés après coup.
        // Les stalactites restent (décision D3 : elles s'abonnent à ChunkUpdated).
        private static readonly HashSet<string> AfterNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "turret(Clone)", "thornbackelder(Clone)", "bandage(Clone)", "fleshchunk(Clone)", "droppings(Clone)",
        };

        private static readonly Dictionary<string, int> skipped = new Dictionary<string, int>();
        private static int skippedCreatures, skippedTraps, skippedLoot;

        // Décision pour un prefab (lue aussi par PrefabDiag, indépendamment de l'ordre des Prefix).
        internal static bool ShouldSkip(GameObject prefab, out SandboxContent.SpawnCategory category)
        {
            category = SandboxContent.SpawnCategory.None;
            if (!SandboxSession.Protecting || prefab == null) return false;
            category = SandboxContent.CategoryOf(prefab.name);
            return SandboxContent.Removed(SandboxSession.Spawns, category);
        }

        internal static void CountSkip(string name, SandboxContent.SpawnCategory category)
        {
            skipped[name] = skipped.TryGetValue(name, out int n) ? n + 1 : 1;
            if (category == SandboxContent.SpawnCategory.Creature) skippedCreatures++;
            else if (category == SandboxContent.SpawnCategory.Trap) skippedTraps++;
            else if (category == SandboxContent.SpawnCategory.Loot) skippedLoot++;
        }

        private static void ResetCounts()
        {
            skipped.Clear();
            skippedCreatures = skippedTraps = skippedLoot = 0;
        }

        // Objets racines nommés comme les poses directes (instance ID).
        private static HashSet<int> SnapshotAfterObjects()
        {
            var ids = new HashSet<int>();
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>())
                if (t != null && t.parent == null && AfterNames.Contains(t.name)) ids.Add(t.gameObject.GetInstanceID());
            return ids;
        }

        // Enveloppe de WorldPlaceEntities : relaie chaque yield tel quel, puis retire les nouvelles poses directes décochées.
        internal static IEnumerator Wrap(IEnumerator inner)
        {
            HashSet<int> before = null;
            try
            {
                ResetCounts();
                before = SnapshotAfterObjects();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] cases : relevé avant génération illisible, aucun retrait après coup : " + e.Message);
            }

            while (true)
            {
                bool more;
                try
                {
                    more = inner.MoveNext();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("[CU Sandbox] cases : erreur dans WorldPlaceEntities (jeu) : " + e);
                    throw;
                }
                if (!more) break;
                yield return inner.Current;
            }

            try
            {
                SandboxContent.Spawns s = SandboxSession.Spawns;
                var removed = new Dictionary<string, int>();
                int kept = 0;
                if (before != null)
                {
                    foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>())
                    {
                        if (t == null || t.parent != null || !AfterNames.Contains(t.name)) continue;
                        GameObject go = t.gameObject;
                        if (before.Contains(go.GetInstanceID())) { kept++; continue; } // posé avant : structure, capsule
                        SandboxContent.SpawnCategory c = SandboxContent.CategoryOf(t.name);
                        if (!SandboxContent.Removed(s, c)) continue;
                        removed[t.name] = removed.TryGetValue(t.name, out int n) ? n + 1 : 1;
                        UnityEngine.Object.Destroy(go);
                    }
                }
                int total = skippedCreatures + skippedTraps + skippedLoot;
                int totalRemoved = removed.Values.Sum();
                Plugin.Diag("cases : couche " + (WorldGeneration.world != null ? (WorldGeneration.world.biomeDepth + 1).ToString() : "?") +
                            " — " + total + " prefabs sautés (créatures " + skippedCreatures + ", pièges " + skippedTraps +
                            ", objets " + skippedLoot + ")" +
                            (skipped.Count > 0 ? " [" + string.Join(", ", skipped.Select(kv => kv.Key + " ×" + kv.Value).ToArray()) + "]" : "") +
                            ", " + totalRemoved + " retirés après coup" +
                            (removed.Count > 0 ? " [" + string.Join(", ", removed.Select(kv => kv.Key + " ×" + kv.Value).ToArray()) + "]" : "") +
                            ", " + kept + " gardés (posés avant : structures, capsules) ; " + s.Describe() + ".");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] cases : retrait après coup : erreur : " + e);
            }
        }
    }

    // (a) Le point de passage de presque tout ce qui apparaît naturellement (WorldGeneration.cs:1735).
    [HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeEntities))]
    internal static class SpawnFilterDistributePatch
    {
        private static bool Prefix(GameObject basObj)
        {
            try
            {
                if (!SpawnFilter.ShouldSkip(basObj, out SandboxContent.SpawnCategory c)) return true;
                SpawnFilter.CountSkip(basObj.name, c);
                return false;
            }
            catch
            {
                return true;
            }
        }
    }

    // (b) Poses directes de WorldPlaceEntities (tourelles des parois, thornback adulte, bandages, débris).
    [HarmonyPatch(typeof(WorldGeneration), "WorldPlaceEntities")]
    internal static class SpawnFilterPlaceEntitiesPatch
    {
        private static void Postfix(ref IEnumerator __result)
        {
            try
            {
                if (!SandboxSession.Protecting || __result == null) return;
                __result = SpawnFilter.Wrap(__result);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] cases : enveloppe de WorldPlaceEntities impossible : " + e.Message);
            }
        }
    }

    // (c) Mini-barils, posés dans FinishWorldGeneration (WorldGeneration.cs:4599) : Objets au sol.
    [HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeMiniBarrels))]
    internal static class SpawnFilterMiniBarrelsPatch
    {
        private static bool Prefix()
        {
            try
            {
                if (!SandboxSession.Protecting || SandboxSession.Spawns.Loot) return true;
                Plugin.Diag("cases : mini-barils non posés (Objets au sol décochés).");
                return false;
            }
            catch
            {
                return true;
            }
        }
    }

    // (d) Cristal mimique (CrystalMimic.cs:30, :43) : ne fait plus apparaître de crystalenemy si Créatures décochées.
    [HarmonyPatch]
    internal static class SpawnFilterCrystalMimicPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CrystalMimic), nameof(CrystalMimic.Touched));
            yield return AccessTools.Method(typeof(CrystalMimic), nameof(CrystalMimic.Hit));
        }

        private static readonly HashSet<object> logged = new HashSet<object>();

        private static bool Prefix(object __instance)
        {
            try
            {
                if (!SandboxSession.Protecting || SandboxSession.Spawns.Creatures) return true;
                if (__instance != null && logged.Add(__instance)) // une ligne par cristal (Touched revient à chaque contact)
                    Plugin.Diag("cases : cristal mimique neutralisé (Créatures décochées).");
                return false;
            }
            catch
            {
                return true;
            }
        }
    }
}
