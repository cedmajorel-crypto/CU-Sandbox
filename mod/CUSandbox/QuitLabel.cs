using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUSandbox
{
    internal static class QuitHelper
    {
        // Solo = pas de lobby Together en cours (le lobby garde l'ancien comportement jusqu'à la 0.8).
        internal static bool Solo() => !SandboxSession.Flat && TogetherInfo.Role() == "solo";
    }

    // 0.6.3 : pendant que le choix de fin de couche (WorldGeneration.savePanel) est affiché en session solo,
    // le texte du bouton qui appelle SaveAndExit devient « Quitter ». Le bouton est retrouvé par la méthode qu'il
    // appelle (lien posé dans la scène), pas par sa position. Son UILocalizer écrit le texte une seule fois, au
    // premier affichage (UILocalizer.cs:10-19) : on le réécrit donc à chaque image tant qu'il diffère.
    // Ne touche que la scène en cours ; une vraie partie recharge la scène d'origine.
    internal class QuitLabelWatcher : MonoBehaviour
    {
        private GameObject panelSeen;
        private TMP_Text label;
        private UITooltip tip;
        private string wanted;

        private void LateUpdate()
        {
            try
            {
                WorldGeneration world = WorldGeneration.world;
                GameObject panel = world != null ? world.savePanel : null;
                if (panel == null || !panel.activeInHierarchy || !SandboxSession.Protecting || !QuitHelper.Solo())
                {
                    RemettreDisquette("panneau fermé ou fin de session");
                    return;
                }

                if (panel != panelSeen)
                {
                    RemettreDisquette("nouveau panneau");
                    panelSeen = panel;
                    Find(panel);
                }
                if (label != null && label.text != wanted) label.text = wanted;
                if (iconImage != null && saveSprite != null && iconImage.sprite != exitSprite) PoserPorte();
                if (tip != null && tip.tipName != wanted)
                {
                    tip.tipName = wanted;
                    tip.tipDesc = "";
                    tip.skipLocale = true;
                }
            }
            catch (Exception e)
            {
                Plugin.Note("fin de couche : texte « Quitter » non posé (" + e.Message + ").");
                enabled = false;
            }
        }

        // 0.8.6b : le bouton n'a pas de texte affiché : c'est un carré avec l'image « saveicon » (la disquette).
        // Cette image prend l'icône de sortie (PauseHandler.exitSprite, la porte), lue à l'affichage et jamais copiée,
        // comme le jeu le fait pour son bouton de pause du tutoriel (PauseHandler.cs:143). Seule la référence de
        // l'Image change : le sprite « saveicon » lui-même n'est pas modifié.
        // La disquette est remise dès que le panneau se ferme ou que la session sandbox se termine, même si le panneau
        // est recréé avec la scène (sécurité demandée par heuryus) : rien ne peut passer en vraie partie.
        // 0.8.6c : la porte est agrandie 1,5 fois (choix de heuryus : environ 190 px au lieu de 128), autour de son centre,
        // sans dépasser du bouton ; taille et position d'origine remises avec la disquette.
        private const float Agrandi = 1.5f;
        private Image iconImage;
        private Button iconButton;
        private Sprite saveSprite, exitSprite;
        private Vector3 origScale, origPos;

        private void PoserPorte()
        {
            var t = (RectTransform)iconImage.transform;
            t.localScale = origScale;
            t.localPosition = origPos;
            iconImage.sprite = exitSprite;
            Rect i = SandboxMenuButton.ScreenRect(t);
            float f = Agrandi;
            if (iconButton != null && i.width > 0f && i.height > 0f)
            {
                Rect b = SandboxMenuButton.ScreenRect((RectTransform)iconButton.transform);
                f = Mathf.Min(f, b.width / i.width, b.height / i.height);
            }
            Vector3 c0 = i.center;
            t.localScale = origScale * f;
            Vector3 c1 = SandboxMenuButton.ScreenRect(t).center;
            t.position += c0 - c1; // agrandie autour de son centre, quel que soit son pivot
        }

        private void RemettreDisquette(string quand)
        {
            if (iconImage != null && saveSprite != null && iconImage.sprite != saveSprite)
            {
                iconImage.sprite = saveSprite;
                iconImage.transform.localScale = origScale;
                iconImage.transform.localPosition = origPos;
                Plugin.Diag("fin de couche : icône de sauvegarde remise, taille d'origine (" + quand + ").");
            }
        }

        private void Find(GameObject panel)
        {
            label = null;
            tip = null;
            iconImage = null;
            iconButton = null;
            saveSprite = exitSprite = null;
            Plugin.Diag("fin de couche : panneau " + panel.name + " dans la scène « " + panel.scene.name + " ».");
            Button button = panel.GetComponentsInChildren<Button>(true).FirstOrDefault(b => Calls(b, "SaveAndExit"));
            if (button == null)
            {
                Plugin.Note("fin de couche : aucun bouton relié à SaveAndExit trouvé dans " + panel.name +
                            " ; texte laissé tel quel (le clic ramène quand même au menu).");
                return;
            }
            // Pour le test 086 : les images du bouton (une icône de sauvegarde déjà présente se verrait ici).
            var images = string.Join(", ", button.GetComponentsInChildren<Image>(true)
                .Select(i => i.name + "=" + (i.sprite != null ? i.sprite.name : "aucune")).ToArray());
            Plugin.Diag("fin de couche : images du bouton " + button.name + " : " + images + ".");
            Image save = button.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.sprite != null && i.sprite.name == "saveicon");
            Sprite exit = PauseHandler.main != null ? PauseHandler.main.exitSprite : null;
            if (save == null)
                Plugin.Note("fin de couche : image « saveicon » introuvable sur le bouton (" + images + ") ; icône laissée telle quelle.");
            else if (exit == null)
                Plugin.Note("fin de couche : icône de sortie du jeu (PauseHandler.exitSprite) absente ; la disquette reste.");
            else
            {
                iconImage = save;
                iconButton = button;
                saveSprite = save.sprite;
                exitSprite = exit;
                origScale = save.transform.localScale;
                origPos = save.transform.localPosition;
                Rect avant = SandboxMenuButton.ScreenRect((RectTransform)save.transform);
                PoserPorte();
                Rect apres = SandboxMenuButton.ScreenRect((RectTransform)save.transform);
                Plugin.Note("fin de couche : icône « saveicon » remplacée par l'icône de sortie « " + exit.name + " » (sandbox solo), " +
                            avant.width.ToString("0") + " → " + apres.width.ToString("0") + " px.");
            }
            label = button.GetComponentInChildren<TMP_Text>(true);
            tip = button.GetComponent<UITooltip>();
            string old = label != null ? label.text : null;
            string q = Textes.T("quit");
            bool upper = old != null && old.Length > 0 && old == old.ToUpperInvariant() && old.Any(char.IsLetter);
            wanted = upper ? q.ToUpperInvariant() : q;
            Plugin.Diag("fin de couche : bouton " + button.name + " (SaveAndExit) ; texte « " + (old ?? "aucun") + " » → « " + wanted +
                        " » ; bulle " + (tip != null ? "« " + tip.tipName + " » remplacée" : "aucune") + ".");
        }

        private static bool Calls(Button b, string method)
        {
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                if (b.onClick.GetPersistentMethodName(i) == method) return true;
            return false;
        }
    }
}
