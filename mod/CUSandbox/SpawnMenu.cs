using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // 0.7.0 : menu d'apparition (F3 par défaut, [Menu] OpenKey de heuryus.cusandbox.cfg).
    // Il n'existe qu'en session sandbox solo (Salle et vraies couches). Hors session, la touche ne fait rien
    // et rien n'est écrit au journal. Les objets sont créés comme la commande « spawn » (ConsoleScript.cs:571-587),
    // SANS passer par la console, donc sans CheckForCheats (marquage triche, ConsoleScript.cs:1387-1393).
    internal class SpawnMenuWatcher : MonoBehaviour
    {
        // 0.8.0 : onglet PNJ caché pour la v1. Passer à true pour le réactiver (rien d'autre à changer).
        internal static readonly bool ShowNpcTab = false;

        internal static CraftStyleMenu Menu;
        private static PlayerCamera menuCam;
        private bool keyChecked;

        internal static bool IsOpen => Menu != null && Menu.Root != null && Menu.IsOpen;

        private void Update()
        {
            try
            {
                PlayerCamera cam = PlayerCamera.main;
                if (cam != menuCam || (Menu != null && Menu.Root == null))
                {
                    // Nouvelle scène : l'ancienne copie a été détruite avec elle.
                    Menu = null;
                    menuCam = null;
                    tracked.Clear(); // 0.7.3 : les ennemis suivis disparaissent avec leur scène
                    trackedDrops.Clear();
                    trackedDecor.Clear();
                    Placing = false;
                    placeEntry = null;
                }

                if (Placing)
                {
                    TickPlacement(cam);
                    return;
                }

                if (IsOpen)
                {
                    string why = WhyNot(cam, allowOpenMenu: true, allowUnconscious: true);
                    if (why != null)
                    {
                        Plugin.Diag("menu d'apparition fermé (" + why + ").");
                        Menu.Close(false);
                    }
                    else
                    {
                        LockIfUnconscious(cam);
                        Menu.Tick();
                    }
                }

                if (!Input.GetKeyDown(Plugin.OpenKey.Value)) return;
                if (!SandboxSession.Active) return; // vraie partie : rien
                if (!QuitHelper.Solo())
                {
                    // 1.2 (finition F3) : lobby Together ou sol plat, une alerte au lieu de rien.
                    Plugin.Note("menu d'apparition refusé (lobby ou sol plat).");
                    if (cam != null) try { cam.DoAlert(Textes.T("menu_solo_only")); } catch { }
                    return;
                }

                if (!keyChecked) CheckKey();
                if (IsOpen)
                {
                    Menu.Close();
                    return;
                }
                // 0.8.3 : inconscient, le moniteur cardiaque est souvent le panneau de santé ouvert ; on le ferme
                // comme sa propre touche (PlayerCamera.ToggleWoundView, :1258-1284), sinon F3 serait refusé.
                if (cam != null && cam.body != null && !cam.body.conscious && cam.woundView != null && cam.woundView.activeSelf)
                {
                    cam.ToggleWoundView(false);
                    Plugin.Note("menu d'apparition : panneau de santé fermé (joueur inconscient).");
                }
                string reason = WhyNot(cam, allowOpenMenu: false, allowUnconscious: true);
                if (reason != null)
                {
                    Plugin.Note("menu d'apparition refusé (" + reason + ").");
                    if (cam != null)
                    {
                        cam.PlayUISound(PlayerCamera.UISoundType.Deny);
                        // 1.2 (finition F3) : la raison à l'écran, comme menu_unavailable, au lieu du seul son.
                        string cle = CleRaison(reason);
                        if (cle != null) try { cam.DoAlert(Textes.T("menu_refused", Textes.T(cle))); } catch { }
                    }
                    return;
                }
                if (Menu == null) Menu = BuildMenu(cam);
                if (Menu == null)
                {
                    cam.PlayUISound(PlayerCamera.UISoundType.Deny);
                    // 0.8.2d (demande de heuryus) : une alerte à l'écran plutôt que rien ; la raison est au journal.
                    try { cam.DoAlert(Textes.T("menu_unavailable")); } catch { }
                    return;
                }
                Menu.Open();
                LockIfUnconscious(cam);
            }
            catch (Exception e)
            {
                Plugin.Note("menu d'apparition : erreur inattendue (" + e.GetType().Name + " : " + e.Message + ") ; menu désactivé jusqu'au redémarrage du jeu.");
                try { if (IsOpen) Menu.Close(false); } catch { }
                Menu = null;
                enabled = false;
            }
        }

        // 0.8.3 (problème 1 de heuryus) : index de l'onglet Joueur dans BuildMenu (Objets, Décor, Ennemis, Joueur).
        // 1.1.0e : même index dans la démo (4 onglets).
        private const int PlayerTabIndex = 3;

        // 0.8.3 : inconscient → menu ouvert sur l'onglet Joueur seul (« Soigner tout » sans la console) ; sinon libre.
        private static void LockIfUnconscious(PlayerCamera cam)
        {
            if (Menu == null || cam == null || cam.body == null) return;
            bool lockIt = !cam.body.conscious;
            if (lockIt != lockedUnconscious)
            {
                lockedUnconscious = lockIt;
                Plugin.Note(lockIt ? "menu d'apparition : joueur inconscient, onglet Joueur seul." : "menu d'apparition : joueur conscient, tous les onglets.");
            }
            Menu.LockToTab(lockIt ? PlayerTabIndex : -1);
        }

        private static bool lockedUnconscious;

        // null = autorisé ; sinon la raison du refus.
        // 0.8.3 : allowUnconscious = le menu peut s'ouvrir inconscient (onglet Joueur seul) ; jamais pour le placement.
        private static string WhyNot(PlayerCamera cam, bool allowOpenMenu, bool allowUnconscious = false)
        {
            if (!SandboxSession.Active) return "pas de session sandbox";
            if (!QuitHelper.Solo()) return "lobby";
            if (cam == null || cam.body == null) return "pas de joueur";
            if (!cam.body.alive) return "joueur mort";
            if (!allowUnconscious && !cam.body.conscious) return "joueur inconscient";
            WorldGeneration w = WorldGeneration.world;
            if (w == null || w.generatingWorld) return "monde en génération";
            if (JeuComplet.Cinematique(w)) return "cinématique";
            if (PauseHandler.paused) return "pause";
            if (ConsoleScript.instance != null && ConsoleScript.instance.active) return "console ouverte";
            if (MinigameBase.main != null && MinigameBase.main.currentMinigame != null) return "mini-jeu";
            if (cam.craftingPanel != null && cam.craftingPanel.activeSelf) return "vrai craft ouvert";
            if (cam.woundView != null && cam.woundView.activeSelf) return "vue des blessures";
            if (cam.tradeMenu != null && cam.tradeMenu.activeSelf) return "commerce";
            if (JeuComplet.PersonnalisationOuverte(cam)) return "personnalisation d'objet";
            return null;
        }

        // 1.2 (finition F3) : clé du texte affiché pour une raison de WhyNot ; null = pas d'alerte
        // (pas de session, lobby : traités avant ; pas de joueur : rien pour afficher).
        private static string CleRaison(string why)
        {
            switch (why)
            {
                case "joueur mort": return "why_dead";
                case "monde en génération": return "why_generating";
                case "cinématique": return "why_cutscene";
                case "pause": return "why_pause";
                case "console ouverte": return "why_console";
                case "mini-jeu": return "why_minigame";
                case "vrai craft ouvert": return "why_craft";
                case "vue des blessures": return "why_wounds";
                case "commerce": return "why_trade";
                case "personnalisation d'objet": return "why_customize";
                default: return null;
            }
        }

        private void CheckKey()
        {
            keyChecked = true;
            KeyCode k = Plugin.OpenKey.Value;
            List<string> taken = KeyBinds.cachedBinds.Where(b => b.Value == k).Select(b => b.Key).ToList();
            if (taken.Count == 0) Plugin.Diag("menu d'apparition : touche " + k + " ; libre dans les réglages du jeu.");
            else Plugin.Warn("menu d'apparition : touche " + k + " ; ATTENTION, aussi utilisée par le jeu pour : " + string.Join(", ", taken) + ".");
        }

        private static CraftStyleMenu BuildMenu(PlayerCamera cam)
        {
            // 1.1.0e : la démo a les 4 onglets ; ses listes sont filtrées dans SandboxContent (rencontrable dans la démo).
            string[] filterNames = SandboxContent.FilterNames();
            var items = new CraftStyleMenu.Tab { Name = Textes.T("tab_items"), FilterNames = filterNames };
            foreach (SandboxContent.SpawnItem it in SandboxContent.SpawnItems())
            {
                items.Entries.Add(new CraftStyleMenu.Entry
                {
                    Id = it.Id,
                    Name = it.Name,
                    Search = it.Search,
                    Sprite = it.Sprite,
                    Color = it.Color,
                    Description = it.Description,
                    Info = Textes.T("info_type", filterNames[it.Filter]),
                    Filter = it.Filter,
                });
            }
            items.Quantities = SandboxContent.ItemQuantities;
            CraftStyleMenu.Tab enemies = BuildEnemyTab();
            CraftStyleMenu.Tab decor = BuildDecorTab(); // 0.7.4 (après les ennemis : enemyDefs est vidé par BuildEnemyTab)
            CraftStyleMenu.Tab player = BuildPlayerTab(); // 0.8.2 : à la place de l'onglet PNJ caché
            CraftStyleMenu.Tab liquids = BuildLiquidTab(); // 1.2.0 : après Joueur (PlayerTabIndex ne bouge pas)
            var tabs = new List<CraftStyleMenu.Tab>
            {
                items,
                decor,
                enemies,
                player,
                liquids,
            };
            // 0.8.0 : onglet PNJ caché en v1 ; ShowNpcTab = true pour le remettre (dernier onglet, les autres icônes ne bougent pas).
            if (ShowNpcTab)
            {
                tabs.Add(new CraftStyleMenu.Tab { Name = Textes.T("tab_npcs") });
                // 0.7.1 : candidats pour l'icône PNJ écrits au journal pour le choix de heuryus.
                SandboxContent.LogNpcIconCandidates(cam);
            }
            var used = new List<string>();
            for (int i = 0; i < tabs.Count; i++)
            {
                tabs[i].Icon = SandboxContent.TabIcon(i, out string from);
                used.Add(tabs[i].Name + " = " + from);
            }
            // 0.8.2c : icône de l'onglet Joueur = la tête de l'Experiment du panneau de santé (choix de heuryus, 05/12).
            Sprite playerIcon = ExperimentHead(cam, out string headFrom) ?? SandboxContent.PrefabSprite("medkit");
            if (playerIcon != null) { player.Icon = playerIcon; used.Add(player.Name + " = " + (headFrom ?? "medkit (repli)")); }
            Sprite canteen = SandboxContent.PrefabSprite("canteen"); // 1.2.0 : la gourde, dans les deux jeux
            if (canteen != null) { liquids.Icon = canteen; used.Add(liquids.Name + " = canteen"); }
            Plugin.Diag("icônes des onglets : " + string.Join(" ; ", used) + ".");
            CraftStyleMenu menu = CraftStyleMenu.Build(cam, tabs,
                (e, n) =>
                {
                    if (e.Kind == 1 || e.Kind == 2) StartPlacement(cam, e, n);
                    else if (e.Kind == 3) TogglePower(cam, e);
                    else if (e.Kind == 4) FillHeld(cam, e);
                    else Spawn(cam, e, n);
                }, "CUSandbox.SpawnMenu");
            if (menu != null)
            {
                menuCam = cam;
                string pret = "menu d'apparition prêt (" + items.Entries.Count + " objets, " + decor.Entries.Count + " éléments de décor, " +
                              enemies.Entries.Count + " ennemis).";
                // 1.1.0e : toujours écrit dans la démo (test 110e), sinon seulement en diagnostic.
                if (Edition.Demo) Plugin.Note(pret + " Démo : objets attendus " + SandboxContent.ExpectedSpawnItems + ", ennemis : " +
                                              string.Join(", ", enemies.Entries.Select(e => e.Id).ToArray()) + ".");
                else Plugin.Diag(pret);
            }
            return menu;
        }

        // ------------------------------------------------------------------ 0.8.2 : onglet Joueur

        // Bascules (immortalité, vol libre) et « Soigner tout ». Plus tard : labo médical, statuts (VISION).
        // 0.8.2c : icônes choisies par heuryus dans le relevé du 05/12 (le relevé n'est plus lancé : ReleveIcones.cs gardé) :
        // immortalité = icône d'état « highimmunity » (bouclier vert) ; vol libre = « wings » éclaircie ;
        // soigner tout = le Med-kit de l'onglet Objets. Repli : l'ancienne icône si l'image est introuvable.
        private static CraftStyleMenu.Tab BuildPlayerTab()
        {
            var tab = new CraftStyleMenu.Tab { Name = Textes.T("tab_player"), NoQuantity = true };
            var notes = new List<string>();
            Sprite immortal = FindSprite("Moodles", "highimmunity");
            notes.Add("immortalité = " + (immortal != null ? "highimmunity" : "medkit (repli)"));
            Sprite wings = IconTools.Eclaircie(FindSprite(null, "wings"), out string wingsFrom);
            notes.Add("vol libre = " + (wings != null ? wingsFrom : "jumppad (repli, " + wingsFrom + ")"));
            notes.Add("soigner tout = medkit");
            tab.Entries.Add(PowerEntry(Pouvoirs.IdImmortel, immortal ?? SandboxContent.PrefabSprite("medkit"), "power_immortal", "power_immortal_desc"));
            tab.Entries.Add(PowerEntry(Pouvoirs.IdVol, wings ?? SandboxContent.PrefabSprite("jumppad"), "power_flight", "power_flight_desc"));
            tab.Entries.Add(PowerEntry(Pouvoirs.IdSoin, SandboxContent.PrefabSprite("medkit"), "power_healall", "power_healall_desc"));
            Plugin.Diag("icônes de l'onglet Joueur : " + string.Join(" ; ", notes) + ".");
            return tab;
        }

        // Image du jeu par son nom : dans Resources/<dossier>, ou parmi les images déjà chargées puis tout Resources.
        private static Sprite FindSprite(string dossier, string nom)
        {
            try
            {
                if (dossier != null)
                    return Resources.LoadAll<Sprite>(dossier).FirstOrDefault(s => s != null && s.name == nom);
                return Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s != null && s.name == nom)
                       ?? Resources.LoadAll<Sprite>("").FirstOrDefault(s => s != null && s.name == nom);
            }
            catch { return null; }
        }

        // Tête de l'Experiment dans le panneau de santé (WoundView.headCharSprites[0], WoundView.cs:243, :296-308).
        private static Sprite ExperimentHead(PlayerCamera cam, out string from)
        {
            from = null;
            try
            {
                WoundView wv = WoundView.view ?? (cam.woundView != null ? cam.woundView.GetComponentInChildren<WoundView>(true) : null);
                Sprite s = JeuComplet.TeteExperiment(wv);
                if (s != null) from = "tête de l'Experiment (" + s.name + ")";
                return s;
            }
            catch { return null; }
        }

        private static CraftStyleMenu.Entry PowerEntry(string id, Sprite sprite, string nameKey, string descKey)
        {
            string name = Textes.T(nameKey);
            return new CraftStyleMenu.Entry
            {
                Id = id,
                Name = name,
                Search = name,
                Sprite = sprite,
                Color = Color.white,
                Description = Textes.T(descKey),
                Info = PowerInfo(id),
                Kind = 3,
            };
        }

        private static string PowerInfo(string id) =>
            id == Pouvoirs.IdSoin ? Textes.T("heal_hint") :
            Textes.T("power_state", Pouvoirs.Etat(id == Pouvoirs.IdImmortel ? Pouvoirs.Immortel : Pouvoirs.Vol));

        private static void TogglePower(PlayerCamera cam, CraftStyleMenu.Entry e)
        {
            if (e.Id == Pouvoirs.IdSoin) Pouvoirs.SoignerTout();
            else Pouvoirs.Basculer(e.Id);
            e.Info = PowerInfo(e.Id);
            Menu?.Refresh();
            cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
        }

        // ------------------------------------------------------------------ 1.2.0 : onglet Liquides

        // Un liquide par ligne (liste : SandboxContent.Liquids) ; la gourde teintée de sa couleur sert d'image.
        // Clic : le récipient tenu est vidé, puis rempli à ras bord (décision de Ced, 22/12/2026), comme la commande
        // « addliquid » (ConsoleScript.cs:942-968) mais SANS la console, donc sans CheckForCheats.
        private static CraftStyleMenu.Tab BuildLiquidTab()
        {
            var tab = new CraftStyleMenu.Tab { Name = Textes.T("tab_liquids"), NoQuantity = true };
            Sprite canteen = SandboxContent.PrefabSprite("canteen");
            foreach (SandboxContent.LiquidDef l in SandboxContent.Liquids())
            {
                tab.Entries.Add(new CraftStyleMenu.Entry
                {
                    Id = l.Id,
                    Name = l.Name,
                    Search = CraftStyleMenu.Clean(l.Name),
                    Sprite = canteen,
                    Color = new Color(l.Color.r, l.Color.g, l.Color.b, 1f),
                    Description = Textes.T("liquid_desc"),
                    Info = Textes.T("liquid_hint"),
                    Kind = 4,
                });
            }
            return tab;
        }

        // Le récipient de la main active (Body.handSlot), sinon celui de l'autre main.
        private static WaterContainerItem HeldContainer(Body body, out Item held)
        {
            held = null;
            foreach (int slot in new[] { body.handSlot, body.handSlot == 0 ? 1 : 0 })
            {
                Item it = body.GetItem(slot);
                WaterContainerItem w = it != null ? it.GetComponent<WaterContainerItem>() : null;
                if (w != null && w.Capacity > 0f) { held = it; return w; }
            }
            return null;
        }

        private static void FillHeld(PlayerCamera cam, CraftStyleMenu.Entry e)
        {
            WaterContainerItem w = HeldContainer(cam.body, out Item held);
            if (w == null)
            {
                cam.PlayUISound(PlayerCamera.UISoundType.Deny);
                try { cam.DoAlert(Textes.T("liquid_no_container")); } catch { }
                Plugin.Note("liquides : aucun récipient en main (" + e.Id + " non versé).");
                return;
            }
            w.DrainAll();
            float added = w.AddLiquid(e.Id, w.Capacity);
            cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
            try { cam.DoAlert(Textes.T("liquid_filled", held.fullName, e.Name, Mathf.RoundToInt(added))); } catch { }
            Plugin.Note("liquides : " + held.id + " vidé puis rempli de " + e.Id + " (" + added + " mL sur " + w.Capacity + ").");
        }

        // ------------------------------------------------------------------ 0.7.3 : ennemis

        private static readonly List<GameObject> tracked = new List<GameObject>();
        private static readonly List<GameObject> trackedDecor = new List<GameObject>(); // 0.7.4 : son butin n'est jamais suivi

        private static CraftStyleMenu.Tab BuildDecorTab()
        {
            string[] names = SandboxContent.DecorFilterNames();
            var tab = new CraftStyleMenu.Tab
            {
                Name = Textes.T("tab_decor"),
                FilterNames = names,
                FilterIcons = SandboxContent.DecorFilterIcons(),
                Quantities = SandboxContent.EnemyQuantities,
                ExtraLabel = () => Textes.T("remove_decor", trackedDecor.Count(g => g != null)),
                ExtraAction = RemoveDecor,
            };
            int missing = 0, noIcon = 0;
            foreach (SandboxContent.EnemyDef d in SandboxContent.Decor().OrderBy(x => x.Group).ThenBy(x => SandboxContent.EnemyName(x)))
            {
                string firstId = d.IdWallLeft ?? d.Id;
                GameObject prefab = Resources.Load<GameObject>(firstId);
                string name = SandboxContent.EnemyName(d);
                if (prefab == null) { missing++; Plugin.Note("décor " + d.Id + " : prefab introuvable ; non proposé."); continue; }
                enemyDefs[d.Id] = d;
                BuildingEntity be = prefab.GetComponent<BuildingEntity>();
                Plugin.Diag("décor " + d.Id + (d.IdWallRight != null ? "/" + d.IdWallRight : "") + " (« " + name + " », groupe " + d.Group + ", " +
                            SandboxContent.ModeName(d.Mode) + ") : " +
                            (be != null ? "requireGround " + (be.requireGround ? "oui" : "non") + " ; laisse : toujours [" + Drops(be.alwaysDrop, false) +
                                          "], au hasard [" + Drops(be.itemsDropOnDestroy, true) + "], tirés " + be.guaranteedDropAmount : "pas de BuildingEntity") +
                            " ; composants : " + string.Join(", ", prefab.GetComponents<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name)) + ".");
                // 0.7.4b : sans image (grabberplant, grabbershroom), l'icône du groupe ; sinon la grande image, qui est le
                // bouton d'apparition, restait masquée et l'élément ne pouvait pas être posé.
                // 0.7.5c : icône construite à partir des images du jeu (plantes dessinées par une ligne).
                Sprite icon = IconTools.Special(d.Id, out string iconFrom);
                if (iconFrom != null) Plugin.Diag("décor " + d.Id + " : icône " + (icon != null ? iconFrom : "spéciale impossible, " + iconFrom + " ; repli") + ".");
                icon = icon ?? SandboxContent.PrefabSprite(d.IconId) ?? SandboxContent.PrefabSprite(firstId);
                if (icon == null)
                {
                    noIcon++;
                    icon = tab.FilterIcons != null && d.Group < tab.FilterIcons.Length ? tab.FilterIcons[d.Group] : null;
                    Plugin.Diag("décor " + d.Id + " : pas d'image dans le jeu ; icône du groupe " + names[d.Group] + (icon != null ? "." : " introuvable aussi."));
                }
                tab.Entries.Add(new CraftStyleMenu.Entry
                {
                    Id = d.Id,
                    Name = name,
                    Search = name,
                    Sprite = icon,
                    Color = Color.white,
                    Description = SandboxContent.GroupDesc(d.Group),
                    Info = Textes.T("info_decor", names[d.Group], SandboxContent.ModeName(d.Mode)) +
                           (string.IsNullOrEmpty(d.Layers) ? "" : Textes.T("info_decor_layer", SandboxContent.EnemyLayers(d))),
                    Filter = d.Group,
                    Kind = 2,
                });
            }
            Plugin.Diag("décor : " + tab.Entries.Count + " éléments proposés" + (missing > 0 ? ", " + missing + " introuvable(s)" : "") +
                        ", " + noIcon + " avec l'icône de leur groupe.");
            return tab;
        }

        private static void RemoveDecor()
        {
            int n = 0;
            foreach (GameObject g in trackedDecor)
                if (g != null) { UnityEngine.Object.Destroy(g); n++; }
            trackedDecor.Clear();
            Plugin.Diag("décor retiré : " + n + ".");
        }
        private static readonly Dictionary<string, SandboxContent.EnemyDef> enemyDefs = new Dictionary<string, SandboxContent.EnemyDef>();
        private static SpawnMenuWatcher instance;

        private void Awake() => instance = this;

        private static CraftStyleMenu.Tab BuildEnemyTab()
        {
            var tab = new CraftStyleMenu.Tab
            {
                Name = Textes.T("tab_enemies"),
                Quantities = SandboxContent.EnemyQuantities,
                ExtraLabel = () => Textes.T("remove_enemies", tracked.Count(g => g != null)),
                ExtraAction = RemoveEnemies,
            };
            enemyDefs.Clear();
            foreach (SandboxContent.EnemyDef d in SandboxContent.Enemies().OrderBy(x => x.SortLayer).ThenBy(x => SandboxContent.EnemyName(x)))
            {
                enemyDefs[d.Id] = d;
                GameObject prefab = Resources.Load<GameObject>(d.Id);
                string name = SandboxContent.EnemyName(d);
                if (prefab == null)
                {
                    Plugin.Note("ennemi " + d.Id + " : prefab introuvable ; non proposé.");
                    continue;
                }
                BuildingEntity be = prefab.GetComponent<BuildingEntity>();
                Plugin.Diag("ennemi " + d.Id + " (« " + name + " », couche " + d.Layers + ") : " +
                            (be != null ? "BuildingEntity, requireGround " + (be.requireGround ? "oui" : "non") : "pas de BuildingEntity") +
                            " ; composants : " + string.Join(", ", prefab.GetComponents<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name)) +
                            (be != null ? " ; laisse à sa mort : toujours [" + Drops(be.alwaysDrop, false) + "], au hasard [" + Drops(be.itemsDropOnDestroy, true) +
                                          "], tirés " + be.guaranteedDropAmount : "") + ".");
                // 0.7.5c : icône construite à partir des images du jeu (garde : silhouette en gris clair).
                Sprite icon = IconTools.Special(d.Id, out string iconFrom);
                if (iconFrom != null) Plugin.Diag("ennemi " + d.Id + " : icône " + (icon != null ? iconFrom : "spéciale impossible, " + iconFrom + " ; repli " + d.IconId) + ".");
                icon = icon ?? SandboxContent.PrefabSprite(d.IconId) ?? SandboxContent.PrefabSprite(d.Id);
                tab.Entries.Add(new CraftStyleMenu.Entry
                {
                    Id = d.Id,
                    Name = name,
                    Search = name,
                    Sprite = icon,
                    Color = Color.white,
                    Description = SandboxContent.EnemyDesc(d),
                    Info = Textes.T("info_enemy_layer", SandboxContent.EnemyLayers(d)),
                    Kind = 1,
                });
            }
            try
            {
                Plugin.Diag("ennemis : réglage de partie « enemystrength » = " + WorldGeneration.GetRunSettingFloat("enemystrength").ToString("0.##") + ".");
            }
            catch (Exception e)
            {
                Plugin.Diag("ennemis : réglage « enemystrength » illisible (" + e.Message + ").");
            }
            return tab;
        }

        // ---- 0.7.3b : mode « cliquer pour poser » (décision de heuryus après le test P) ----
        // Choix dans le menu → le menu se ferme → clic gauche dans le monde = endroit ; Échap ou clic droit = annuler.
        // L'écran-filtre reste actif : les clics ne vont pas à la barre du jeu. HandleInput reste bloqué.
        internal static bool Placing { get; private set; }
        private static CraftStyleMenu.Entry placeEntry;
        private static int placeCount, placeFrame;
        // 0.8.3 : 25 → 60 m (accord de heuryus du 06/12). 25 m était une marge de prudence de la 0.7.3b, sans raison
        // technique : le jeu garde les collisions de tout le monde chargé et ne cache que l'affichage au-delà de
        // 3 chunks de 64 (WorldGeneration.cs:1605-1631). 60 m ≈ un écran, même dézoomé.
        private const float MaxPlaceDistance = 60f;

        // 0.8.3 : refus visibles à l'écran (avant : journal de diagnostic et son « refus » seulement).
        private static void Refuse(PlayerCamera cam, string key, params object[] args)
        {
            cam.PlayUISound(PlayerCamera.UISoundType.Deny);
            string msg = Textes.T(key, args);
            try { cam.DoAlert(msg); } catch { }
            Plugin.Note("placement refusé : " + msg);
        }

        private static void StartPlacement(PlayerCamera cam, CraftStyleMenu.Entry e, int count)
        {
            placeEntry = e;
            placeCount = count;
            placeFrame = Time.frameCount;
            Placing = true;
            Menu.Close(false);
            Menu.SetBlocker(true);
            Plugin.Diag("placement : " + e.Id + " x" + count + " ; clic gauche pour poser, Échap ou clic droit pour annuler.");
            try
            {
                cam.DoAlert(Textes.T("place_alert", e.Name));
            }
            catch { }
        }

        internal static void EndPlacement(string why)
        {
            if (!Placing) return;
            Placing = false;
            placeEntry = null;
            if (Menu != null && Menu.Root != null) Menu.SetBlocker(false);
            if (why != null) Plugin.Diag("placement annulé (" + why + ").");
        }

        // Appelé dans Update tant que Placing est vrai.
        private static void TickPlacement(PlayerCamera cam)
        {
            string why = WhyNot(cam, allowOpenMenu: true);
            if (why != null) { EndPlacement(why); return; }
            if (Time.frameCount == placeFrame) return;
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyBinds.GetBind("pause")) || Input.GetKeyDown(Plugin.OpenKey.Value))
            {
                cam.PlayUISound(PlayerCamera.UISoundType.Close);
                EndPlacement("par le joueur");
                return;
            }
            if (!Input.GetMouseButtonDown(0) || Camera.main == null) return;
            Vector2 target = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            if (SpawnEnemyAt(cam, placeEntry, placeCount, target)) EndPlacement(null);
        }

        // Comme la génération du monde (WorldGeneration.DistributeEntities, :1735-1772), sans la console :
        // posé au sol sous le point cliqué, blockPlacedOn réglé, CheckSeating abonné si requireGround.
        // Renvoie faux (refus, on reste en placement) si rien n'a pu être créé.
        private static bool SpawnEnemyAt(PlayerCamera cam, CraftStyleMenu.Entry e, int count, Vector2 target)
        {
            Body body = cam.body;
            WorldGeneration w = WorldGeneration.world;
            if (body == null || w == null || e == null || !enemyDefs.TryGetValue(e.Id, out SandboxContent.EnemyDef d)) return true;
            int ground = LayerMask.GetMask("Ground");
            Vector2 player = body.transform.position;
            float far = Vector2.Distance(player, target);
            if (far > MaxPlaceDistance)
            {
                Plugin.Diag("placement " + e.Id + " : joueur " + P(player) + ", cible " + P(target) + ".");
                Refuse(cam, "place_too_far", far.ToString("0"), MaxPlaceDistance.ToString("0"));
                return false;
            }
            if (Physics2D.OverlapPoint(target, ground))
            {
                Plugin.Diag("placement " + e.Id + " : joueur " + P(player) + ", cible " + P(target) + ".");
                Refuse(cam, "place_in_rock");
                return false;
            }
            // 1.2.0 : grand Thornback, un seul à la fois et loin des bords (GrandThornback.cs), vérifié AVANT la création.
            if (e.Id == GrandThornback.Id)
            {
                count = 1;
                if (GrandThornback.Vivants(tracked) > 0)
                {
                    Refuse(cam, "elder_one");
                    return false;
                }
                RaycastHit2D sol = Physics2D.Raycast(target, Vector2.down, Mathf.Infinity, ground);
                if (!sol)
                {
                    Refuse(cam, "place_no_ground");
                    return false;
                }
                Vector2 centre = sol.point + Vector2.up * d.Offset;
                string cle = GrandThornback.Refus(w, centre, player, SandboxSession.Room, out string detail);
                if (cle != null)
                {
                    Plugin.Diag("placement " + e.Id + " refusé : " + detail + " ; joueur " + P(player) + ", centre prévu " + P(centre) + ".");
                    Refuse(cam, cle);
                    return false;
                }
                Plugin.Diag("placement " + e.Id + " : centre prévu " + P(centre) + ", loin des bords" + (SandboxSession.Room ? " et des murs de la Salle." : "."));
            }
            bool before = JeuComplet.TricheMarquee();
            int made = 0, skipped = 0;
            string error = null, lastSkip = null;
            var created = new List<(GameObject go, Vector2 at)>();
            bool wall = d.Mode == SandboxContent.PlaceMode.Wall || d.Mode == SandboxContent.PlaceMode.Turret;
            Vector2 axis = wall ? Vector2.up : Vector2.right; // au mur : écartés à la verticale
            var used = new List<Vector2>(); // points visés déjà pris
            int shifted = 0;
            for (int i = 0; i < count; i++)
            {
                float k = (i - (count - 1) / 2f) * 1.5f;
                Vector2 p = target + axis * k;
                try
                {
                    // 1.1.0f : point dans la roche ou sans appui → points voisins sur le même axe, par pas de 0,5 m
                    // jusqu'à 3 m de chaque côté, à 1 m au moins des points déjà pris ; sauté seulement si rien ne va.
                    // (Recherche plus large et contrôle de ligne essayés en 1.1.0f2, abandonnés : voir BUGS_CONNUS.md.)
                    GameObject go = null;
                    Vector2 pos = p;
                    string firstSkip = null;
                    for (int s = 0; s <= 12 && go == null; s++)
                    {
                        float off = (s + 1) / 2 * 0.5f * (s % 2 == 1 ? 1f : -1f); // 0, +0,5, -0,5, +1, -1…
                        Vector2 q = p + axis * off;
                        if (used.Exists(u => Vector2.Distance(u, q) < 1f)) continue;
                        string skip;
                        if (Physics2D.OverlapPoint(q, ground)) skip = "place_in_rock";
                        else
                        {
                            go = PlaceOne(w, d, q, ground, out pos, out skip);
                            if (skip == null && go == null) { error = "introuvable"; break; }
                        }
                        if (go != null) { used.Add(q); if (s > 0) shifted++; }
                        else if (firstSkip == null) firstSkip = skip;
                    }
                    if (error != null) break;
                    if (go == null) { skipped++; lastSkip = firstSkip; continue; }
                    made++;
                    (e.Kind == 2 ? trackedDecor : tracked).Add(go);
                    created.Add((go, pos));
                }
                catch (Exception ex)
                {
                    error = ex.GetType().Name + " : " + ex.Message;
                    break;
                }
            }
            bool after = JeuComplet.TricheMarquee();
            if (after != before || error != null) // 0.8.0 : toujours écrit si le marquage change ou en cas d'erreur
                Plugin.Warn("apparition " + e.Id + " : " + (error != null ? "ERREUR " + error + " ; " : "") +
                            "marquage triche " + (after == before ? "inchangé." : "CHANGÉ (" + before + " → " + after + ")."));
            Plugin.Diag("apparition " + (e.Kind == 2 ? "décor" : "ennemi") + " : " + e.Id + " x" + count + " (" + made + " créé(s) dont " + shifted + " décalé(s), " + skipped + " sauté(s)" +
                        (lastSkip != null ? ", dernier sauté : " + lastSkip : "") + ") ; joueur " + P(player) +
                        ", cible " + P(target) + " (à " + far.ToString("0.0") + " m)" +
                        (created.Count > 0 ? ", posé(s) : " + string.Join(", ", created.Select(c => P(c.at) + " à " + Vector2.Distance(player, c.at).ToString("0.0") + " m")) : "") +
                        (error != null ? " ; ERREUR " + error : "") +
                        " ; marquage triche : " + (after == before ? "inchangé." : "ATTENTION, changé (" + before + " → " + after + ")."));
            if (made == 0)
            {
                if (error == null && lastSkip != null) Refuse(cam, lastSkip);
                else cam.PlayUISound(PlayerCamera.UISoundType.Deny);
            }
            else
            {
                cam.PlayUISound(PlayerCamera.UISoundType.MiniClick);
                // 0.8.3 : posé au sol loin sous la cible et hors de l'écran → message, sinon on croirait que rien n'est posé.
                if (d.Mode == SandboxContent.PlaceMode.Ground && Camera.main != null)
                {
                    Vector2 at = created[0].at;
                    Vector3 vp = Camera.main.WorldToViewportPoint(at);
                    if (vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f)
                    {
                        string m = Textes.T("place_far_below", (target.y - at.y).ToString("0"));
                        try { cam.DoAlert(m); } catch { }
                        Plugin.Note("placement : " + m);
                    }
                }
                // 1.1.0f : message seulement si des exemplaires n'ont trouvé aucune place, même décalés.
                if (skipped > 0)
                {
                    string m = Textes.T("place_partial", made, count);
                    try { cam.DoAlert(m); } catch { }
                    Plugin.Note("placement : " + m + " (" + e.Id + ", dernier sauté : " + lastSkip + ")");
                }
            }
            if (made > 0 && instance != null) instance.StartCoroutine(CheckLater((e.Kind == 2 ? "décor " : "ennemi ") + e.Id, created));
            return made > 0;
        }

        // 0.7.4 : un élément posé selon son mode (sol, plafond, mur, tourelle), comme DistributeEntities
        // (:1735-1772 : création à point − dir × décalage, blockPlacedOn = point + dir × 0,5, CheckSeating si
        // requireGround) et la pose des tourelles (:2093-2097). Rotation = celle du prefab (:1752).
        // skip != null : rien de créé, avec la raison.
        private static GameObject PlaceOne(WorldGeneration w, SandboxContent.EnemyDef d, Vector2 p, int ground, out Vector2 pos, out string skip)
        {
            pos = p;
            skip = null;
            float want = d.Offset + (d.Deviation > 0f ? UnityEngine.Random.Range(-d.Deviation, d.Deviation) : 0f);
            Vector2 dir;
            RaycastHit2D hit;
            string id = d.Id;
            float side = 0f;
            switch (d.Mode)
            {
                case SandboxContent.PlaceMode.Ceiling:
                    dir = Vector2.up;
                    hit = Physics2D.Raycast(p, dir, 15f, ground);
                    if (!hit) { skip = "place_no_ceiling"; return null; }
                    break;
                case SandboxContent.PlaceMode.Wall:
                case SandboxContent.PlaceMode.Turret:
                    RaycastHit2D l = Physics2D.Raycast(p, Vector2.left, 6f, ground);
                    RaycastHit2D r = Physics2D.Raycast(p, Vector2.right, 6f, ground);
                    if (!l && !r) { skip = "place_no_wall"; return null; }
                    bool useLeft = l && (!r || l.distance <= r.distance);
                    hit = useLeft ? l : r;
                    side = useLeft ? -1f : 1f;
                    dir = new Vector2(side, 0f);
                    string v = useLeft ? d.IdWallLeft : d.IdWallRight;
                    if (!string.IsNullOrEmpty(v)) id = v;
                    if (d.Mode == SandboxContent.PlaceMode.Turret) want = 1f;
                    break;
                default:
                    // 0.8.3 (demande de heuryus) : premier sol en dessous, quelle que soit la hauteur (avant : 15 m au plus),
                    // comme la génération du jeu qui pose tout au sol sous un point (WorldGeneration.cs:1737-1754).
                    dir = Vector2.down;
                    hit = Physics2D.Raycast(p, dir, Mathf.Infinity, ground);
                    if (!hit) { skip = "place_no_ground"; return null; }
                    break;
            }
            // Ne pas naître dans la roche d'en face : la hauteur est limitée par ce qu'il y a de l'autre côté.
            want = Mathf.Max(want, 0f);
            RaycastHit2D back = Physics2D.Raycast(hit.point - dir * 0.1f, -dir, want + 0.5f, ground);
            if (back) want = Mathf.Max(0f, Mathf.Min(want, back.distance - 0.5f));
            pos = hit.point - dir * want;

            GameObject prefab = Resources.Load<GameObject>(id);
            float rot = prefab != null ? prefab.transform.eulerAngles.z : 0f;
            GameObject go = Utils.Create(id, pos, rot);
            if (go == null) return null;
            if (d.Mode == SandboxContent.PlaceMode.Turret)
            {
                go.transform.localScale = new Vector2(-side, 1f); // tournée vers le vide (:2097)
                return go;
            }
            if (d.FlipOnRight && side > 0f) go.transform.localScale = new Vector3(-1f, 1f, 1f);
            if (go.TryGetComponent<BuildingEntity>(out BuildingEntity be))
            {
                Vector2Int bp = w.WorldToBlockPos(hit.point + dir * 0.5f);
                be.blockPlacedOn = bp;
                if (be.requireGround && w.ChunkUpdated != null)
                {
                    int cx = bp.x / WorldGeneration.CHUNKSIZE, cy = bp.y / WorldGeneration.CHUNKSIZE;
                    if (cx >= 0 && cy >= 0 && cx < w.ChunkUpdated.GetLength(0) && cy < w.ChunkUpdated.GetLength(1) && w.ChunkUpdated[cx, cy] != null)
                        w.ChunkUpdated[cx, cy].AddListener(be.CheckSeating);
                }
            }
            return go;
        }

        private static string Drops(ItemDrop[] list, bool chance) =>
            list == null || list.Length == 0 ? "" :
            string.Join(", ", list.Where(x => x != null).Select(x => x.id + (chance ? " " + (x.chance * 100f).ToString("0") + " %" : "")));

        private static string P(Vector2 v) => "(" + v.x.ToString("0.0") + " ; " + v.y.ToString("0.0") + ")";

        // ---- 0.7.3b : ce que laissent nos ennemis à leur mort (le noyau exposé de la Manifestation, qui en recrée 2,
        //      CustomItemBehaviour.cs:362-368). Suivi pour que « Retirer » l'enlève aussi.
        private static readonly List<Item> trackedDrops = new List<Item>();

        internal static bool IsTracked(GameObject g) => g != null && tracked.Contains(g);

        // 0.7.3c (décision de heuryus) : seul le noyau exposé est suivi ; le butin (carcasses, glandes…) reste au joueur.
        internal static void TrackDrop(Item i)
        {
            if (i == null || trackedDrops.Contains(i) || !IsCore(i)) return;
            trackedDrops.Add(i);
            Plugin.Diag("objet laissé par un ennemi suivi : " + i.name + ".");
        }

        private static bool IsCore(Item i) => i != null && i.name.StartsWith("exposedcore", StringComparison.OrdinalIgnoreCase);

        // Une Manifestation qui naît à moins de 1,5 m d'un noyau suivi arrivé à 0 % est l'une des 2 qu'il recrée.
        internal static void MaybeAdopt(GameObject enemy)
        {
            if (enemy == null || tracked.Contains(enemy)) return;
            foreach (Item i in trackedDrops)
            {
                if (i == null || !i.name.StartsWith("exposedcore", StringComparison.OrdinalIgnoreCase) || i.condition > 0f) continue;
                if (Vector2.Distance(i.transform.position, enemy.transform.position) > 1.5f) continue;
                tracked.Add(enemy);
                Plugin.Diag("Manifestation recréée par un noyau suivi : ajoutée aux ennemis suivis.");
                return;
            }
        }

        private static System.Collections.IEnumerator CheckLater(string id, List<(GameObject go, Vector2 at)> created)
        {
            yield return new WaitForSecondsRealtime(3f);
            var parts = new List<string>();
            foreach (var c in created)
            {
                if (c.go == null) { parts.Add("détruit"); continue; }
                BuildingEntity be = c.go.GetComponent<BuildingEntity>();
                parts.Add("vivant" + (be != null ? ", santé " + be.health.ToString("0") : "") + ", a bougé de " +
                          Vector2.Distance(c.at, c.go.transform.position).ToString("0.0") + " m");
            }
            Plugin.Diag(id + " 3 s après : " + string.Join(" ; ", parts) + ".");
        }

        private static void RemoveEnemies()
        {
            int n = 0, cores = 0, kept = 0;
            foreach (GameObject g in tracked)
                if (g != null) { UnityEngine.Object.Destroy(g); n++; }
            tracked.Clear();
            foreach (Item i in trackedDrops)
            {
                if (!IsCore(i)) continue;
                if (i.transform.parent != null) { kept++; continue; } // ramassé : il reste au joueur
                UnityEngine.Object.Destroy(i.gameObject);
                cores++;
            }
            trackedDrops.Clear();
            Plugin.Diag("ennemis retirés : " + n + " ; noyaux retirés : " + cores +
                        (kept > 0 ? " ; " + kept + " noyau(x) ramassé(s), gardé(s)" : "") + " (le butin reste au sol).");
        }

        private static void Spawn(PlayerCamera cam, CraftStyleMenu.Entry e, int count)
        {
            Body body = cam.body;
            if (body == null) return;
            bool before = JeuComplet.TricheMarquee();
            Vector2 origin = body.transform.position;
            int made = 0, picked = 0;
            string error = null;
            for (int i = 0; i < count; i++)
            {
                float dx = count == 1 ? 0f : Mathf.Lerp(-1f, 1f, i / (float)(count - 1));
                Vector2 pos = origin + new Vector2(dx, 1f);
                try
                {
                    GameObject go = Utils.Create(e.Id, pos, 0f);
                    if (go == null) { error = "introuvable"; break; }
                    made++;
                    if (go.TryGetComponent<Item>(out Item item))
                    {
                        item.SetCondition(1f);
                        if (go.TryGetComponent<AmmoScript>(out AmmoScript ammo) && ammo.itemType == AmmoScript.AmmoItemType.Magazine)
                            ammo.rounds = ammo.maxRounds;
                        if (Vector2.Distance(go.transform.position, body.transform.position) < 2f)
                        {
                            body.AutoPickUpItem(item);
                            if (item.transform.parent != null) picked++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    error = ex.GetType().Name + " : " + ex.Message;
                    break;
                }
            }
            bool after = JeuComplet.TricheMarquee();
            if (after != before || error != null) // 0.8.0 : toujours écrit si le marquage change ou en cas d'erreur
                Plugin.Warn("apparition " + e.Id + " : " + (error != null ? "ERREUR " + error + " ; " : "") +
                            "marquage triche " + (after == before ? "inchangé." : "CHANGÉ (" + before + " → " + after + ")."));
            Plugin.Diag("apparition : " + e.Id + " x" + count + " (" + made + " créé(s), " + picked + " dans l'inventaire, " +
                        (made - picked) + " au sol)" + (error != null ? " ; ERREUR " + error : "") + " ; marquage triche : " +
                        (after == before ? "inchangé." : "ATTENTION, changé (" + before + " → " + after + ")."));
            cam.PlayUISound(made > 0 ? PlayerCamera.UISoundType.MiniClick : PlayerCamera.UISoundType.Deny);
        }
    }

    // Tant que le menu d'apparition est ouvert, le jeu ne lit plus le clavier ni la souris pour le joueur
    // (mouvement, attaque, craft, pause…), comme il le fait pour son vrai craft (PlayerCamera.cs:1347).
    // Échap ou la touche « iteminteract » ferment le menu, comme le craft (PlayerCamera.cs:1308, :1339).
    [HarmonyPatch(typeof(PlayerCamera), "HandleInput")]
    internal static class SpawnMenuInputPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(PlayerCamera __instance)
        {
            if (SpawnMenuWatcher.Placing)
            {
                // 0.7.3b : mode placement : le jeu ne lit pas les touches ; Échap / clic droit sont lus par le watcher.
                if (__instance.body != null) __instance.body.moveDir = Vector2.zero;
                return false;
            }
            if (!SpawnMenuWatcher.IsOpen) return true;
            if (__instance.body != null) __instance.body.moveDir = Vector2.zero;
            if (Input.GetKeyDown(KeyBinds.GetBind("pause")) ||
                (!SpawnMenuWatcher.Menu.SearchFocused && Input.GetKeyDown(KeyBinds.GetBind("iteminteract"))))
            {
                SpawnMenuWatcher.Menu.Close();
            }
            return false;
        }
    }

    // 0.7.3b : à la mort d'un ennemi SUIVI (créé par le menu), les objets qu'il laisse (BuildingEntity.CheckDamage,
    // BuildingEntity.cs:109-185) sont suivis aussi, pour que « Retirer » les enlève. Hors session ou pour tout autre
    // bâtiment : rien.
    [HarmonyPatch(typeof(BuildingEntity), "CheckDamage")]
    internal static class EnemyDropTrackPatch
    {
        private static void Prefix(BuildingEntity __instance, out HashSet<int> __state)
        {
            __state = null;
            try
            {
                if (!SandboxSession.Active || !JeuComplet.VaMourir(__instance)) return;
                if (!SpawnMenuWatcher.IsTracked(__instance.gameObject)) return;
                __state = new HashSet<int>(UnityEngine.Object.FindObjectsOfType<Item>().Select(i => i.GetInstanceID()));
            }
            catch { __state = null; }
        }

        private static void Postfix(HashSet<int> __state)
        {
            if (__state == null) return;
            try
            {
                foreach (Item i in UnityEngine.Object.FindObjectsOfType<Item>())
                    if (!__state.Contains(i.GetInstanceID())) SpawnMenuWatcher.TrackDrop(i);
            }
            catch { }
        }
    }

    // 0.7.3b : une Manifestation recréée par un noyau suivi (CustomItemBehaviour.cs:362-368) est suivie elle aussi.
    [HarmonyPatch(typeof(CrystalEnemy), "Awake")]
    internal static class CrystalAdoptPatch
    {
        private static void Postfix(CrystalEnemy __instance)
        {
            if (!SandboxSession.Active) return;
            try { SpawnMenuWatcher.MaybeAdopt(__instance.gameObject); }
            catch { }
        }
    }
}
