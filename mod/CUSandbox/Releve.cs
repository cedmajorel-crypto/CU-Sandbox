using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CUSandbox
{
    // 0.7.0-releve : relevés T1 / T2 / liste des objets, avant de construire le menu d'apparition (étude :
    // rapports\2026-11-29_etude_menu_craft.md). LECTURE SEULE : aucun Instantiate, aucun SetActive, aucune écriture
    // hors du journal BepInEx. Chaque relevé est écrit une seule fois par lancement du jeu.
    //   T2a : premier menu principal, 3 s après PreRunScript.Start (sprites, polices, prefabs Special/RecipeBox…).
    //   T1  : en session sandbox, quand le joueur ouvre le vrai menu de craft (hiérarchie, liens, images, géométrie).
    //   OBJ : en session sandbox, 3 s après la fin de génération (ce que « spawn » sait créer).
    //   T2b : au retour au menu après T1 (les images du panneau sont-elles encore chargées ?).
    [HarmonyPatch(typeof(PreRunScript), "Start")]
    internal static class ReleveMenuPatch
    {
        private static void Postfix() => Releve.MenuSeenAt = Time.realtimeSinceStartup;
    }

    internal class ReleveWatcher : MonoBehaviour
    {
        private bool wasGenerating;
        private float itemsTimer = -1f;
        private float openTime;

        private void Update()
        {
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                Plugin.Diag("relevé : erreur inattendue (" + e.GetType().Name + " : " + e.Message + ").");
                enabled = false; // un relevé ne doit jamais gêner le jeu
            }
        }

        private void Tick()
        {
            if (Releve.MenuSeenAt >= 0f && Time.realtimeSinceStartup - Releve.MenuSeenAt > 3f)
            {
                Releve.MenuSeenAt = -1f;
                if (!Releve.T2aDone) Releve.RunT2a();
                else if (Releve.T1Done && !Releve.T2bDone) Releve.RunT2b();
            }

            WorldGeneration world = WorldGeneration.world;
            if (world == null || !SandboxSession.Active)
            {
                wasGenerating = false;
                itemsTimer = -1f;
                openTime = 0f;
                return;
            }

            bool generating = world.generatingWorld;
            if (wasGenerating && !generating && !Releve.ItemsDone) itemsTimer = 3f;
            wasGenerating = generating;
            if (itemsTimer > 0f)
            {
                itemsTimer -= Time.unscaledDeltaTime;
                if (itemsTimer <= 0f) Releve.RunItems();
            }

            if (Releve.T1Done || generating) return;
            PlayerCamera cam = PlayerCamera.main;
            GameObject panel = cam != null ? cam.craftingPanel : null;
            if (panel == null || !panel.activeInHierarchy)
            {
                openTime = 0f;
                return;
            }
            // Le panneau s'ouvre en zoom (0,1 → 1, PlayerCamera.LateUpdate) : on attend qu'il soit à taille réelle.
            openTime += Time.unscaledDeltaTime;
            if ((panel.transform.localScale.x >= 0.98f && openTime > 0.6f) || openTime > 2.5f) Releve.RunT1(cam);
        }
    }

    internal static class Releve
    {
        internal static float MenuSeenAt = -1f;
        internal static bool T2aDone, T1Done, T2bDone, ItemsDone;

        // Noms des sprites chargés au PREMIER menu (avant toute scène de jeu), et ceux vus dans le panneau (T1).
        private static HashSet<string> menuSprites;
        private static readonly HashSet<Sprite> panelSprites = new HashSet<Sprite>();

        private const int MaxNodes = 600;
        private static int nodes;

        private static void W(string tag, string msg) => Plugin.Diag("relevé " + tag + " | " + msg);

        // ---------------------------------------------------------------- T2a : menu principal

        internal static void RunT2a()
        {
            T2aDone = true;
            W("T2", "début (menu principal, écran " + Screen.width + "x" + Screen.height + ").");
            try
            {
                Sprite[] sprites = Resources.FindObjectsOfTypeAll<Sprite>();
                menuSprites = new HashSet<string>(sprites.Where(s => s != null).Select(s => s.name));
                W("T2", "sprites chargés en mémoire : " + sprites.Length + " (" + menuSprites.Count + " noms différents).");

                string[] keys = { "ui", "nano", "panel", "frame", "border", "button", "tab", "box", "window", "background", "slot", "craft", "recipe" };
                var hits = sprites.Where(s => s != null && keys.Any(k => s.name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0))
                                  .GroupBy(s => s.name).Select(g => g.First()).OrderBy(s => s.name).ToList();
                W("T2", "sprites dont le nom évoque l'interface : " + hits.Count + (hits.Count > 200 ? " (200 premiers)" : "") + ".");
                foreach (Sprite s in hits.Take(200)) W("T2", "sprite " + SpriteInfo(s));

                foreach (string want in new[] { "uiNano", "darkenedUiNano" })
                    W("T2", "sprite « " + want + " » au menu : " + (menuSprites.Contains(want) ? "OUI" : "non") +
                            " ; Resources.Load par nom : " + (Resources.Load<Sprite>(want) != null ? "oui" : "non") + ".");

                var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f => f != null).Select(f => f.name).Distinct().OrderBy(n => n);
                W("T2", "polices TMP chargées : " + string.Join(", ", fonts) + ".");

                W("T2", "Item.GlobalItems au menu : " + (Item.GlobalItems == null ? "absent (créé par WorldGeneration.Awake)" : Item.GlobalItems.Count + " entrées") + ".");

                foreach (string path in new[] { "Special/RecipeBox", "Special/RecipeItemPreview" })
                {
                    GameObject prefab = Resources.Load<GameObject>(path);
                    if (prefab == null)
                    {
                        W("T2", "prefab " + path + " : introuvable.");
                        continue;
                    }
                    W("T2", "prefab " + path + " (asset, non instancié) :");
                    nodes = 0;
                    Dump("T2", prefab.transform, "", 0, null, null, geometry: false);
                }
            }
            catch (Exception e)
            {
                W("T2", "illisible (" + e.GetType().Name + " : " + e.Message + ").");
            }
            W("T2", "fin.");
        }

        // ---------------------------------------------------------------- T1 : vrai panneau de craft, en session

        internal static void RunT1(PlayerCamera cam)
        {
            T1Done = true;
            GameObject panel = cam.craftingPanel;
            W("T1", "début (session sandbox, panneau ouvert, échelle " + panel.transform.localScale.x.ToString("0.00") +
                    ", écran " + Screen.width + "x" + Screen.height + ", PlayerCamera.uiScale " + SafeUiScale() + ").");
            try
            {
                Canvas canvas = panel.GetComponentInParent<Canvas>();
                Canvas root = canvas != null ? canvas.rootCanvas : null;
                if (root != null)
                {
                    CanvasScaler sc = root.GetComponent<CanvasScaler>();
                    W("T1", "canvas racine « " + root.name + " » : mode " + root.renderMode + ", scaleFactor " + root.scaleFactor.ToString("0.###") +
                            ", tri " + root.sortingOrder + ", caméra " + (root.worldCamera != null ? root.worldCamera.name : "aucune") +
                            (sc != null ? ", CanvasScaler " + sc.uiScaleMode + " réf " + sc.referenceResolution + " match " + sc.matchWidthOrHeight : ", pas de CanvasScaler") +
                            " ; chemin du panneau : " + PathFrom(root.transform, panel.transform) + ".");
                }

                // Champs d'inspecteur de PlayerCamera qui pointent dans le panneau.
                Transform p = panel.transform;
                Ref(p, "craftButton", cam.craftButton);
                Ref(p, "recipeFilterField", cam.recipeFilterField);
                Ref(p, "recipeListContent", cam.recipeListContent);
                Ref(p, "searchClearButton", cam.searchClearButton);
                Ref(p, "recipeScrollRect", cam.recipeScrollRect);
                Ref(p, "recipesBackToTopButton", cam.recipesBackToTopButton);
                Ref(p, "pinRecipeImage", cam.pinRecipeImage);
                Ref(p, "pinRecipeText", cam.pinRecipeText);
                if (cam.recipeCategorySelectImages != null)
                    for (int i = 0; i < cam.recipeCategorySelectImages.Length; i++) Ref(p, "recipeCategorySelectImages[" + i + "]", cam.recipeCategorySelectImages[i]);
                W("T1", "sprite uiNano = " + SpriteInfo(cam.uiNano) + " ; darkenedUiNano = " + SpriteInfo(cam.darkenedUiNano) + ".");
                if (cam.uiNano != null) panelSprites.Add(cam.uiNano);
                if (cam.darkenedUiNano != null) panelSprites.Add(cam.darkenedUiNano);

                nodes = 0;
                Transform list = cam.recipeListContent != null ? cam.recipeListContent.transform : null;
                Dump("T1", p, "", 0, list, root, geometry: true);

                // Les images du panneau étaient-elles déjà chargées au premier menu ?
                W("T1", "images différentes vues dans le panneau : " + panelSprites.Count + ".");
                foreach (Sprite s in panelSprites.OrderBy(s => s.name))
                    W("T1", "image " + SpriteInfo(s) + " ; chargée au 1er menu : " +
                            (menuSprites == null ? "inconnu (T2 pas fait)" : menuSprites.Contains(s.name) ? "OUI" : "non") +
                            " ; Resources.Load par nom : " + (Resources.Load<Sprite>(s.name) != null ? "oui" : "non") + ".");
            }
            catch (Exception e)
            {
                W("T1", "illisible (" + e.GetType().Name + " : " + e.Message + ").");
            }
            W("T1", "fin.");
        }

        internal static void RunT2b()
        {
            T2bDone = true;
            try
            {
                var now = new HashSet<string>(Resources.FindObjectsOfTypeAll<Sprite>().Where(s => s != null).Select(s => s.name));
                W("T2b", "retour au menu : " + panelSprites.Count + " images du panneau ; encore chargées : " +
                         panelSprites.Count(s => now.Contains(s.name)) + ".");
                foreach (Sprite s in panelSprites.OrderBy(s => s.name))
                    W("T2b", "image « " + s.name + " » : chargée au 1er menu " +
                             (menuSprites == null ? "?" : menuSprites.Contains(s.name) ? "OUI" : "non") +
                             ", chargée maintenant " + (now.Contains(s.name) ? "OUI" : "non") + ".");
            }
            catch (Exception e)
            {
                W("T2b", "illisible (" + e.GetType().Name + " : " + e.Message + ").");
            }
        }

        // ---------------------------------------------------------------- OBJ : ce que « spawn » sait créer

        internal static void RunItems()
        {
            ItemsDone = true;
            try
            {
                Dictionary<string, ItemInfo> global = Item.GlobalItems ?? new Dictionary<string, ItemInfo>();
                W("OBJ", "début. Item.GlobalItems : " + global.Count + " entrées ; par catégorie : " +
                         string.Join(", ", global.Values.GroupBy(v => v.category ?? "?").OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())) + ".");

                // Même filtre que la console (ConsoleScript.RegisterSpawnEntities) : prefabs de Resources avec Item ou BuildingEntity.
                GameObject[] all = Resources.LoadAll<GameObject>("");
                var spawnable = all.Where(g => g != null && (g.GetComponent<Item>() != null || g.GetComponent<BuildingEntity>() != null))
                                   .GroupBy(g => g.name).Select(g => g.First()).ToList();
                W("OBJ", "Resources : " + all.Length + " prefabs, dont " + spawnable.Count + " avec Item ou BuildingEntity (liste de spawn).");
                W("OBJ", "colonnes : id | type | catégorie | nom affiché | icône (sprite / texture) | spawn par id | dans GlobalItems | secret");

                var rows = new List<string[]>();
                foreach (GameObject g in spawnable)
                {
                    bool isItem = g.GetComponent<Item>() != null;
                    global.TryGetValue(g.name, out ItemInfo info);
                    string cat = info != null ? info.category ?? "?" : isItem ? "(item hors GlobalItems)" : "bâtiment";
                    string name = info != null && !string.IsNullOrEmpty(info.fullName) ? info.fullName
                                : SafeLocale(isItem, g.name);
                    SpriteRenderer sr = g.GetComponent<SpriteRenderer>() ?? g.GetComponentInChildren<SpriteRenderer>(true);
                    string icon = sr != null && sr.sprite != null ? sr.sprite.name + " / " + (sr.sprite.texture != null ? sr.sprite.texture.name : "?") : "aucune";
                    rows.Add(new[]
                    {
                        g.name, isItem ? "objet" : "bâtiment", cat, Clean(name), icon,
                        Resources.Load(g.name) != null ? "oui" : "NON", info != null ? "oui" : "non", JeuComplet.ObjetSecret(info) ? "oui" : "non",
                    });
                }
                foreach (string[] r in rows.OrderBy(r => r[1]).ThenBy(r => r[2]).ThenBy(r => r[0]))
                    W("OBJ", string.Join(" | ", r));

                var missing = global.Keys.Where(k => !spawnable.Any(g => g.name == k)).OrderBy(k => k).ToList();
                W("OBJ", "entrées de GlobalItems sans prefab de ce nom : " + missing.Count + (missing.Count > 0 ? " : " + string.Join(", ", missing) : "") + ".");
            }
            catch (Exception e)
            {
                W("OBJ", "illisible (" + e.GetType().Name + " : " + e.Message + ").");
            }
            W("OBJ", "fin.");
        }

        // ---------------------------------------------------------------- outils

        // Une ligne par élément : chemin (n° d'ordre:nom), actif, géométrie, composants, images, textes, liens.
        private static void Dump(string tag, Transform t, string path, int depth, Transform list, Canvas root, bool geometry)
        {
            if (nodes >= MaxNodes)
            {
                if (nodes++ == MaxNodes) W(tag, "… limite de " + MaxNodes + " éléments atteinte, suite non écrite.");
                return;
            }
            nodes++;
            string me = path.Length == 0 ? t.name : path + "/" + t.GetSiblingIndex() + ":" + t.name;
            var sb = new StringBuilder();
            sb.Append(me).Append(t.gameObject.activeSelf ? "" : " [inactif]");

            if (t is RectTransform rt)
            {
                sb.Append(" ; pos ").Append(V(rt.anchoredPosition)).Append(" taille ").Append(V(rt.rect.size))
                  .Append(" ancres ").Append(V(rt.anchorMin)).Append("-").Append(V(rt.anchorMax)).Append(" pivot ").Append(V(rt.pivot));
                if (rt.localScale != Vector3.one) sb.Append(" échelle ").Append(rt.localScale.x.ToString("0.##"));
                if (geometry && root != null && t.gameObject.activeInHierarchy)
                {
                    var c = new Vector3[4];
                    rt.GetWorldCorners(c);
                    Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                    Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
                    sb.Append(" écran ").Append(V(a)).Append("→").Append(V(b));
                }
            }

            var comps = t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).ToList();
            if (comps.Count > 0) sb.Append(" ; composants ").Append(string.Join(", ", comps.Select(c => c.GetType().Name)));

            foreach (Component c in comps)
            {
                if (c is Image img)
                {
                    sb.Append(" ; image ").Append(SpriteInfo(img.sprite)).Append(" couleur ").Append(Col(img.color)).Append(" type ").Append(img.type);
                    if (img.sprite != null) panelSpritesAdd(tag, img.sprite);
                }
                else if (c is RawImage raw)
                {
                    sb.Append(" ; rawimage ").Append(raw.texture != null ? raw.texture.name : "aucune");
                }
                else if (c is TMP_Text txt)
                {
                    sb.Append(" ; texte « ").Append(Short(txt.text, 50)).Append(" » police ").Append(txt.font != null ? txt.font.name : "?")
                      .Append(" taille ").Append(txt.fontSize.ToString("0.#")).Append(" couleur ").Append(Col(txt.color));
                }
                else if (c is Text legacy)
                {
                    sb.Append(" ; texte UI « ").Append(Short(legacy.text, 50)).Append(" » police ").Append(legacy.font != null ? legacy.font.name : "?");
                }
                else if (c is ScrollRect sr)
                {
                    sb.Append(" ; défilement contenu ").Append(sr.content != null ? sr.content.name : "?").Append(" vertical ").Append(sr.vertical);
                }
                if (c is MonoBehaviour mb) sb.Append(Links(mb));
            }
            W(tag, sb.ToString());

            int n = t.childCount;
            for (int i = 0; i < n; i++)
            {
                // Les lignes de la liste (RecipeBox créés par RefreshRecipeList) : 2 en détail, le reste compté.
                if (list != null && t == list && i >= 2)
                {
                    W(tag, me + " … et " + (n - 2) + " autres lignes de la liste (même modèle), non détaillées.");
                    break;
                }
                Dump(tag, t.GetChild(i), me, depth + 1, list, root, geometry);
            }
        }

        private static void panelSpritesAdd(string tag, Sprite s)
        {
            if (tag == "T1") panelSprites.Add(s);
        }

        // Liens des événements Unity : posés dans la scène (persistants, avec la méthode) et ajoutés par le code (nombre).
        private static readonly FieldInfo CallsField = typeof(UnityEventBase).GetField("m_Calls", BindingFlags.Instance | BindingFlags.NonPublic);

        private static string Links(MonoBehaviour mb)
        {
            var sb = new StringBuilder();
            if (mb is EventTrigger et && et.triggers != null)
                foreach (EventTrigger.Entry e in et.triggers) sb.Append(EventText(mb, "EventTrigger." + e.eventID, e.callback));

            for (Type ty = mb.GetType(); ty != null && ty != typeof(MonoBehaviour); ty = ty.BaseType)
            {
                foreach (FieldInfo f in ty.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(UnityEventBase).IsAssignableFrom(f.FieldType)) continue;
                    UnityEventBase ev;
                    try { ev = f.GetValue(mb) as UnityEventBase; }
                    catch { continue; }
                    if (ev != null) sb.Append(EventText(mb, f.Name, ev));
                }
            }
            return sb.ToString();
        }

        private static string EventText(MonoBehaviour mb, string field, UnityEventBase ev)
        {
            int persistent = ev.GetPersistentEventCount();
            int runtime = RuntimeCount(ev);
            if (persistent == 0 && runtime <= 0) return "";
            var parts = new List<string>();
            for (int i = 0; i < persistent; i++)
            {
                UnityEngine.Object target = ev.GetPersistentTarget(i);
                parts.Add((target != null ? target.GetType().Name + "(" + target.name + ")" : "null") + "." + ev.GetPersistentMethodName(i));
            }
            return " ; LIEN " + mb.GetType().Name + "." + field + " → scène [" + string.Join(", ", parts) + "]" +
                   " code " + (runtime < 0 ? "?" : runtime.ToString());
        }

        private static int RuntimeCount(UnityEventBase ev)
        {
            try
            {
                object calls = CallsField?.GetValue(ev);
                if (calls == null) return 0;
                FieldInfo rf = calls.GetType().GetField("m_RuntimeCalls", BindingFlags.Instance | BindingFlags.NonPublic);
                return rf?.GetValue(calls) is ICollection col ? col.Count : -1;
            }
            catch
            {
                return -1;
            }
        }

        private static void Ref(Transform panel, string field, Component c) => Ref(panel, field, c != null ? c.gameObject : null);

        private static void Ref(Transform panel, string field, GameObject g)
        {
            W("T1", "PlayerCamera." + field + " = " + (g == null ? "null" : PathFrom(panel, g.transform)) + ".");
        }

        private static string PathFrom(Transform from, Transform to)
        {
            var parts = new List<string>();
            for (Transform t = to; t != null; t = t.parent)
            {
                if (t == from) return from.name + (parts.Count > 0 ? "/" + string.Join("/", Enumerable.Reverse(parts)) : "");
                parts.Add(t.GetSiblingIndex() + ":" + t.name);
            }
            return "(hors du panneau) " + string.Join("/", Enumerable.Reverse(parts));
        }

        private static string SpriteInfo(Sprite s)
        {
            if (s == null) return "aucune";
            string tex = s.texture != null ? s.texture.name + " " + s.texture.width + "x" + s.texture.height : "?";
            return "« " + s.name + " » (texture " + tex + ", zone " + s.rect.width + "x" + s.rect.height +
                   (s.border != Vector4.zero ? ", bords 9 cases " + s.border : "") + ")";
        }

        private static string SafeLocale(bool item, string id)
        {
            try { return item ? Locale.GetItem(id) : Locale.GetBuilding(id); }
            catch { return "?"; }
        }

        private static string SafeUiScale()
        {
            try { return PlayerCamera.uiScale.ToString("0.###"); }
            catch { return "?"; }
        }

        private static readonly Regex Tags = new Regex("<[^>]*>");
        private static string Clean(string s) => s == null ? "" : Tags.Replace(s, "").Replace("|", "/").Trim();
        private static string Short(string s, int max)
        {
            if (s == null) return "";
            s = s.Replace("\n", "\\n").Replace("\r", "");
            return s.Length > max ? s.Substring(0, max) + "…" : s;
        }
        private static string V(Vector2 v) => "(" + v.x.ToString("0.#") + ";" + v.y.ToString("0.#") + ")";
        private static string Col(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
    }
}
