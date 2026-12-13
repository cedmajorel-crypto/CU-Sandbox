using System;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // 0.8.2 : deux bascules de l'onglet « Joueur » du menu F3, désactivées par défaut, seulement en session sandbox
    // (décision de heuryus du 05/12). Aucune ne passe par la console : pas de CheckForCheats, pas de marquage triche.
    //  - Immortalité (version « ne pas mourir ») : mêmes planchers que le tutoriel du jeu
    //    (TutorialHandler.PreventFromDying, TutorialHandler.cs:480-505). La mort ne dépend que de brainHealth > 0
    //    (Body.cs:648) et l'écran de mort n'arrive qu'après le fondu au noir (PlayerCamera.HandleDeathScreen, :2791) :
    //    remonter le cerveau à chaque image arrête aussi les morts « instantanées » (commande kill, morsure du grand
    //    Thornback, autodestruction). Les blessures restent (fractures, saignements, amputations).
    //  - Vol libre : le noclip du jeu (ConsoleScript.noClip / noClipPos, :65-67), réglé sans la commande. Le
    //    déplacement est fait par le jeu (ConsoleScript.Update, :301-305) avec body.moveDir, qui lit les touches
    //    réglées dans les options (PlayerCamera.cs:1374-1375). Le ×4 est Maj gauche, codé en dur par le jeu (:303).
    internal static class Pouvoirs
    {
        internal static bool Immortel { get; private set; }
        internal static bool Vol { get; private set; }
        private static float prochainJournal, prochainCoeur;

        internal const string IdImmortel = "power_immortal";
        internal const string IdVol = "power_flight";

        internal static string Etat(bool on) => Textes.T(on ? "power_on" : "power_off");

        internal static void Basculer(string id)
        {
            bool avant = JeuComplet.TricheMarquee();
            if (id == IdImmortel)
            {
                Immortel = !Immortel;
                Plugin.Note("immortalité : " + (Immortel ? "activée" : "désactivée") + " ; marquage triche : " +
                            (JeuComplet.TricheMarquee() == avant ? "inchangé." : "ATTENTION, changé."));
            }
            else if (id == IdVol)
            {
                RegleVol(!Vol);
                Plugin.Note("vol libre : " + (Vol ? "activé" : "désactivé") + " ; marquage triche : " +
                            (JeuComplet.TricheMarquee() == avant ? "inchangé." : "ATTENTION, changé."));
            }
        }

        private static void RegleVol(bool on)
        {
            ConsoleScript cs = ConsoleScript.instance;
            Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (cs == null || body == null)
            {
                Plugin.Warn("vol libre : console ou corps du joueur introuvable ; rien n'est changé.");
                return;
            }
            Vol = on;
            cs.noClip = on;
            cs.noClipPos = body.transform.position;
            if (body.rb != null) body.rb.simulated = !on;
            if (!on && Physics2D.OverlapPoint(body.transform.position, LayerMask.GetMask("Ground")))
                Plugin.Warn("vol libre coupé dans la roche (" + body.transform.position.x.ToString("0.0") + " ; " +
                            body.transform.position.y.ToString("0.0") + ") : le réactiver pour sortir.");
            if (!on)
            {
                // 0.8.2b : diagnostic du saut bloqué après le vol (test Y) : maintenant, puis 2 s après.
                DiagSaut(body, "à la coupure");
                diagSautA = Time.time + 2f;
            }
        }

        // ---- 0.8.2b : diagnostic du saut (Body.Jump, Body.cs:2655 et :2672) ----
        private static float diagSautA = -1f;

        private static void DiagSaut(Body b, string quand)
        {
            if (!Plugin.VerboseLog.Value) return;
            try
            {
                var jambes = new System.Text.StringBuilder();
                if (b.legLimbs != null)
                    foreach (Limb l in b.legLimbs)
                        if (l != null)
                            jambes.Append(" [" + l.name + " cassée " + (l.broken ? "oui" : "non") + ", luxée " + (l.dislocated ? "oui" : "non") +
                                          ", muscle " + l.muscleHealth.ToString("0") + ", perdue " + (l.dismembered ? "oui" : "non") + "]");
                Plugin.Diag("saut (" + quand + ") : debout " + Oui(b.standing) + ", au sol " + Oui(b.grounded) +
                            ", délai de saut " + b.jumpCooldown.ToString("0.00") + ", déplacement permis " + Oui(b.movingAllowed) +
                            ", marche forcée " + Oui(b.forceWalk) + ", physique " + Oui(b.rb != null && b.rb.simulated) +
                            " ; a des jambes " + JeuComplet.AJambes(b) +", vitesse des jambes " + b.legSpeedMult.ToString("0.00") +
                            ", conscient " + Oui(b.conscious) + ", choc " + b.shock.ToString("0") + " ; jambes :" + jambes + ".");
            }
            catch (Exception e)
            {
                Plugin.Diag("saut (" + quand + ") : relevé illisible (" + e.Message + ").");
            }
        }

        private static string Oui(bool v) => v ? "oui" : "non";

        // Appelé à chaque Body.Update du joueur (même sans pouvoir actif) : le relevé « 2 s après ».
        internal static void Tick(Body b)
        {
            if (diagSautA < 0f || Time.time < diagSautA) return;
            diagSautA = -1f;
            DiagSaut(b, "2 s après");
        }

        // Fin de session (ou nouvelle session) : tout est coupé. 0.8.2b : sans chercher le corps, qui peut déjà
        // être détruit (l'avertissement « console ou corps introuvable » de la fermeture au test Y).
        internal static void ToutCouper(string pourquoi)
        {
            bool etait = Immortel || Vol;
            Immortel = false;
            Vol = false;
            diagSautA = -1f;
            try
            {
                if (ConsoleScript.instance != null) ConsoleScript.instance.noClip = false;
                Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
                if (etait && body != null && body.rb != null) body.rb.simulated = true;
            }
            catch { }
            if (etait) Plugin.Note("pouvoirs coupés (" + pourquoi + ").");
        }

        // ---- 0.8.2b : « Soigner tout » (décision de heuryus, 05/12) ----
        // Body.Heal() = la commande heal du jeu (ConsoleScript.cs:518, Body.cs:4538), sans la console. Elle ne répare
        // ni les os cassés ni les luxations : MendBone (Limb.cs:446) et UnDislocate (:389) sur chaque membre en plus.
        // Les attelles restent posées (comme heal). MendBone tente le succès GOODASNEW : bloqué en session.
        internal const string IdSoin = "power_healall";

        internal static void SoignerTout()
        {
            Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (body == null) { Plugin.Warn("soigner tout : corps du joueur introuvable."); return; }
            bool avant = JeuComplet.TricheMarquee();
            int os = 0, luxations = 0, perdus = 0;
            foreach (Limb l in body.limbs)
            {
                if (l == null) continue;
                if (l.broken) os++;
                if (l.dislocated) luxations++;
                if (l.dismembered) perdus++;
            }
            // 1.1.0a : Body.Heal passe par JeuComplet (absent de la démo).
            // 1.1.0e : démo : action de la commande heal du jeu (SoinParCommande).
            string soin = JeuComplet.SoignerCorps(body) ? "Body.Heal" : SoinParCommande() ? "commande heal du jeu" : null;
            if (soin == null) Plugin.Warn("soigner tout : soins du jeu indisponibles dans cette édition ; os et luxations seulement.");
            foreach (Limb l in body.limbs)
            {
                if (l == null) continue;
                l.MendBone();
                l.UnDislocate();
            }
            Plugin.Note("soigner tout : fait (" + (soin ?? "os et luxations seulement") + " ; os réparés " + os + ", luxations " + luxations + ", membres rattachés " + perdus +
                        ") ; marquage triche : " + (JeuComplet.TricheMarquee() == avant ? "inchangé." : "ATTENTION, changé."));
        }

        // 1.1.0e : démo seulement. Lance l'action de la commande « heal » du jeu (démo ConsoleScript.cs:518) sans passer
        // par la console : le jeu se soigne lui-même, rien n'est recopié. La démo n'a aucun marquage triche, et cette
        // action n'écrit aucune clé de registre. Elle écrit seulement « Healed the player. » dans la console du jeu.
        private static bool SoinParCommande()
        {
            if (!Edition.Demo) return false;
            Command heal = null;
            foreach (Command c in ConsoleScript.Commands)
                if (c != null && c.name == "heal") { heal = c; break; }
            if (heal == null || heal.action == null) { Plugin.Warn("soigner tout : commande heal introuvable dans la démo."); return false; }
            try { heal.action(new[] { "heal" }); return true; }
            catch (Exception e)
            {
                Plugin.Warn("soigner tout : commande heal en échec (" + (e.InnerException ?? e).Message + ").");
                return false;
            }
        }

        // Appelé après Body.Update, pour le corps du joueur seulement.
        internal static void Proteger(Body b)
        {
            float cerveau = b.brainHealth;
            if (b.thirst < 60f) b.thirst = 60f;
            if (b.hunger < 60f) b.hunger = 60f;
            // 0.8.3 (problème 1 de heuryus) : un cœur arrêté restait à 0 pour toujours (Body.cs:1257-1260), l'oxygène
            // tombait et la conscience avec (Body.cs:3468) : inconscient sans fin sur le moniteur cardiaque.
            // Cœur relancé, oxygène ≥ 80, tension ≥ 90 (au lieu de 61 : sous 88, la fibrillation repart, :618-622).
            if (b.inCardiacArrest)
            {
                b.heartRate = 70f;
                if (Time.unscaledTime >= prochainCoeur)
                {
                    prochainCoeur = Time.unscaledTime + 2f;
                    Plugin.Note("immortalité : cœur arrêté relancé (70).");
                }
            }
            if (b.bloodOxygen < 80f) b.bloodOxygen = 80f;
            if (b.bloodPressure < 90f) b.bloodPressure = 90f;
            if (b.fibrillationProgress > 50f) b.fibrillationProgress = 50f;
            if (b.brainHealth < 96f) b.brainHealth = 96f;
            if (b.happiness < -15f) b.happiness = -15f;
            if (cerveau <= 0f && Time.unscaledTime >= prochainJournal)
            {
                prochainJournal = Time.unscaledTime + 2f;
                Plugin.Diag("immortalité : mort évitée (cerveau " + cerveau.ToString("0.#") + " → 96).");
            }
        }
    }

    [HarmonyPatch(typeof(Body), "Update")]
    internal static class PouvoirsBodyPatch
    {
        // Avant ET après Body.Update : une mort posée entre deux images (commande kill, morsure) n'est jamais
        // vue par Body.Update lui-même, et ce que Body.Update fait baisser est remonté aussitôt.
        private static void Prefix(Body __instance) => Postfix(__instance);

        private static void Postfix(Body __instance)
        {
            if (!SandboxSession.Active) return;
            try
            {
                PlayerCamera cam = PlayerCamera.main;
                if (cam == null || cam.body != __instance) return;
                Pouvoirs.Tick(__instance); // 0.8.2b : relevé du saut 2 s après la coupure du vol
                if (!Pouvoirs.Immortel) return;
                Pouvoirs.Proteger(__instance);
            }
            catch (Exception e)
            {
                Plugin.Warn("immortalité : erreur (" + e.Message + ").");
            }
        }
    }
}
