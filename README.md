# RoTCampPilot

Un soir sur la route, pendant le service de Ver Gris, le menu d’enrôlement de Realm of Thrones propose de visiter le camp d’AI Influence. Tu peux aussi laisser passer la nuit. Le pilote ne déclenche aucun dialogue automatiquement.

**Version 0.3.2** · Bannerlord 1.5.7.125802 · Realm of Thrones 8.2 · AI Influence 8.1.0 (API 9) · Windows

## Une soirée avec la troupe

Ver Gris peut être accompagné de huit soldats et deux héros supplémentaires de son groupe, selon le terrain et les effectifs disponibles. Les blessés et les captifs restent à l’écart. Les soldats ordinaires gardent leur type de troupe et n’ont pas encore d’identité persistante entre deux visites.

**À l’arrivée**, les soldats se répartissent par petits groupes. Ceux qui sont libres peuvent se regarder, changer de posture et rendre visite à des camarades. Deux visites peuvent se chevaucher. Ils laissent la table aux officiers et essaient d’utiliser les bancs du camp F10 quand le jeu les signale comme disponibles. Le pilote ne déplace jamais un soldat instantanément pour le faire asseoir.

**À portée de voix**, jusqu’à trois courts échanges en français peuvent apparaître dans les messages du jeu pendant une visite. Ces répliques sont écrites à l’avance, sans voix, sans requête IA et sans ajout à l’historique des personnages. Éloigne-toi et tu manqueras la suite.

| Envie | Action |
| --- | --- |
| Discuter en passant | Approche-toi de quelqu’un et utilise AI Influence comme d’habitude. |
| Réunir Ver Gris et les autres héros | Utilise la table d’AI Influence. |
| Inviter des soldats à te rejoindre | Une fois le groupe installé, ouvre **Ctrl + F8** et choisis **Faire signe à deux soldats**. Le même menu permet de les laisser repartir. |
| Couper les échanges écrits | **Ctrl + F8 → Masquer les bribes de conversation**. |
| Entendre une discussion générée à ta demande | **Ctrl + F8 → Discussion entre deux soldats (quota IA)**, près de deux soldats libres. |
| Laisser les soldats lancer une discussion IA | **Ctrl + F8 → Discussions spontanées à chaque halte (quota IA)**. Le pilote cherche deux soldats disponibles et proches de toi à chaque visite, y compris celle en cours. Tu peux couper cette option au même endroit. |

Les réglages du menu valent pour la session de campagne en cours. Au chargement suivant, les bribes sont actives et les discussions IA spontanées sont désactivées. Les modes manuel et automatique se partagent **une seule invitation IA par visite**, même en cas de refus. Une invitation acceptée peut produire plusieurs répliques et consommer du quota. Le mode automatique remplace les bribes locales. Si l’API refuse l’invitation, les bribes peuvent reprendre. AI Influence conserve ses propres initiatives.

**Validation** · L’entrée de nuit, l’arrivée de huit soldats et la venue de Ver Gris à la table ont été observées en 0.3.1. La version 0.3.2 a été compilée et testée hors jeu. L’assise sur les bancs générés, les postures et le rendu des échanges restent à vérifier dans Bannerlord.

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
