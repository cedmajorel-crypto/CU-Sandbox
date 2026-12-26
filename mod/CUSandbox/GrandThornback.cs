using System.Collections.Generic;
using UnityEngine;

namespace CUSandbox
{
    // 1.2.0 : grand Thornback (thornbackelder) dans l'onglet Ennemis de F3 (plan du 22/12, validé par Ced).
    // À son apparition, il creuse un disque de rayon 8 blocs, FORCÉ : même l'infiniroche des bords du monde et des
    // structures (ElderThornbackBehaviour.cs:24, WorldGeneration.cs:1776-1806). D'où trois gardes, avant toute création :
    //  1. un seul à la fois (parmi ceux posés par F3 et encore en vie) ;
    //  2. loin des bords : le disque, plus une marge, reste loin de la bande d'infiniroche des côtés (8 blocs) et du
    //     haut et du bas du monde, et ne contient aucun bloc d'infiniroche (bords, structures) ;
    //  3. dans la Salle : toute case vide du disque doit communiquer avec la case du joueur sans traverser de bloc.
    //     Sinon c'est le vide qui entoure la salle, ou une poche fermée : le trou percerait un mur (doute = refus).
    // Le succès « TOPOFTHEFOODCHAIN » (à sa mort) est déjà bloqué par AchievementBlockPatch.
    internal static class GrandThornback
    {
        internal const string Id = "thornbackelder";
        private const int Rayon = 8;              // ElderThornbackBehaviour.Start
        private const int Marge = 3;
        private const int BordInfiniroche = 8;    // bande des côtés (WorldGeneration.cs:2483-2501)
        private const ushort Infiniroche = 14;
        private const int BoiteSalle = 60;        // recherche de communication : ±60 blocs autour du disque

        internal static bool EstGrand(GameObject go) => go != null && go.name.StartsWith(Id);

        internal static int Vivants(IEnumerable<GameObject> suivis)
        {
            int n = 0;
            foreach (GameObject go in suivis) if (EstGrand(go)) n++;
            return n;
        }

        // Rend la clé du texte de refus, ou null si la pose est permise. centre : position où il naîtra.
        internal static string Refus(WorldGeneration w, Vector2 centre, Vector2 joueur, bool salle, out string detail)
        {
            detail = null;
            int r = Rayon + Marge;
            Vector2Int c = w.WorldToBlockPos(centre);
            long largeur = w.width, hauteur = w.height;
            if (c.x - r < BordInfiniroche || c.x + r > largeur - 1 - BordInfiniroche || c.y - r < 1 || c.y + r > hauteur - 2)
            {
                detail = "trop près du bord du monde (bloc " + c + ", monde " + largeur + " x " + hauteur + ")";
                return salle ? "elder_room" : "elder_edge"; // 1.2 (test du 22/12) : dans la Salle, dire « essayez dans une couche »
            }
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (dx * dx + dy * dy > r * r) continue;
                    var p = new Vector2Int(c.x + dx, c.y + dy);
                    if (w.GetBlock(p) == Infiniroche)
                    {
                        detail = "infiniroche à " + Mathf.Sqrt(dx * dx + dy * dy).ToString("0.0") + " blocs (bloc " + p + ")";
                        return salle ? "elder_room" : "elder_edge";
                    }
                }
            if (salle)
            {
                string pourquoi = PocheFermee(w, c, r, w.WorldToBlockPos(joueur));
                if (pourquoi != null) { detail = pourquoi; return "elder_room"; }
            }
            return null;
        }

        // Salle : parcours des cases vides depuis la case du joueur, dans une boîte autour du disque. Rend null si toutes
        // les cases vides du disque (rayon r) sont atteintes, sinon la raison.
        private static string PocheFermee(WorldGeneration w, Vector2Int c, int r, Vector2Int depart)
        {
            int b = BoiteSalle + r;
            int x0 = c.x - b, y0 = c.y - b, n = 2 * b + 1;
            if (depart.x < x0 || depart.x >= x0 + n || depart.y < y0 || depart.y >= y0 + n)
                return "joueur trop loin du point visé pour vérifier les murs de la Salle";
            if (w.GetBlock(depart) != 0) return "case du joueur non vide (" + depart + ")";
            var vu = new bool[n, n];
            var file = new Queue<Vector2Int>();
            vu[depart.x - x0, depart.y - y0] = true;
            file.Enqueue(depart);
            var voisins = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (file.Count > 0)
            {
                Vector2Int p = file.Dequeue();
                foreach (Vector2Int v in voisins)
                {
                    Vector2Int q = p + v;
                    int ix = q.x - x0, iy = q.y - y0;
                    if (ix < 0 || iy < 0 || ix >= n || iy >= n || vu[ix, iy]) continue;
                    if (w.GetBlock(q) != 0) continue;
                    vu[ix, iy] = true;
                    file.Enqueue(q);
                }
            }
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (dx * dx + dy * dy > r * r) continue;
                    var q = new Vector2Int(c.x + dx, c.y + dy);
                    if (w.GetBlock(q) == 0 && !vu[q.x - x0, q.y - y0])
                        return "case vide sans passage vers le joueur à " + Mathf.Sqrt(dx * dx + dy * dy).ToString("0.0") +
                               " blocs (bloc " + q + ") : le trou percerait un mur";
                }
            return null;
        }
    }
}
