using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace CUSandbox
{
    // 0.8.7 : « tout ou rien ». Les patchs sont posés un par un (PatchAll s'arrêtait à la première erreur et laissait
    // le reste à moitié posé). Chaque filet de la promesse est noté ; s'il en manque un seul, le sandbox refuse de
    // se lancer (MenuEntry.CanLaunch), avec un message à l'écran et la liste au journal. Les patchs de confort
    // (F3, peluche, filtres, vol, diagnostics) peuvent manquer sans bloquer : une ligne au journal seulement.
    internal static class Filets
    {
        // Classes de patch qui sont des filets de la promesse (Patches.cs, EndGuard.cs).
        private static readonly HashSet<string> Requis = new HashSet<string>
        {
            "MenuAwakeClosePatch",     // fermeture de session au menu, remise en place de la sauvegarde
            "RealLaunchCancelPatch",   // une vraie partie annule une demande de session en attente
            "WorldDebugPatch",         // monde de la session
            "AchievementBlockPatch",   // succès Steam
            "SaveAndExitBlockPatch",   // Sauvegarder et quitter
            "PauseQuitPatch",          // Abandonner
            "CommandBlockPatch",       // commandes de la console (sauvegarde, progression, marquage triche)
            "LayerNineBarrierPatch",   // barrière de la couche 9
            "EndingNetPatch",          // fins du jeu
            "PracticeLoadFilterPatch", // 1.2.0 : chargement d'une partie en session (copie d'entraînement seulement)
        };

        // 1.1.0c : classes de patch sans cible dans la démo (rapports/2026-12-10_etude_demo.md §1), jamais posées là.
        //  - sans objet : la démo n'a pas ce que le patch protège (pas de succès Steam : classe SteamManager absente) ;
        //  - confort indisponible : la cible manque (démo BuildingEntity.cs:83, la mort est gérée dans Update).
        //    1.1.0e : sans version démo. Depuis la 0.7.3c, seul le noyau exposé du crystalenemy est suivi (TrackDrop) ;
        //    cet ennemi n'est pas dans le F3 de la démo, le patch n'y aurait donc rien à faire.
        private static readonly HashSet<string> SansObjetDemo = new HashSet<string> { "AchievementBlockPatch" };
        private static readonly HashSet<string> IndisponiblesDemo = new HashSet<string> { "EnemyDropTrackPatch" };

        // Filet requis dans l'édition en cours (Edition.Demo est fixé avant toute pose).
        private static bool EstRequis(string nom) => Requis.Contains(nom) && !(Edition.Demo && SansObjetDemo.Contains(nom));

        private static readonly List<string> manquants = new List<string>();
        private static readonly HashSet<string> requisPoses = new HashSet<string>();
        private static int requisOk;

        internal static bool ToutEnPlace => manquants.Count == 0;
        internal static string Premier => manquants.Count > 0 ? manquants[0] : null;

        // 1.1.0d : filets manquants venant de Together (méthode attendue absente alors que Together est installé).
        private static int manquantsTogether;

        // 1.1.0d : vrai si TOUS les filets manquants sont ceux de Together : seule une mise à jour de Together
        // les rendrait (message dédié). Si un filet du jeu manque aussi, le message général reste.
        internal static bool TogetherTropAncien => manquants.Count > 0 && manquantsTogether == manquants.Count;

        internal static void Manque(string nom, string raison, bool together = false)
        {
            manquants.Add(nom);
            if (together) manquantsTogether++;
            Plugin.Warn("FILET MANQUANT : " + nom + " (" + raison + ").");
        }

        internal static void Ok() => requisOk++;

        // Pose tous les patchs déclarés par attribut, classe par classe.
        internal static void PoserPatchs(Harmony harmony)
        {
            int confortOk = 0, confortKo = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                // 1.1.0c : avant de lire l'attribut (dans la démo, typeof(SteamManager) ne se résout pas).
                if (Edition.Demo && SansObjetDemo.Contains(type.Name)) { Plugin.Diag("démo : " + type.Name + " sans objet, non posé."); continue; }
                if (Edition.Demo && IndisponiblesDemo.Contains(type.Name))
                {
                    Plugin.Note("démo : confort indisponible : " + type.Name + " (cible absente de la démo) ; le reste n'en dépend pas.");
                    continue;
                }
                bool patchClass;
                try { patchClass = type.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0; }
                catch (Exception e)
                {
                    // Attribut illisible (type du jeu absent) : la classe ne peut pas être posée.
                    Echec(type.Name, "attribut illisible : " + (e.InnerException ?? e).Message, ref confortKo);
                    continue;
                }
                if (!patchClass) continue;
                try
                {
                    List<MethodInfo> poses = harmony.CreateClassProcessor(type).Patch();
                    if (poses == null || poses.Count == 0) { Echec(type.Name, "aucune méthode patchée", ref confortKo); continue; }
                    if (EstRequis(type.Name)) { Ok(); requisPoses.Add(type.Name); }
                    else confortOk++;
                    Plugin.Diag("patch posé : " + type.Name + " (" + poses.Count + " méthode(s)).");
                }
                catch (Exception e)
                {
                    Echec(type.Name, (e.InnerException ?? e).Message, ref confortKo);
                }
            }
            // Un filet requis dont la classe n'a même pas été vue (renommée, retirée) compte aussi comme manquant.
            foreach (string r in Requis)
                if (EstRequis(r) && !requisPoses.Contains(r) && !manquants.Contains(r)) Manque(r, "classe de patch introuvable dans le mod");
            Plugin.Diag("patchs de confort : " + confortOk + " posés, " + confortKo + " non posés.");
        }

        private static void Echec(string nom, string raison, ref int confortKo)
        {
            if (EstRequis(nom)) Manque(nom, raison);
            else
            {
                confortKo++;
                Plugin.Warn("patch de confort non posé : " + nom + " (" + raison + ") ; le sandbox reste utilisable.");
            }
        }

        // Après la pose : dossier de la copie de sauvegarde, simulation de test, bilan.
        internal static void Bilan()
        {
            // 1.1.0b : dossier commun au jeu complet et à la démo (SauvegardeCopie.Base).
            try { Directory.CreateDirectory(SauvegardeCopie.Base); Ok(); }
            catch (Exception e) { Manque("copie de la sauvegarde", "dossier " + SauvegardeCopie.Base + " impossible à créer : " + e.Message); }

            string simule = Plugin.SimulerFiletManquant != null ? Plugin.SimulerFiletManquant.Value : "";
            if (!string.IsNullOrWhiteSpace(simule) && !simule.Equals("false", StringComparison.OrdinalIgnoreCase))
                Manque(simule.Trim(), "SIMULÉ pour un test ([Debug] SimulerFiletManquant) ; le patch réel est posé");

            string edition = Edition.Demo ? " ; démo" : "";
            if (ToutEnPlace) Plugin.Note("filets : tous en place (" + requisOk + edition + ").");
            else Plugin.Warn("filets MANQUANTS : " + string.Join(", ", manquants.ToArray()) +
                             " ; le sandbox refusera de se lancer (" + requisOk + " filets en place).");
        }

        // ---- Démo ----

        internal const string DemoAppId = "4576510";

        // Démo = numéro Steam de la démo dans steam_appid.txt, ou classe SteamManager absente (le jeu complet l'a),
        // ou [Debug] SimulerDemo. Appelé tout au début, avant tout patch.
        internal static bool Demo(out string pourquoi)
        {
            pourquoi = null;
            if (Plugin.SimulerDemo != null && Plugin.SimulerDemo.Value) { pourquoi = "SIMULÉE ([Debug] SimulerDemo)"; return true; }
            try
            {
                string f = Path.Combine(BepInEx.Paths.GameRootPath, "steam_appid.txt");
                if (File.Exists(f) && File.ReadAllText(f).Trim() == DemoAppId) { pourquoi = "steam_appid.txt = " + DemoAppId; return true; }
            }
            catch { }
            if (AccessTools.TypeByName("SteamManager") == null) { pourquoi = "classe SteamManager absente"; return true; }
            return false;
        }
    }

    // Démo : message discret au menu principal, au-dessus du numéro de version. Pas de patch pour lui : on attend que
    // PreRunScript.instance existe (le champ et versionText existent aussi dans la démo, PreRunScript.cs:17 et :33).
    // 1.1.0b : sert aussi à l'avis de copie refusée (Plugin.AvisMenu) : texte, importance (orange, plus grand), rang.
    // 1.1.0c : l'avis orange est centré en haut de l'écran.
    internal class DemoNotice : MonoBehaviour
    {
        internal string Cle; // toujours donnée par Plugin.AvisMenu (1.2 : plus de valeur par défaut « démo »)
        internal bool Important;
        internal int Rang;
        internal string Arg; // {0} du texte (chemin de la copie refusée), ou null
        private PreRunScript vu;
        private GameObject cree;
        private string Nom => "avis " + Cle;

        // Nouveau {0} : le texte affiché est refait (au menu actuel s'il est ouvert, sinon au prochain).
        internal void Changer(string arg)
        {
            Arg = arg;
            if (cree != null) Destroy(cree);
            cree = null;
            vu = null;
        }

        private void Update()
        {
            try
            {
                PreRunScript menu = PreRunScript.instance;
                if (menu == null || menu == vu || menu.versionText == null) return;
                vu = menu;
                TextMeshProUGUI v = menu.versionText;
                var vRect = (RectTransform)v.transform;
                var go = new GameObject("CUSandbox_DemoNotice", typeof(RectTransform));
                cree = go;
                var rect = (RectTransform)go.transform;
                rect.SetParent(vRect.parent, false);
                rect.anchorMin = rect.anchorMax = vRect.anchorMin;
                rect.pivot = vRect.pivot;
                rect.localScale = vRect.localScale;
                var t = go.AddComponent<TextMeshProUGUI>();
                t.font = v.font;
                t.fontSharedMaterial = v.fontSharedMaterial;
                t.fontSize = v.fontSize * (Important ? 0.75f : 0.6f); // discret : plus petit que le numéro de version
                t.color = Important ? new Color(1f, 0.62f, 0.2f, 1f) : new Color(v.color.r, v.color.g, v.color.b, v.color.a * 0.7f);
                t.alignment = Important ? TextAlignmentOptions.Top : v.alignment;
                t.enableWordWrapping = false;
                t.overflowMode = TextOverflowModes.Overflow;
                t.raycastTarget = false;
                t.text = Arg == null ? Textes.T(Cle) : Textes.T(Cle, Arg);
                Vector2 size = t.GetPreferredValues(t.text);
                rect.sizeDelta = new Vector2(size.x + 10f, size.y + 4f);
                Rect vr = SandboxMenuButton.ScreenRect(vRect);
                Rect r = SandboxMenuButton.ScreenRect(rect);
                // 1.1.0c : avis orange en haut de l'écran, centré (en bas, il chevauchait le titre du menu : test 110b, cas E) ;
                // trop large : retour à la ligne à 90 % de l'écran. Rang = place parmi les avis orange (0 = le plus haut).
                if (Important && r.width > Screen.width * 0.9f && r.width > 0f)
                {
                    float largeur = rect.sizeDelta.x * Screen.width * 0.9f / r.width;
                    t.enableWordWrapping = true;
                    Vector2 s = t.GetPreferredValues(t.text, largeur, 0f);
                    rect.sizeDelta = new Vector2(largeur, s.y + 4f);
                    r = SandboxMenuButton.ScreenRect(rect);
                }
                Vector2 cible;
                if (Important)
                {
                    float marge = Screen.height * 0.03f;
                    cible = new Vector2((Screen.width - r.width) / 2f, Screen.height - marge - r.height - Rang * (r.height + 6f));
                }
                else // Juste au-dessus du texte de version, aligné sur lui.
                {
                    float x = Mathf.Clamp(vr.xMax - r.width, 0f, Mathf.Max(0f, Screen.width - r.width));
                    cible = new Vector2(x, vr.yMax + 2f + Rang * (r.height + 4f));
                }
                rect.position += (Vector3)(cible - r.position);
                Plugin.Note(Nom + " : message affiché au menu (" + t.text + ").");
            }
            catch (Exception e)
            {
                Plugin.Warn(Nom + " : message du menu non affiché (" + e.Message + ").");
                enabled = false;
            }
        }
    }
}
