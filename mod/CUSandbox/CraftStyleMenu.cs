using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CUSandbox
{
    // 0.7.0 : coque générique « style craft ». Une COPIE du panneau de craft du jeu (PlayerCamera.craftingPanel),
    // dont tous les branchements sont remplacés par les nôtres. Le vrai panneau n'est jamais modifié :
    // Instantiate le lit seulement. La copie vit dans la scène en cours et disparaît avec elle.
    //
    // Elle ne connaît ni les objets ni les onglets : on lui donne des onglets (nom + entrées) et une action.
    // Structure du panneau : rapports\2026-11-29_version_0.7.0-releve.md §4.1 (16 enfants, 10 liens de scène).
    internal class CraftStyleMenu
    {
        internal class Entry
        {
            internal string Id;
            internal string Name;        // texte affiché (balises TMP du jeu gardées)
            internal string Search;      // nom nettoyé pour la recherche
            internal Sprite Sprite;
            internal Color Color = Color.white;
            internal string Description;
            internal string Info;        // ligne grise sous la description
            internal int Filter;         // 0.7.1 : sous-filtre 1 à 5 (index des onglets du craft, PlayerCamera.cs:545-568)
            internal int Kind;           // 0.7.3 : 0 = objet, 1 = ennemi (l'action choisit d'après lui)
        }

        internal class Tab
        {
            internal string Name;
            internal Sprite Icon;            // 0.7.1 : icône du grand onglet (null = celle du craft)
            internal string[] FilterNames;   // 0.7.1 : 6 noms (Tout + 5) ; null = pas de sous-filtres
            internal Sprite[] FilterIcons;   // 0.7.4 : icônes des 6 sous-filtres (null = celles du craft)
            internal int[] Quantities;       // 0.7.3 : 3 quantités ; null = x1 / x5 / x10
            internal Func<string> ExtraLabel; // 0.7.3 : bouton en plus, propre à l'onglet (null = aucun)
            internal Action ExtraAction;
            internal bool NoQuantity;        // 0.8.2 : onglet Joueur (bascules) : pas de x1 / x5 / x10
            internal List<Entry> Entries = new List<Entry>();
        }

        // Noms attendus des 16 enfants, dans l'ordre (R §4.1). Au moindre écart, on ne construit rien.
        private static readonly string[] ExpectedChildren =
        {
            "Back1", "Back1 (1)", "Back1 (2)", "RecipeList", "SearchBar", "CurrentRecipeName", "ResultImage", "Filler1",
            "Ingredients", "Filler2", "RecipeInfo", "NewCraftTip", "ClearSearch", "BackToTop", "PinButton", "CategoryButtons",
        };

        internal static readonly int[] Quantities = { 1, 5, 10 };
        private static readonly Color Grey = new Color32(0x4C, 0x4C, 0x4C, 0xFF);
        private static readonly Color Picked = new Color(0.65f, 1f, 0.65f, 1f);

        internal GameObject Root { get; private set; }
        internal bool IsOpen => Root != null && Root.activeSelf;

        private readonly PlayerCamera cam;
        private readonly List<Tab> tabs;
        private readonly Action<Entry, int> onAction;

        private TMP_InputField search;
        private GameObject clearButton;
        private RectTransform content;
        private ScrollRect scroll;
        private TMP_Text title, filler1, description, filler2, tip;
        private Image resultImage;
        private Button resultButton;
        private Image[] tabImages = new Image[0];
        // 0.8.3 : onglet imposé (joueur inconscient : onglet Joueur seul) ; -1 = aucun.
        private Button[] tabButtons = new Button[0];
        private Image[] tabIcons = new Image[0];
        private int lockedTab = -1;
        private Image[] filterImages = new Image[0];
        private UITooltip[] filterTips = new UITooltip[0];
        private Image[] filterIconImgs = new Image[0];
        private Sprite[] filterIconOrig = new Sprite[0];
        private Vector2[] filterIconOrigSize = new Vector2[0];
        private GameObject filterRow;
        private GameObject blocker;
        private readonly List<List<GameObject>> rows = new List<List<GameObject>>();
        private readonly List<Image> quantityImages = new List<Image>();
        private readonly List<TMP_Text> quantityLabels = new List<TMP_Text>();
        private GameObject extraButton;
        private TMP_Text extraText;

        private int currentTab;
        private int currentFilter;
        private int selected = -1;
        private int quantityIndex;

        private CraftStyleMenu(PlayerCamera cam, List<Tab> tabs, Action<Entry, int> onAction)
        {
            this.cam = cam;
            this.tabs = tabs;
            this.onAction = onAction;
        }

        // Construit la copie. Renvoie null (avec une ligne de journal) si quoi que ce soit ne va pas.
        internal static CraftStyleMenu Build(PlayerCamera cam, List<Tab> tabs, Action<Entry, int> onAction, string name)
        {
            GameObject real = cam != null ? cam.craftingPanel : null;
            if (real == null) { Plugin.Note("menu : panneau de craft introuvable ; menu non créé."); return null; }
            if (real.activeSelf) { Plugin.Note("menu : vrai craft ouvert ; copie refusée."); return null; }

            var menu = new CraftStyleMenu(cam, tabs, onAction);
            GameObject copy = Object.Instantiate(real, real.transform.parent);
            copy.name = name;
            copy.SetActive(false);
            menu.Root = copy;
            try
            {
                if (!menu.Setup())
                {
                    Object.Destroy(copy);
                    return null;
                }
            }
            catch (Exception e)
            {
                Plugin.Note("menu : construction impossible (" + e.GetType().Name + " : " + e.Message + ") ; menu non créé.");
                Object.Destroy(copy);
                return null;
            }
            menu.MakeBlocker();
            menu.MakeLayer();
            return menu;
        }

        // 0.7.2 : au test N, l'écran-filtre (rangé dans MainView) n'arrêtait pas les clics vers la barre du jeu.
        // Le menu et l'écran-filtre ont maintenant leur propre couche d'affichage (Canvas à tri forcé + son
        // GraphicRaycaster), devant toute l'interface, où qu'elle soit rangée.
        private const int LayerOrder = 30000;
        private int clicksLogged;

        private void MakeLayer()
        {
            AddLayer(blocker, LayerOrder - 1);
            AddLayer(Root, LayerOrder);
            try
            {
                var top = Object.FindObjectsOfType<Canvas>()
                    .Where(c => c != null && (c.isRootCanvas || c.overrideSorting) && c.gameObject != Root && c.gameObject != blocker)
                    .OrderByDescending(c => c.sortingOrder).Take(8)
                    .Select(c => c.name + " " + c.sortingOrder + (c.isRootCanvas ? " (racine, " + c.renderMode + ")" : " (forcé)"));
                Plugin.Diag("menu : couche d'affichage à part, ordre " + LayerOrder + " (écran-filtre " + (LayerOrder - 1) +
                            ") ; autres couches de la scène, les plus hautes d'abord : " + string.Join(" ; ", top) + ".");
            }
            catch (Exception e)
            {
                Plugin.Diag("menu : couche d'affichage posée, relevé des autres couches illisible (" + e.Message + ").");
            }
        }

        private static void AddLayer(GameObject g, int order)
        {
            if (g == null) return;
            Canvas c = g.GetComponent<Canvas>() ?? g.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = order;
            if (g.GetComponent<GraphicRaycaster>() == null) g.AddComponent<GraphicRaycaster>();
        }

        // Diagnostic du clic : ce que l'EventSystem touche quand on clique, menu ouvert (15 clics par menu au plus).
        private void LogClick()
        {
            if (clicksLogged >= 15 || EventSystem.current == null) return;
            if (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1)) return;
            clicksLogged++;
            var ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            string what = string.Join(" ; ", hits.Take(3).Select(h => PathOf(h.gameObject) + " [ordre " + h.sortingOrder + "]"));
            Plugin.Diag("clic menu ouvert n° " + clicksLogged + " (" + (Input.GetMouseButtonDown(0) ? "gauche" : "droit") + ") : " +
                        hits.Count + " cible(s)" + (hits.Count > 0 ? ", d'abord : " + what : "") + ".");
        }

        private static string PathOf(GameObject g)
        {
            if (g == null) return "?";
            var parts = new List<string>();
            for (Transform t = g.transform; t != null && parts.Count < 4; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        // 0.7.1 : écran-filtre invisible juste derrière le menu. Il attrape les clics qui passeraient sinon à la
        // barre du jeu (vue des blessures au test M). Aucun événement : un clic dessus ne fait rien.
        private void MakeBlocker()
        {
            blocker = new GameObject("CUSandbox.SpawnMenuBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blocker.transform.SetParent(Root.transform.parent, false);
            var rt = blocker.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(10000f, 10000f);
            Image img = blocker.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            blocker.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            blocker.SetActive(false);
        }

        private bool Setup()
        {
            Transform p = Root.transform;
            // 0.8.2d : d'autres mods ajoutent des éléments au panneau de craft (QoL Unknown : 18 au lieu de 16, test K1
            // du 05/12). On les retire de NOTRE copie seulement (le vrai craft n'est pas touché) ; les vérifications
            // qui suivent restent strictes (les 16 éléments du jeu, dans l'ordre, puis aucun lien restant vers le jeu).
            var ajoutes = new List<string>();
            for (int i = p.childCount - 1; i >= 0; i--)
            {
                Transform c = p.GetChild(i);
                if (Array.IndexOf(ExpectedChildren, c.name) >= 0) continue;
                ajoutes.Add(c.name);
                Object.DestroyImmediate(c.gameObject);
            }
            if (ajoutes.Count > 0)
            {
                ajoutes.Reverse();
                Plugin.Note("menu : " + ajoutes.Count + " élément(s) ajouté(s) par un autre mod, retiré(s) de la copie : " + string.Join(", ", ajoutes) + ".");
            }
            if (p.childCount != ExpectedChildren.Length)
            {
                Plugin.Note("menu : le panneau a " + p.childCount + " enfants (attendu " + ExpectedChildren.Length + ") ; menu non créé.");
                return false;
            }
            for (int i = 0; i < ExpectedChildren.Length; i++)
            {
                if (p.GetChild(i).name != ExpectedChildren[i])
                {
                    Plugin.Note("menu : enfant " + i + " « " + p.GetChild(i).name + " » (attendu « " + ExpectedChildren[i] + " ») ; menu non créé.");
                    return false;
                }
            }

            // 1. Les UILocalizer réécriraient nos textes à leur premier affichage (UILocalizer.cs:10-19).
            foreach (UILocalizer l in Root.GetComponentsInChildren<UILocalizer>(true)) Object.DestroyImmediate(l);

            // 2. Événements neufs : remplacer l'objet événement efface aussi les liens posés dans la scène.
            foreach (Button b in Root.GetComponentsInChildren<Button>(true)) b.onClick = new Button.ButtonClickedEvent();
            foreach (TMP_InputField f in Root.GetComponentsInChildren<TMP_InputField>(true))
            {
                f.onValueChanged = new TMP_InputField.OnChangeEvent();
                f.onEndEdit = new TMP_InputField.SubmitEvent();
                f.onSubmit = new TMP_InputField.SubmitEvent();
                f.onSelect = new TMP_InputField.SelectionEvent();
                f.onDeselect = new TMP_InputField.SelectionEvent();
            }
            // Les bulles copiées ne lisent plus la traduction du jeu (UITooltip.cs:18-25) : on écrit les nôtres.
            foreach (UITooltip t in Root.GetComponentsInChildren<UITooltip>(true)) SetTip(t, "", "");

            // 3. Les lignes de recettes copiées.
            ScrollRect sr = p.GetChild(3).GetComponent<ScrollRect>();
            scroll = sr;
            content = sr != null ? sr.content : p.GetChild(3).GetChild(0).GetChild(0) as RectTransform;
            if (content == null) { Plugin.Note("menu : liste introuvable ; menu non créé."); return false; }
            int copied = content.childCount;
            for (int i = content.childCount - 1; i >= 0; i--) Object.DestroyImmediate(content.GetChild(i).gameObject);

            // 4. Masqués : retour en haut, épingle.
            p.GetChild(13).gameObject.SetActive(false);
            p.GetChild(14).gameObject.SetActive(false);

            // 5. Recherche et croix.
            search = p.GetChild(4).GetComponent<TMP_InputField>();
            search.text = "";
            if (search.placeholder is TMP_Text ph) ph.text = Textes.T("menu_search");
            search.onValueChanged.AddListener(_ => ApplyFilter(true));
            clearButton = p.GetChild(12).gameObject;
            clearButton.GetComponent<Button>().onClick.AddListener(() => search.text = "");

            // 6. Détail.
            title = p.GetChild(5).GetComponent<TMP_Text>();
            resultImage = p.GetChild(6).GetComponent<Image>();
            resultButton = p.GetChild(6).GetComponent<Button>();
            resultButton.onClick.AddListener(DoAction);
            SetTip(p.GetChild(6).GetComponent<UITooltip>(), Textes.T("menu_spawn"), "");
            filler1 = p.GetChild(7).GetComponent<TMP_Text>();
            description = p.GetChild(8).GetComponent<TMP_Text>();
            SetupDescription();
            filler2 = p.GetChild(9).GetComponent<TMP_Text>();
            tip = p.GetChild(11).GetComponent<TMP_Text>();
            if (filler1 != null) filler1.text = Textes.T("menu_description");
            if (filler2 != null) filler2.text = Textes.T("menu_amount");
            if (tip != null)
            {
                tip.text = Textes.T("menu_click_picture");
                tip.color = Color.white;
            }

            // 7. Quantité : 3 boutons à la place de RecipeInfo (n° 10).
            RectTransform info = p.GetChild(10) as RectTransform;
            info.gameObject.SetActive(false);
            for (int q = 0; q < Quantities.Length; q++)
            {
                GameObject box = Utils.Create("Special/RecipeBox", p);
                if (box == null) { Plugin.Note("menu : prefab Special/RecipeBox introuvable ; menu non créé."); return false; }
                box.name = "Quantity" + Quantities[q];
                var rt = box.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(150f, 54f);
                rt.anchoredPosition = new Vector2(info.anchoredPosition.x + (q - 1) * 170f, info.anchoredPosition.y);
                TMP_Text label = box.transform.GetChild(0).GetComponent<TMP_Text>();
                label.text = "x" + Quantities[q];
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                var lrt = label.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = lrt.offsetMax = Vector2.zero;
                box.transform.GetChild(1).gameObject.SetActive(false);
                box.transform.GetChild(2).gameObject.SetActive(false);
                int qi = q;
                Button qb = box.GetComponent<Button>();
                qb.onClick = new Button.ButtonClickedEvent();
                qb.onClick.AddListener(() => SetQuantity(qi));
                quantityImages.Add(box.GetComponent<Image>());
                quantityLabels.Add(label);
            }

            // 7 bis. 0.7.3 : un bouton propre à l'onglet (« Retirer mes ennemis »), à la place de la consigne n° 11.
            {
                RectTransform tipRt = p.GetChild(11) as RectTransform;
                GameObject box = Utils.Create("Special/RecipeBox", p);
                if (box == null) { Plugin.Note("menu : prefab Special/RecipeBox introuvable ; menu non créé."); return false; }
                box.name = "ExtraAction";
                var rt = box.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(420f, 46f);
                rt.anchoredPosition = new Vector2(tipRt.anchoredPosition.x, tipRt.anchoredPosition.y);
                extraText = box.transform.GetChild(0).GetComponent<TMP_Text>();
                extraText.alignment = TextAlignmentOptions.Center;
                extraText.color = Color.white;
                var lrt = extraText.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = lrt.offsetMax = Vector2.zero;
                box.transform.GetChild(1).gameObject.SetActive(false);
                box.transform.GetChild(2).gameObject.SetActive(false);
                Button xb = box.GetComponent<Button>();
                xb.onClick = new Button.ButtonClickedEvent();
                xb.onClick.AddListener(() =>
                {
                    Action a = tabs[currentTab].ExtraAction;
                    if (a == null) return;
                    cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
                    a();
                });
                box.SetActive(false);
                extraButton = box;
            }

            // 8. 0.7.1 : grands onglets = une copie de la rangée d'onglets (déjà sans lien), au-dessus du panneau.
            //    La rangée d'origine garde les icônes du craft et sert de sous-filtres (onglet Objets).
            //    La copie est descendue de 32 pour que la nouvelle rangée reste dans l'écran (973 + 55 > 1080 / 2).
            var prt = (RectTransform)p;
            prt.anchoredPosition = new Vector2(prt.anchoredPosition.x, prt.anchoredPosition.y - 32f);
            Transform cats = p.GetChild(15);
            var crt = (RectTransform)cats;
            GameObject main = Object.Instantiate(cats.gameObject, p);
            main.name = "MainTabs";
            var mrt = main.GetComponent<RectTransform>();
            mrt.anchoredPosition = new Vector2(crt.anchoredPosition.x, prt.rect.height / 2f + 31f);
            var imgs = new List<Image>();
            var btns = new List<Button>();
            var icons = new List<Image>();
            for (int i = 0; i < main.transform.childCount; i++)
            {
                GameObject c = main.transform.GetChild(i).gameObject;
                if (i >= tabs.Count) { c.SetActive(false); continue; }
                int ti = i;
                Button b = c.GetComponent<Button>();
                b.onClick = new Button.ButtonClickedEvent();
                b.onClick.AddListener(() => SelectTab(ti, true));
                SetTip(c.GetComponent<UITooltip>() ?? c.AddComponent<UITooltip>(), tabs[i].Name, "");
                imgs.Add(c.GetComponent<Image>());
                btns.Add(b);
                Transform iconT = c.transform.Find("Icon") ?? (c.transform.childCount > 0 ? c.transform.GetChild(0) : null);
                Image icon = iconT != null ? iconT.GetComponent<Image>() : null;
                icons.Add(icon);
                if (icon != null && tabs[i].Icon != null)
                {
                    icon.sprite = tabs[i].Icon;
                    icon.color = Color.white;
                    icon.preserveAspect = true;
                    icon.rectTransform.sizeDelta = Fit(tabs[i].Icon, 40f, 3f);
                }
            }
            tabImages = imgs.ToArray();
            tabButtons = btns.ToArray();
            tabIcons = icons.ToArray();

            filterRow = cats.gameObject;
            var fimgs = new List<Image>();
            var ftips = new List<UITooltip>();
            for (int i = 0; i < cats.childCount; i++)
            {
                GameObject c = cats.GetChild(i).gameObject;
                int fi = i;
                c.GetComponent<Button>().onClick.AddListener(() => SelectFilter(fi, true));
                fimgs.Add(c.GetComponent<Image>());
                ftips.Add(c.GetComponent<UITooltip>() ?? c.AddComponent<UITooltip>());
            }
            filterImages = fimgs.ToArray();
            filterTips = ftips.ToArray();
            // 0.7.4 : icônes d'origine (celles du craft), remises quand l'onglet n'a pas les siennes.
            filterIconImgs = new Image[cats.childCount];
            filterIconOrig = new Sprite[cats.childCount];
            filterIconOrigSize = new Vector2[cats.childCount];
            for (int i = 0; i < cats.childCount; i++)
            {
                Transform c = cats.GetChild(i);
                Transform it = c.Find("Icon") ?? (c.childCount > 0 ? c.GetChild(0) : null);
                Image im = it != null ? it.GetComponent<Image>() : null;
                filterIconImgs[i] = im;
                if (im != null) { filterIconOrig[i] = im.sprite; filterIconOrigSize[i] = im.rectTransform.sizeDelta; }
            }

            // 9. Lignes : créées une seule fois par onglet.
            for (int t = 0; t < tabs.Count; t++)
            {
                var list = new List<GameObject>();
                for (int i = 0; i < tabs[t].Entries.Count; i++) list.Add(MakeRow(tabs[t].Entries[i], i));
                rows.Add(list);
            }

            CheckDescriptions(); // 0.7.5b

            // 10. Contrôle : plus aucun lien posé dans la scène dans toute la copie.
            int links = PersistentLinks(Root);
            Plugin.Diag("menu « " + Root.name + " » : copie du panneau de craft ; " + copied + " lignes de recettes copiées supprimées ; " +
                        tabs.Count + " onglets ; liens restants : " + links + ".");
            if (links != 0)
            {
                Plugin.Note("menu : " + links + " lien(s) du jeu encore présent(s) dans la copie ; menu non créé (le vrai craft n'est pas touché).");
                return false;
            }

            SetQuantity(0, false);
            SelectTab(0, false);
            return true;
        }

        private GameObject MakeRow(Entry e, int index)
        {
            GameObject row = Utils.Create("Special/RecipeBox", content);
            row.name = "Row " + e.Id;
            var name = row.transform.GetChild(0).GetComponent<TextMeshProUGUI>();
            name.text = e.Name;
            name.color = Color.white;
            row.transform.GetChild(1).GetComponent<TextMeshProUGUI>().text = "";
            Image icon = row.transform.GetChild(2).GetComponent<Image>();
            if (e.Sprite != null)
            {
                icon.sprite = e.Sprite;
                icon.color = e.Color;
                icon.rectTransform.sizeDelta = Fit(e.Sprite, 42f, 3f); // 0.7.3 : d'après la zone du sprite (les créatures sont grandes)
            }
            else
            {
                icon.enabled = false;
            }
            row.GetComponent<Image>().color = Color.white;
            Button b = row.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(() => Select(index, true));
            SetTip(row.GetComponent<UITooltip>() ?? row.AddComponent<UITooltip>(), e.Search, e.Description ?? "");
            row.SetActive(false);
            return row;
        }

        // ------------------------------------------------------------------ ouverture

        internal void Open()
        {
            if (blocker != null)
            {
                blocker.SetActive(true);
                blocker.transform.SetAsLastSibling();
            }
            Root.SetActive(true);
            Root.transform.SetAsLastSibling();
            // Le tri forcé est remis à l'activation (un Canvas imbriqué peut le perdre tant qu'il est inactif).
            AddLayer(blocker, LayerOrder - 1);
            AddLayer(Root, LayerOrder);
            Root.transform.localScale = Vector3.one * 0.1f;
            TooltipFront(true);
            cam.PlayUISound(PlayerCamera.UISoundType.Click);
        }

        // 0.8.4 (idée 4 de heuryus) : la bulle d'aide du jeu (une seule, GlobalDark.tooltipRect, remplie par
        // GlobalDark.HandleTooltip, GlobalDark.cs:150-175) était dessinée derrière notre menu (LayerOrder).
        // Menu ouvert : sa propre couche juste devant (LayerOrder + 1), SANS GraphicRaycaster (elle suit la souris :
        // elle prendrait les clics et sa propre infobulle). Menu fermé : remise exacte comme avant.
        // Champs statiques : le menu peut être reconstruit (nouvelle scène) sans être passé par Close.
        private static Canvas tipCanvas;
        private static bool tipCanvasAdded, tipOldOverride;
        private static int tipOldOrder;

        private static void TooltipFront(bool on)
        {
            try
            {
                if (on)
                {
                    if (tipCanvas != null) { KeepTooltipFront(); return; }
                    GlobalDark gd = GlobalDark.main;
                    if (gd == null || gd.tooltipRect == null) return;
                    GameObject g = gd.tooltipRect.gameObject;
                    tipCanvas = g.GetComponent<Canvas>();
                    tipCanvasAdded = tipCanvas == null;
                    if (tipCanvasAdded) tipCanvas = g.AddComponent<Canvas>();
                    else { tipOldOverride = tipCanvas.overrideSorting; tipOldOrder = tipCanvas.sortingOrder; }
                    KeepTooltipFront();
                    Plugin.Diag("bulle d'aide : devant le menu (" + (tipCanvasAdded ? "couche ajoutée" : "couche existante réglée") + ").");
                }
                else
                {
                    if (tipCanvas == null) return;
                    if (tipCanvasAdded) Object.Destroy(tipCanvas);
                    else { tipCanvas.overrideSorting = tipOldOverride; tipCanvas.sortingOrder = tipOldOrder; }
                    tipCanvas = null;
                    Plugin.Diag("bulle d'aide : ordre d'affichage remis comme avant.");
                }
            }
            catch (Exception e)
            {
                tipCanvas = null;
                Plugin.Warn("bulle d'aide : erreur (" + e.Message + ") ; le menu continue sans elle.");
            }
        }

        // La bulle est souvent désactivée puis réactivée par le jeu : un Canvas imbriqué peut perdre son tri forcé.
        private static void KeepTooltipFront()
        {
            if (tipCanvas == null) return;
            if (!tipCanvas.overrideSorting) tipCanvas.overrideSorting = true;
            if (tipCanvas.sortingOrder != LayerOrder + 1) tipCanvas.sortingOrder = LayerOrder + 1;
        }

        internal void Close(bool sound = true)
        {
            TooltipFront(false);
            if (!IsOpen) return;
            if (search != null) search.DeactivateInputField();
            Root.SetActive(false);
            if (blocker != null) blocker.SetActive(false);
            if (sound) cam.PlayUISound(PlayerCamera.UISoundType.Close);
        }

        // Appelé chaque image tant que le menu est ouvert (même effet que PlayerCamera.LateUpdate, :3239).
        internal void Tick()
        {
            if (!IsOpen) return;
            KeepTooltipFront(); // 0.8.4
            LogClick();
            Root.transform.localScale = Vector3.Lerp(Root.transform.localScale, Vector3.one, Time.unscaledDeltaTime * 8f);
            if (clearButton != null) clearButton.SetActive(!string.IsNullOrEmpty(search.text));
            Func<string> label = tabs[currentTab].ExtraLabel;
            if (extraText != null && label != null)
            {
                string s = label();
                if (extraText.text != s) extraText.text = s;
            }
        }

        internal bool SearchFocused => search != null && search.isFocused;

        // 0.7.3b : garde l'écran-filtre actif menu fermé (mode placement : les clics ne vont pas à la barre du jeu).
        internal void SetBlocker(bool on)
        {
            if (blocker == null) return;
            blocker.SetActive(on);
            if (on)
            {
                blocker.transform.SetAsLastSibling();
                AddLayer(blocker, LayerOrder - 1);
            }
        }

        // ------------------------------------------------------------------ onglets, liste, détail

        // 0.8.3 : t >= 0 impose cet onglet (les autres grisés, non cliquables) ; -1 libère. Appelé à chaque image.
        internal void LockToTab(int t)
        {
            if (t == lockedTab) return;
            lockedTab = t;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                bool on = t < 0 || i == t;
                if (tabButtons[i] != null) tabButtons[i].interactable = on;
                if (tabIcons[i] == null) continue;
                Color c = tabIcons[i].color;
                c.a = on ? 1f : 0.3f;
                tabIcons[i].color = c;
            }
            if (t >= 0 && t < tabs.Count && currentTab != t) SelectTab(t, false);
        }

        private void SelectTab(int t, bool sound)
        {
            if (lockedTab >= 0 && t != lockedTab) return;
            for (int i = 0; i < rows.Count; i++)
                if (i != t) foreach (GameObject r in rows[i]) r.SetActive(false);
            currentTab = t;
            for (int i = 0; i < tabImages.Length; i++)
                if (tabImages[i] != null) tabImages[i].sprite = i == t ? cam.darkenedUiNano : cam.uiNano;
            string[] names = tabs[t].FilterNames;
            if (filterRow != null) filterRow.SetActive(names != null);
            if (names != null)
                for (int i = 0; i < filterTips.Length; i++) SetTip(filterTips[i], i < names.Length ? names[i] : "", "");
            Sprite[] icons = tabs[t].FilterIcons;
            for (int i = 0; i < filterIconImgs.Length; i++)
            {
                Image im = filterIconImgs[i];
                if (im == null) continue;
                Sprite s = icons != null && i < icons.Length ? icons[i] : null;
                if (s != null) { im.sprite = s; im.preserveAspect = true; im.rectTransform.sizeDelta = Fit(s, 28f, 3f); }
                else { im.sprite = filterIconOrig[i]; im.rectTransform.sizeDelta = filterIconOrigSize[i]; }
            }
            selected = -1;
            // 0.7.3 : quantités et bouton propres à l'onglet.
            int[] q = QuantitiesOf(tabs[t]);
            for (int i = 0; i < quantityLabels.Count; i++)
                if (quantityLabels[i] != null) quantityLabels[i].text = i < q.Length ? "x" + q[i] : "";
            SetQuantity(0, false);
            for (int i = 0; i < quantityImages.Count; i++)
                if (quantityImages[i] != null) quantityImages[i].gameObject.SetActive(!tabs[t].NoQuantity);
            if (extraButton != null) extraButton.SetActive(tabs[t].ExtraAction != null);
            if (sound) cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
            SelectFilter(0, false);
        }

        private static int[] QuantitiesOf(Tab tab) =>
            tab.Quantities != null && tab.Quantities.Length >= 3 ? tab.Quantities : Quantities;

        // 0.7.1 : sous-filtre (0 = Tout). Même rendu que SetRecipeCategory (PlayerCamera.cs:545-568).
        private void SelectFilter(int f, bool sound)
        {
            currentFilter = f;
            for (int i = 0; i < filterImages.Length; i++)
                if (filterImages[i] != null) filterImages[i].sprite = i == f ? cam.darkenedUiNano : cam.uiNano;
            if (sound) cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
            ApplyFilter(true);
        }

        private void ApplyFilter(bool toTop)
        {
            string f = Normalize(search != null ? search.text : "");
            List<GameObject> list = rows[currentTab];
            List<Entry> entries = tabs[currentTab].Entries;
            int shown = 0;
            for (int i = 0; i < list.Count; i++)
            {
                // Recherche remplie : tout l'onglet, comme le vrai craft (PlayerCamera.cs:684-691) ; sinon le sous-filtre.
                bool ok = f.Length > 0
                    ? Normalize(entries[i].Search).Contains(f)
                    : currentFilter == 0 || tabs[currentTab].FilterNames == null || entries[i].Filter == currentFilter;
                list[i].SetActive(ok);
                if (ok)
                {
                    list[i].GetComponent<RectTransform>().anchoredPosition = new Vector2(-9f, -shown * 64f);
                    shown++;
                }
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, shown * 64f);
            if (toTop && scroll != null) scroll.verticalNormalizedPosition = 1f;
            if (selected >= 0 && !list[selected].activeSelf) selected = -1;
            RefreshDetail();
        }

        private void Select(int index, bool sound)
        {
            selected = index;
            if (sound) cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
            RefreshDetail();
        }

        private void SetQuantity(int qi, bool sound = true)
        {
            quantityIndex = qi;
            for (int i = 0; i < quantityImages.Count; i++)
                if (quantityImages[i] != null) quantityImages[i].color = i == qi ? Color.white : Grey;
            if (sound) cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
        }

        // 0.8.2 : après une bascule de l'onglet Joueur (la fiche change d'état).
        internal void Refresh() => RefreshDetail();

        private void RefreshDetail()
        {
            Tab tab = tabs[currentTab];
            List<GameObject> list = rows[currentTab];
            for (int i = 0; i < list.Count; i++) list[i].GetComponent<Image>().color = i == selected ? Picked : Color.white;

            Entry e = selected >= 0 ? tab.Entries[selected] : null;
            if (tab.Entries.Count == 0) title.text = Textes.T("menu_soon");
            else title.text = e != null ? e.Name : Textes.T("menu_pick");

            if (e != null && e.Sprite != null)
            {
                resultImage.enabled = true;
                resultImage.sprite = e.Sprite;
                resultImage.color = e.Color;
                resultImage.rectTransform.sizeDelta = Fit(e.Sprite, 150f, 12f);
            }
            else
            {
                resultImage.enabled = false;
            }
            resultButton.interactable = e != null;
            if (description != null) description.text = DetailText(e);
            if (tip != null) tip.gameObject.SetActive(e != null && tab.ExtraAction == null);
        }

        private void DoAction()
        {
            Tab tab = tabs[currentTab];
            if (selected < 0 || selected >= tab.Entries.Count) return;
            int[] q = QuantitiesOf(tab);
            onAction(tab.Entries[selected], q[Mathf.Clamp(quantityIndex, 0, q.Length - 1)]);
        }

        // ------------------------------------------------------------------ outils

        private static void SetTip(UITooltip t, string name, string desc)
        {
            if (t == null) return;
            t.skipLocale = true;
            t.localeName = "";
            t.localeDesc = "";
            t.tipName = name;
            t.tipDesc = desc;
        }

        // Taille d'une icône d'après la zone du sprite (pas la texture entière), dans un carré de « box »,
        // sans dépasser « maxScale » unités par pixel.
        private static string DetailText(Entry e) => e == null ? "" :
            (e.Description ?? "") + (string.IsNullOrEmpty(e.Info) ? "" : "\n\n<color=#888888>" + e.Info + "</color>");

        // 0.7.5b : la copie du craft coupait les descriptions longues par « … ». On passe à la ligne, et le texte
        // rétrécit (jusqu'à 70 % de sa taille) s'il reste trop long. Jamais de « … » : en dernier recours, il déborde.
        private void SetupDescription()
        {
            if (description == null) return;
            RectTransform rt = description.rectTransform;
            Plugin.Diag("description : réglage du jeu : taille " + description.fontSize.ToString("0.#") + ", retour à la ligne " +
                        (description.enableWordWrapping ? "oui" : "non") + ", débordement " + description.overflowMode +
                        ", taille auto " + (description.enableAutoSizing ? "oui" : "non") + ", cadre " +
                        rt.rect.width.ToString("0") + " x " + rt.rect.height.ToString("0") + ".");
            float size = description.fontSize;
            description.enableWordWrapping = true;
            description.overflowMode = TextOverflowModes.Overflow;
            description.fontSizeMax = size;
            description.fontSizeMin = size * 0.7f;
            description.enableAutoSizing = true;
        }

        // 0.7.5b : chaque fiche est essayée une fois dans le cadre ; le journal donne la plus longue, la plus petite
        // taille de texte utilisée, et les fiches qui dépassent encore.
        private void CheckDescriptions()
        {
            if (description == null) return;
            try
            {
                float frame = description.rectTransform.rect.height, minSize = float.MaxValue;
                string longest = null, smallest = null;
                int longestLen = -1, checkedCount = 0;
                var over = new List<string>();
                foreach (Tab t in tabs)
                    foreach (Entry e in t.Entries)
                    {
                        string text = DetailText(e);
                        description.text = text;
                        description.ForceMeshUpdate(true, true);
                        checkedCount++;
                        int len = Clean(text).Length;
                        if (len > longestLen) { longestLen = len; longest = e.Id; }
                        if (description.fontSize < minSize) { minSize = description.fontSize; smallest = e.Id; }
                        if (description.textBounds.size.y > frame + 0.5f) over.Add(e.Id);
                    }
                description.text = "";
                // 0.8.1 : fiches essayées dans la langue active ; un dépassement devient un avertissement.
                if (over.Count > 0)
                    Plugin.Warn("descriptions (" + Textes.Langue + ") : " + over.Count + " fiche(s) dépassent du cadre : " +
                                string.Join(", ", over.Take(10)) + (over.Count > 10 ? "…" : "") + ".");
                Textes.EssayerPolice(description.font as TMP_FontAsset, "menu F3");
                Plugin.Diag("descriptions (" + Textes.Langue + ") : " + checkedCount + " fiches essayées ; la plus longue : " + longest + " (" + longestLen +
                            " caractères) ; plus petite taille utilisée : " + minSize.ToString("0.#") + " (" + smallest + ") ; " +
                            (over.Count == 0 ? "aucune ne dépasse du cadre." :
                             over.Count + " dépassent encore : " + string.Join(", ", over.Take(10)) + (over.Count > 10 ? "…" : "") + "."));
            }
            catch (Exception ex)
            {
                Plugin.Note("descriptions : essai impossible (" + ex.GetType().Name + " : " + ex.Message + ").");
            }
        }

        private static Vector2 Fit(Sprite s, float box, float maxScale)
        {
            Rect r = s.rect;
            if (r.width <= 0f || r.height <= 0f) return new Vector2(box, box);
            float k = Mathf.Min(box / r.width, box / r.height, maxScale);
            return new Vector2(r.width * k, r.height * k);
        }

        private static readonly Regex Tags = new Regex("<[^>]*>");

        // Sans balises, sans accents, en minuscules.
        internal static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = Tags.Replace(s, "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant().Trim();
        }

        internal static string Clean(string s) => s == null ? "" : Tags.Replace(s, "").Trim();

        // Nombre de liens posés dans la scène (persistants) dans tous les événements de tous les composants.
        internal static int PersistentLinks(GameObject root)
        {
            int n = 0;
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                for (Type ty = mb.GetType(); ty != null && ty != typeof(MonoBehaviour); ty = ty.BaseType)
                {
                    foreach (FieldInfo f in ty.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (!typeof(UnityEventBase).IsAssignableFrom(f.FieldType)) continue;
                        if (f.GetValue(mb) is UnityEventBase ev) n += ev.GetPersistentEventCount();
                    }
                }
            }
            return n;
        }
    }
}
