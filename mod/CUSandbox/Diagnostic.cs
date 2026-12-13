using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CUSandbox
{
    // Rôle réseau lu par réflexion dans Together (Together.Net), sans dépendre de son DLL.
    internal static class TogetherInfo
    {
        private static bool looked;
        private static PropertyInfo isRunning, isClient;

        internal static string Role()
        {
            if (!looked)
            {
                looked = true;
                Type net = AccessTools.TypeByName("Together.Net");
                if (net != null)
                {
                    isRunning = AccessTools.Property(net, "IsRunning");
                    isClient = AccessTools.Property(net, "IsClient");
                }
            }
            try
            {
                if (isRunning == null || !(bool)isRunning.GetValue(null)) return "solo";
                return isClient != null && (bool)isClient.GetValue(null) ? "invité" : "hôte";
            }
            catch
            {
                return "inconnu";
            }
        }

        // Together chargé ET pas en « Self-Destruct » (Plugin.FORCE_DISABLE_MP_MOD, Together 5.5.1 Plugin.cs:99, :234).
        // En Self-Destruct, Together se détruit avant de poser ses patchs : c'est du vrai solo.
        internal static bool Active()
        {
            try
            {
                Type plugin = AccessTools.TypeByName("Together.Plugin");
                if (plugin == null) return false;
                PropertyInfo off = AccessTools.Property(plugin, "FORCE_DISABLE_MP_MOD");
                return off == null || !(bool)off.GetValue(null);
            }
            catch
            {
                return true; // dans le doute : on considère Together actif (le plus prudent)
            }
        }

        // 1.1.0d2 (règle de Ced, 11/12 : pas de lecture du code de Together) : état Self-Destruct lu dans les DONNÉES,
        // c'est-à-dire la valeur PlayerPrefs « CasualtiesMP_FORCE_DISABLE_MP_MOD » (registre du jeu, nom
        // …_h1046402504), commune au jeu complet et à la démo. Absente des fichiers CasualtiesMP.cfg (5.4.1 et 5.5.7).
        // Constat dans les journaux : valeur 1 au lancement → « Multiplayer Mod Self-Destruct activated. »
        // (110c_V_demo en 5.4.1, 110d_F en 5.5.7) ; valeur 0 (après restauration 110c) → Together actif (110d_D0_demo).
        private const string CleSelfDestruct = "CasualtiesMP_FORCE_DISABLE_MP_MOD";
        private static int selfDestructAuLancement = -1;

        // Appelé au chargement du mod (Plugin.Awake), juste après Together qui lit ce réglage à son propre lancement.
        internal static void NoterSelfDestructAuLancement() => selfDestructAuLancement = LireSelfDestruct();

        private static int LireSelfDestruct()
        {
            try { return PlayerPrefs.HasKey(CleSelfDestruct) ? PlayerPrefs.GetInt(CleSelfDestruct) : -1; }
            catch { return -1; }
        }

        // Désactivé seulement si la valeur valait 1 au lancement ET vaut toujours 1. Un changement en cours de partie
        // (réglage ou bouton MP MOD) n'est pas supposé pris en compte avant un redémarrage : dans le doute, actif.
        internal static bool DesactiveSelonRegistre() => selfDestructAuLancement == 1 && LireSelfDestruct() == 1;

        // Together chargé par BepInEx (GUID « CasualtiesMP », lu dans l'en-tête de son CasualtiesMP.cfg).
        internal static bool Charge() => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("CasualtiesMP");

        // Pour le journal seulement (-1 = valeur absente).
        internal static string EtatSelfDestruct() =>
            CleSelfDestruct + " au lancement " + selfDestructAuLancement + ", maintenant " + LireSelfDestruct();

        // Nombre de joueurs du lobby autres que l'hôte (ScavPlayer.AllPlayers, 5.5.1 ScavPlayer.cs:195,
        // champ IsHost comme dans ServerMain._UpdateSpecialPlayerLists). -1 si on ne sait pas compter.
        internal static int OtherPlayers()
        {
            try
            {
                Type scav = AccessTools.TypeByName("Together.ScavPlayer");
                PropertyInfo all = scav == null ? null : AccessTools.Property(scav, "AllPlayers");
                PropertyInfo isHost = scav == null ? null : AccessTools.Property(scav, "IsHost");
                if (all == null || isHost == null) return -1;
                int n = 0;
                foreach (object p in (System.Collections.IEnumerable)all.GetValue(null))
                    if (p != null && !(bool)isHost.GetValue(p)) n++;
                return n;
            }
            catch
            {
                return -1;
            }
        }
    }

    // Note la position du perso local 3 s après la fin de chaque génération de monde.
    internal class DiagWatcher : MonoBehaviour
    {
        private bool wasGenerating;
        private float timer = -1f;

        private void Update()
        {
            WorldGeneration world = WorldGeneration.world;
            if (world == null)
            {
                wasGenerating = false;
                return;
            }

            if (!SandboxSession.Protecting) return;

            bool generating = world.generatingWorld;
            if (wasGenerating && !generating)
            {
                timer = 3f;
                Plugin.Diag("diag fin de génération : " + Describe(world));
                StartLanding(world);
            }
            wasGenerating = generating;

            if (timer > 0f)
            {
                timer -= Time.unscaledDeltaTime;
                if (timer <= 0f) Plugin.Diag("diag 3 s après la génération : " + Describe(world));
            }

            WatchLanding(world);
        }

        // ---- Atterrissage (0.6.0) : hauteur d'arrivée et blessures de la chute dans une vraie couche ----
        // Chute dure = Body.OnCollisionEnter2D → Ragdoll + hasRagdolled (Body.cs:2271-2278).
        private bool landing;
        private float landingTime;
        private float startY;
        private bool ragdolledBefore;
        private int brokenBefore, dislocatedBefore;
        private float painBefore;

        private void StartLanding(WorldGeneration world)
        {
            Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (body == null) return;
            landing = true;
            landingTime = 0f;
            startY = body.transform.position.y;
            ragdolledBefore = JeuComplet.ChuteDure(world);
            Count(body, out brokenBefore, out dislocatedBefore);
            painBefore = body.averagePain;
        }

        private void WatchLanding(WorldGeneration world)
        {
            if (!landing) return;
            Body body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (body == null)
            {
                landing = false;
                return;
            }
            landingTime += Time.unscaledDeltaTime;
            bool still = body.rb != null && Mathf.Abs(body.rb.velocity.y) < 0.5f;
            bool landed = landingTime > 0.3f && body.standing && still;
            if (!landed && landingTime < 30f) return;

            landing = false;
            Count(body, out int broken, out int dislocated);
            float y = body.transform.position.y;
            Plugin.Diag("diag atterrissage" + (landed ? "" : " (pas de sol stable en 30 s)") + " : couche " +
                        (world.biomeDepth + 1) + ", de y=" + startY.ToString("0.0") + " à y=" + y.ToString("0.0") +
                        " (chute " + (startY - y).ToString("0.0") + ") en " + landingTime.ToString("0.0") + " s ; " +
                        "chute dure (ragdoll) " + (JeuComplet.ChuteDure(world) && !ragdolledBefore ? "OUI" : "non") +
                        " ; membres cassés " + brokenBefore + "→" + broken +
                        ", luxés " + dislocatedBefore + "→" + dislocated +
                        " ; douleur moyenne " + painBefore.ToString("0.0") + "→" + body.averagePain.ToString("0.0") +
                        " ; saignement " + body.totalBleedSpeed.ToString("0.00") +
                        " ; conscience " + body.consciousness.ToString("0") + ".");
        }

        private static void Count(Body body, out int broken, out int dislocated)
        {
            broken = 0;
            dislocated = 0;
            if (body.limbs == null) return;
            foreach (Limb l in body.limbs)
            {
                if (l == null) continue;
                if (l.broken) broken++;
                if (l.dislocated) dislocated++;
            }
        }

        private static string Describe(WorldGeneration world)
        {
            PlayerCamera cam = PlayerCamera.main;
            string pos = cam != null && cam.body != null ? cam.body.transform.position.ToString() : "(pas de perso)";
            return "position " + pos + ", biomeOverride " + world.biomeOverride +
                   ", couche " + world.biomeDepth + ", halfHeight " + world.halfHeight +
                   ", rôle " + TogetherInfo.Role();
        }
    }

    // 0.7.2 : comptage des NullReferenceException de Item.Update (118 264 au test N, absentes de LogOutput.log car
    // seul Player.log les reçoit). Lecture seule : on écoute le journal de Unity, on ne touche à aucun objet.
    // Un bilan par scène (sandbox ou vraie partie), écrit au changement de scène et à la fermeture du jeu,
    // pour comparer la sandbox (couche 1, cases toutes cochées) et la vraie partie (test O).
    internal class ItemErrorCounter : MonoBehaviour
    {
        private static int count;
        private static float sceneStart, firstAt;
        private static string label = "menu";

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
            sceneStart = Time.realtimeSinceStartup;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception || condition == null || !condition.StartsWith("NullReferenceException", StringComparison.Ordinal)) return;
            if (stackTrace == null || stackTrace.IndexOf("Item.Update", StringComparison.Ordinal) < 0) return;
            if (count == 0)
            {
                firstAt = Time.realtimeSinceStartup - sceneStart;
                Plugin.Diag("erreurs Item.Update : première dans « " + label + " », " + firstAt.ToString("0.0") + " s après le chargement de la scène.");
            }
            count++;
        }

        // Le contexte est relevé à chaque image : au changement de scène, la session est déjà fermée.
        private void Update()
        {
            try
            {
                WorldGeneration w = WorldGeneration.world;
                if (w == null) { label = "menu"; return; }
                if (SandboxSession.Active)
                    label = SandboxSession.Room ? "sandbox Salle"
                          : "sandbox couche " + (w.biomeDepth + 1) + ", cases " + (SandboxSession.Spawns.IsAll ? "toutes cochées" : "en partie décochées");
                else
                    label = "vraie partie, couche " + (w.biomeDepth + 1);
            }
            catch { }
        }

        private static void OnScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Flush("changement de scène");

        private void OnApplicationQuit() => Flush("fermeture du jeu");

        private static void Flush(string why)
        {
            float secs = Time.realtimeSinceStartup - sceneStart;
            if (label != "menu" || count > 0)
                Plugin.Diag("erreurs Item.Update : " + count + " dans « " + label + " » en " + secs.ToString("0") + " s (" +
                            (secs > 0 ? (count / secs).ToString("0.0") : "?") + " par seconde)" +
                            (count > 0 ? ", la première " + firstAt.ToString("0.0") + " s après le chargement" : "") + " ; " + why + ".");
            count = 0;
            sceneStart = Time.realtimeSinceStartup;
        }
    }
}
