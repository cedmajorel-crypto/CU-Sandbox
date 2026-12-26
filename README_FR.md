# CU Sandbox

Un bac à sable pour **Casualties: Unknown** : teste tout ce que tu veux, ta vraie partie n'est jamais marquée comme trichée.

Je l'ai créé en travaillant sur mon autre mod, CU Emotes. Je devais tester mes emotes sur tous les personnages, mais je ne les avais pas tous débloqués, et tricher pour y arriver aurait marqué ma vraie partie. Alors j'ai fait un sandbox qui vit à côté de ta vraie partie, sans jamais y toucher.

**Télécharger sur Nexus Mods :** https://www.nexusmods.com/scavprototype/mods/1295

[English](README.md) · [简体中文](README_ZH.md)

## Prérequis

- Casualties: Unknown 1.0.2 ou 1.1.0 (jeu complet) ou la démo gratuite, sous Windows.
  S'entraîner dans sa partie demande le jeu complet 1.1.0.
- BepInEx 5.4.23.5 (Windows x64) :  
  https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
- Aucun autre mod n'est nécessaire.

Aide pas à pas pour télécharger BepInEx (Assets, pièges) : annexe à la fin de
ce fichier.

## Installation

Jeu fermé :

1. Trouve le dossier du jeu : dans Steam, clic droit sur le jeu > Gérer >
   Parcourir les fichiers locaux. C'est le dossier qui contient
   `CasualtiesUnknown.exe`.
2. Extrais le .zip de BepInEx dans le dossier du jeu, lance le jeu une fois,
   puis ferme-le.
3. Ouvre le .zip de CU Sandbox et copie le dossier `CUSandbox` dans
   `BepInEx\plugins\` (dans le dossier du jeu). Tu obtiens
   `BepInEx\plugins\CUSandbox\`, avec `CUSandbox.dll` et le dossier `Locales`
   dedans.

**Démo** : mêmes étapes dans le dossier de la démo (`Casualties Unknown Demo`).
Chaque jeu a besoin de son propre BepInEx et de sa propre copie de CU Sandbox.

**Désinstaller** : supprime `BepInEx\plugins\CUSandbox\` et
`BepInEx\config\heuryus.cusandbox.cfg` (dans chaque jeu où tu l'as installé). Si
le jeu a planté pendant un bac à sable, relance-le une fois avec CU Sandbox
installé avant de le retirer : c'est à ce moment que ta sauvegarde est remise en
place. Ensuite, tu peux supprimer
`%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\` (voir Ta vraie partie reste
protégée).

## Vérifier l'installation

Lance le jeu depuis Steam, entre dans un bac à sable, puis quitte. Compare avec
ton dossier :

```
Casualties Unknown\                          (dossier du jeu)
├── CasualtiesUnknown.exe                    (jeu)
├── CasualtiesUnknown_Data\                  (jeu)
├── MonoBleedingEdge\                        (jeu)
├── UnityCrashHandler64.exe                  (jeu)
├── UnityPlayer.dll                          (jeu)
├── .doorstop_version                        (BepInEx)
├── changelog.txt                            (BepInEx)
├── doorstop_config.ini                      (BepInEx)
├── winhttp.dll                              (BepInEx)
└── BepInEx\
    ├── LogOutput.log                        (BepInEx, créé au lancement)
    ├── cache\                               (BepInEx, créé au lancement)
    ├── config\
    │   ├── BepInEx.cfg                      (BepInEx, créé au lancement)
    │   └── heuryus.cusandbox.cfg            (CU Sandbox, créé au lancement)
    ├── core\                                (BepInEx, dossier complet)
    │   ├── 0Harmony.dll, 0Harmony20.dll
    │   ├── BepInEx.dll, BepInEx.Harmony.dll, BepInEx.Preloader.dll
    │   ├── HarmonyXInterop.dll
    │   ├── Mono.Cecil.dll, Mono.Cecil.Mdb.dll, Mono.Cecil.Pdb.dll,
    │   │   Mono.Cecil.Rocks.dll
    │   ├── MonoMod.RuntimeDetour.dll, MonoMod.Utils.dll
    │   └── 0Harmony.xml, BepInEx.xml, BepInEx.Harmony.xml,
    │       BepInEx.Preloader.xml, MonoMod.RuntimeDetour.xml,
    │       MonoMod.Utils.xml
    └── plugins\
        └── CUSandbox\                       (CU Sandbox, dossier complet)
            ├── CUSandbox.dll
            ├── LICENSE.txt, README.txt, README_FR.txt, README_ZH.txt
            └── Locales\
                ├── EN-heuryus.cusandbox.json
                ├── fr-FR-heuryus.cusandbox.json
                └── zh-CN-heuryus.cusandbox.json
