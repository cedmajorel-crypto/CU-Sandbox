using System;
using System.Collections.Generic;
using System.Linq;

namespace CUSandbox
{
    // SEULE source de ce que l'écran Sandbox propose. L'écran et le lancement ne lisent rien d'autre.
    //
    // 0.5 : tout est proposé (choix de heuryus, spoil annoncé sur la page du mod et dans le README).
    // Plus tard, option « anti-spoil » (NON implémentée) : filtrer ici, en LECTURE SEULE du registre :
    //   - personnage i >= 1 si PlayerPrefs.GetInt("wonchar" + (i - 1)) > 0  (même test que PreRunScript.cs:318) ;
    //   - couche n si n <= PlayerPrefs.GetInt("deepestlayer")             (écrit par WorldGeneration.cs:1443, :1453).
    internal static class SandboxContent
    {
        internal struct Character
        {
            internal int Id;      // 0 = Experiment, 1 = Milky, 2 = Dune (PlayerCamera.SpawnCharacter, :1113-1121)
            internal string Name; // nom traduit par le jeu
        }

        internal static List<Character> Characters()
        {
            var list = new List<Character>();
            for (int i = 0; i <= 2; i++) list.Add(new Character { Id = i, Name = CharacterName(i) });
            return list;
        }

        // 0.6.1 : la Salle (cours « bac à sable » du tutoriel, SandboxCourse), proposée avant les couches.
        // Numéro de lieu 0 sur l'écran ; elle n'a pas de couche (monde Tutorial).
        internal const int RoomPlace = 0;
        internal static string RoomName() => Textes.T("place_room");

        // 1.1.0d : dernière couche de la sandbox (numéro affiché). Jeu complet : 9. Démo : 5 (amountOfLayers = 5,
        // démo WorldGeneration.cs:263 ; après la couche 5, la démo repart en couche 2).
        internal static int MaxLayer => Edition.Demo ? 5 : 9;

        // Numéros de couche affichés (1 à MaxLayer) ; l'index du jeu est n - 1. Les index 9 à 11 sont spéciaux
        // (WorldGeneration.cs:454-462, :1199) et ne sont jamais proposés.
        internal static List<int> Layers()
        {
            var list = new List<int>();
            for (int n = 1; n <= MaxLayer; n++) list.Add(n);
            return list;
        }

        // Luminosité : réglage de partie « ambientlight » (none / enough / bright = 0 / 1 / 2 ;
        // intensité 0 / 0,12 / 0,4, WorldGeneration.UpdateAmbientLight, :1418-1432).
        // Posée seulement dans la copie des réglages que la sandbox donne au monde (MenuEntry.Launch).
        internal struct Light
        {
            internal int Value;
            internal string Name;
        }

        internal const int DefaultLight = 2; // Claire

        internal static List<Light> Lights() => new List<Light>
        {
            new Light { Value = 0, Name = Textes.T("light_dark") },
            new Light { Value = 1, Name = Textes.T("light_normal") },
            new Light { Value = 2, Name = Textes.T("light_bright") },
        };

        internal static string LightName(int value)
        {
            foreach (Light l in Lights())
                if (l.Value == value) return l.Name;
            return value.ToString();
        }

        // ---- 0.6.2 : cases d'apparition naturelle (vraies couches en solo seulement) ----
        // Tout coché = la vraie couche telle quelle. Les choix vivent en mémoire uniquement.
        internal struct Spawns
        {
            internal bool Creatures, Traps, Loot, Traders, Modifiers, Radiation;

            internal static Spawns All => new Spawns
            {
                Creatures = true, Traps = true, Loot = true, Traders = true, Modifiers = true, Radiation = true,
            };

            internal bool IsAll => Creatures && Traps && Loot && Traders && Modifiers && Radiation;

            internal string Describe() =>
                "créatures " + YesNo(Creatures) + ", pièges " + YesNo(Traps) + ", objets au sol " + YesNo(Loot) +
                ", marchands " + YesNo(Traders) + ", modificateurs " + YesNo(Modifiers) + ", radiation " + YesNo(Radiation);

            private static string YesNo(bool b) => b ? "oui" : "non";
        }

        internal enum SpawnCategory { None, Creature, Trap, Loot }

        // Libellés des 6 cases, dans l'ordre de l'écran.
        internal static string[] SpawnLabels() => new[]
        {
            Textes.T("spawn_creatures"),
            Textes.T("spawn_traps"),
            Textes.T("spawn_loot"),
            Textes.T("spawn_traders"),
            Textes.T("spawn_modifiers"),
            Textes.T("spawn_radiation"),
        };

        // Table nom de prefab → catégorie (WorldGeneration.WorldPlaceEntities, couches 1 à 9 ; plan 0.6.2 §2).
        // Comparée sans tenir compte des majuscules (« CaveTicks » et « caveticks »). Un nom absent est GARDÉ.
        // Restent toujours (décisions de heuryus du 29/11) : geyser d'eau, pop, browncap, corecrystal, stalactites,
        // frigiant, fungalibungali, plantes, lumières, cristaux, notes.
        private static readonly Dictionary<string, SpawnCategory> SpawnTable = BuildSpawnTable();

