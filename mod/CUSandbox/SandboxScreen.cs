using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUSandbox
{
    // Écran Sandbox (0.5) : choix du personnage et de la couche, puis Lancer ou Retour.
    // Ouvert par le bouton Sandbox (MenuEntry). Objet neuf, posé par-dessus le menu ; aucun objet du décor touché.
    // Les listes viennent de SandboxContent (seule source). Les choix vivent en mémoire uniquement.
    internal class SandboxScreen : MonoBehaviour
    {
        // ---- État statique (mémoire seulement) ----
        private static bool open;
        private static bool waitRelease;   // fermé, mais le bouton de la souris n'est pas encore relâché
        private static bool launching;
        private static float launchAt;
        private static int chosenCharacter = 0;
        private static int chosenLayer = 1;  // numéro affiché (1 à 9), couche 1 par défaut
        private static int chosenLight = SandboxContent.DefaultLight; // Claire par défaut
        private static SandboxContent.Spawns chosenSpawns = SandboxContent.Spawns.All; // 0.6.2 : tout coché par défaut
        private static SandboxScreen current;

        // Vrai tant que le décor du menu doit ignorer la souris (lu par le Postfix sur AdaptiveButton.overlayActive).
        // Le clic qui ferme l'écran est encore « enfoncé » dans la même image : sans waitRelease, la zone du décor
        // sous « Lancer » ou « Retour » le recevrait aussi (AdaptiveButton.Update lit GetMouseButtonDown, :43-60).
        internal static bool Holding
        {
            get
            {
                if (waitRelease && !Input.GetMouseButton(0)) waitRelease = false;
                if (launching && Time.realtimeSinceStartup - launchAt > 15f) launching = false; // filet : jamais bloqué
                return open || waitRelease || launching;
            }
        }

        // Retour au menu (PreRunScript.Awake) : la scène a été rechargée, l'objet est détruit avec elle.
        internal static void Reset()
        {
            open = false;
            waitRelease = false;
            launching = false;
            current = null;
        }

        // ---- Instance ----
        private PreRunScript menu;
        private TextMeshProUGUI version;
        private readonly List<TextButton> characterButtons = new List<TextButton>();
        private readonly Dictionary<TextButton, int> characterIds = new Dictionary<TextButton, int>();
        private readonly List<TextButton> layerButtons = new List<TextButton>();
        private readonly Dictionary<TextButton, int> layerNumbers = new Dictionary<TextButton, int>();
        private readonly List<TextButton> lightButtons = new List<TextButton>();
        private readonly Dictionary<TextButton, int> lightValues = new Dictionary<TextButton, int>();
        private readonly List<TextButton> spawnButtons = new List<TextButton>();  // ordre de SandboxContent.SpawnLabels
        private string[] spawnLabels;
        private GameObject lobbyNote;
        private GameObject lobbyPlaceNote;
        private GameObject spawnNote;
        private int openFrame;
        private float nextRoleCheck;
        private bool lobby;

        internal static bool IsOpen => open;

        internal static bool Open(PreRunScript menu, TextMeshProUGUI versionText, string role)
        {
            if (open) return true;
            GameObject go = null;
            try
            {
                Canvas root = versionText.canvas != null ? versionText.canvas.rootCanvas : null;
                if (root == null) throw new InvalidOperationException("canvas du menu introuvable");

                go = new GameObject("CUSandbox_Screen", typeof(RectTransform));
                var rect = (RectTransform)go.transform;
                rect.SetParent(root.transform, false);
                Stretch(rect);
                rect.SetAsLastSibling();

                // Canvas à nous, au-dessus du reste, avec un raycaster : le fond arrête les clics Unity
                // vers les Button du dessous (jeu, autres mods).
                var canvas = go.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 30000;
                go.AddComponent<GraphicRaycaster>();

                var screen = go.AddComponent<SandboxScreen>();
                screen.menu = menu;
                screen.version = versionText;
                screen.openFrame = Time.frameCount;
                open = true;
                current = screen;
                screen.Build(role == "hôte");
                Plugin.Diag("écran Sandbox ouvert (rôle : " + role + ", personnage " +
                            (role == "hôte" ? "celui du lobby" : chosenCharacter.ToString()) + ", lieu " +
                            (role == "hôte" ? "sol plat" : PlaceLog()) + ", lumière " +
                            SandboxContent.LightName(chosenLight) + ", cases : " + chosenSpawns.Describe() + ").");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] écran Sandbox : échec d'ouverture : " + e);
                if (go != null) Destroy(go);
                open = false;
                current = null;
                return false;
            }
        }

        private void Build(bool inLobby)
        {
            lobby = inLobby;

            // Fond sombre plein écran.
            var bg = new GameObject("Fond", typeof(RectTransform));
            var bgRect = (RectTransform)bg.transform;
            bgRect.SetParent(transform, false);
            Stretch(bgRect);
            var img = bg.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.85f);
            img.raycastTarget = true;

            // Mise en page en proportion de l'écran ; rien sous 25 % (bande du bouton MP de Together).
            Row(0.80f, Label(Textes.T("screen_title"), 1.5f, version.color));

            // 1.1.0d : la démo n'a que l'Experiment (démo PlayerCamera.Awake ne choisit aucun personnage) : pas de ligne
            // Personnage (characterButtons reste vide, lobbyNote null : ApplyState et la mise en page le supportent).
            if (!Edition.Demo)
            {
                var chars = new List<TextMeshProUGUI> { Label(Textes.T("screen_character"), 1f, version.color) };
                foreach (SandboxContent.Character c in SandboxContent.Characters())
                {
                    int id = c.Id;
                    TextButton b = Option(c.Name, () => ChooseCharacter(id));
                    characterButtons.Add(b);
                    characterIds[b] = id;
                    chars.Add(b.Text);
                }
                Row(0.71f, chars.ToArray());

                TextMeshProUGUI note = Label(Textes.T("screen_lobby_character"), 0.75f, TextButton.DimColor);
                Row(0.675f, note);
                lobbyNote = note.gameObject;
            }
            else if (chosenLayer > SandboxContent.MaxLayer) chosenLayer = 1; // ceinture : couche hors démo

            var layers = new List<TextMeshProUGUI> { Label(Textes.T("screen_place"), 1f, version.color) };
            // 0.6.1 : la Salle (bac à sable du tutoriel) avant les couches, numéro SandboxContent.RoomPlace.
            TextButton room = Option(SandboxContent.RoomName(), () => ChooseLayer(SandboxContent.RoomPlace));
            layerButtons.Add(room);
            layerNumbers[room] = SandboxContent.RoomPlace;
            layers.Add(room.Text);
            foreach (int n in SandboxContent.Layers())
            {
                int number = n;
                TextButton b = Option(n.ToString(), () => ChooseLayer(number));
                layerButtons.Add(b);
                layerNumbers[b] = number;
                layers.Add(b.Text);
            }
            Row(0.61f, layers.ToArray());

            TextMeshProUGUI placeNote = Label(Textes.T("screen_lobby_place"), 0.75f, TextButton.DimColor);
            Row(0.575f, placeNote);
            lobbyPlaceNote = placeNote.gameObject;

            var lights = new List<TextMeshProUGUI> { Label(Textes.T("screen_light"), 1f, version.color) };
            foreach (SandboxContent.Light l in SandboxContent.Lights())
            {
                int value = l.Value;
                TextButton b = Option(l.Name, () => ChooseLight(value));
                lightButtons.Add(b);
                lightValues[b] = value;
                lights.Add(b.Text);
            }
            Row(0.51f, lights.ToArray());

            // 0.6.2 : cases d'apparition naturelle, deux lignes de trois (bascule : « sélectionné » = coché).
            spawnLabels = SandboxContent.SpawnLabels();
            var spawnRow1 = new List<TextMeshProUGUI> { Label(Textes.T("screen_spawns"), 1f, version.color) };
            var spawnRow2 = new List<TextMeshProUGUI>();
            for (int i = 0; i < spawnLabels.Length; i++)
            {
                int index = i;
                TextButton b = Option(SpawnText(i, true), () => ToggleSpawn(index));
                spawnButtons.Add(b);
                (i < 3 ? spawnRow1 : spawnRow2).Add(b.Text);
            }
            Row(0.45f, spawnRow1.ToArray());
            Row(0.41f, spawnRow2.ToArray());

            TextMeshProUGUI sNote = Label(Textes.T("screen_spawns_note"), 0.75f, TextButton.DimColor);
            Row(0.375f, sNote);
            spawnNote = sNote.gameObject;

            TextButton launch = Option(Textes.T("screen_launch"), OnLaunch);
            TextButton back = Option(Textes.T("screen_back"), () => Close("Retour"));
            launch.NormalColor = version.color;
            back.NormalColor = version.color;
            Row(0.33f, launch.Text, back.Text);

            Row(0.28f, Label(Textes.T("screen_spoilers"), 0.75f, TextButton.DimColor));

            // 0.8.1 : la police de l'écran a-t-elle tous nos caractères (chinois compris) ?
            Textes.EssayerPolice(version.font, "écran de lancement");

            ApplyState();
            LogLayout(launch, back);
        }

        private void Update()
        {
            try
            {
                if (!open) return;

                // Le rôle peut changer écran ouvert (lobby ouvert par le menu MP de Together).
                if (Time.unscaledTime >= nextRoleCheck)
                {
                    nextRoleCheck = Time.unscaledTime + 0.5f;
                    bool nowLobby = TogetherInfo.Role() == "hôte";
                    if (nowLobby != lobby)
                    {
                        lobby = nowLobby;
                        ApplyState();
                        Plugin.Diag("écran Sandbox : " + (lobby ? "lobby ouvert, personnage laissé au lobby, sol plat seulement."
                                                                : "plus de lobby, choix du personnage et de la couche rendus."));
                    }
                }

                if (Time.frameCount > openFrame && !Blocked() && Input.GetKeyDown(KeyBinds.GetBind("pause")))
                    Close("Échap");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[CU Sandbox] écran Sandbox : erreur, fermeture : " + e);
                ForceClose();
            }
        }

        private void OnDestroy()
        {
            // Quoi qu'il arrive (scène rechargée, erreur), un écran détruit ne bloque plus le décor.
            if (current == this)
            {
                open = false;
                current = null;
            }
        }

        // Ce qui bloque les boutons de l'écran. On ne lit PAS overlayActive : il vaut vrai à cause de nous.
        private static bool Blocked()
        {
            try
            {
                return !open || launching || MenuBlockers.ConsoleOpen() || MenuBlockers.MpMenuOpen() || MenuBlockers.SkinPopupOpen();
            }
            catch
            {
                return true;
            }
        }

        private void ChooseCharacter(int id)
        {
            if (lobby) return;
            chosenCharacter = id;
            ApplyState();
        }

        private void ChooseLayer(int number)
        {
            if (lobby) return;
            chosenLayer = number;
            ApplyState();
        }

        private static string PlaceLog() =>
            chosenLayer == SandboxContent.RoomPlace ? "Salle" : "couche " + chosenLayer;

        private void ChooseLight(int value)
        {
            chosenLight = value;
            ApplyState();
        }

        // ---- Cases d'apparition (0.6.2) ----

        // Les cases ne servent qu'aux vraies couches en solo : grisées en lobby et quand la Salle est choisie.
        private bool SpawnsDisabled => lobby || chosenLayer == SandboxContent.RoomPlace;

        private string SpawnText(int index, bool on) => (on ? "[x] " : "[ ] ") + spawnLabels[index];

        private static bool GetSpawn(int index)
        {
            switch (index)
            {
                case 0: return chosenSpawns.Creatures;
                case 1: return chosenSpawns.Traps;
                case 2: return chosenSpawns.Loot;
                case 3: return chosenSpawns.Traders;
                case 4: return chosenSpawns.Modifiers;
                default: return chosenSpawns.Radiation;
            }
        }

        private void ToggleSpawn(int index)
        {
            if (SpawnsDisabled) return;
            bool on = !GetSpawn(index);
            switch (index)
            {
                case 0: chosenSpawns.Creatures = on; break;
                case 1: chosenSpawns.Traps = on; break;
                case 2: chosenSpawns.Loot = on; break;
                case 3: chosenSpawns.Traders = on; break;
                case 4: chosenSpawns.Modifiers = on; break;
                default: chosenSpawns.Radiation = on; break;
            }
            ApplyState();
        }

        private void ApplyState()
        {
            foreach (TextButton b in characterButtons)
            {
                b.Disabled = lobby;
                b.Selected = !lobby && characterIds[b] == chosenCharacter;
                b.Refresh();
            }
            foreach (TextButton b in layerButtons)
            {
                b.Disabled = lobby; // en lobby : sol plat seulement (chemin validé en 0.5)
                b.Selected = !lobby && layerNumbers[b] == chosenLayer;
                b.Refresh();
            }
            foreach (TextButton b in lightButtons)
            {
                b.Selected = lightValues[b] == chosenLight;
                b.Refresh();
            }
            bool spawnsOff = SpawnsDisabled;
            for (int i = 0; i < spawnButtons.Count; i++)
            {
                TextButton b = spawnButtons[i];
                bool on = spawnsOff || GetSpawn(i); // grisées : affichées cochées (la session reçoit tout coché)
                b.Text.text = SpawnText(i, on);
                b.Disabled = spawnsOff;
                b.Selected = !spawnsOff && on;
                b.Refresh();
            }
            if (lobbyNote != null) lobbyNote.SetActive(lobby);
            if (lobbyPlaceNote != null) lobbyPlaceNote.SetActive(lobby);
            if (spawnNote != null) spawnNote.SetActive(spawnsOff);
        }

        private void OnLaunch()
        {
            if (Blocked()) return;
            try
            {
                if (!MenuEntry.CanLaunch(menu, out string role))
                {
                    Close("refus au lancement");
                    return;
                }
                int character = role == "hôte" ? -1 : chosenCharacter;
                bool room = chosenLayer == SandboxContent.RoomPlace; // en lobby, Launch impose le sol plat couche 1
                int layerIndex = room ? 0 : chosenLayer - 1;
                launching = true;
                launchAt = Time.realtimeSinceStartup;
                Close("Lancer");
                SandboxContent.Spawns spawns = (role == "hôte" || room) ? SandboxContent.Spawns.All : chosenSpawns;
                if (!MenuEntry.Launch(menu, character, layerIndex, room, chosenLight, role, spawns)) launching = false;
            }
            catch (Exception e)
            {
                launching = false;
                Plugin.Log.LogError("[CU Sandbox] écran Sandbox : erreur au lancement : " + e);
                ForceClose();
            }
        }

        private void Close(string why)
        {
            try
            {
                Plugin.Diag("écran Sandbox fermé (" + why + ").");
            }
            finally
            {
                open = false;
                waitRelease = true; // le décor attend que le clic soit relâché
                current = null;
                Destroy(gameObject);
            }
        }

        // Après une erreur : tout lâcher, pour que le menu ne reste jamais bloqué.
        private void ForceClose()
        {
            open = false;
            waitRelease = false;
            current = null;
            try { Destroy(gameObject); } catch { }
        }

        // ---- Construction des textes ----

        private TextMeshProUGUI Label(string s, float scale, Color color)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = version.font;
            t.fontSharedMaterial = version.fontSharedMaterial;
            t.fontSize = version.fontSize * scale;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false; // clics lus à la main (TextButton)
            t.text = s;
            Vector2 size = t.GetPreferredValues(s);
            rect.sizeDelta = new Vector2(size.x + 10f, size.y + 4f);
            return t;
        }

        private TextButton Option(string s, Action click)
        {
            TextMeshProUGUI t = Label(s, 1f, TextButton.DimColor);
            TextButton b = t.gameObject.AddComponent<TextButton>();
            b.Setup(t, Blocked, click);
            b.NormalColor = TextButton.DimColor;
            b.IgnoreClicksUntilFrame = openFrame; // le clic qui a ouvert l'écran ne compte pas
            return b;
        }

        // Aligne des textes sur une ligne centrée, à la hauteur y (proportion de l'écran).
        private static void Row(float y, params TextMeshProUGUI[] items)
        {
            const float gap = 28f;
            float total = -gap;
            foreach (TextMeshProUGUI t in items) total += ((RectTransform)t.transform).sizeDelta.x + gap;
            float x = -total / 2f;
            foreach (TextMeshProUGUI t in items)
            {
                var r = (RectTransform)t.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, y);
                r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(x, 0f);
                x += r.sizeDelta.x + gap;
            }
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
        }

        // Journal : rectangle de chaque mot cliquable, et la zone du décor qu'il recouvre (protocole A3).
        private void LogLayout(TextButton launch, TextButton back)
        {
            try
            {
                Canvas.ForceUpdateCanvases();
                AdaptiveButton[] decor = FindObjectsOfType<AdaptiveButton>();
                var all = new List<TextButton>(characterButtons);
                all.AddRange(layerButtons);
                all.AddRange(lightButtons);
                all.AddRange(spawnButtons);
                all.Add(launch);
                all.Add(back);
                foreach (TextButton b in all)
                {
                    Rect r = SandboxMenuButton.ScreenRect((RectTransform)b.transform);
                    var under = new List<string>();
                    foreach (AdaptiveButton d in decor)
                        if (r.Overlaps(SandboxMenuButton.ScreenRect((RectTransform)d.transform)))
                            under.Add(d.transform.parent != null ? d.transform.parent.name : d.name);
                    Plugin.Diag("écran Sandbox : « " + b.Text.text + " » écran " + r +
                                (under.Count > 0 ? " ; au-dessus de : " + string.Join(", ", under.ToArray()) : " ; aucune zone du décor dessous"));
                }
            }
            catch (Exception e)
            {
                Plugin.Diag("écran Sandbox : rectangles illisibles (" + e.Message + ").");
            }
        }
    }

    // Le décor du menu (AdaptiveButton) ignore la souris tant que l'écran Sandbox est ouvert ou vient de se fermer.
    // Même crochet que celui que Together utilise pour sa console et son menu MP.
    [HarmonyPatch(typeof(AdaptiveButton), nameof(AdaptiveButton.overlayActive), MethodType.Getter)]
    internal static class SandboxScreenOverlayPatch
    {
        private static void Postfix(ref bool __result)
        {
            try
            {
                if (SandboxScreen.Holding) __result = true;
            }
            catch
            {
                // jamais bloquant en cas d'erreur
            }
        }
    }
}
