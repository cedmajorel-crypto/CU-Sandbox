using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUSandbox
{
    // Un mot cliquable : survol orange et souligné, clic lu à la main, comme les boutons du menu du jeu
    // (AdaptiveButton.Update, :43-60) : pas besoin de l'EventSystem. Sert au bouton Sandbox et à l'écran Sandbox.
    internal class TextButton : MonoBehaviour
    {
        internal static readonly Color HoverColor = new Color(1f, 0.78f, 0.2f);
        internal static readonly Color DimColor = new Color(0.6f, 0.6f, 0.6f);
        internal static readonly Color DisabledColor = new Color(0.35f, 0.35f, 0.35f);

        internal TextMeshProUGUI Text;
        internal Color NormalColor = Color.white;
        internal bool Selected;   // choix en cours : blanc et souligné
        internal bool Disabled;   // grisé : ni survol ni clic
        internal int IgnoreClicksUntilFrame = -1;

        private Func<bool> blocked;
        private Action onClick;
        private int shown = -1;

        internal void Setup(TextMeshProUGUI label, Func<bool> isBlocked, Action click)
        {
            Text = label;
            blocked = isBlocked;
            onClick = click;
            NormalColor = label.color;
        }

        private void Update()
        {
            bool over = false;
            try
            {
                over = !Disabled && !blocked() &&
                       RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, Input.mousePosition, null);
            }
            catch
            {
                over = false; // dans le doute, on ne clique pas
            }

            int state = Disabled ? 3 : over ? 2 : Selected ? 1 : 0;
            if (state != shown)
            {
                shown = state;
                Text.color = state == 3 ? DisabledColor : state == 2 ? HoverColor : state == 1 ? Color.white : NormalColor;
                bool underline = state == 1 || state == 2;
                Text.fontStyle = underline ? (Text.fontStyle | FontStyles.Underline) : (Text.fontStyle & ~FontStyles.Underline);
            }

            if (over && Input.GetMouseButtonDown(0) && Time.frameCount > IgnoreClicksUntilFrame)
            {
                try
                {
                    onClick?.Invoke();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("[CU Sandbox] clic sur « " + Text.text + " » : erreur : " + e);
                }
            }
        }

        // Force le rafraîchissement de l'apparence (après un changement de Selected / Disabled).
        internal void Refresh() => shown = -1;
    }

    // Ce qui bloque nos boutons, lu dans le jeu et dans Together (par réflexion : absent = faux).
    internal static class MenuBlockers
    {
        private static bool looked;
        private static PropertyInfo skinPopupOpen;
        private static MethodInfo mpMenuOpen;

        private static void Look()
        {
            if (looked) return;
            looked = true;
            Type skin = AccessTools.TypeByName("SkinMenuUI");
            if (skin != null) skinPopupOpen = AccessTools.Property(skin, "IsPopupOpen");
            Type mp = AccessTools.TypeByName("Together.UIMainMenu");
            if (mp != null) mpMenuOpen = AccessTools.Method(mp, "IsOpen");
        }

        // Fenêtre de skins de Together (elle désactive aussi tous les AdaptiveButton, SkinMenuUI.cs:1077-1092).
        internal static bool SkinPopupOpen()
        {
            Look();
            return skinPopupOpen != null && (bool)skinPopupOpen.GetValue(null);
        }

        // Menu MP de Together (UIMainMenu.IsOpen, UIMainMenu.cs:329).
        internal static bool MpMenuOpen()
        {
            Look();
            return mpMenuOpen != null && (bool)mpMenuOpen.Invoke(null, null);
        }

        // Console du jeu (ConsoleScript.active), ouverte aussi par Together.
        internal static bool ConsoleOpen() => ConsoleScript.instance != null && ConsoleScript.instance.active;
    }

    // Le bouton « Sandbox » du menu (créé par MenuEntry) : placement à côté du texte de version, et blocage.
    // Blocage (aucun survol, aucun clic) :
    //   - un écran du menu est ouvert, ou la console / le menu MP de Together, ou l'écran Sandbox :
    //     AdaptiveButton.overlayActive (:21-31), que Together et nous complétons par un Postfix ;
    //   - la fenêtre de skins de Together est ouverte.
    // Placement : sans toucher aucun bouton ni zone cliquable du décor ; revérifié pendant 5 s
    // (Together peut créer son bouton MP après nous).
    internal class SandboxMenuButton : MonoBehaviour
    {
        private RectTransform version;
        private AdaptiveButton reference;
        private float age;
        private float nextCheck;
        private string lastWhy;

        internal void Setup(TextMeshProUGUI label, RectTransform versionText, AdaptiveButton referenceButton, Action click)
        {
            version = versionText;
            reference = referenceButton;
            gameObject.AddComponent<TextButton>().Setup(label, Blocked, click);
            Place(first: true);
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age < 5f && age >= nextCheck)
            {
                nextCheck = age + 0.5f;
                if (Obstacle(ScreenRect((RectTransform)transform)) != null) Place(first: false);
            }
        }

        private bool Blocked()
        {
            if (reference != null)
            {
                if (!reference.enabled) return true;
                if (reference.overlayActive) return true;
            }
            else
            {
                // Même test que AdaptiveButton.overlayActive, sans les compléments.
                PreRunScript m = PreRunScript.instance;
                if (m == null || m.runSettingsScreen.activeSelf || m.contentWarning.activeSelf ||
                    m.tutorialWarning.activeSelf || ScrollableText.textExists || SettingsMenu.instance ||
                    m.creditsScreen.activeSelf || SandboxScreen.Holding)
                    return true;
            }
            return MenuBlockers.SkinPopupOpen();
        }

        private void Place(bool first)
        {
            var self = (RectTransform)transform;
            Rect v = ScreenRect(version);
            Rect s = ScreenRect(self);
            const float gap = 4f;

            // Au-dessus, en dessous, à gauche, à droite du texte de version (positions du coin bas-gauche).
            var corners = new List<Vector2>
            {
                new Vector2(v.xMin, v.yMax + gap),
                new Vector2(v.xMin, v.yMin - gap - s.height),
                new Vector2(v.xMin - gap - s.width, v.yMin),
                new Vector2(v.xMax + gap, v.yMin),
                new Vector2(v.xMax - s.width, v.yMax + gap),
                new Vector2(v.xMax - s.width, v.yMin - gap - s.height),
            };
            string why = null;
            foreach (Vector2 c in corners)
            {
                var r = new Rect(c, s.size);
                string obstacle = OnScreen(r) ? Obstacle(r) : "bord de l'écran";
                if (obstacle == null)
                {
                    bool moved = (c - s.position).sqrMagnitude > 0.25f;
                    self.position += (Vector3)(c - s.position);
                    if (first || moved)
                        Plugin.Diag((first ? "bouton Sandbox placé" : "bouton Sandbox déplacé (un bouton est apparu dessous)") +
                                    " : écran " + ScreenRect(self));
                    lastWhy = null;
                    return;
                }
                if (why == null) why = obstacle; // ce qui gêne la place préférée
            }
            if (first) self.position += (Vector3)(corners[0] - s.position);
            if (why != lastWhy) // une seule ligne tant que la cause ne change pas
                Plugin.Note("bouton Sandbox : aucune place libre près du texte de version (place préférée gênée par : " +
                            why + "), laissé à " + ScreenRect(self) + ".");
            lastWhy = why;
        }

        // Ce que le rectangle touche : un Button visible (jeu, Together, autre mod), une zone cliquable du décor
        // ou le texte de version. null = libre. Marge de 2 px.
        private string Obstacle(Rect r)
        {
            Rect test = new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f);
            if (test.Overlaps(ScreenRect(version))) return "texte de version";
            foreach (Button b in FindObjectsOfType<Button>())
                if (test.Overlaps(ScreenRect((RectTransform)b.transform))) return "Button " + PathOf(b.transform);
            foreach (AdaptiveButton b in FindObjectsOfType<AdaptiveButton>())
                if (test.Overlaps(ScreenRect((RectTransform)b.transform))) return "AdaptiveButton " + PathOf(b.transform);
            return null;
        }

        private static bool OnScreen(Rect r) =>
            r.xMin >= 0f && r.yMin >= 0f && r.xMax <= Screen.width && r.yMax <= Screen.height;

        // Rectangle à l'écran. Le menu est un canvas « overlay » : coordonnées monde = pixels
        // (AdaptiveButton.GetDistanceToCursor utilise d'ailleurs une caméra nulle).
        internal static Rect ScreenRect(RectTransform t)
        {
            var c = new Vector3[4];
            t.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        internal static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
