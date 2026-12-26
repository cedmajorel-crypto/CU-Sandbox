using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUSandbox
{
    // Bouton « Sandbox » au menu principal. 0.5 : il ouvre l'écran Sandbox (choix du personnage et de la couche).
    // Le menu principal est un décor : ses « boutons » (AdaptiveButton) sont des zones cliquables posées sur
    // des objets dessinés (radio = tutoriel, capsule = réglages…). On n'y touche pas. Le bouton Sandbox est
    // un texte à nous, créé de zéro avec la police et la taille du texte de version du menu
    // (PreRunScript.versionText, PreRunScript.cs:33, :238), posé à côté de lui. Clic et survol : SandboxMenuButton.
    [HarmonyPatch(typeof(PreRunScript), "Start")]
    internal static class MenuEntry
    {
        private static bool launching;
        private static TextMeshProUGUI versionLabel;
        private static bool listed;
        private static TextMeshProUGUI label;
        private static string labelText;

        internal static void ResetLaunching() => launching = false;

        private static void Postfix(PreRunScript __instance)
        {
            try
            {
                List<AdaptiveButton> menuButtons = ListMenuButtons(__instance);
                TextMeshProUGUI version = __instance.versionText;
                if (version == null)
                {
                    Plugin.Note("bouton Sandbox : texte de version du menu introuvable, aucun bouton ajouté.");
                    return;
                }
                CreateButton(version, menuButtons);
                // 0.8.5 : la peluche du décor devient le bouton Sandbox ; le bouton texte reste en secours.
                // 1.1.0f : aussi dans la démo (même image du sac back12, AdaptiveButton.Update identique) ; le bouton
                // texte n'y reste qu'en secours, si la peluche ne peut pas être posée (une ligne au journal).
                bool peluche = false;
                try { peluche = PelucheMenu.Creer(__instance, menuButtons, OnClick); }
                catch (Exception e) { Plugin.Log.LogError("[CU Sandbox] peluche du menu : échec : " + e); }
                if (peluche && label != null) label.gameObject.SetActive(false);
                RappelEndorsement.Proposer(__instance, version); // 1.2.0 : après une session, au plus une fois par jour
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] bouton Sandbox : échec de création : " + e);
            }
        }

        // 1.1.1 : le jeu 1.1.0 charge un emplacement par son chemin (SaveSystem.runToLoad, lu puis SUPPRIMÉ par
        // TryLoadGame quand loadedRun est vrai). loadedRun = false suffit déjà ; on vide aussi le chemin, par sécurité.
        // Par réflexion : le champ n'existe ni dans le jeu 1.0.2 ni dans la démo (absent = rien à faire).
        private static void ViderRunToLoad()
        {
            try
            {
                var champ = AccessTools.Field(typeof(SaveSystem), "runToLoad");
                if (champ == null || champ.FieldType != typeof(string)) return;
                string avant = champ.GetValue(null) as string;
                champ.SetValue(null, "");
                if (!string.IsNullOrEmpty(avant)) Plugin.Note("sauvegarde : chemin d'emplacement en attente vidé avant la session (fichier non touché) : " + avant + ".");
            }
            catch (Exception e)
            {
                Plugin.Note("sauvegarde : runToLoad non vidé (" + e.Message + ") ; loadedRun = false suffit à ne rien charger.");
            }
        }

        private static List<AdaptiveButton> ListMenuButtons(PreRunScript menu)
        {
            var list = new List<AdaptiveButton>(menu.GetComponentsInChildren<AdaptiveButton>(true));
            if (list.Count == 0) list.AddRange(UnityEngine.Object.FindObjectsOfType<AdaptiveButton>(true));
            list.RemoveAll(b => b == null || !b.gameObject.activeInHierarchy);

            if (!listed)
            {
                foreach (AdaptiveButton b in list)
                    Plugin.Diag("menu : AdaptiveButton " + PathOf(b.transform) + " action " + b.action +
                                " ; écran " + SandboxMenuButton.ScreenRect((RectTransform)b.transform));
                Plugin.Diag("menu : EventSystem " + (UnityEngine.EventSystems.EventSystem.current != null ? "présent" : "absent") +
                            ", GraphicRaycaster actifs : " + UnityEngine.Object.FindObjectsOfType<GraphicRaycaster>().Length +
                            " (pour information : le bouton Sandbox n'en dépend pas).");
                listed = true; // une fois par lancement du jeu
            }
            return list;
        }

        private static void CreateButton(TextMeshProUGUI version, List<AdaptiveButton> menuButtons)
        {
            var vRect = (RectTransform)version.transform;

            // Un objet neuf : aucun objet du menu n'est copié ni modifié.
            var go = new GameObject("CUSandbox_Button", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(vRect.parent, false);
            rect.anchorMin = vRect.anchorMin;
            rect.anchorMax = vRect.anchorMin; // taille fixe, donnée par le texte
            rect.pivot = vRect.pivot;
            rect.localScale = vRect.localScale;

            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = version.font;
            text.fontSharedMaterial = version.fontSharedMaterial;
            text.fontSize = version.fontSize;
            text.color = version.color;
            text.alignment = version.alignment;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false; // le clic est lu à la main, comme les boutons du jeu
            labelText = Textes.T("menu_button");
            text.text = labelText;
            Vector2 size = text.GetPreferredValues(labelText);
            rect.sizeDelta = new Vector2(size.x + 10f, size.y + 4f);
            label = text;
            versionLabel = version;

            // Le premier AdaptiveButton sert de référence pour « le menu accepte-t-il un clic ? ».
            AdaptiveButton reference = menuButtons.Count > 0 ? menuButtons[0] : null;

            Plugin.Diag("texte de version : écran " + SandboxMenuButton.ScreenRect(vRect) + " (" + PathOf(vRect) + ")");
            go.AddComponent<SandboxMenuButton>().Setup(text, vRect, reference, OnClick);
            Plugin.Diag("bouton Sandbox ajouté : texte neuf à côté du texte de version ; aucun objet du décor touché.");
        }

        // Clic sur Sandbox : mêmes refus qu'en 0.4, puis ouverture de l'écran (rien n'est lancé ici).
        private static void OnClick()
        {
            if (launching || SandboxScreen.IsOpen || RappelEndorsement.IsOpen) return;
            PreRunScript menu = PreRunScript.instance;
            if (menu == null || versionLabel == null) return;
            if (!CanLaunch(menu, out string role)) return;
            if (!SandboxScreen.Open(menu, versionLabel, role)) Refuse(menu, Textes.T("refuse_screen"), null);
        }

        // Refus de la 0.4 (Together hors lobby, invité, lobby à plusieurs). Appelé à l'ouverture de l'écran
        // ET au clic sur Lancer (un joueur a pu rejoindre entre-temps). Faux = refusé, message déjà affiché.
        internal static bool CanLaunch(PreRunScript menu, out string role)
        {
            role = TogetherInfo.Role();
            if (launching || menu == null) return false;
            // 0.8.7 : tout ou rien. Un seul filet de la promesse manquant = aucun lancement (Filets.cs).
            if (!Filets.ToutEnPlace)
            {
                // 1.1.0d : si seuls des filets de Together manquent, message dédié (Together trop ancien).
                Refuse(menu, Textes.T(Filets.TogetherTropAncien ? "refuse_together_old" : "refuse_nets"), // 0.8.7b : message court, le nom du filet reste au journal
                       "filet manquant (" + Filets.Premier + ")" + (Filets.TogetherTropAncien ? ", Together trop ancien" : "") +
                       " : rien n'est lancé. Liste complète au chargement du mod (« filets MANQUANTS »).");
                return false;
            }
            bool together = TogetherInfo.Active();

            // 1.1.0d2 (option b de Ced, 11/12) : dans la démo, Together chargé et pas désactivé = refus. Ses 3 filets y
            // sont sans objet (ProgressGuard) et son code n'est pas lu : il pourrait écrire lastchar en lobby.
            // « Désactivé » est lu dans le registre (TogetherInfo.DesactiveSelonRegistre), pas dans le code de Together.
            if (Edition.Demo && TogetherInfo.Charge() && !TogetherInfo.DesactiveSelonRegistre())
            {
                Refuse(menu, Textes.T("refuse_demo_together_active"),
                       "démo avec Together actif (" + TogetherInfo.EtatSelfDestruct() + ") : rien n'est lancé.");
                return false;
            }
            // Démo, au-delà de ce point : Together absent ou désactivé selon le registre ; la lecture de la 0.4
            // (TogetherInfo.Active, tirée du code de Together) n'est pas utilisée dans la démo.
            if (Edition.Demo) together = false;

            // Règles de la 0.4 : on ne contourne pas le refus du solo de Together.
            if (together && role == "solo")
            {
                Refuse(menu, Textes.T("refuse_lobby_first"), "Together actif hors lobby : il refuse le solo, rien n'est lancé.");
                return false;
            }
            if (role == "invité")
            {
                Refuse(menu, Textes.T("refuse_host_only"), "invité réseau : rien n'est lancé.");
                return false;
            }
            if (role == "inconnu")
            {
                Refuse(menu, Textes.T("refuse_network"), "rôle réseau illisible : rien n'est lancé.");
                return false;
            }
            if (role == "hôte")
            {
                int others = TogetherInfo.OtherPlayers();
                if (others != 0)
                {
                    Refuse(menu, others < 0 ? Textes.T("refuse_lobby_players") : Textes.T("refuse_not_alone"),
                           others < 0 ? "impossible de compter les joueurs du lobby : rien n'est lancé."
                                      : others + " autre(s) joueur(s) dans le lobby : sandbox à plusieurs pas encore prévue (0.7).");
                    return false;
                }
            }
            return true;
        }

        // Lance la session. character = -1 : hôte de lobby, le personnage est celui du lobby (Together le prend dans
        // ScavPlayer.LocalPlayer au PlayerCamera.Awake) ; on n'écrit alors ni characterSelected ni le choix du lobby.
        // layerIndex : 0 = couche 1. Faux = échec (message affiché).
        // light : réglage ambientlight (0 / 1 / 2). En lobby (hôte) : sol plat Debug, couche 1 (chemin validé en 0.5).
        // room : la Salle (0.6.1, solo seulement). Le monde passe en Tutorial dans WorldDebugPatch ; ni la clé
        // « tutorial » ni StartTutorial ne sont utilisés.
        // spawns (0.6.2) : cases d'apparition naturelle ; forcées à « tout coché » en Salle et en lobby.
        internal static bool Launch(PreRunScript menu, int character, int layerIndex, bool room, int light, string role,
                                    SandboxContent.Spawns spawns)
        {
            if (launching || menu == null) return false;
            if (!AutreJeuFerme(menu) || !CopieDeSession(menu, role == "hôte")) return false;
            // 1.1.0b : toute erreur après la copie (avant ou après la demande de session) passe par « doute = refus » :
            // jamais une marque sans session.
            try
            {
                bool flat = role == "hôte";
                int layer = flat ? 0 : layerIndex;
                bool inRoom = room && !flat;
                SandboxContent.Spawns cases = (flat || inRoom) ? SandboxContent.Spawns.All : spawns;

                // Comme StartRun (PreRunScript.cs:466-469), sans l'appeler : Together l'intercepte.
                if (character >= 0) JeuComplet.ChoisirPersonnage(character); // 1.1.0a : sans objet dans la démo
                SaveSystem.loadedRun = false;
                ViderRunToLoad();
                // Une COPIE du preset normal : on ne touche jamais au preset du jeu ni à PreRunScript.runSettings.
                // Une vraie partie remet ensuite ses propres réglages (StartRun, sauvegarde, tutoriel).
                var settings = new Dictionary<string, object>(RunSettings.GetPreset("normal").presetValues);
                settings["ambientlight"] = light; // int : GetRunSettingInt fait un cast (int) (WorldGeneration.cs:314-317)
                WorldGeneration.runSettings = settings;
                Plugin.Diag("lumière : " + SandboxContent.LightName(light) + " (ambientlight " + light + ").");
                // Cases Marchands / Modificateurs / Radiation : dans la même copie. Valeurs en float : GetRunSettingFloat
                // fait un cast (float)object (WorldGeneration.cs:304-307).
                if (!cases.Traders) settings["traderchance"] = 0f;               // GenerateLifePods, :4422
                if (!cases.Modifiers) settings["layermodifierchance"] = 0f;      // ApplyLayerModifiers, :4763
                if (!cases.Radiation) settings["timelimit"] = 1000000f;          // ligne de radiation, :463 et :1047
                // 1.1.1 : depuis le jeu 1.1.0, le nombre de grands Thornbacks vient du réglage « eldercount » (preset
                // normal : 3, lu dans WorldPlaceEntities). Créatures décochées : aucun n'est posé, donc pas de trou forcé
                // avant leur retrait après coup (SpawnFilter). Clé ignorée par le jeu 1.0.2 et la démo (jamais lue).
                if (!cases.Creatures) settings["eldercount"] = 0f;
                if (!cases.Traders || !cases.Modifiers || !cases.Radiation || !cases.Creatures)
                    Plugin.Diag("réglages de la copie : traderchance " + settings["traderchance"] + ", layermodifierchance " +
                                settings["layermodifierchance"] + ", timelimit " + settings["timelimit"] +
                                (settings.TryGetValue("eldercount", out object elder) ? ", eldercount " + elder : "") + ".");
                SandboxSession.Request(character, layer, flat, inRoom, cases);
                launching = true;

                if (role == "hôte")
                {
                    // Le monde Debug de Together lui-même (commande « map debug ») : PreserveSave = true, donc
                    // aucune écriture de mp_save pendant la session, et lancement annoncé au lobby
                    // (Together 5.5.1 WorldMP.cs:338-354).
                    var load = AccessTools.Method(AccessTools.TypeByName("Together.WorldMP"), "LoadDebugWorld");
                    if (load == null) throw new MissingMethodException("Together.WorldMP.LoadDebugWorld");
                    Plugin.Diag("lancement de la sandbox en hôte de lobby (WorldMP.LoadDebugWorld de Together).");
                    load.Invoke(null, null);
                }
                else
                {
                    Plugin.Diag("lancement de la sandbox en solo (PreRunScript.WaitLoad).");
                    menu.StartCoroutine(menu.WaitLoad());
                }
                return true;
            }
            catch (Exception e)
            {
                launching = false;
                SauvegardeCopie.Abandonner("échec du lancement", "erreur au lancement de la sandbox (" + (e.InnerException ?? e).Message + ")");
                SandboxSession.CancelPending("échec du lancement");
                Plugin.Log.LogError("[CU Sandbox] lancement de la sandbox : échec : " + (e.InnerException ?? e).Message);
                Refuse(menu, Textes.T("refuse_launch_failed"), null);
                return false;
            }
        }

        // 1.1.0b : l'autre jeu (complet ou démo) partage la sauvegarde : pas de sandbox tant qu'il est ouvert.
        private static bool AutreJeuFerme(PreRunScript menu)
        {
            if (!SauvegardeCopie.AutreJeuOuvert(out string autre)) return true;
            Refuse(menu, Textes.T("refuse_other_game"), "un autre Casualties Unknown est ouvert (" + autre + ") : il partage la sauvegarde, pas de sandbox.");
            return false;
        }

        // 1.1.0b : copie de la sauvegarde AVANT la demande de session (Pending jamais posé sans copie).
        private static bool CopieDeSession(PreRunScript menu, bool lobby)
        {
            if (SauvegardeCopie.Prendre(lobby)) return true;
            if (SauvegardeCopie.RefusAuClic) // ancienne copie rangée à ce clic : voir l'avis, le clic suivant ouvre la session
                Refuse(menu, Textes.T("refuse_old_copy_set_aside"), "ancienne copie refusée et rangée à ce clic : pas de session, reclic nécessaire.");
            else
                Refuse(menu, Textes.T("refuse_save_copy"), "copie de la sauvegarde impossible ou ancienne copie en attente : pas de session (détails plus haut).");
            return false;
        }

        // 1.2.0 : « S'entraîner dans sa vraie partie » (décisions de Ced du 22/12). Le personnage et la couche viennent de
        // l'emplacement ; jeu 1.1.0 complet seulement ; refusé en lobby Together. Ordre :
        //  1. copie de l'emplacement dans entrainement\ (empreinte de l'original vérifiée avant et après) ;
        //  2. copie de la sauvegarde de la session, comme pour toute session ;
        //  3. le jeu reçoit le chemin de la COPIE (runToLoad), jamais celui de l'original.
        // original : chemin de l'emplacement choisi dans la liste (EntrainementJeu.Emplacements).
        internal static bool LaunchPractice(PreRunScript menu, string role, string original)
        {
            if (launching || menu == null) return false;
            if (!EntrainementJeu.Disponible)
            {
                Refuse(menu, Textes.T("refuse_practice_unavailable"), "entraînement : chargement par emplacement absent (démo ou jeu 1.0.2), rien n'est lancé.");
                return false;
            }
            if (role != "solo")
            {
                Refuse(menu, Textes.T("refuse_practice_lobby"), "entraînement refusé hors solo (rôle : " + role + ") : rien n'est lancé.");
                return false;
            }
            if (!AutreJeuFerme(menu)) return false;

            string copie = Entrainement.Preparer(original, out string raison);
            if (copie == null)
            {
                Refuse(menu, Textes.T("refuse_practice_copy"), null); // raison déjà au journal (Entrainement.Preparer)
                return false;
            }
            if (!EntrainementJeu.Lire(copie, out EntrainementJeu.Emplacement slot, out string erreur))
            {
                Entrainement.Nettoyer("copie illisible");
                Refuse(menu, Textes.T("refuse_practice_copy"), "entraînement : copie illisible (" + erreur + "), effacée ; rien n'est lancé.");
                return false;
            }
            if (!CopieDeSession(menu, false))
            {
                Entrainement.Nettoyer("pas de copie de la sauvegarde");
                return false;
            }
            try
            {
                JeuComplet.ChoisirPersonnage(slot.Personnage); // comme LoadRun (PreRunScript.cs:243)
                SaveSystem.loadedRun = false;
                ViderRunToLoad();
                // Même préréglage que la sandbox normale ; la copie chargée remet ensuite les réglages de la partie.
                WorldGeneration.runSettings = new Dictionary<string, object>(RunSettings.GetPreset("normal").presetValues);
                SandboxSession.Request(slot.Personnage, slot.Couche, false, false, SandboxContent.Spawns.All, practice: true);
                EntrainementJeu.DonnerAuJeu(copie);
                launching = true;
                Plugin.Diag("lancement de l'entraînement en solo (PreRunScript.WaitLoad), copie " + copie + ".");
                menu.StartCoroutine(menu.WaitLoad());
                return true;
            }
            catch (Exception e)
            {
                launching = false;
                EntrainementJeu.Vider();
                SauvegardeCopie.Abandonner("échec du lancement", "erreur au lancement de l'entraînement (" + (e.InnerException ?? e).Message + ")");
                SandboxSession.CancelPending("échec du lancement");
                Entrainement.Nettoyer("échec du lancement");
                Plugin.Log.LogError("[CU Sandbox] lancement de l'entraînement : échec : " + (e.InnerException ?? e).Message);
                Refuse(menu, Textes.T("refuse_launch_failed"), null);
                return false;
            }
        }

        // Message pendant 6 s (bulle de la peluche, sinon texte centré : 1.1.0d3), et une ligne au journal.
        // 0.8.7b : une seule ligne au journal par passage au menu pour un même refus (pas une par clic).
        private static PreRunScript refusMenu;
        private static string refusNote;

        private static void Refuse(PreRunScript menu, string shown, string logged)
        {
            if (logged != null && (menu != refusMenu || logged != refusNote))
            {
                refusMenu = menu;
                refusNote = logged;
                Plugin.Note("bouton Sandbox : " + logged);
            }
            PlayerCamera.PlayUISound("click");
            if (PelucheMenu.Active) PelucheMenu.Flash(shown); // 0.8.5 : bouton texte masqué, message dans la bulle
            else menu.StartCoroutine(Message(shown));          // 1.1.0d3 : texte centré, le bouton garde « Sandbox »
        }

        // 1.1.0d3 (test 110d T) : sans peluche (démo, ou peluche cachée à Halloween), le message ne s'écrit plus dans le
        // bouton texte : aligné à droite et sur une ligne, il sortait de l'écran par la gauche. Texte à nous, centré,
        // sur plusieurs lignes (60 % de la largeur), posé au-dessus de la bande du bas où Together centre son bouton
        // (l'écran Sandbox évite déjà ces 25 %) ; il grandit vers le haut. 6 s, comme la bulle de la peluche.
        private const float MessageHauteur = 0.27f;
        private static TextMeshProUGUI message;
        private static int messageTour;

        private static IEnumerator Message(string shown)
        {
            TextMeshProUGUI t = MessageTexte();
            if (t == null) yield break;
            int tour = ++messageTour; // un nouveau refus repart pour 6 s, sans être effacé par l'ancien
            var rect = (RectTransform)t.transform;
            t.text = shown;
            Vector2 size = t.GetPreferredValues(shown, rect.rect.width, 0f);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, size.y + 4f);
            t.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(PelucheMenu.FlashSecondes);
            if (tour == messageTour && t != null) t.gameObject.SetActive(false);
        }

        // Créé au premier refus, sous le canevas racine du texte de version (détruit avec le menu, recréé ensuite).
        private static TextMeshProUGUI MessageTexte()
        {
            if (message != null) return message;
            Canvas canvas = versionLabel != null && versionLabel.canvas != null ? versionLabel.canvas.rootCanvas : null;
            if (canvas == null) { Plugin.Note("message de refus : canevas du menu introuvable, message non affiché."); return null; }
            var go = new GameObject("CUSandbox_Message", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = new Vector2(0.2f, MessageHauteur);
            rect.anchorMax = new Vector2(0.8f, MessageHauteur); // largeur = 60 % de l'écran, donnée par les ancres
            rect.pivot = new Vector2(0.5f, 0f);                  // bas du texte sur la hauteur choisie
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, 40f);
            rect.SetAsLastSibling();
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = versionLabel.font;
            t.fontSharedMaterial = versionLabel.fontSharedMaterial;
            t.fontSize = versionLabel.fontSize;
            t.color = versionLabel.color;
            t.alignment = TextAlignmentOptions.Bottom;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            go.SetActive(false);
            message = t;
            return t;
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
