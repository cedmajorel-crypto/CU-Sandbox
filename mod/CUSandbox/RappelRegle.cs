using System;
using System.Globalization;

namespace CUSandbox
{
    // 1.2.0 : règle du rappel d'endorsement (décisions de Ced du 22/12), sans API Unity : testée hors jeu
    // (outils\test_sauvegarde). Le rappel s'affiche au menu principal, après une session sandbox de ce lancement,
    // au plus une fois par jour, jamais après « Don't show again », et jamais en même temps qu'un avis de sauvegarde.
    internal static class RappelRegle
    {
        internal const string FormatDate = "yyyy-MM-dd";

        // actif : réglage EndorsementReminder ; dernier : réglage EndorsementLastShown (date du dernier affichage).
        internal static bool ADire(bool actif, string dernier, DateTime maintenant, bool sessionFinie, bool avisSauvegarde, out string pourquoi)
        {
            if (!actif) { pourquoi = "« Don't show again » choisi"; return false; }
            if (!sessionFinie) { pourquoi = "pas de session sandbox terminée à ce lancement"; return false; }
            if (avisSauvegarde) { pourquoi = "avis de sauvegarde à l'écran"; return false; }
            if (DateTime.TryParseExact((dernier ?? "").Trim(), FormatDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d) &&
                d.Date >= maintenant.Date)
            {
                pourquoi = "déjà affiché aujourd'hui (" + d.ToString(FormatDate, CultureInfo.InvariantCulture) + ")";
                return false;
            }
            pourquoi = null;
            return true;
        }

        internal static string Aujourdhui(DateTime maintenant) => maintenant.ToString(FormatDate, CultureInfo.InvariantCulture);
    }
}