        private static Dictionary<string, SpawnCategory> BuildSpawnTable()
        {
            var t = new Dictionary<string, SpawnCategory>(StringComparer.OrdinalIgnoreCase);
            foreach (string n in new[]
            {
                "shadecrawler", "wallbiter", "thornbackyoung", "thornbackelder", "overgrowntick", "caveticks",
                "snowstrider", "laserdrone", "bloodsuckerden",
            }) t[n] = SpawnCategory.Creature;
            foreach (string n in new[]
            {
                "spikestabber", "sidestabber", "sidestabberflip", "barbedwirefence", "beartrap", "jumppad", "fan", "coil",
                "soundcannon", "landmine", "gunmine", "grabberplant", "grabbershroom", "mushroomdropper", "sawblade",
                "piston", "pistonleft", "pistonright", "icestalagmite", "spentfuel", "skullcrusher", "drillpod",
                "bananaplant", "lavageyser", "coldpuff", "turret", "ceilingturret",
            }) t[n] = SpawnCategory.Trap;
            foreach (string n in new[]
            {
                "medcrate", "containercrate", "foodbox", "corpse", "animalcorpse", "rag", "spaceheater",
                "bandage", "fleshchunk", "droppings",
            }) t[n] = SpawnCategory.Loot;
            return t;
        }

        // Catégorie d'un nom de prefab ou d'objet créé (« (Clone) » retiré).
        internal static SpawnCategory CategoryOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return SpawnCategory.None;
            const string clone = "(Clone)";
            if (name.EndsWith(clone, StringComparison.Ordinal)) name = name.Substring(0, name.Length - clone.Length);
            return SpawnTable.TryGetValue(name.Trim(), out SpawnCategory c) ? c : SpawnCategory.None;
        }

        internal static string CategoryName(SpawnCategory c) =>
            c == SpawnCategory.Creature ? "créature" : c == SpawnCategory.Trap ? "piège" : c == SpawnCategory.Loot ? "objet au sol" : "autre";

        // Vrai si la catégorie est décochée (donc à ne pas faire apparaître).
        internal static bool Removed(Spawns s, SpawnCategory c) =>
            (c == SpawnCategory.Creature && !s.Creatures) || (c == SpawnCategory.Trap && !s.Traps) ||
            (c == SpawnCategory.Loot && !s.Loot);

        private static readonly bool[] nameLogged = new bool[3];

        // Le jeu renvoie un nom décoré, par exemple [SAW-01] "Experiment" (journal de l'essai 05b) :
        // on garde le texte entre guillemets ("…", « … », 「…」, “…”), sinon le nom fixe.
        internal static string CharacterName(int id)
        {
            string fallback = id == 0 ? "Experiment" : id == 1 ? "Milky" : "Dune";
            string raw = null, kept = fallback;
            try
            {
                raw = Locale.GetOther("char" + id + "name"); // PreRunScript.cs:348
                string quoted = Quoted(raw);
                if (!string.IsNullOrEmpty(quoted)) kept = quoted;
            }
            catch
            {
                kept = fallback;
            }
            if (id >= 0 && id < nameLogged.Length && !nameLogged[id])
            {
                nameLogged[id] = true;
                Plugin.Diag("nom du personnage " + id + " : brut « " + (raw ?? "(illisible)") + " » → retenu « " + kept + " ».");
            }
            return kept;
        }

        private static readonly string[][] Quotes =
        {
            new[] { "\"", "\"" },
            new[] { "«", "»" },
            new[] { "「", "」" },
            new[] { "“", "”" },
        };

        private static string Quoted(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            foreach (string[] q in Quotes)
            {
                int a = s.IndexOf(q[0], StringComparison.Ordinal);
                if (a < 0) continue;
                int b = s.IndexOf(q[1], a + q[0].Length, StringComparison.Ordinal);
                if (b < 0) continue;
                string inner = s.Substring(a + q[0].Length, b - a - q[0].Length).Trim();
                if (inner.Length > 0) return inner;
            }
            return null;
        }

        // Textes de l'écran, en français ou en anglais selon la langue du jeu (Locale.currentLangName, Locale.cs:12, :202).
        internal static bool French()
        {
            try
            {
                string lang = Locale.currentLangName;
                return !string.IsNullOrEmpty(lang) && lang.ToLowerInvariant().StartsWith("fr");
            }
            catch
            {
                return false;
            }
        }

        // 0.8.1 : l'ancien T(fr, en) est remplacé par Textes.T(clé) (3 langues, fichiers JSON).

        // ---- 0.7.0 : objets du menu d'apparition (onglet Objets) ----
        // Même source que la console (ConsoleScript.cs:130-139) : prefabs de Resources avec un Item, créables par
        // leur id (Utils.Create). Sans les 10 « unobtainable » (décision de heuryus) : 291 attendus (relevé R §4.3).
        internal struct SpawnItem
        {
            internal string Id;
            internal string Name;        // nom affiché par le jeu (ItemInfo.fullName)
            internal string Search;      // nom sans balises
            internal UnityEngine.Sprite Sprite;
            internal UnityEngine.Color Color;
            internal string Description;
            internal string Category;    // catégorie du jeu (ItemInfo.category)
            internal int Filter;         // 0.7.1 : sous-filtre 1 à 5 (Matériaux, Outils, Médecine, Utilitaires, Nourriture)
            internal string FilterSource; // recette, étiquette, catégorie ou table
        }