```

Les autres mods ajoutent leurs propres fichiers à côté (par exemple un dossier
`Together` dans `plugins\`). Le dossier de la démo (`Casualties Unknown Demo`)
est pareil.

Quand tu entres dans un bac à sable, CU Sandbox crée aussi
`%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`, à côté du dossier de
sauvegarde du jeu (`...\Orsoniks\CasualtiesUnknown\`) : la copie de ta
sauvegarde y est gardée pendant la session.

## Utilisation

- **Lancer un bac à sable depuis le menu principal** : clique sur la peluche au
  pied du sac de couchage (dessinée à la main par moi). Pendant certains
  événements saisonniers, la peluche est cachée : un bouton texte **Sandbox**
  s'affiche à la place, au-dessus du numéro de version.
- **Choisis ton personnage** : les trois, y compris les deux qu'on débloque en
  jouant. Ils restent verrouillés dans ta vraie partie.
- **Choisis ton lieu** : la **Salle** (la salle du tutoriel, en salle de test
  vide) ou une vraie couche de **1 à 9**, avec ses vraies structures.
- **Règle la lumière** (Sombre, Correcte, Claire) et, dans une vraie couche,
  choisis les apparitions naturelles permises : Créatures, Pièges, Objets au
  sol, Marchands, Modificateurs, Radiation.
- **Fais apparaître des objets, des ennemis et du décor** (conteneurs, plantes,
  pièges, machines, minéraux) depuis le menu **F3**, au style du menu de
  fabrication du jeu. Clique pour les poser, jusqu'à 60 m. Vise le vide et les
  ennemis tombent sur le sol en dessous. Si un endroit ne convient pas, un
  message dit pourquoi (« Trop loin », « aucun sol en dessous »…).
- **Le grand Thornback** (le boss de la couche 5) est dans l'onglet Ennemis :
  un seul à la fois, dans les couches, loin des bords du monde et des
  structures.
- **Onglet Liquides** du menu F3 : tiens un récipient (gourde, bouteille,
  baril…), clique sur un liquide, et le récipient est vidé puis rempli à ras
  bord de ce liquide.
- **S'entraîner dans ma partie** (jeu complet 1.1.0) : sur l'écran de
  lancement, choisis une de tes sauvegardes et joue une copie dans le bac à
  sable, avec son personnage, sa couche et son inventaire, là où tu t'étais
  arrêté. Ta vraie sauvegarde est seulement lue, jamais modifiée.
- **Pouvoirs du joueur** (onglet Joueur du menu F3) : immortalité, vol libre (le
  vol du jeu lui-même ; maintiens Maj gauche pour voler 4 fois plus vite) et
  soigner tout. En vol, les coups, les pièges et les tirs ne te touchent pas ;
  les liquides, la température et l'état de ton corps comptent toujours.
- **Toutes les recettes de fabrication sont débloquées** dans le bac à sable.
- **Pars quand tu veux sans mourir** : Quitter dans le menu pause, ou Quitter à
  la fin d'une couche. Au fond de la couche 9, Continuer est refusé (« Couche 9 :
  fond de la sandbox »).
- **Langues** : anglais, français et chinois simplifié, selon la langue du jeu.
- **Dans la démo** : la même peluche, le même écran de lancement et le même
  menu F3, limités à ce que la démo te fait rencontrer : l'Expérience seule, la
  Salle ou les couches **1 à 5**, et dans le menu F3 les 282 objets, 7 ennemis
  (grand Thornback compris), les liquides et les éléments de décor des couches
  1 à 5. « Soigner tout » marche aussi. S'entraîner dans sa partie n'existe pas
  dans la démo.
- **Rappel d'endorsement** : après une session, une fois par jour au plus, un
  petit message propose d'endorser le mod sur Nexus. La page Nexus ne s'ouvre
  que si tu cliques ; « Ne plus afficher » le coupe pour de bon.

## Ta vraie partie reste protégée

- Le bac à sable ne sauvegarde jamais la partie.
- Ton dossier de sauvegarde est copié quand tu entres et remis en place quand
  tu sors, même après Alt+F4 ou un plantage (il est alors remis en place au
  lancement suivant). La copie est gardée dans
  `%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`.
- S'entraîner dans sa partie charge une **copie** de la sauvegarde choisie.
  L'original est seulement lu (vérifié avant et après la copie) et jamais
  modifié.
- **Le jeu complet et la démo partagent le même dossier de sauvegarde**, les
  mêmes réglages et la même progression : une partie dans l'un peut écraser ou
  effacer une partie de l'autre. C'est le fonctionnement du jeu, pas de CU Sandbox. La copie du bac
  à sable est commune elle aussi : les deux jeux savent remettre ta sauvegarde
  en place. Tant que l'un est ouvert, le bac à sable refuse de se lancer dans
  l'autre (« Ferme l'autre jeu »).
- Si tu as joué une vraie partie après un plantage, avant que CU Sandbox ait pu
  remettre ta sauvegarde en place, la vieille copie n'est **pas** remise
  par-dessus ta partie plus récente : elle est mise de côté, et un avis orange en
  haut du menu te dit où elle se trouve.
- Les succès sont bloqués dans le bac à sable, même avec 'No Cheats' Bypasser
  installé.
- Ton compteur de morts et ta progression (couche la plus profonde, fins,
  personnages débloqués, tutoriels) ne sont jamais touchés.
- Les commandes de console utilisées dans le bac à sable ne marquent pas ta
  vraie partie. Les quelques commandes qui sauvegardent ou effacent la
  progression sont bloquées (« … bloqué en sandbox »), tout comme
  le saut au-delà de la couche 9.
- Si une protection de la sauvegarde ne peut pas être mise en place (par
  exemple après une mise à jour du jeu), le bac à sable refuse de se lancer
  plutôt que de tourner sans protection.

## Attention aux spoilers

L'écran de lancement dit « Presque tout le contenu du jeu » : voici ce que cela
veut dire. Le bac à sable te donne les trois personnages (y compris les deux qu'on
débloque en jouant), les couches 1 à 9 même si tu ne les as jamais atteintes,
toutes les recettes, et des objets et ennemis de la fin du jeu. Si tu n'as pas
encore exploré le jeu, cela peut gâcher quelques découvertes. Les plus grosses
surprises restent protégées : rien au-delà de la couche 9 ni aucune fin n'est
accessible, et les objets de l'histoire sont tenus hors des menus. Dans la démo,
rien ne va au-delà de ce que la démo montre elle-même (couches 1 à 5).

## Compatibilité

Testé avec QoL Unknown, 'No Cheats' Bypasser et Item Spawner (Community
Update).

- **QoL Unknown** : sa sauvegarde automatique continue d'écrire pendant le bac
  à sable. CU Sandbox affiche un court message et remet ta sauvegarde en place
  à la fin de la session.
- **Item Spawner** : ses triches sont enregistrées dans ses propres réglages et
  restent actives dans tes vraies parties. Cela vient d'Item Spawner, pas de CU
  Sandbox : désactive-les avant de partir.
- **Casualties Together** : tu peux le garder installé, mais le bac à sable
  complet est en solo pour l'instant.
  - **Jeu complet** : utilise la dernière version de Together (une version
    plus ancienne est refusée : « Version de Casualties Together trop
    ancienne »). Quand Together est actif, le bac à sable ne se lance que
    depuis un lobby multijoueur où tu es seul, et tu y as un sol de test plat
    avec le personnage du lobby, sans le menu F3. Pour le bac à sable complet,
    désactive Together (voir Problèmes fréquents).
  - **Démo** : Together 5.4.1 (la version pour la démo) est accepté, mais il
    doit être **désactivé** pour utiliser le bac à sable.
  - **S'entraîner dans ma partie** est en solo seulement : désactive Together
    pour l'utiliser (le bouton est grisé tant que Together est actif).
  - Le réglage qui active ou désactive Together est **commun aux deux jeux** :
    le désactiver dans l'un le désactive dans l'autre.
  - Un vrai bac à sable en coop est prévu.

## Problèmes fréquents

- **`heuryus.cusandbox.cfg` n'existe pas** dans `BepInEx\config\` :
  - aucun dossier `BepInEx\config` : BepInEx ne démarre pas. Vérifie que
    `winhttp.dll` est juste à côté de `CasualtiesUnknown.exe` (pas dans un
    sous-dossier).
  - sinon : vérifie que le dossier `CUSandbox` est directement dans
    `BepInEx\plugins\` (pas `BepInEx\plugins\CUSandbox\CUSandbox\`).
    `BepInEx\LogOutput.log` doit contenir `Loading [CU Sandbox 1.2.0.0]`.
- **Pas de peluche au menu principal** : cherche le bouton texte **Sandbox**
  au-dessus du numéro de version (les événements saisonniers cachent la
  peluche).
- **« Dans la démo, désactive d'abord Casualties Together »** : Together est
  actif dans la démo. Désactive-le comme ci-dessous ; pour le réactiver, utilise
  le bouton **MP MOD**. Ce réglage est commun avec le jeu complet.
- **« Version de Casualties Together trop ancienne pour CU Sandbox »** (jeu
  complet) : mets Together à jour avec sa dernière version.
- **« Ferme l'autre jeu (complet ou démo) »** : le jeu complet et la démo sont
  ouverts en même temps. Ferme l'un des deux : ils partagent ta sauvegarde.
- **Un avis orange en haut du menu** : une vieille copie de ta sauvegarde a été
  mise de côté au lieu d'être remise en place (en général après un plantage
  suivi d'une vraie partie). Ta partie actuelle est gardée. L'avis donne le
  dossier de la vieille copie : suis ses instructions si tu veux la retrouver,
  sinon supprime ce dossier.
- **« Ouvre un lobby MP d'abord »** : Casualties Together est actif. Soit tu
  ouvres un lobby multijoueur seul (sol de test plat seulement, sans menu F3),
  soit tu désactives Together pour le bac à sable complet :
  1. au menu principal, ouvre les réglages et clique sur **Deactivate
     Multiplayer Mod** : le jeu redémarre sans Together ;
  2. joue dans le bac à sable ;
  3. pour réactiver Together, clique sur le bouton **MP MOD** en bas à gauche
     du menu principal (le jeu redémarre).
- **« S'entraîner dans ma partie » est grisé** : Casualties Together est actif.
  Désactive-le comme ci-dessus. Dans la démo ou dans la version 1.0.2 du jeu,
  l'entraînement n'existe pas (« L'entraînement demande le jeu complet 1.1.0 »).
- **« Pas encore à plusieurs »** ou **« Seul l'hôte peut lancer »** : il y a
  d'autres joueurs dans le lobby, ou tu as rejoint le lobby de quelqu'un
  d'autre. Le bac à sable ne se lance que si tu héberges le lobby seul.
- **« Sandbox indisponible : une protection de ta sauvegarde manque. »** :
  le jeu a changé (souvent après une mise à jour) et une des protections n'a
  pas pu être mise en place, donc rien n'est lancé. Les détails sont dans
  `BepInEx\LogOutput.log`. Attends une mise à jour de CU Sandbox.
- **F3 ne fait rien** : le menu F3 ne s'ouvre qu'en session de bac à sable
  solo. Quand quelque chose gêne (pause, console, panneau de santé,
  commerce...), un message à l'écran dit pourquoi : ferme-le et appuie de
  nouveau sur F3. S'il n'y a aucun message :
  - sur un portable, les touches F demandent parfois **Fn** : appuie sur
    **Fn + F3** ;
  - un overlay (Discord, NVIDIA, AMD) peut garder F3 pour lui : change son
    raccourci ;
  - ou choisis une autre touche avec `OpenKey` dans
    `BepInEx\config\heuryus.cusandbox.cfg` (voir « Optionnel : réglages »).
- **Le jeu a planté pendant un bac à sable** : relance-le avec CU Sandbox
  toujours installé. Ta sauvegarde est remise en place au lancement. Si tu as
  le jeu complet et la démo, relance l'un ou l'autre avec CU Sandbox installé :
  les deux partagent la même copie.

## Limites connues

- **Le vol n'est pas encore un vrai mode dieu** : la lave, l'acide, la
  radiation et l'état de ton corps t'affectent toujours.
- **Les dégâts infligés directement par d'autres mods** peuvent encore
  t'atteindre, même immortel ou en vol.
- **Coop** : voir Compatibilité. Avec Together actif, le bac à sable est un sol
  plat dans un lobby où tu es seul.
- **Faire apparaître x5 juste contre une paroi** (F3, Décor et Ennemis) en pose
  parfois 4 sur 5, avec un message : vise un peu plus loin de la paroi.
- **Le grand Thornback** ne peut pas encore être posé dans la Salle : il creuse
  un grand trou à son apparition, et la Salle est trop petite (« Essayez-le dans
  une couche »).
- **S'entraîner dans sa partie** : une sauvegarde qui contient des objets d'un
  mod retiré depuis peut ne pas se charger entièrement (le jeu ouvre sa
  console). Remets d'abord ce mod.
- Le bouton texte **Sandbox** (affiché seulement quand la peluche est cachée)
  peut se trouver un peu à l'écart du numéro de version.

## Prochaines étapes

- Bac à sable en coop avec Casualties Together
- Labo médical : commencer avec la blessure de ton choix
- Vrai mode dieu
- Le grand Thornback dans la Salle
- Changer de couche depuis le menu F3
- Un nouvel écran de lancement avec la bannière de chaque couche
- Modificateurs de couche et événements
- Onglet PNJ et objets des autres mods
- Un mode anti-spoiler optionnel

## Optionnel : réglages

Pas nécessaire pour jouer. Modifie `BepInEx\config\heuryus.cusandbox.cfg` avec
un éditeur de texte, jeu fermé.

| Section | Clé | Par défaut | Rôle |
|---|---|---|---|
| `[Menu]` | `OpenKey` | `F3` | Touche qui ouvre le menu d'apparition (bac à sable solo seulement) |
| `[Reminder]` | `EndorsementReminder` | `true` | `false` = ne plus jamais afficher le rappel d'endorsement (comme « Ne plus afficher ») |
| `[Reminder]` | `EndorsementLastShown` | (vide) | Date du dernier rappel (une fois par jour au plus) ; remplie par le mod |

La section `[Debug]` (`VerboseLog`, `SimulerFiletManquant`, `SimulerDemo`) est
un outil de développement : laisse-la telle quelle.

## Traductions

L'anglais et le français sont écrits par moi. **La traduction en chinois
simplifié est automatique : les locuteurs natifs sont les bienvenus pour
l'améliorer.** Les nouvelles langues sont bienvenues aussi. Tous les textes du
mod sont dans `BepInEx\plugins\CUSandbox\Locales\`, un fichier JSON par langue
(par exemple `zh-CN-heuryus.cusandbox.json`) : partage ton fichier en
commentaire sur la page du mod ou dans une issue, et je l'ajouterai avec ton nom
dans les remerciements.

## Remerciements

- **Orsoniks**, pour Casualties: Unknown. CU Sandbox est un mod de fan non
  officiel.
- **BepInEx** et **HarmonyX**.
- La communauté de modding de Casualties: Unknown.
- Du même auteur : **CU Emotes**, une roue d'emotes pour t'exprimer dans
  Casualties: Unknown. Jette un œil ! https://www.nexusmods.com/scavprototype/mods/971

## À propos de l'IA

Conçu, testé et réglé par heuryus. Le code est généré par IA (Claude,
d'Anthropic), sous ma direction : je conçois le mod, je prends les décisions et
je teste chaque version en jeu, y compris des plantages provoqués exprès et des
parties avec des mods populaires installés. La peluche
du menu principal est dessinée à la main par moi dans Procreate : il n'y a
aucune image générée par IA. La traduction chinoise est automatique : les
corrections sont les bienvenues (ouvre une issue ou laisse un commentaire sur
la page du mod).

## Compiler depuis les sources

Il faut le SDK .NET et le jeu installé. Ensuite, dans `mod\CUSandbox` :
`dotnet build -c Release`. Si le jeu n'est pas dans le dossier Steam par défaut
(`C:\Program Files (x86)\Steam\steamapps\common\Casualties Unknown`), ajoute
`-p:GameDir="<dossier de ton jeu>"`. Les DLL du jeu sont lues dans le dossier
du jeu à la compilation ; aucune n'est incluse. Le résultat est
`mod\CUSandbox\bin\Release\net48\CUSandbox.dll` ; copie-le toi-même dans
`BepInEx\plugins\CUSandbox\`.

## Licence

MIT © heuryus. Voir [LICENSE](LICENSE). Les dessins de la peluche sont
un fan art de heuryus d'un personnage de Casualties: Unknown. Ils ne sont pas
couverts par la licence MIT.

## Annexe : aide pour télécharger BepInEx

### BepInEx 5.4.23.5

1. Ouvre la page officielle de la version 5.4.23.5 :  
   https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5
2. Descends jusqu'à la section « Assets » (clique sur « Assets » si elle est
   fermée).
3. Clique sur `BepInEx_win_x64_5.4.23.5.zip` pour le télécharger.  
   Lien direct : https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip

Pièges :

- « Source code (zip) » et « Source code (tar.gz) » sont le code source, pas
  le programme : ne les prends pas.
- `BepInEx_win_x86_...` est la version 32 bits : le jeu a besoin de x64. Les
  fichiers linux, macos et Patcher ne sont pas pour Windows non plus.
- Le haut de la page des versions montre une version plus récente (5.4.23.6 ou
  après) : reste sur 5.4.23.5, la version avec laquelle CU Sandbox a été testé.
- BepInEx 6 (6.0.0-pre, versions « Bleeding Edge ») ne fonctionne pas avec ce
  mod.
