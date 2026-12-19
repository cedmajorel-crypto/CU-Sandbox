using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // Bloque l'écriture des clés de progression aux endroits du jeu (et de Together) qui les écrivent.
    // Dans ces méthodes seulement, chaque appel PlayerPrefs.SetInt est redirigé vers SetInt ci-dessous,
    // qui ne bloque que pendant une session sandbox (SandboxSession.Protecting).
    // PlayerPrefs n'est pas patché : les réglages et les autres mods écrivent normalement.
    internal static class ProgressGuard
    {
        private static readonly HashSet<string> Keys = new HashSet<string>
        {
            "deathcount", "deepestlayer", "lastchar", "didbasiccourse",
            "didbiopod", "didescape", "didmerc", "pdaIndex", "pdaSeed"
        };

        private static readonly MethodInfo RealSetInt =
            AccessTools.Method(typeof(PlayerPrefs), nameof(PlayerPrefs.SetInt), new[] { typeof(string), typeof(int) });

        private static readonly MethodInfo GuardSetInt =
            AccessTools.Method(typeof(ProgressGuard), nameof(SetInt));

        private static int redirected;

        // (type, méthode, coroutine ?, jeu complet seulement ?) — sources : fichier:ligne du code décompilé 1.0.2
        // (1.1.1 : écritures PlayerPrefs identiques dans le jeu 1.1.0, vérifié le 18/12/2026) /
        // Together 5.5.0. 1.1.0c : « jeu complet seulement » = absente ou sans écriture dans la démo
        // (rapports/2026-12-10_etude_demo.md §1, filets 11 et 15-25) : non cherchée dans la démo.
        private static readonly (string type, string method, bool coroutine, bool complet)[] Targets =
        {
            ("PlayerCamera", "Awake", false, true),                     // lastchar        PlayerCamera.cs:1127 (démo : 0 écriture)
            ("PlayerCamera", "EndSequence", true, false),               // deathcount      PlayerCamera.cs:2651
            ("WorldGeneration", "ContinueRun", false, false),           // deepestlayer    WorldGeneration.cs:1443
            ("WorldGeneration", "RegenerateWorld", true, false),        // deepestlayer    WorldGeneration.cs:1489
            ("WorldGeneration", "MercEnding", true, true),              // didmerc         :1326
            ("WorldGeneration", "BiopodEnding", true, true),            // didbiopod       :1341
            ("WorldGeneration", "BiopodEndingAlt", true, true),         // didbiopod       :1358
            ("WorldGeneration", "BiopodEndingAlt2", true, true),        // didbiopod       :1374
            ("WorldGeneration", "EscapeEnding", true, true),            // didescape       :1402
            ("WorldGeneration", "SetGameWon", false, true),             // wonchar<n>      :1415
            ("EPdaScript", "GetText", false, true),                     // pdaSeed/pdaIndex EPdaScript.cs:53-71
            ("TutorialHandler", "CompleteTut", false, true),            // tutcomplete<n>  TutorialHandler.cs:138
            ("BasicCourse", "Sequence", true, false),                   // didbasiccourse  BasicCourse.cs:469
            ("PreRunScript", "MarkTutorialCompleted", false, false),    // didbasiccourse  PreRunScript.cs:475
            ("SteamManager", "Awake", false, true),                     // did*            SteamManager.cs:39-47
            ("Together.ConcurrentEndings", "GrantWoncharForLocalCharacter", false, false),          // wonchar<n>
            ("Together.ConcurrentEndings", "MpMercEnding", true, false),                            // didmerc
            ("Together.PlayerCamera_Awake_CharacterSelect_MultiplayerPatch", "Prefix", false, false) // lastchar (réseau)
        };

        internal static void Apply(Harmony harmony)
        {
            var transpiler = new HarmonyMethod(typeof(ProgressGuard), nameof(Transpiler));
            int ok = 0, togetherMissing = 0, cherchees = 0, togetherSansObjet = 0; // 0.8.0 : une ligne de résumé ; détail en Diag
            foreach (var (typeName, methodName, coroutine, complet) in Targets)
            {
                if (complet && Edition.Demo) continue; // 1.1.0c
                cherchees++;
                string label = typeName + "." + methodName;
                try
                {
                    Type type = AccessTools.TypeByName(typeName);
                    MethodInfo method = type == null ? null : AccessTools.Method(type, methodName);
                    if (method != null && coroutine) method = AccessTools.EnumeratorMoveNext(method);
                    if (method == null)
                    {
                        // Sans Together, ses 3 méthodes manquent normalement : pas d'avertissement.
                        // Together installé mais méthode absente = une mise à jour a cassé une protection en lobby.
                        // 0.8.7 : c'est alors un filet manquant (tout ou rien), comme une méthode du jeu absente.
                        if (typeName.StartsWith("Together.") && !TogetherInstalled()) { togetherMissing++; Plugin.Diag("garde progression : " + label + " introuvable (Together absent), ignoré."); }
                        // 1.1.0d2 (décision de Ced, 11/12) : démo. Together 5.4.1 est la dernière version pour la démo
                        // (notes de la v5.5.0) et n'a pas ces 3 méthodes. Elles protègent wonchar, didmerc et lastchar,
                        // que le jeu de la démo n'écrit jamais (10 écritures PlayerPrefs relevées, aucune de ces clés).
                        // Filet sans objet dans la démo, comme AchievementBlockPatch ; posé normalement s'il existe.
                        // Together ACTIF dans la démo : sandbox refusé (MenuEntry.CanLaunch), son code n'étant pas lu.
                        else if (typeName.StartsWith("Together.") && Edition.Demo)
                        {
                            togetherSansObjet++;
                            Plugin.Note("garde progression : " + label + " absente de Together " + TogetherVersion() +
                                        " (démo) : sans objet, la démo n'écrit ni wonchar, ni didmerc, ni lastchar.");
                        }
                        // 1.1.0d : méthode de Together absente, Together installé = Together trop ancien (jeu complet).
                        // Tout ou rien gardé ; on ne lit pas le code de Together, seulement la présence de la méthode.
                        else if (typeName.StartsWith("Together.")) Filets.Manque("garde progression " + label,
                            "méthode introuvable, Together " + TogetherVersion() + " trop ancien ?", together: true);
                        else Filets.Manque("garde progression " + label, "méthode introuvable");
                        continue;
                    }
                    redirected = 0;
                    harmony.Patch(method, transpiler: transpiler);
                    Plugin.Diag("garde progression : " + label + " → " + redirected + " écriture(s) surveillée(s).");
                    if (redirected == 0) Filets.Manque("garde progression " + label, "0 écriture surveillée, le jeu a changé ?");
                    else { ok++; Filets.Ok(); }
                }
                catch (Exception e)
                {
                    Filets.Manque("garde progression " + label, "échec du patch : " + e.Message);
                }
            }
            Plugin.Note("garde progression : " + ok + "/" + cherchees + " méthodes OK" + (Edition.Demo ? " (démo)" : "") +
                        (togetherSansObjet > 0 ? " ; " + togetherSansObjet + " de Together sans objet dans la démo" : "") +
                        (togetherMissing > 0 ? " (" + togetherMissing + " de Together absentes, normal sans Together)." : "."));
        }

        // 0.8.0 : Together est installé si BepInEx l'a chargé (même désactivé par Self-Destruct, il est chargé).
        private static bool TogetherInstalled() =>
            BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("CasualtiesMP") || AccessTools.TypeByName("Together.Plugin") != null;

        // 1.1.0d : version annoncée par Together à BepInEx, pour le journal seulement (ne décide de rien).
        private static string TogetherVersion()
        {
            try
            {
                return BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("CasualtiesMP", out var info)
                    ? info.Metadata.Version.ToString() : "(version inconnue)";
            }
            catch { return "(version illisible)"; }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var ins in instructions)
            {
                if (ins.Calls(RealSetInt))
                {
                    ins.operand = GuardSetInt;
                    redirected++;
                }
                yield return ins;
            }
        }

        public static void SetInt(string key, int value)
        {
            // Hors session sandbox : écriture normale, comme si le patch n'existait pas.
            if (SandboxSession.Protecting && IsProgression(key))
            {
                Plugin.Note("progression bloquée : " + key);
                return;
            }
            PlayerPrefs.SetInt(key, value);
        }

        private static bool IsProgression(string key) =>
            key != null && (Keys.Contains(key) || key.StartsWith("wonchar") || key.StartsWith("tutcomplete"));
    }
}