        // 1.1.0e : démo = 285 prefabs d'objets (relevé R du 12/12) moins craftingbottle (« unobtainable »), exposedcore
        // et reinforcedrope (ObjetsHorsDemo).
        internal static int ExpectedSpawnItems => Edition.Demo ? 282 : 291;

        // 1.1.0e : objets présents dans les fichiers de la démo mais qu'un joueur n'y rencontre jamais (règle de Ced du 12/12 :
        // dans la démo, le F3 donne ce qu'on peut rencontrer en jouant à la démo, rien de plus).
        //  - exposedcore : en se cassant, fait naître deux crystalenemy (couche 8 ; démo CustomItemBehaviour.cs:348) ;
        //  - reinforcedrope : prefab sans aucune source (ni registre, ni recette, ni butin ; relevé R).
        // Les objets vendables par le marchand (tout le registre de valeur > 0, démo TraderScript.cs:727) restent.
        private static readonly HashSet<string> ObjetsHorsDemo = new HashSet<string> { "exposedcore", "reinforcedrope" };
        private static List<SpawnItem> spawnItems;
        private static string spawnItemsLang; // 0.8.1b : langue de la liste (noms et descriptions viennent du jeu)

        // Construite à la première ouverture du menu (en session : GlobalItems existe), puis reconstruite si la langue
        // du jeu a changé depuis (0.8.1b : sinon les objets restaient dans la langue de la première construction).
        internal static List<SpawnItem> SpawnItems()
        {
            string lang = Locale.currentLangName ?? "";
            if (spawnItems != null && spawnItemsLang == lang) return spawnItems;
            spawnItemsLang = lang;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var list = new List<SpawnItem>();
            var seen = new HashSet<string>();
            Dictionary<string, ItemInfo> global = Item.GlobalItems ?? new Dictionary<string, ItemInfo>();
            int unobtainable = 0, notCreatable = 0, horsDemo = 0;
            Dictionary<string, int> recipeFilters = RecipeFilters();
            foreach (UnityEngine.GameObject g in UnityEngine.Resources.LoadAll<UnityEngine.GameObject>(""))
            {
                if (g == null || g.GetComponent<Item>() == null || !seen.Add(g.name)) continue;
                global.TryGetValue(g.name, out ItemInfo info);
                if (info != null && info.category == "unobtainable") { unobtainable++; continue; }
                if (Edition.Demo && ObjetsHorsDemo.Contains(g.name)) { horsDemo++; continue; }
                if (UnityEngine.Resources.Load(g.name) == null) { notCreatable++; continue; }
                string name = CustomItemName(g.name) ?? (info != null && !string.IsNullOrEmpty(info.fullName) ? info.fullName : ItemName(g.name));
                UnityEngine.SpriteRenderer sr = g.GetComponent<UnityEngine.SpriteRenderer>() ?? g.GetComponentInChildren<UnityEngine.SpriteRenderer>(true);
                int filter = FilterOf(g.name, info, recipeFilters, out string source);
                list.Add(new SpawnItem
                {
                    Id = g.name,
                    Name = name,
                    Search = CraftStyleMenu.Clean(name),
                    Sprite = sr != null ? sr.sprite : null,
                    Color = sr != null ? sr.color : UnityEngine.Color.white,
                    Description = info != null ? info.description : "",
                    Category = info != null ? info.category : null,
                    Filter = filter,
                    FilterSource = source,
                });
            }
            list.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Search, b.Search));
            spawnItems = list;
            Plugin.Diag("menu d'apparition : " + list.Count + " objets (attendu " + ExpectedSpawnItems + ") ; écartés : " +
                        unobtainable + " « unobtainable », " + notCreatable + " non créables par leur id" +
                        (Edition.Demo ? ", " + horsDemo + " jamais rencontrés dans la démo" : "") + " ; sans icône : " +
                        list.Count(i => i.Sprite == null) + " ; " + recipeFilters.Count + " recettes lues ; construit en " +
                        watch.ElapsedMilliseconds + " ms.");
            string[] names = FilterNames();
            Plugin.Diag("sous-filtres : " + string.Join(" ; ", Enumerable.Range(1, 5).Select(f =>
                names[f] + " " + list.Count(i => i.Filter == f) + " (" +
                string.Join(", ", list.Where(i => i.Filter == f).GroupBy(i => i.FilterSource).OrderBy(g => g.Key)
                                      .Select(g => g.Key + " " + g.Count())) + ")")) + ".");
            foreach (SpawnItem it in list)
                Plugin.Diag("liste OBJ | " + it.Id + " | " + it.Search + " | " + names[it.Filter] + " (" + it.FilterSource + ")");
            return list;
        }

        // ---- 1.2.0 : onglet Liquides (demande de TimeSignMaid, plan validé par Ced le 22/12/2026) ----
        // Jeu complet : tout le registre des liquides (Liquids.Registry, comme l'autocomplétion de « addliquid »,
        // ConsoleScript.cs:942-968). Démo : seulement ce qu'on peut y rencontrer, avec la même règle que les objets
        // (ce qui existe dans les fichiers de la démo), sources relevées le 22/12 dans le code et les fichiers de la démo :
        //  1. contenu de départ d'un objet de l'onglet Objets (LiquidItemInfo.defaultContents) ;
        //  2. liquide déjà posé dans le prefab d'un de ces objets (WaterContainerItem.stack) ;
        //  3. résultat liquide d'une recette (RecipeResult.isLiquid) ;
        //  4. liquides du monde des couches : water, groundwater (WorldGeneration.cs:850), sap (:3264), oil
        //     (OilPipeScript.cs:20). lumalgae et dirtywater : aucune source trouvée dans la démo, donc écartés.
        // Liste construite une fois par langue (le nom vient du jeu), comme SpawnItems ; écrite au journal.
        internal struct LiquidDef
        {
            internal string Id;
            internal string Name;
            internal UnityEngine.Color Color;
        }

        private static readonly string[] LiquidesDuMondeDemo = { "water", "groundwater", "sap", "oil" };
        private static List<LiquidDef> liquids;
        private static string liquidsLang;

        internal static List<LiquidDef> Liquids()
        {
            string lang = Locale.currentLangName ?? "";
            if (liquids != null && liquidsLang == lang) return liquids;
            liquidsLang = lang;
            var ids = new HashSet<string>(global::Liquids.Registry.Keys);
            int registre = ids.Count;
            if (Edition.Demo) ids.IntersectWith(SourcesDemo());
            var list = new List<LiquidDef>();
            foreach (string id in ids)
            {
                LiquidType t = global::Liquids.Registry[id];
                string name = null;
                try { name = t.localeFromItem ? Locale.GetItem(id) : Locale.GetOther(t.localeName); } catch { }
                if (string.IsNullOrEmpty(name)) name = id;
                list.Add(new LiquidDef { Id = id, Name = name, Color = t.color });
            }
            list.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(CraftStyleMenu.Clean(a.Name), CraftStyleMenu.Clean(b.Name)));
            liquids = list;
            string resume = "onglet Liquides : " + list.Count + " liquides" + (Edition.Demo ? " rencontrables dans la démo, sur " + registre + " au registre" : "") +
                            " : " + string.Join(", ", list.Select(l => l.Id).ToArray()) + ".";
            if (Edition.Demo) Plugin.Note(resume);
            else Plugin.Diag(resume);
            return list;
        }

        // Démo : liquides qui ont une source (voir plus haut). Lecture seule : prefabs, registre et recettes.
        private static HashSet<string> SourcesDemo()
        {
            var sources = new HashSet<string>(LiquidesDuMondeDemo);
            Dictionary<string, ItemInfo> global = Item.GlobalItems ?? new Dictionary<string, ItemInfo>();
            foreach (SpawnItem it in SpawnItems())
            {
                if (global.TryGetValue(it.Id, out ItemInfo info) && info is LiquidItemInfo li && li.defaultContents != null)
                    foreach (LiquidStack s in li.defaultContents) if (s != null && !string.IsNullOrEmpty(s.liquidId)) sources.Add(s.liquidId);
                UnityEngine.GameObject g = UnityEngine.Resources.Load<UnityEngine.GameObject>(it.Id);
                WaterContainerItem w = g != null ? g.GetComponent<WaterContainerItem>() : null;
                if (w != null && w.stack != null)
                    foreach (LiquidStack s in w.stack) if (s != null && !string.IsNullOrEmpty(s.liquidId)) sources.Add(s.liquidId);
            }
            if (Recipes.recipes != null)
                foreach (Recipe r in Recipes.recipes)
                    if (r != null && r.result != null && r.result.isLiquid && !string.IsNullOrEmpty(r.result.id)) sources.Add(r.result.id);
            return sources;
        }

        // ---- 0.7.1 : sous-filtres de l'onglet Objets (les 6 onglets du vrai craft) ----
        internal static string[] FilterNames() => new[]
        {
            Textes.T("filter_all"), Textes.T("filter_materials"), Textes.T("filter_tools"),
            Textes.T("filter_medicine"), Textes.T("filter_utilities"), Textes.T("filter_food"),
        };

        // Objet fabricable → catégorie de sa recette (Recipes.cs:7-14, remplie par WorldGeneration.cs:293). Lecture seule.
        private static Dictionary<string, int> RecipeFilters()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (Recipes.recipes == null) return d;
                foreach (Recipe r in Recipes.recipes)
                {
                    if (r == null || r.result == null || r.result.isLiquid || string.IsNullOrEmpty(r.result.id)) continue;
                    if (!d.ContainsKey(r.result.id)) d[r.result.id] = (int)r.category + 1;
                }
            }
            catch (Exception e)
            {
                Plugin.Note("sous-filtres : recettes illisibles (" + e.Message + ") ; étiquettes et catégories seulement.");
            }
            return d;
        }

        // « custom », « trash » ou inconnu, sans recette ni étiquette utile (plan 0.7.1 §2.4, à relire au test).
        private static readonly HashSet<string> CustomFood = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "blobflesh", "browncap", "bucketofnochicken", "bulbskin", "bunchunk", "cactusflesh", "frigiantfruit", "geofruit",
            "glowplantfruit", "heatfernsponge", "helluce", "internalorgans", "nopopcorn", "popfruit", "rosepod", "ryebulb",
            "spicevineleaf", "stonefruitclosed", "stonefruitopen",
        };
        private static readonly HashSet<string> CustomUtility = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "epda", "minibarrel", "present",
        };

        // 0.7.5 : choix de heuryus (étude du 29/11), pour des objets sans recette. 2 Outils, 3 Médecine, 4 Utilitaires.
        private static readonly Dictionary<string, int> ChoixAuteur = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "lighter", 2 }, { "roselight", 2 },
            { "pistol", 4 }, { "rifle", 4 }, { "shotgun", 4 },
            { "medkit", 3 },
        };

        // 0.7.5 : objets sans fiche dans le jeu (le menu affichait leur id).
        private static string CustomItemName(string id) =>
            string.Equals(id, "reinforcedrope", StringComparison.OrdinalIgnoreCase) ? Textes.T("name_reinforcedrope") : null;

        // Ordre : recette → choix de heuryus → étiquettes → catégorie de l'objet → table.
        private static int FilterOf(string id, ItemInfo info, Dictionary<string, int> recipes, out string source)
        {
            if (recipes.TryGetValue(id, out int rf)) { source = "recette"; return rf; }
            if (ChoixAuteur.TryGetValue(id, out int cf)) { source = "choix"; return cf; }

            source = "étiquette";
            string tags = info != null && info.tags != null ? "," + info.tags.ToLowerInvariant().Replace(" ", "") + "," : ",";
            if (tags.Contains(",medicine,") || tags.Contains(",dressing,") || tags.Contains(",antiseptic,")) return 3;
            if (tags.Contains(",material,")) return 1;
            if (tags.Contains(",gun,") || tags.Contains(",tool,")) return 2;
            if (tags.Contains(",bullet,")) return 4;
            if (tags.Contains(",fruit,")) return 5;

            source = "catégorie";
            switch (info != null ? info.category : null)
            {
                case "medical":
                case "drug": return 3;
                case "food":
                case "water": return 5;
                case "tool": return 2;
                case "utility":
                case "container": return 4;
            }

            source = "table";
            if (CustomFood.Contains(id)) return 5;
            if (CustomUtility.Contains(id)) return 4;
            return 1;
        }

        // ---- 0.7.1 : icônes des 4 grands onglets (décision de heuryus du 29/11 ; PNJ à choisir au test) ----
        private static readonly string[] TabIconIds = { "containercrate", "geotree", "shadecrawler", null };

        internal static UnityEngine.Sprite TabIcon(int tab, out string from)
        {
            from = "craft";
            try
            {
                if (tab >= 0 && tab < TabIconIds.Length && TabIconIds[tab] != null)
                {
                    UnityEngine.Sprite s = PrefabSprite(TabIconIds[tab]);
                    if (s != null) { from = TabIconIds[tab] + " / " + s.name; return s; }
                    return null;
                }
                if (tab == 3)
                {
                    UnityEngine.GameObject t = UnityEngine.Resources.Load<UnityEngine.GameObject>("trader1");
                    if (t != null)
                        foreach (UnityEngine.SpriteRenderer sr in t.GetComponentsInChildren<UnityEngine.SpriteRenderer>(true))
                            if (sr.sprite != null && sr.sprite.name != "debug") { from = "trader1 / " + sr.sprite.name; return sr.sprite; }
                    UnityEngine.Sprite b = PrefabSprite("bandage");
                    if (b != null) { from = "bandage (aucune image de marchand)"; return b; }
                }
            }
            catch (Exception e)
            {
                from = "craft (" + e.Message + ")";
            }
            return null;
        }

        internal static UnityEngine.Sprite PrefabSprite(string id)
        {
            UnityEngine.GameObject g = UnityEngine.Resources.Load<UnityEngine.GameObject>(id);
            if (g == null) return null;
            UnityEngine.SpriteRenderer sr = g.GetComponent<UnityEngine.SpriteRenderer>() ?? g.GetComponentInChildren<UnityEngine.SpriteRenderer>(true);
            return sr != null ? sr.sprite : null;
        }

        // ---- 0.7.3 : onglet Ennemis (plan 0.7.3 §1, décisions de heuryus du 29/11) ----
        // 10 ennemis des couches 1 à 9. Décalage et dispersion au-dessus du sol = ceux de la génération du monde
        // (WorldGeneration.cs:1975-2361, DistributeEntities). Mis de côté (groupe « Spécial », après étude) :
        // thornbackelder (creuse un trou forcé, ElderThornbackBehaviour.cs:24 ; ajouté en 1.2.0 avec ses gardes, GrandThornback.cs),
        // turret / ceilingturret (murs et plafonds), heatfern (plante, onglet Décor).
        // 0.7.5 : guard ajouté (couche 12, étude du 29/11).
        internal static readonly int[] ItemQuantities = { 1, 5, 10 };
        internal static readonly int[] EnemyQuantities = { 1, 3, 5 };

        // 0.7.4 : où un élément s'accroche (WorldGeneration.DistributeEntities, paramètre dir, :1735-1772).
        internal enum PlaceMode { Ground, Ceiling, Wall, Turret }

        // Sert aux ennemis (0.7.3) et au décor (0.7.4).
        internal struct EnemyDef
        {
            internal string Id, IconId, Layers;
            internal int SortLayer;
            internal float Offset, Deviation;
            // 0.8.1 : nom, description et couche d'origine écrits par nous sont dans les textes (Textes.cs) :
            // cusandbox_name_<id> (sinon nom du jeu), cusandbox_desc_<id>, cusandbox_layers_<id> (sinon Layers).
            internal PlaceMode Mode;          // 0.7.4 (ennemis : Ground)
            internal string IdWallLeft, IdWallRight; // variante selon le côté du mur (null = Id)
            internal bool FlipOnRight;        // retourné si le mur est à droite (mushroomplatform, :2290)
            internal int Group;               // décor : 1 à 5 (sous-filtre)
        }

        // 0.8.1 : noms (Nid de tiques, Nid de suceur, Drone laser), descriptions et couches en mots (« 1 à 7 »)
        // sont dans les textes (cusandbox_name_/desc_/layers_<id>) ; « layers » ne garde que les chiffres.
        private static EnemyDef E(string id, string icon, string layers, int sort, float off, float dev) =>
            new EnemyDef { Id = id, IconId = icon, Layers = layers, SortLayer = sort, Offset = off, Deviation = dev };

        internal static string EnemyDesc(EnemyDef d) => Textes.T("desc_" + d.Id);

        internal static string EnemyLayers(EnemyDef d)
        {
            // 1.1.0e : dans la démo, aucune couche au-delà de 5 (CouchesDemo, plus bas).
            if (Edition.Demo)
            {
                if (Textes.Existe("cusandbox_layersdemo_" + d.Id)) return Textes.T("layersdemo_" + d.Id);
                if (CouchesDemo.TryGetValue(d.Id, out string c)) return c;
            }
            return Textes.Existe("cusandbox_layers_" + d.Id) ? Textes.T("layers_" + d.Id) : d.Layers;
        }

        internal static List<EnemyDef> Enemies() => SansHorsDemo(new List<EnemyDef>
        {
            E("shadecrawler", "shadecrawler", "1-7", 1, 2f, 0f),
            E("CaveTicks", "cavetick", "1-2, 5, 7", 1, 4f, 3f),
            E("cavetick", "cavetick", "1-2, 5, 7", 1, 1f, 0f),
            E("wallbiter", "wallbiter", "3-5", 3, 4.8f, 0f),
            E("thornbackyoung", "thornbackyoung", "5", 5, 4.8f, 0f),
            // 1.2.0 : grand Thornback, un seul à la fois et loin des bords (GrandThornback.cs) : il creuse un trou forcé.
            E(GrandThornback.Id, GrandThornback.Id, "5", 5, 4.8f, 0f),
            E("overgrowntick", "overgrowntick", "5, 7", 5, 4.8f, 0f),
            E("snowstrider", "snowstrider", "6", 6, 4.8f, 0f),
            E("crystalenemy", "crystalenemy", "8", 8, 1f, 0f),
            E("bloodsuckerden", "bloodsuckerden", "9", 9, 8f, 5f),
            E("laserdrone", "laserdrone", "9", 9, 2f, 0f),
            // 0.7.5 : sans gravité, il ne se déplace que de côté (GuardScript.cs:285) : posé pieds au sol,
            // 3,0 m sous son centre (collider et image du prefab). anyGuardKilled est remis à faux par EndLabScript.cs:89.
            // 0.7.5b : icône = le pistolet (son arme, son butin) ; toutes les images du garde sont des silhouettes
            // noires (guardmove1, guardbody, guardhead…), invisibles sur le fond sombre du menu.
            // 0.7.5c : le pistolet n'est plus qu'un repli ; l'icône est sa silhouette en gris clair (IconTools).
            E("guard", "pistol", "12", 12, 3f, 0f),
        }, EnnemisHorsDemo);

        internal static string EnemyName(EnemyDef d)
        {
            if (Textes.Existe("cusandbox_name_" + d.Id)) return Textes.T("name_" + d.Id);
            string n = null;
            try { n = Locale.GetBuilding(d.Id); }
            catch { }
            n = CraftStyleMenu.Clean(n);
            // 0.7.4b : le nom du jeu est gardé même s'il ne diffère de l'id que par la majuscule (« Geotree », « Turret »).
            return string.IsNullOrEmpty(n) ? d.Id : n;
        }

        // ---- 0.7.4 : onglet Décor (plan 0.7.4, décisions de heuryus du 29/11) ----
        // Décalage / dispersion = ceux de la génération (WorldGeneration.cs:1968-2419). Mis de côté : drillpod
        // (RegenerateWorld, DrillPod.cs:13-27, groupe « Spécial » plus tard), cordes Special/* (non créables par id).
        internal static string[] DecorFilterNames() => new[]
        {
            Textes.T("filter_all"), Textes.T("decor_containers"), Textes.T("decor_flora"),
            Textes.T("decor_traps"), Textes.T("decor_machines"), Textes.T("decor_minerals"),
        };

        private static readonly string[] DecorFilterIconIds = { null, "medcrate", "glowplant", "beartrap", "turret", "corecrystal" };

        internal static UnityEngine.Sprite[] DecorFilterIcons()
        {
            var s = new UnityEngine.Sprite[DecorFilterIconIds.Length];
            for (int i = 0; i < s.Length; i++)
                if (DecorFilterIconIds[i] != null) s[i] = PrefabSprite(DecorFilterIconIds[i]);
            return s;
        }

        internal static string GroupDesc(int g)
        {
            return Textes.T("group_desc_" + (g >= 1 && g <= 4 ? g : 5));
        }

        internal static string ModeName(PlaceMode m) =>
            m == PlaceMode.Ceiling ? Textes.T("mode_ceiling") :
            m == PlaceMode.Wall || m == PlaceMode.Turret ? Textes.T("mode_wall") : Textes.T("mode_ground");

        // 0.8.1 : les noms écrits par nous (Cadavre, Piège à loup…) sont dans les textes, clé cusandbox_name_<id>.
        private static EnemyDef D(int group, string id, PlaceMode mode, float off, float dev = 0f,
                                  string left = null, string right = null, bool flipRight = false) =>
            new EnemyDef
            {
                Id = id, IconId = left ?? id, Group = group, Mode = mode, Offset = off, Deviation = dev,
                IdWallLeft = left, IdWallRight = right, FlipOnRight = flipRight,
                Layers = "", SortLayer = group,
            };

        // 0.7.5 : couche d'origine affichée dans la fiche du décor (vide = non affichée).
        private static EnemyDef L(EnemyDef d, string layers)
        {
            d.Layers = layers;
            return d;
        }

        internal static List<EnemyDef> Decor()
        {
            const PlaceMode G = PlaceMode.Ground, C = PlaceMode.Ceiling, W = PlaceMode.Wall;
            return SansHorsDemo(new List<EnemyDef>
            {
                // 1. Conteneurs
                D(1, "medcrate", G, 3f), D(1, "containercrate", G, 3f), D(1, "foodbox", G, 3f),
                D(1, "corpse", G, 0f), D(1, "animalcorpse", G, 0f),
                // 2. Flore
                D(2, "glowplant", G, 1.25f, 0.25f), D(2, "stoneplant", G, 1.9f, 0.1f), D(2, "geotree", G, 3f, 0.15f),
                D(2, "hydreed", G, 2.6f, 0.4f), D(2, "leadbush", G, 0.6f, 0.1f), D(2, "brownshroom", G, 0.9f),
                D(2, "cactus", G, 2.1f, 0.3f), D(2, "drybush", G, 2f), D(2, "sandrose", G, 1.5f), D(2, "pop", G, 2f, 0.2f),
                D(2, "frigiant", G, 1.8f, 0.2f), D(2, "fungalibungali", G, 0.5f), D(2, "heatfern", G, 1.8f, 0.2f),
                D(2, "bouncecap", G, 1.5f), D(2, "mushroomtree", G, 5f, 3f), D(2, "spicevine", G, 3f, 1f),
                D(2, "lavalamp", G, 1f), D(2, "crimsonbush", G, 2f), D(2, "crimsontree", G, 2.5f, 0.375f),
                D(2, "pussack", G, 1f, 0.25f), D(2, "mushlight", G, 1.1f, 0.15f),
                D(2, "wallflower", G, 0.5f),
                D(2, "ceilingrye", C, 1f, 0.5f), D(2, "glowshroom", C, 1f, 0.5f),
                D(2, "spicevineceiling", C, 3f, 1f),
                D(2, "mushroomplatform", W, 1f, 0f, null, null, flipRight: true),
                // 3. Pièges
                D(3, "spikestabber", G, 0f), D(3, "barbedwirefence", G, 4.8f),
                D(3, "beartrap", G, 1f), D(3, "jumppad", G, 0f),
                D(3, "fan", G, 0.625f), D(3, "coil", G, 2f), D(3, "soundcannon", G, 1f),
                D(3, "landmine", G, 0.4f), D(3, "gunmine", G, 0f), D(3, "grabberplant", G, 0f), D(3, "grabbershroom", G, 1.8f, 0.2f),
                D(3, "sawblade", G, 0f), D(3, "piston", G, 3.125f), D(3, "spentfuel", G, 1.875f),
                D(3, "bananaplant", G, 0.4f, 0.1f), D(3, "coldpuff", G, 1f), D(3, "lavageyser", G, 0.6f),
                D(3, "icestalagmite", G, 2.8f),
                D(3, "mushroomdropper", C, 1f), D(3, "skullcrusher", C, 1f),
                D(3, "sidestabber", W, 0f, 0f, "sidestabber", "sidestabberflip"),
                D(3, "pistonright", W, 2f, 0f, "pistonright", "pistonleft"),
                // 4. Machines
                // 0.7.5 : couche d'origine des tourelles (turret :2097, :2271, :2402 ; ceilingturret :2389).
                // 1.0.0 : libellé « late game » au lieu des couches au-delà de 9 (anti-spoil, textes layers_<id>).
                L(D(4, "turret", PlaceMode.Turret, 1f), "3-4, 6, late game"), L(D(4, "ceilingturret", C, 1.25f), "late game"),
                D(4, "spaceheater", G, 1.5f),
                // 0.7.5 : même prefab que ceilingturret, autres images ; pas de nom dans le jeu.
                D(4, "ceilingturretslim", C, 1.25f),
                // 5. Minéraux et divers
                D(5, "geyser", G, 0.6f), D(5, "stalagmite", G, 2.8f, 0.15f),
                D(5, "stalagmitedark", G, 2.8f, 0.15f),
                D(5, "corecrystal", G, 1.25f),
                D(5, "crystalmini", G, 1f), D(5, "crystalsmall", G, 1f), D(5, "crystalmedium", G, 1f),
                D(5, "crystalbig", G, 1f), D(5, "crystalmassive", G, 1f),
                D(5, "BloodCrystal", G, 1f), D(5, "DigestionCrystal", G, 1f), D(5, "EmissiveCrystal", G, 1f),
                D(5, "OxygenCrystal", G, 1f), D(5, "ReliefCrystal", G, 1f), D(5, "SoothingCrystal", G, 1f), D(5, "TurbulentCrystal", G, 1f),
                D(5, "oilpipe", G, 1f), D(5, "LoreNote", G, 4f, 2f),
                D(5, "stalactite", C, 1.5f), D(5, "icestalactite", C, 1.5f),
            }, DecorHorsDemo);
        }

        // ---- 1.1.0e : contenu du F3 dans la démo (plan validé par Ced le 12/12/2026) ----
        // Gardé : ce que posent les couches 1 à 5 de la démo (WorldGeneration.cs:1538-1791 et structures :1862-2175 ;
        // la démo n'a que 5 couches, :263, le code des couches 6 et plus n'y tourne jamais). Relevé R du 12/12 : aucun
        // décor ci-dessous n'est caché dans une structure posée (sawblade : seulement dans LongCorridor, couches 8 et plus).

        // Ennemis : snowstrider (couche 6), crystalenemy (couche 8), absents du code de la démo (bloodsuckerden, laserdrone, guard).
        private static readonly HashSet<string> EnnemisHorsDemo = new HashSet<string>
            { "snowstrider", "crystalenemy", "bloodsuckerden", "laserdrone", "guard" };

        // Décor jamais posé dans la démo (18 n'ont même pas de prefab dans ses fichiers, relevé R).
        private static readonly HashSet<string> DecorHorsDemo = new HashSet<string>
        {
            "frigiant", "fungalibungali", "heatfern", "bouncecap", "mushroomtree", "spicevine", "lavalamp",
            "crimsonbush", "crimsontree", "pussack", "mushlight", "glowshroom", "spicevineceiling", "mushroomplatform",
            "fan", "gunmine", "grabbershroom", "sawblade", "piston", "pistonright", "coldpuff", "lavageyser",
            "icestalagmite", "icestalactite", "mushroomdropper", "sidestabber", "ceilingturret", "ceilingturretslim",
            "spaceheater", "stalagmitedark", "corecrystal", "crystalmini", "crystalsmall", "crystalmedium",
            "crystalbig", "crystalmassive",
        };

        // Couches affichées dans la démo (au-delà de 5 retiré) ; shadecrawler a un texte (cusandbox_layersdemo_shadecrawler).
        private static readonly Dictionary<string, string> CouchesDemo = new Dictionary<string, string>
        {
            { "CaveTicks", "1-2, 5" }, { "cavetick", "1-2, 5" }, { "overgrowntick", "5" }, { "thornbackyoung", "5" }, { GrandThornback.Id, "5" },
            { "turret", "3-4" },
        };

        private static List<EnemyDef> SansHorsDemo(List<EnemyDef> liste, HashSet<string> horsDemo) =>
            Edition.Demo ? liste.Where(d => !horsDemo.Contains(d.Id)).ToList() : liste;

        // Candidats pour l'icône PNJ : images des marchands et du menu de commerce, écrites au journal (lecture seule).
        internal static void LogNpcIconCandidates(PlayerCamera cam)
        {
            try
            {
                foreach (string id in new[] { "trader1", "trader2", "trader3" })
                {
                    UnityEngine.GameObject t = UnityEngine.Resources.Load<UnityEngine.GameObject>(id);
                    if (t == null) { Plugin.Diag("icône PNJ | " + id + " : introuvable."); continue; }
                    var parts = t.GetComponentsInChildren<UnityEngine.SpriteRenderer>(true)
                        .Where(sr => sr.sprite != null)
                        .Select(sr => sr.gameObject.name + " = " + sr.sprite.name + " " + sr.sprite.rect.width + "x" + sr.sprite.rect.height)
                        .Distinct().Take(30).ToList();
                    Plugin.Diag("icône PNJ | " + id + " : " + (parts.Count == 0 ? "aucune image" : string.Join(" ; ", parts)) + ".");
                }
                if (cam != null && cam.tradeMenu != null)
                {
                    var sprites = cam.tradeMenu.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                        .Where(i => i.sprite != null)
                        .Select(i => i.sprite.name + " " + i.sprite.rect.width + "x" + i.sprite.rect.height)
                        .Distinct().Take(30).ToList();
                    Plugin.Diag("icône PNJ | menu de commerce : " + (sprites.Count == 0 ? "aucune image" : string.Join(" ; ", sprites)) + ".");
                }
            }
            catch (Exception e)
            {
                Plugin.Diag("icône PNJ : relevé illisible (" + e.Message + ").");
            }
        }

        private static string ItemName(string id)
        {
            try { return Locale.GetItem(id); }
            catch { return id; }
        }

        // Catégorie du jeu en mots simples ; « custom » (fourre-tout), « trash » et l'inconnu deviennent « divers ».
        internal static string ItemCategoryName(string category)
        {
            switch (category)
            {
                case "medical": return Textes.T("cat_medical");
                case "drug": return Textes.T("cat_drug");
                case "food": return Textes.T("cat_food");
                case "water": return Textes.T("cat_water");
                case "tool": return Textes.T("cat_tool");
                case "utility": return Textes.T("cat_utility");
                case "container": return Textes.T("cat_container");
                default: return Textes.T("cat_misc");
            }
        }
    }
}
