# RoTCampPilot

Un soir sur la route, pendant le service de Ver Gris, le menu d’enrôlement de Realm of Thrones propose de visiter le camp d’AI Influence. Tu peux aussi laisser passer la nuit. Par défaut, le pilote ne demande aucune génération à AI Influence.

**Version 0.3.3** · Bannerlord 1.5.7.125802 · Realm of Thrones 8.2 · AI Influence 8.1.0 (API 9) · Windows

## Une soirée avec la troupe

Ver Gris peut être accompagné de huit soldats et deux héros supplémentaires de son groupe, selon le terrain et les effectifs disponibles. Les blessés et les captifs restent à l’écart. Les soldats portent encore le nom de leur type de troupe.

**Ver Gris fait sa ronde.** Lorsque le pilote l’a fait apparaître, il peut aller voir ses hommes ou inspecter le camp. Il reste disponible pour la table. Un héros déjà présent à l’arrivée reste entièrement sous le contrôle du jeu.

**La troupe se répartit.** Jusqu’à quatre soldats utilisent les bancs. Un camarade isolé peut faire un tour de garde ou s’arrêter près d’une monture libre, d’un feu, de la marmite, d’une tente ou d’une charrette. Le pilote cherche ces emplacements dans le décor existant. Une tente fermée peut rester inaccessible. Auprès d’une bête, le soldat la regarde sans la déplacer. Les gestes utilisent les postures du jeu. Il n’y a pas encore d’animation dédiée au pansage ou aux mains au-dessus du feu.

**À portée de voix**, on peut lire deux ou trois répliques dans les messages du jeu. Les hommes debout doivent se faire face. Les hommes assis gardent la position du banc. Les échanges peuvent continuer au-delà des premières minutes, avec des silences. Ver Gris peut reparler à un homme d’une occupation observée au cours de cette halte. Si tu t’éloignes, tu peux manquer la suite.

Ces textes français sont écrits à l’avance et chaque échange ne sert qu’une fois par visite. Ils ne consomment pas de quota, n’ont pas de voix et ne sont pas ajoutés à la mémoire d’AI Influence. Les soldats n’ont pas encore d’identité persistante entre deux visites.

| Envie | Action |
| --- | --- |
| Discuter en passant | Approche-toi de quelqu’un et utilise AI Influence comme d’habitude. |
| Réunir Ver Gris et les autres héros | Utilise la table d’AI Influence. |
| Inviter des soldats à te rejoindre | Une fois le groupe installé, ouvre **Ctrl + F8** et choisis **Faire signe à deux soldats**. Le même menu permet de les laisser repartir. |
| Couper les échanges écrits | **Ctrl + F8 → Masquer les bribes de conversation**. |
| Entendre une discussion générée à ta demande | **Ctrl + F8 → Discussion entre deux soldats (quota IA)**, près de deux soldats libres. |
| Laisser les soldats lancer une discussion IA | **Ctrl + F8 → Discussions spontanées à chaque halte (quota IA)**. Le pilote cherche deux soldats disponibles et proches de toi à chaque visite, y compris celle en cours. Tu peux couper cette option au même endroit. |

Les réglages du menu valent pour la session de campagne en cours. Au chargement suivant, les bribes sont actives et les discussions IA spontanées sont désactivées. Les modes manuel et automatique se partagent **une seule invitation IA par visite**, même en cas de refus. Une invitation acceptée peut produire plusieurs répliques et consommer du quota. La demande met les bribes locales en pause. D’autres personnes peuvent ensuite reprendre leurs conversations. Chaque réplique détectée par l’API donne de nouveau la priorité au dialogue. AI Influence conserve ses propres initiatives.

**Validation** · L’entrée de nuit, la table et la présence de huit soldats ont été observées en jeu en 0.3.1. Les quatre places effectivement occupées sur les bancs ont été observées en 0.3.2. Les rondes, les rotations et la reconnaissance des objets de la 0.3.3 ont été testées sur des scènes simulées. Leur rendu et la priorité de la table pendant une ronde restent à vérifier dans Bannerlord.

## Installer ou mettre à jour

**Case grisée en 0.3.0** · La 0.3.1 corrige l’identifiant de la dépendance `Sandbox`. Ferme le lanceur et relance le même `Maj-RoTCampPilot.cmd` pour récupérer le correctif.

Ferme Bannerlord et le lanceur. Garde une copie de ta sauvegarde et des données de campagne d’AI Influence. Le module est déjà compilé dans ce dépôt.

Avec [Git pour Windows](https://git-scm.com/download/win), garde [Maj-RoTCampPilot.cmd](https://raw.githubusercontent.com/ElSofian/ROTCampPilot/main/Maj-RoTCampPilot.cmd) sur ton Bureau, hors du dossier du jeu. Double-clique dessus à chaque nouvelle version. Si le jeu n’est pas détecté, glisse son dossier « Mount & Blade II Bannerlord » sur le fichier.

Le premier lancement vérifie le nouveau module avant de déplacer l’ancienne installation manuelle dans `RoTCampPilot-Archives`, à côté de `Modules`. Les lancements suivants mettent à jour le clone local par avance rapide. Le script s’arrête si le jeu est ouvert, si un fichier suivi a été modifié, ou si le dépôt ou la branche diffère. Il ne modifie ni la sauvegarde ni les autres mods.

Pour une installation manuelle avec Git, ouvre un terminal dans `Modules` une fois l’ancienne installation déplacée hors de ce dossier.

```powershell
git clone --branch main --single-branch https://github.com/ElSofian/ROTCampPilot.git RoTCampPilot
```

Pour les mises à jour suivantes depuis le même dossier, une seule commande suffit.

```powershell
git -C RoTCampPilot pull --ff-only
```

## Entrer au camp

1. Dans le lanceur, active une seule copie de RoTCampPilot après Sandbox, ROT-Core et AIInfluence.
2. Enrôlé auprès de Ver Gris, attends la nuit sur terre, loin des villes, des sièges et des combats.
3. Choisis **Entrer au camp (puis F10)**. Une fois la carte en pause, utilise **F10** et confirme.
4. Laisse quelques secondes au groupe pour s’installer. La troupe a besoin d’une table active dans le camp F10. Si la détection échoue et que tu es seul dans le camp, **Ctrl + F8** sert de secours pour Ver Gris seul.
5. Pour reprendre la marche, sors du camp et relance le temps sur la carte.

Ce prototype concerne uniquement le service auprès de Ver Gris. Les visiteurs créés par le pilote sont désarmés et protégés. Le pilote ne transfère personne entre les groupes et ne crée aucun héros dans ta sauvegarde. Garde une copie de ta partie et des données d’AI Influence avant un premier essai. [Guide et diagnostic](LISEZ-MOI.txt).

## Développement

Le SDK .NET 8 suffit pour les contrôles hors jeu et la compilation. Exécuter depuis la racine du dépôt.

```powershell
dotnet run --project tests/CampChecks.csproj
dotnet build Source/RoTCampPilot.csproj -c Release
```

Le projet cible .NET Framework 4.7.2. Les références Bannerlord viennent de NuGet. Les tests emploient des doublures sans sauvegarde, sans serveur et sans requêtes IA. Une compilation locale laisse intacte la version jouable. Pour publier une nouvelle version, synchroniser les numéros dans le code et SubModule.xml, puis livrer la DLL construite dans `Source/bin/Release/net472` sous `bin/Win64_Shipping_Client` avec les sources correspondantes. Ne jamais copier les doublures de tests dans le jeu.
