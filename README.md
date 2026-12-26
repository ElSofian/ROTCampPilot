# RoTCampPilot

Un soir sur la route, pendant le service de Ver Gris, le menu d’enrôlement de Realm of Thrones propose de visiter le camp d’AI Influence. Tu peux aussi laisser passer la nuit. Le pilote ne déclenche aucun dialogue automatiquement.

**Version 0.2.1** · Bannerlord 1.5.7.125802 · Realm of Thrones 8.2 · AI Influence 8.1.0 (API 9) · Windows

La 0.2.0 a permis d’entrer au camp le soir sans bataille préalable et d’y retrouver Ver Gris avec son historique. À la table, AI Influence acceptait la sélection puis signalait qu’il ne pouvait pas le diriger.

La 0.2.1 équipe le visiteur des composants de navigation de SandBox qui lui manquent et laisse AI Influence gérer l’invitation, le trajet et la place à table. La marche jusqu’à la table reste à confirmer dans Bannerlord. Le pilote ne déclenche ni suivi permanent ni téléportation.

## Installer ou mettre à jour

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

## En jeu

1. Dans le lanceur, active une seule copie de RoTCampPilot après SandBox, ROT-Core et AIInfluence.
2. Enrôlé auprès de Ver Gris, attends la nuit sur terre, loin des villes, des sièges et des combats.
3. Choisis **Entrer au camp (puis F10)**. Une fois la carte en pause, utilise **F10** et confirme.
4. Si la table est détectée dans le camp et qu’aucun autre humain n’est présent, Ver Gris apparaît. Si tu es toujours seul après quelques secondes, **Ctrl + F8** permet une confirmation manuelle.
5. Pour vérifier le trajet, approche de la table en laissant Ver Gris à quelques mètres. Sélectionne-le à la table et observe s’il te rejoint. Tu peux aussi simplement aller lui parler.
6. Pour reprendre la marche, sors du camp et relance le temps sur la carte.

Ce prototype concerne uniquement le service auprès de Ver Gris. L’agent est temporaire, désarmé et protégé. Le pilote ne transfère personne entre les groupes. Dans `%TEMP%\RoTCampPilot.log`, `NAV_READY` indique que le navigateur est attaché. `NAV_SOCIAL` signale l’activation du groupe social et `NAV_MOVED` un déplacement horizontal d’au moins un mètre depuis l’apparition. Seule la scène permet de confirmer qu’il a rejoint la table. [Détails et précautions](LISEZ-MOI.txt).

## Développement

Le SDK .NET 8 suffit pour les contrôles hors jeu et la compilation. Exécuter depuis la racine du dépôt.

```powershell
dotnet run --project tests/CampChecks.csproj
dotnet build Source/RoTCampPilot.csproj -c Release
```

Le projet cible .NET Framework 4.7.2. Les références Bannerlord viennent de NuGet. Les tests emploient des doublures sans sauvegarde, sans serveur et sans requêtes IA. Une compilation locale laisse intacte la version jouable. Pour publier une nouvelle version, synchroniser les numéros dans le code et SubModule.xml, puis livrer la DLL construite dans `Source/bin/Release/net472` sous `bin/Win64_Shipping_Client` avec les sources correspondantes. Ne jamais copier les doublures de tests dans le jeu.
