using System;
using System.Collections;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUSandbox
{
    // 1.2.0 : rappel d'endorsement au menu principal (décisions de Ced du 22/12). Texte « Enjoying CU Sandbox? … », trois
    // boutons : « Open the Nexus page » (le SEUL endroit qui ouvre un lien, et seulement à ce clic), « Later », « Don't
    // show again ». Règle d'affichage : RappelRegle.cs. Réglages dans heuryus.cusandbox.cfg (jamais dans le registre ni
    // la sauvegarde du jeu). Objet neuf par-dessus le menu, comme l'écran Sandbox ; le décor ignore la souris pendant ce temps.
    internal class RappelEndorsement : MonoBehaviour
    {
        internal const string Url = "https://www.nexusmods.com/scavprototype/mods/1295";
        private const float Delai = 1.5f; // laisse le menu finir d'apparaître (fondu)

        internal static ConfigEntry<bool> Actif;
        internal static ConfigEntry<string> Dernier;

        internal static void Lier(ConfigFile config)
        {
            Actif = config.Bind("Reminder", "EndorsementReminder", true,
                "Rappel d'endorsement au menu après une session, au plus une fois par jour. false = plus jamais (bouton « Don't show again »). / Endorsement reminder at the menu after a session, at most once a day.");
            Dernier = config.Bind("Reminder", "EndorsementLastShown", "",
                "Date du dernier affichage du rappel (aaaa-mm-jj), écrite par le mod. / Date the reminder was last shown, written by the mod.");
        }

        private static bool ouvert;
        private static bool attendRelache;
        internal static bool IsOpen => ouvert;

        // Lu par le patch du décor (SandboxScreenOverlayPatch) : le clic qui ferme le rappel ne passe pas au décor.
        internal static bool Holding
        {
            get
            {
                if (attendRelache && !Input.GetMouseButton(0)) attendRelache = false;
                return ouvert || attendRelache;
            }
        }

        internal static void Reset()
        {
            ouvert = false;
            attendRelache = false;
        }

        // Au menu principal (MenuEntry.Postfix). Rien si la règle dit non (une ligne au journal de diagnostic).
        internal static void Proposer(PreRunScript menu, TextMeshProUGUI version)
        {
            try
            {
                if (Actif == null || Dernier == null || menu == null || version == null) return;
                bool avis = SauvegardeCopie.Refusee || SauvegardeCopie.Douteuse;
                if (!RappelRegle.ADire(Actif.Value, Dernier.Value, DateTime.Now, SandboxSession.SessionFinie, avis, out string pourquoi))
                {
                    if (SandboxSession.SessionFinie) Plugin.Diag("rappel d'endorsement : pas affiché (" + pourquoi + ").");
                    return;
                }
                menu.StartCoroutine(Afficher(version));
            }
            catch (Exception e) { Plugin.Warn("rappel d'endorsement : erreur (" + e.Message + ") ; pas affiché."); }
        }

        private static IEnumerator Afficher(TextMeshProUGUI version)
        {
            yield return new WaitForSecondsRealtime(Delai);
            if (ouvert || SandboxScreen.IsOpen || version == null) yield break; // l'écran Sandbox a été ouvert entre-temps
            try
            {
                Canvas root = version.canvas != null ? version.canvas.rootCanvas : null;
                if (root == null) yield break;
                var go = new GameObject("CUSandbox_Rappel", typeof(RectTransform));
                var rect = (RectTransform)go.transform;
                rect.SetParent(root.transform, false);
                Etirer(rect);
                rect.SetAsLastSibling();
                var canvas = go.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 30000;
                go.AddComponent<GraphicRaycaster>();
                var r = go.AddComponent<RappelEndorsement>();
                r.version = version;
                r.ouverture = Time.frameCount;
                ouvert = true;
                SandboxSession.SessionFinie = false; // une fois par session terminée au plus
                Dernier.Value = RappelRegle.Aujourdhui(DateTime.Now); // compté dès l'affichage : une fois par jour au plus
                r.Construire();
                Plugin.Note("rappel d'endorsement affiché (aucun lien ouvert sans clic).");
            }
            catch (Exception e)
            {
                ouvert = false;
                Plugin.Warn("rappel d'endorsement : affichage impossible (" + e.Message + ").");
            }
        }

        private TextMeshProUGUI version;
        private int ouverture;

        private void Construire()
        {
            var fond = new GameObject("Fond", typeof(RectTransform));
            var fr = (RectTransform)fond.transform;
            fr.SetParent(transform, false);
            Etirer(fr);
            var img = fond.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.85f);
            img.raycastTarget = true;

            Ligne(0.56f, Texte(Textes.T("reminder_text"), 1.2f, version.color));
            TextButton ouvrir = Bouton(Textes.T("reminder_open"), () => Fermer("Open the Nexus page", true));
            TextButton plusTard = Bouton(Textes.T("reminder_later"), () => Fermer("Later", false));
            TextButton jamais = Bouton(Textes.T("reminder_never"), () =>
            {
                Actif.Value = false;
                Fermer("Don't show again", false);
            });
            ouvrir.NormalColor = version.color;
            Ligne(0.46f, ouvrir.Text, plusTard.Text, jamais.Text);
            Textes.EssayerPolice(version.font, "rappel d'endorsement");
        }

        private void Update()
        {
            if (!ouvert) return;
            if (Time.frameCount > ouverture && Input.GetKeyDown(KeyBinds.GetBind("pause"))) Fermer("Échap (Later)", false);
        }

        private void Fermer(string pourquoi, bool lien)
        {
            if (!ouvert) return;
            ouvert = false;
            attendRelache = true;
            Plugin.Note("rappel d'endorsement : « " + pourquoi + " »" + (lien ? ", page du mod ouverte : " + Url : "") +
                        (Actif.Value ? "." : " ; plus jamais affiché (EndorsementReminder = false)."));
            try { if (lien) Application.OpenURL(Url); } // seul appel du mod, et seulement sur ce clic
            catch (Exception e) { Plugin.Warn("rappel d'endorsement : lien impossible à ouvrir (" + e.Message + ")."); }
            finally { Destroy(gameObject); }
        }

        private void OnDestroy()
        {
            ouvert = false;
        }

        private TextMeshProUGUI Texte(string s, float echelle, Color couleur)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = version.font;
            t.fontSharedMaterial = version.fontSharedMaterial;
            t.fontSize = version.fontSize * echelle;
            t.color = couleur;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.text = s;
            Vector2 taille = t.GetPreferredValues(s);
            rect.sizeDelta = new Vector2(taille.x + 10f, taille.y + 4f);
            return t;
        }

        private TextButton Bouton(string s, Action clic)
        {
            TextMeshProUGUI t = Texte(s, 1f, TextButton.DimColor);
            TextButton b = t.gameObject.AddComponent<TextButton>();
            b.Setup(t, () => !ouvert, clic);
            b.NormalColor = TextButton.DimColor;
            b.IgnoreClicksUntilFrame = ouverture;
            return b;
        }

        // Textes alignés sur une ligne centrée, à la hauteur y (proportion de l'écran), comme l'écran Sandbox.
        private static void Ligne(float y, params TextMeshProUGUI[] items)
        {
            const float ecart = 40f;
            float total = -ecart;
            foreach (TextMeshProUGUI t in items) total += ((RectTransform)t.transform).sizeDelta.x + ecart;
            float x = -total / 2f;
            foreach (TextMeshProUGUI t in items)
            {
                var r = (RectTransform)t.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, y);
                r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(x, 0f);
                x += r.sizeDelta.x + ecart;
            }
        }

        private static void Etirer(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
