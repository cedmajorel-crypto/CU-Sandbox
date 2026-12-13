using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUSandbox
{
    // 0.8.5 : la peluche du menu (dessin de heuryus), bouton Sandbox posé dans le décor.
    // Images 1920 x 1080 intégrées à la DLL, agrandies x2 en plus proche voisin. Elles sont posées EN ENFANTS du
    // calque du sac de couchage (Canvas/MenuBackground/SleepingBag, 2100 x 1180, image back12) et l'étirent en
    // entier, comme son Overlay : la peluche suit donc le décor quelle que soit la résolution ou le format d'écran.
    // Survol et clic comme les objets du jeu (AdaptiveButton.Update, :43-60) : halo selon la distance au curseur,
    // bulle « Sandbox » quand le curseur est sur la peluche, clic lu à la main sur la silhouette du masque.
    // Garde-fous (bouton texte gardé en secours, une ligne au journal) :
    //   - le calque du sac n'est pas celui attendu (autre version du jeu, variante du décor) ;
    //   - la position du moment est « cachée » dans la table ;
    //   - la peluche ou son ombre chevauche une décoration du jeu affichée (saisons, fins).
    internal class PelucheMenu : MonoBehaviour
    {
        private const string BagSprite = "back12";
        private const string BagOverlaySprite = "sleepingBagOverlay";
        private const int W = 1920, H = 1080;

        // 0.8.5c : table des positions par événement du jeu (SeasonalManager.GetSeasonalEvent, SeasonalManager.cs:14).
        // Une position = un préfixe d'images, dessinées à leur place dans le cadre 1920 x 1080 :
        //   <préfixe>.png, <préfixe>_ombre.png, <préfixe>_contour.png, <préfixe>_masque.png (dans Images\).
        // null = peluche cachée pour cet événement (bouton texte). Ajouter une position : une ligne ici + 4 images.
        // Un événement absent de la table prend la ligne None.
        // 1.1.0a : clés = noms des valeurs de SeasonalManager.SeasonalEventType (JeuComplet.EvenementSaisonnier),
        // pour ne plus citer ce type absent de la démo (où l'événement vaut toujours « None »).
        private static readonly Dictionary<string, string> Positions = new Dictionary<string, string>
        {
            { "None", "peluche" },      // au pied du sac de couchage
            { "Halloween", null },      // la citrouille est à cette place : cachée pour l'instant
            { "Holidays", "peluche" },  // sapin et guirlandes : aucun pixel commun (relevé du 06/12)
        };

        // Les 4 images d'une position, chargées une fois.
        private class Jeu
        {
            internal string Prefixe;
            internal Texture2D Ombre, Peluche, Contour, Masque;
            internal RectInt MaskBox;          // cadre du masque, en pixels de l'image (origine en bas à gauche)
            internal List<Vector2Int> Points;  // pixels visibles de la peluche et de l'ombre (1 sur 2), pour les chevauchements
        }

        private static readonly Dictionary<string, Jeu> jeux = new Dictionary<string, Jeu>();
        private static readonly HashSet<string> illisibles = new HashSet<string>();

        internal static AdaptiveButton BagButton; // le « Quitter » du sac : sa zone recouvre le haut de la peluche
        private static PelucheMenu current;

        private RectTransform layer;
        private Jeu jeu;
        private Image overlay;
        private TextMeshProUGUI bulle;
        private string bulleTexte;
        private Action onClick;
        private float flashUntil = -1f;

        internal static bool Active => current != null && current.isActiveAndEnabled;

        // Pose la peluche. Vrai = en place (le bouton texte peut être masqué).
        internal static bool Creer(PreRunScript menu, List<AdaptiveButton> menuButtons, Action click)
        {
            current = null;
            BagButton = null;
            AdaptiveButton bag = menuButtons.Find(b => b != null && b.action == AdaptiveButton.MenuAction.Quit &&
                                                       b.transform.parent != null && b.transform.parent.name == "SleepingBag");
            string why = Verifier(bag);
            if (why != null)
            {
                Plugin.Note("peluche du menu : non posée (" + why + ") ; le bouton texte Sandbox reste.");
                return false;
            }

            string evt = JeuComplet.EvenementSaisonnier();
            if (!Positions.TryGetValue(evt, out string prefixe)) prefixe = Positions["None"];
            if (prefixe == null)
            {
                Plugin.Note("peluche du menu : cachée pendant l'événement " + evt + " (table des positions) ; le bouton texte Sandbox reste.");
                return false;
            }
            Jeu j = Charger(prefixe);
            if (j == null)
            {
                Plugin.Note("peluche du menu : images « " + prefixe + " » illisibles dans la DLL ; le bouton texte Sandbox reste.");
                return false;
            }

            var bagLayer = (RectTransform)bag.transform.parent;
            string gene = Chevauchement(menu, bagLayer, j);
            if (gene != null)
            {
                Plugin.Note("peluche du menu : cachée, elle chevaucherait une décoration du jeu (" + gene + ", événement " + evt +
                            ", position « " + prefixe + " ») ; le bouton texte Sandbox reste.");
                return false;
            }

            // 0.8.5c : juste après le liseré du sac (Overlay), avant sa bulle « Quitter » et la médaille de fin :
            // le liseré du sac passe sous la peluche au lieu de lui traverser la tête.
            int apres = bag.overlay.transform.parent == bagLayer ? bag.overlay.transform.GetSiblingIndex() + 1 : 0;
            Image ombre = Calque(bagLayer, "CUSandbox_PelucheOmbre", j.Ombre, apres);
            Image peluche = Calque(bagLayer, "CUSandbox_Peluche", j.Peluche, apres + 1);
            Image contour = Calque(bagLayer, "CUSandbox_PelucheContour", j.Contour, apres + 2);
            contour.color = new Color(1f, 1f, 1f, 0.025f);

            var self = peluche.gameObject.AddComponent<PelucheMenu>();
            self.layer = bagLayer;
            self.jeu = j;
            self.overlay = contour;
            self.onClick = click;
            self.bulleTexte = Textes.T("menu_button");
            self.bulle = Bulle(bagLayer, bag.text, self.bulleTexte, j.MaskBox);
            BagButton = bag;
            current = self;

            // Pour le test : ce qui est déjà actif dans le calque du sac (médaille de fin, citrouille d'Halloween...).
            var actifs = new System.Text.StringBuilder();
            foreach (Transform t in bagLayer)
                if (t.gameObject.activeSelf && !t.name.StartsWith("CUSandbox_")) actifs.Append(t.name).Append(' ');
            Plugin.Note("peluche du menu posée (position « " + prefixe + " », événement " + evt +
                        ") sur le calque du sac (bouton Sandbox) ; autres calques actifs du sac : " + actifs.ToString().Trim() + ".");
            return true;
        }

        // null = le calque du sac est bien celui pour lequel la peluche a été dessinée.
        private static string Verifier(AdaptiveButton bag)
        {
            if (bag == null) return "bouton du sac de couchage introuvable";
            Image img = bag.transform.parent.GetComponent<Image>();
            if (img == null || img.sprite == null) return "image du sac introuvable";
            if (img.sprite.name != BagSprite) return "image du sac inattendue : " + img.sprite.name;
            Rect r = img.sprite.rect;
            if ((int)r.width != W || (int)r.height != H) return "image du sac de taille inattendue : " + r.width + " x " + r.height;
            if (bag.overlay == null || bag.overlay.sprite == null || bag.overlay.sprite.name != BagOverlaySprite)
                return "masque du sac inattendu : " + (bag.overlay != null && bag.overlay.sprite != null ? bag.overlay.sprite.name : "absent");
            if (bag.text == null) return "bulle du sac introuvable";
            return null;
        }

        private static Jeu Charger(string prefixe)
        {
            if (jeux.TryGetValue(prefixe, out Jeu j) && j.Ombre != null && j.Peluche != null && j.Contour != null && j.Masque != null)
                return j;
            if (illisibles.Contains(prefixe)) return null;
            try
            {
                j = new Jeu
                {
                    Prefixe = prefixe,
                    Ombre = Lire(prefixe + "_ombre.png"),
                    Peluche = Lire(prefixe + ".png"),
                    // 0.8.5b : anneau blanc de 4 px à l'extérieur de la silhouette, affiché au survol, comme
                    // tutorialRadioOverlay / sleepingBagOverlay (relevé : 0 pixel sur l'objet, tout à 1-4 px autour).
                    Contour = Lire(prefixe + "_contour.png"),
                    // Silhouette pleine : test du clic seulement (posée sur la peluche, elle la blanchissait).
                    Masque = Lire(prefixe + "_masque.png"),
                };
                j.MaskBox = Cadre(j.Masque);
                j.Points = Points(j.Peluche, j.Ombre);
                jeux[prefixe] = j;
                return j;
            }
            catch (Exception e)
            {
                illisibles.Add(prefixe);
                Plugin.Warn("peluche du menu : lecture des images « " + prefixe + " » : " + e.Message);
                return null;
            }
        }

        private static Texture2D Lire(string name)
        {
            Assembly asm = typeof(PelucheMenu).Assembly;
            using (Stream s = asm.GetManifestResourceStream("CUSandbox.Images." + name))
            {
                if (s == null) throw new FileNotFoundException(name);
                var buf = new byte[s.Length];
                int read = 0;
                while (read < buf.Length) read += s.Read(buf, read, buf.Length - read);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(buf)) throw new InvalidDataException(name);
                if (tex.width != W || tex.height != H) throw new InvalidDataException(name + " : " + tex.width + " x " + tex.height);
                tex.name = "CUSandbox_" + name;
                tex.filterMode = FilterMode.Point; // bords nets (heuryus) : jamais de lissage bilinéaire
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return tex; // reste lisible : le masque sert au test de silhouette
            }
        }

        private static RectInt Cadre(Texture2D tex)
        {
            Color32[] px = tex.GetPixels32();
            int x0 = W, y0 = H, x1 = -1, y1 = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (px[y * W + x].a > 25)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
            if (x1 < 0) throw new InvalidDataException("masque vide");
            return new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        private static List<Vector2Int> Points(Texture2D peluche, Texture2D ombre)
        {
            Color32[] a = peluche.GetPixels32(), b = ombre.GetPixels32();
            var list = new List<Vector2Int>();
            for (int y = 0; y < H; y += 2)
                for (int x = 0; x < W; x += 2)
                    if (a[y * W + x].a > 25 || b[y * W + x].a > 25) list.Add(new Vector2Int(x, y));
            return list;
        }

        // 0.8.5c : la peluche ou son ombre chevauche-t-elle une décoration du jeu affichée ?
        // Décorations : PreRunScript.halloweenLayers et holidayLayers (PreRunScript.cs:105-107), et les objets « Ending* »
        // du décor (médaille, écharpe, capsule de sang). Test pixel par pixel (1 sur 2), à travers les RectTransform :
        // il reste juste si le jeu déplace ou étire une décoration. null = aucun chevauchement.
        private static string Chevauchement(PreRunScript menu, RectTransform bagLayer, Jeu j)
        {
            var decos = new List<GameObject>();
            JeuComplet.DecorationsSaisonnieres(menu, decos); // 1.1.0a : absentes de la démo
            Transform fond = bagLayer.parent;
            if (fond != null)
                foreach (Transform t in fond.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Ending")) decos.Add(t.gameObject);

            var alphas = new Dictionary<Texture, byte[]>();
            Rect r = bagLayer.rect;
            float sx = r.width / W, sy = r.height / H;
            foreach (GameObject d in decos)
            {
                if (d == null || !d.activeInHierarchy) continue;
                foreach (Image img in d.GetComponentsInChildren<Image>(false))
                {
                    if (!img.enabled || img.sprite == null || img.color.a <= 0.01f) continue;
                    int hits;
                    try { hits = Touches(img, bagLayer, r, sx, sy, j.Points, alphas); }
                    catch (Exception e) { return img.name + " (illisible : " + e.Message + ")"; }
                    if (hits >= 4) return img.name + " (" + img.sprite.name + ", " + hits + " points communs)";
                }
            }
            return null;
        }

        private static int Touches(Image img, RectTransform bagLayer, Rect r, float sx, float sy, List<Vector2Int> points,
                                   Dictionary<Texture, byte[]> alphas)
        {
            Sprite sp = img.sprite;
            Texture2D tex = sp.texture;
            if (!alphas.TryGetValue(tex, out byte[] alpha)) alphas[tex] = alpha = Alpha(tex);
            Rect sr = sp.rect, tr = sp.textureRect; // textureRect lève une exception pour un sprite « tight » : illisible
            Vector2 off = sp.textureRectOffset;
            RectTransform ir = img.rectTransform;
            Rect irr = ir.rect;
            int hits = 0;
            foreach (Vector2Int p in points)
            {
                Vector3 world = bagLayer.TransformPoint(new Vector3(r.xMin + (p.x + 0.5f) * sx, r.yMin + (p.y + 0.5f) * sy, 0f));
                Vector3 lp = ir.InverseTransformPoint(world);
                float u = (lp.x - irr.xMin) / irr.width, v = (lp.y - irr.yMin) / irr.height;
                if (u < 0f || u >= 1f || v < 0f || v >= 1f) continue;
                float tx = u * sr.width - off.x, ty = v * sr.height - off.y;
                if (tx < 0f || ty < 0f || tx >= tr.width || ty >= tr.height) continue;
                int X = (int)(tr.x + tx), Y = (int)(tr.y + ty);
                if (X < 0 || Y < 0 || X >= tex.width || Y >= tex.height) continue;
                if (alpha[Y * tex.width + X] > 25) hits++;
            }
            return hits;
        }

        // Les textures du jeu ne sont pas lisibles : copie par la carte graphique, puis lecture (une fois par menu).
        private static byte[] Alpha(Texture2D tex)
        {
            int w = tex.width, h = tex.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture prev = RenderTexture.active;
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                Color32[] px = tmp.GetPixels32();
                var a = new byte[px.Length];
                for (int i = 0; i < px.Length; i++) a[i] = px[i].a;
                return a;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(tmp);
            }
        }

        // Un calque plein cadre dans le calque du sac, comme son Overlay (ancres 0-1, marges nulles).
        private static Image Calque(RectTransform parent, string name, Texture2D tex, int index)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.SetSiblingIndex(index);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            img.raycastTarget = false; // le clic est lu à la main, comme les boutons du jeu
            return img;
        }

        // La bulle « Sandbox » : un texte neuf, avec la police et la taille de la bulle du sac, au-dessus de la peluche.
        private static TextMeshProUGUI Bulle(RectTransform parent, TextMeshProUGUI modele, string texte, RectInt box)
        {
            var go = new GameObject("CUSandbox_PelucheBulle", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var m = (RectTransform)modele.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = m.pivot;
            rect.sizeDelta = m.sizeDelta;
            rect.localScale = m.localScale;
            Rect pr = parent.rect;
            float cx = (box.x + box.width * 0.5f) / W;
            float top = (float)(box.y + box.height) / H;
            rect.anchoredPosition = new Vector2((cx - 0.5f) * pr.width, (top - 0.5f) * pr.height + m.sizeDelta.y * 0.5f + 8f);

            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = modele.font;
            t.fontSharedMaterial = modele.fontSharedMaterial;
            t.fontSize = modele.fontSize;
            t.fontStyle = modele.fontStyle;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.color = new Color(1f, 1f, 1f, 0f);
            t.text = texte;
            return t;
        }

        // Le curseur est-il sur la silhouette de la peluche ? Calculé à la demande (aussi pour les patchs du sac).
        internal static bool CurseurSurPeluche()
        {
            PelucheMenu p = current;
            if (p == null || !p.isActiveAndEnabled || p.layer == null) return false;
            return p.Distance(out bool inside) <= 0f && inside;
        }

        // Distance du curseur au cadre de la peluche (unités du calque), 0 dans le cadre ; inside = sur la silhouette.
        private float Distance(out bool inside)
        {
            inside = false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, Input.mousePosition, null, out Vector2 lp))
                return 99999f;
            Rect r = layer.rect;
            float sx = r.width / W, sy = r.height / H;
            RectInt mb = jeu.MaskBox;
            var box = new Rect(r.xMin + mb.x * sx, r.yMin + mb.y * sy, mb.width * sx, mb.height * sy);
            if (!box.Contains(lp))
            {
                float x = Mathf.Clamp(lp.x, box.xMin, box.xMax), y = Mathf.Clamp(lp.y, box.yMin, box.yMax);
                return Mathf.Max(Vector2.Distance(new Vector2(x, y), lp), 0.01f);
            }
            int px = Mathf.Clamp((int)((lp.x - r.xMin) / sx), 0, W - 1);
            int py = Mathf.Clamp((int)((lp.y - r.yMin) / sy), 0, H - 1);
            inside = jeu.Masque.GetPixel(px, py).a > 0.1f;
            return 0f;
        }

        private static bool Blocked()
        {
            AdaptiveButton b = BagButton;
            if (b == null || !b.enabled || b.overlayActive) return true;
            return SandboxScreen.IsOpen || MenuBlockers.SkinPopupOpen();
        }

        private void Update()
        {
            bool blocked = Blocked();
            float dist = 99999f;
            bool inside = false;
            if (!blocked)
            {
                try { dist = Distance(out inside); }
                catch { dist = 99999f; inside = false; }
            }
            if (dist <= 0f && !inside) dist = 1f; // dans le cadre mais hors silhouette : halo presque plein, pas de bulle
            // Halo et bulle : mêmes formules que AdaptiveButton.Update (:46-53).
            float a = Mathf.Max(1f - dist * 0.005f, 0.025f);
            overlay.color = Color.Lerp(overlay.color, new Color(1f, 1f, 1f, a), Time.unscaledDeltaTime * 3f);
            bool showText = inside || Time.unscaledTime < flashUntil;
            float ta = showText ? 1f : 0f;
            bulle.color = Color.Lerp(bulle.color, new Color(1f, 1f, 1f, ta), Time.unscaledDeltaTime * 3f);

            if (inside && Input.GetMouseButtonDown(0))
            {
                try { onClick?.Invoke(); }
                catch (Exception e) { Plugin.Log.LogError("[CU Sandbox] clic sur la peluche : erreur : " + e); }
            }
        }

        // Message de refus dans la bulle (le bouton texte est masqué).
        // 0.8.7b : 6 s, la durée des alertes du jeu (PlayerCamera.cs:3112) ; sur plusieurs lignes, dans une zone de
        // 2 fois la largeur de la bulle du jeu, les lignes en plus montant vers le haut ; gardé dans l'écran.
        internal const float FlashSecondes = 6f;

        internal static void Flash(string shown)
        {
            PelucheMenu p = current;
            if (p == null) return;
            p.StopAllCoroutines();
            p.RemettreBulle();
            p.StartCoroutine(p.FlashRoutine(shown));
        }

        private Vector2 bulleTaille, bullePos;
        private TextAlignmentOptions bulleAlign;
        private bool bulleLarge;

        private IEnumerator FlashRoutine(string shown)
        {
            var r = (RectTransform)bulle.transform;
            bulleTaille = r.sizeDelta;
            bullePos = r.anchoredPosition;
            bulleAlign = bulle.alignment;
            bulleLarge = true;
            r.sizeDelta = new Vector2(bulleTaille.x * 2f, bulleTaille.y);
            bulle.enableWordWrapping = true;
            bulle.alignment = TextAlignmentOptions.Bottom; // les lignes en plus montent, la dernière reste au-dessus de la peluche
            bulle.text = shown;
            bulle.color = new Color(1f, 1f, 1f, 1f);
            // Dans l'écran : décalage horizontal si la zone dépasse à gauche ou à droite.
            Rect s = SandboxMenuButton.ScreenRect(r);
            float dx = s.xMin < 0f ? -s.xMin : (s.xMax > Screen.width ? Screen.width - s.xMax : 0f);
            if (dx != 0f) r.position += new Vector3(dx, 0f, 0f);
            flashUntil = Time.unscaledTime + FlashSecondes;
            yield return new WaitForSecondsRealtime(FlashSecondes);
            RemettreBulle();
        }

        private void RemettreBulle()
        {
            if (bulle == null) return;
            if (bulleLarge)
            {
                var r = (RectTransform)bulle.transform;
                r.sizeDelta = bulleTaille;
                r.anchoredPosition = bullePos;
                bulle.alignment = bulleAlign;
                bulle.enableWordWrapping = false;
                bulleLarge = false;
            }
            bulle.text = bulleTexte;
        }

        private void OnDestroy()
        {
            if (current == this) { current = null; BagButton = null; }
        }
    }

    // La zone cliquable du sac (« Quitter », AdaptiveButton rectangulaire) recouvre le haut de la peluche :
    // quand le curseur est sur la peluche, le sac ne quitte pas le jeu et n'affiche pas sa bulle.
    [HarmonyPatch(typeof(AdaptiveButton), "Clicked")]
    internal static class PelucheBagClickPatch
    {
        private static bool Prefix(AdaptiveButton __instance)
        {
            if (__instance != PelucheMenu.BagButton || !PelucheMenu.CurseurSurPeluche()) return true;
            Plugin.Diag("clic sur la peluche : le « Quitter » du sac, dessous, est ignoré.");
            return false;
        }
    }

    [HarmonyPatch(typeof(AdaptiveButton), "Update")]
    internal static class PelucheBagTextPatch
    {
        // 0.8.5c : la couleur du liseré du sac avant son Update, pour refaire son fondu vers le repos.
        private static void Prefix(AdaptiveButton __instance, out Color __state)
        {
            __state = __instance.overlay != null ? __instance.overlay.color : Color.clear;
        }

        private static void Postfix(AdaptiveButton __instance, Color __state)
        {
            if (__instance != PelucheMenu.BagButton || !PelucheMenu.CurseurSurPeluche()) return;
            if (__instance.text != null)
            {
                Color c = __instance.text.color;
                __instance.text.color = new Color(c.r, c.g, c.b, 0f);
            }
            // Lueur du sac : même fondu que le jeu (AdaptiveButton.cs:48), mais vers le niveau de repos (0,025).
            if (__instance.overlay != null)
                __instance.overlay.color = Color.Lerp(__state, new Color(1f, 1f, 1f, 0.025f), Time.unscaledDeltaTime * 3f);
        }
    }
}
