// Outil non branché, à rebrancher si la démo est mise à jour (Plugin.cs : diag.AddComponent<ReleveDemoWatcher>()
// dans la démo, puis comparer le relevé aux listes de SandboxContent : ObjetsHorsDemo, EnnemisHorsDemo, DecorHorsDemo).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CUSandbox
{
    // 1.1.0e1 : relevé de la démo, avant de filtrer le F3 (plan de la 1.1.0e validé par Ced le 12/12/2026).
    // LECTURE SEULE : Resources.LoadAll (comme le F3), aucun Instantiate, aucune écriture hors du journal BepInEx.
    // Une seule fois par lancement, 3 s après le premier menu principal, dans la démo seulement.
    // Il cherche, dans TOUS les prefabs des fichiers de la démo :
    //   1. qui peut donner aquapple, ryebulb ou sleepingpills (un champ texte qui porte leur id) ;
    //   2. qui tire au hasard dans les catégories « custom » ou « drug » (leurs catégories : ItemLootPool
    //      prend alors TOUTE la catégorie, sans filtre de valeur, BuildingEntity.cs:120, CorpseScript.cs:39) ;
    //   3. si l'un des 35 décors exclus est caché dans un autre prefab (enfant du même nom) ;
    //   4. les prefabs d'objets absents du registre de la démo (Item.GlobalItems).
    // Les sources trouvées sont ensuite comparées, à la main, aux prefabs que posent les couches 1 à 5.
    internal class ReleveDemoWatcher : MonoBehaviour
    {
        private float nextCheck;
        private float menuAt = -1f;

        private void Update()
        {
            try
            {
                float now = Time.realtimeSinceStartup;
                if (menuAt < 0f)
                {
                    if (now < nextCheck) return;
                    nextCheck = now + 1f;
                    if (FindObjectOfType<PreRunScript>() != null) menuAt = now;
                    return;
                }
                if (now < menuAt + 3f) return;
                ReleveDemo.Run();
                Destroy(this);
            }
            catch (Exception e)
            {
                Plugin.Warn("relevé démo : erreur inattendue (" + e.GetType().Name + " : " + e.Message + ").");
                Destroy(this);
            }
        }
    }

    internal static class ReleveDemo
    {
        private static readonly string[] Objets = { "aquapple", "ryebulb", "sleepingpills" };
        private static readonly string[] Categories = { "custom", "drug" };
        private static readonly string[] DecorsExclus =
        {
            "frigiant", "fungalibungali", "heatfern", "bouncecap", "mushroomtree", "spicevine", "lavalamp",
            "crimsonbush", "crimsontree", "pussack", "mushlight", "glowshroom", "spicevineceiling", "mushroomplatform",
            "fan", "gunmine", "grabbershroom", "sawblade", "piston", "pistonright", "coldpuff", "lavageyser",
            "icestalagmite", "icestalactite", "mushroomdropper", "sidestabber", "ceilingturret", "ceilingturretslim",
            "spaceheater", "stalagmitedark", "corecrystal", "crystalmini", "crystalsmall", "crystalmedium",
            "crystalbig", "crystalmassive",
        };

        private static readonly Dictionary<Type, FieldInfo[]> champs = new Dictionary<Type, FieldInfo[]>();

        private static void W(string msg) => Plugin.Note("relevé démo | " + msg);

        internal static void Run()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var cherches = new HashSet<string>(Objets.Concat(Categories));
            var decors = new HashSet<string>(DecorsExclus);
            var sources = cherches.ToDictionary(k => k, k => new SortedSet<string>());
            var decorPresent = new HashSet<string>();
            var decorDans = DecorsExclus.ToDictionary(k => k, k => new SortedSet<string>());
            var objetsHorsRegistre = new SortedSet<string>();
            Dictionary<string, ItemInfo> registre = Item.GlobalItems ?? new Dictionary<string, ItemInfo>();
            int prefabs = 0, composants = 0;

            foreach (GameObject g in Resources.LoadAll<GameObject>(""))
            {
                if (g == null) continue;
                prefabs++;
                if (decors.Contains(g.name)) decorPresent.Add(g.name);
                if (g.GetComponent<Item>() != null && !registre.ContainsKey(g.name)) objetsHorsRegistre.Add(g.name);
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                {
                    if (t == g.transform) continue;
                    string nom = NomDeBase(t.name);
                    if (decors.Contains(nom)) decorDans[nom].Add(g.name);
                }
                foreach (MonoBehaviour mb in g.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    composants++;
                    foreach (FieldInfo f in Champs(mb.GetType()))
                    {
                        object v;
                        try { v = f.GetValue(mb); } catch { continue; }
                        foreach (string s in Textes(v, 0))
                            if (s != null && cherches.Contains(s))
                                sources[s].Add(g.name + (mb.gameObject != g ? "/" + mb.gameObject.name : "") + " : " +
                                               mb.GetType().Name + "." + f.Name);
                    }
                }
            }

            W("début : " + prefabs + " prefabs, " + composants + " scripts lus ; registre de la démo : " + registre.Count + " objets.");
            foreach (string id in Objets)
                W("objet " + id + " : " + (sources[id].Count == 0 ? "AUCUNE source dans les prefabs" : string.Join(" ; ", sources[id])));
            foreach (string c in Categories)
                W("catégorie « " + c + " » tirée par : " + (sources[c].Count == 0 ? "aucun prefab" : string.Join(" ; ", sources[c])));
            foreach (string d in DecorsExclus)
                W("décor " + d + " : prefab " + (decorPresent.Contains(d) ? "présent" : "absent") + " ; dans un autre prefab : " +
                  (decorDans[d].Count == 0 ? "non" : string.Join(", ", decorDans[d])));
            W("prefabs d'objets hors registre de la démo (" + objetsHorsRegistre.Count + ") : " +
              (objetsHorsRegistre.Count == 0 ? "aucun" : string.Join(", ", objetsHorsRegistre)));
            W("fin en " + watch.ElapsedMilliseconds + " ms.");
        }

        // « crystalbig (1) » ou « spaceheater(Clone) » → « crystalbig », « spaceheater ».
        private static string NomDeBase(string n)
        {
            if (string.IsNullOrEmpty(n)) return n;
            n = n.Replace("(Clone)", "");
            int p = n.IndexOf(" (", StringComparison.Ordinal);
            return (p > 0 ? n.Substring(0, p) : n).Trim();
        }

        private static FieldInfo[] Champs(Type t)
        {
            if (champs.TryGetValue(t, out FieldInfo[] f)) return f;
            var liste = new List<FieldInfo>();
            for (Type x = t; x != null && x != typeof(MonoBehaviour); x = x.BaseType)
                liste.AddRange(x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(fi => !typeof(UnityEngine.Object).IsAssignableFrom(fi.FieldType)));
            f = liste.ToArray();
            champs[t] = f;
            return f;
        }

        // Textes contenus dans une valeur : texte, tableau ou liste de textes, ou objets simples (ex. ItemDrop.id),
        // sur deux niveaux au plus.
        private static IEnumerable<string> Textes(object v, int niveau)
        {
            if (v == null) yield break;
            if (v is string s) { yield return s; yield break; }
            if (niveau >= 2) yield break;
            if (v is IEnumerable liste)
            {
                foreach (object o in liste)
                    foreach (string x in Textes(o, niveau + 1)) yield return x;
                yield break;
            }
            Type t = v.GetType();
            if (t.IsPrimitive || t.IsEnum || t.Namespace == "UnityEngine") yield break;
            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (f.FieldType != typeof(string)) continue;
                object o;
                try { o = f.GetValue(v); } catch { continue; }
                if (o is string x) yield return x;
            }
        }
    }
}
