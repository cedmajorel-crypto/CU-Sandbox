namespace CUSandbox
{
    // État de la session sandbox. Il vit UNIQUEMENT en mémoire (champs statiques) : jamais écrit dans
    // PlayerPrefs, un fichier, la config ou la sauvegarde. Fermer le jeu l'efface.
    // (0.8.2e : seule exception, la copie de la sauvegarde et sa marque, dans AppData\LocalLow\Orsoniks\CUSandbox\ depuis la 1.1.0b, voir SauvegardeCopie.cs.)
    //
    // Cycle de vie :
    //   bouton Sandbox du menu        → Request()            : Pending
    //   WorldGeneration.Awake         → PromoteOnWorldAwake() : Pending → Active
    //   chargement du menu (PreGen)   → Close()               : tout à false
    //   StartRun / LoadRun / StartTutorial → CancelPending()  : une vraie partie ne peut pas hériter de Pending
    internal static class SandboxSession
    {
        internal static bool Pending { get; private set; }
        internal static bool Active { get; private set; }

        // 0, 1, 2 ; -1 = hôte de lobby : le personnage est celui du lobby (Together), on n'y touche pas.
        internal static int Character { get; private set; }
        // Index de couche (0 = couche 1) ; -1 = non choisi : on laisse celle de la scène.
        internal static int Layer { get; private set; } = -1;
        // Vrai = sol plat Debug (lobby seulement, chemin validé en 0.5). Faux = vraie couche (génération normale).
        internal static bool Flat { get; private set; }
        // Vrai = la Salle (monde Tutorial + cours SandboxCourse, SandboxRoom.cs). Solo seulement.
        internal static bool Room { get; private set; }
        // 0.6.2 : cases d'apparition naturelle. Tout coché hors vraie couche en solo (Salle, sol plat).
        internal static SandboxContent.Spawns Spawns { get; private set; } = SandboxContent.Spawns.All;
        // 1.2.0 : entraînement dans la vraie partie. Le monde vient d'une COPIE d'un emplacement (Entrainement.cs) :
        // personnage et couche de l'emplacement, ni Salle, ni sol plat, cases toutes cochées. Seul cas où le filet
        // du chargement (PracticeLoadFilterPatch) laisse charger un fichier, et seulement dans entrainement\.
        internal static bool Practice { get; private set; }
        // 1.2.0 : une session a tourné puis s'est fermée à ce lancement (rappel d'endorsement, RappelEndorsement.cs).
        internal static bool SessionFinie { get; set; }

        // Les filets (sauvegarde, succès, progression, commandes, apparition) ne s'appliquent que si vrai.
        // Pending compte aussi : PlayerCamera.Awake (lastchar) peut passer avant WorldGeneration.Awake.
        internal static bool Protecting => Pending || Active;

        // État des succès avant la session (SteamManager.disableAchievements). Une commande de triche hors tutoriel
        // le met à true jusqu'au redémarrage du jeu (ConsoleScript.cs:1387-1393), et une vraie partie l'écrirait
        // ensuite dans sa sauvegarde (SaveSystem.cs:213, cheatedSave ; Together : en-tête CHEATED de mp_save).
        // On le remet comme avant à la fin de la session, AVANT tout lancement d'une vraie partie.
        private static bool snapshotTaken;
        private static bool achievementsWereDisabled;

        // practice (1.2.0) : entraînement, layer = numéro de couche de l'emplacement (journal seulement : la couche vient
        // de la copie chargée, Layer reste -1).
        internal static void Request(int character, int layer, bool flat, bool room, SandboxContent.Spawns spawns, bool practice = false)
        {
            Practice = practice;
            Character = character;
            Layer = practice ? -1 : layer;
            Flat = flat && !practice;
            Room = room && !flat && !practice;
            Spawns = (Flat || Room || practice) ? SandboxContent.Spawns.All : spawns;
            Pending = true;
            if (!snapshotTaken)
            {
                achievementsWereDisabled = JeuComplet.TricheMarquee();
                snapshotTaken = true;
            }
            if (practice)
                Plugin.Note("session sandbox demandée : entraînement dans la vraie partie (copie d'un emplacement), personnage " +
                            character + ", couche " + layer + " (de l'emplacement).");
            else
                Plugin.Note("session sandbox demandée : personnage " + (character < 0 ? "lobby" : character.ToString()) +
                            (Room ? ", Salle (bac à sable du tutoriel)."
                                  : ", couche " + (layer + 1) + (flat ? ", sol plat (lobby)." : ", monde normal.")));
            Plugin.Diag("cases : " + Spawns.Describe() + ((flat || Room) ? " (forcées : vraies couches en solo seulement)." : "."));
            // 0.8.2e : copie de la sauvegarde, remise en place au retour au menu. 1.1.0b : prise AVANT, dans
            // MenuEntry.Launch ; sans copie, Request n'est pas appelé (pas de session).
        }

        // Appelé dans WorldGeneration.Awake. Vrai si ce monde est un monde sandbox.
        internal static bool PromoteOnWorldAwake()
        {
            if (!Pending && !Active) return false;
            if (!Active) { Plugin.Note("session sandbox ouverte."); Pouvoirs.ToutCouper("nouvelle session"); } // 0.8.2 : désactivés par défaut
            Active = true;
            Pending = false;
            return true;
        }

        internal static void CancelPending(string why)
        {
            if (!Pending) return;
            Pending = false;
            Practice = false;
            Layer = -1;
            Room = false;
            Spawns = SandboxContent.Spawns.All;
            Plugin.Note("demande de session sandbox annulée (" + why + ").");
            RestoreAchievements();
            // 0.8.2e : aucune session n'a tourné ; on nettoie la copie AVANT la vraie partie (sinon le prochain
            // lancement annulerait ses sauvegardes).
            SauvegardeCopie.RemettreEnPlace(false, "demande annulée");
        }

        internal static void Close(string why)
        {
            if (Pending || Active) Plugin.Note("session sandbox fermée (" + why + ").");
            if (Active) SessionFinie = true;
            Pouvoirs.ToutCouper("fin de session"); // 0.8.2
            Pending = false;
            Active = false;
            Practice = false;
            Layer = -1;
            Room = false;
            Spawns = SandboxContent.Spawns.All;
            RestoreAchievements();
        }

        private static void RestoreAchievements()
        {
            if (!snapshotTaken) return;
            snapshotTaken = false;
            bool now = JeuComplet.TricheMarquee();
            if (now != achievementsWereDisabled)
            {
                JeuComplet.RemettreTriche(achievementsWereDisabled);
                Plugin.Note("succès : marquage « commande de triche » de la session retiré (" +
                            (achievementsWereDisabled ? "désactivés" : "actifs") + " comme avant la session).");
            }
            else
            {
                Plugin.Note("succès : état inchangé par la session (" + (now ? "désactivés" : "actifs") + ").");
            }
        }
    }
}
