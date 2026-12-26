using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace CUSandbox
{
    // 1.1.0a : édition du jeu (démo ou jeu complet), fixée une fois au chargement (Plugin.Awake → Filets.Demo).
    internal static class Edition
    {
        internal static bool Demo { get; set; }
    }

    // 1.1.0a : SEUL endroit du mod qui utilise des éléments du jeu complet absents de la démo
    // (rapports\2026-12-10_etude_demo.md §2). Avec Mono, une méthode qui cite un membre absent échoue entièrement
    // à son premier appel : chaque usage est donc rangé dans une petite méthode privée, jamais mise en ligne
    // (NoInlining), appelée seulement hors démo. Les méthodes internes ci-dessous ne citent aucun membre absent :
    // dans la démo, elles rendent une valeur neutre sans jamais compiler la méthode privée.
    // Vérification à chaque version : compilée contre la DLL de la démo, la copie du mod ne doit avoir d'erreurs
    // que dans ce fichier (et l'attribut de AchievementBlockPatch, Patches.cs).
    internal static class JeuComplet
    {
        // ---- Marquage « commande de triche » (SteamManager.disableAchievements) ; la démo n'en a pas ----

        internal static bool TricheMarquee() => !Edition.Demo && LireTriche();

        internal static void RemettreTriche(bool valeur)
        {
            if (!Edition.Demo) EcrireTriche(valeur);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LireTriche() => SteamManager.disableAchievements;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EcrireTriche(bool valeur) => SteamManager.disableAchievements = valeur;

        // ---- Choix du personnage (PreRunScript.characterSelected) ; la démo n'a que l'Experiment ----

        internal static void ChoisirPersonnage(int personnage)
        {
            if (!Edition.Demo) EcrirePersonnage(personnage);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EcrirePersonnage(int personnage) => PreRunScript.characterSelected = personnage;

        // ---- Menu F3 : états qui empêchent de l'ouvrir ----

        internal static bool Cinematique(WorldGeneration w) => !Edition.Demo && LireCinematique(w);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LireCinematique(WorldGeneration w) => w.cutsceneActive;

        internal static bool PersonnalisationOuverte(PlayerCamera cam) => !Edition.Demo && LirePersonnalisation(cam);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LirePersonnalisation(PlayerCamera cam) => cam.itemCustomizer != null && cam.itemCustomizer.activeSelf;

        // ---- Icône : tête de l'Experiment (WoundView.headCharSprites[0]) ----

        // 1.2 (finition) : la démo n'a pas headCharSprites ; elle n'a que l'Experiment, dont la tête est l'image
        // de départ de limbImages[0] (même champ dans les deux jeux), au lieu du repli « trousse de soin ».
        internal static Sprite TeteExperiment(WoundView wv) => wv == null ? null : Edition.Demo ? TeteDemo(wv) : LireTete(wv);

        private static Sprite TeteDemo(WoundView wv) =>
            wv.limbImages != null && wv.limbImages.Length > 0 && wv.limbImages[0] != null ? wv.limbImages[0].sprite : null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Sprite LireTete(WoundView wv) =>
            wv.headCharSprites != null && wv.headCharSprites.Length > 0 ? wv.headCharSprites[0] : null;

        // ---- Onglet Joueur ----

        // Diagnostic du saut : « oui », « non », ou « ? » dans la démo (Body.hasLegs absent).
        internal static string AJambes(Body b) => Edition.Demo ? "?" : (LireJambes(b) ? "oui" : "non");

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LireJambes(Body b) => b.hasLegs;

        // Soins du jeu (Body.Heal, absent de la démo). Faux si rien n'a été fait (démo : prévu en 1.1.0e).
        internal static bool SoignerCorps(Body b)
        {
            if (Edition.Demo) return false;
            Soigner(b);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Soigner(Body b) => b.Heal(false);

        // ---- Peluche du menu : événements saisonniers (SeasonalManager, absent de la démo) ----

        // Nom de l'événement en cours (« None », « Halloween », « Holidays ») ; « None » dans la démo.
        internal static string EvenementSaisonnier() => Edition.Demo ? "None" : LireEvenement();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string LireEvenement() => SeasonalManager.GetSeasonalEvent().ToString();

        // Décorations saisonnières du menu (PreRunScript.halloweenLayers et holidayLayers), ajoutées à la liste.
        internal static void DecorationsSaisonnieres(PreRunScript menu, List<GameObject> decos)
        {
            if (!Edition.Demo) AjouterDecorations(menu, decos);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AjouterDecorations(PreRunScript menu, List<GameObject> decos)
        {
            if (menu.halloweenLayers != null) decos.AddRange(menu.halloweenLayers);
            if (menu.holidayLayers != null) decos.AddRange(menu.holidayLayers);
        }

        // ---- Butin des ennemis suivis (EnemyDropTrackPatch, SpawnMenu.cs) ----

        // Vrai si CheckDamage va lancer la destruction (vie < 0,5 et destruction pas encore lancée). Faux dans la démo
        // (champs absents ; la mort y est gérée par BuildingEntity.Update, nouvelle cible prévue en 1.1.0e).
        internal static bool VaMourir(BuildingEntity b) => !Edition.Demo && LireVaMourir(b);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LireVaMourir(BuildingEntity b) => b._health < 0.5f && !b.didDestroyRoutine;

        // ---- Diagnostics ----

        internal static bool ChuteDure(WorldGeneration w) => !Edition.Demo && LireChute(w);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LireChute(WorldGeneration w) => w.hasRagdolled;

        internal static bool ObjetSecret(ItemInfo info) => !Edition.Demo && info != null && LireSecret(info);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LireSecret(ItemInfo info) => info.secret;
    }
}
