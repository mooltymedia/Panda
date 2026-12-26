# Panda

Le ménage à deux, en points et dans la bonne humeur : chacun coche les tâches qu'il a faites, elles rapportent des points, et la semaine désigne son gagnant.

L'application est en cours de construction. Le dépôt contient le socle et l'application Windows, qui fonctionne sur un seul PC avec deux profils. Le foyer partagé entre plusieurs appareils et les versions mobiles viendront ensuite.

## Les écrans

| Écran | Ce qu'on y fait |
|---|---|
| Accueil | Le duel de la semaine, les catégories et les tâches : un clic sur une tâche = une croix pour le profil choisi, un clic droit pour ajouter un commentaire |
| Semaine | Les croix jour par jour, filtrées par profil, avec la possibilité d'en supprimer une |
| Classement | Les points par semaine, le cumul et qui fait quoi par catégorie |
| Foyer | Les profils, et les catégories et tâches à masquer, noter ou ajouter |

Deux petits boutons en bas à gauche ouvrent les Réglages (langue, thème clair ou sombre, sons, animations) et l'À propos (aussi avec F1). Échap les referme.

L'application existe en français, anglais, espagnol, portugais, allemand et italien. Au premier lancement, elle prend la langue de Windows si elle fait partie de la liste, l'anglais sinon.

## Organisation

| Dossier | Contenu |
|---|---|
| `Sources/Panda.Core` | Catalogue des tâches et textes dans les six langues, base SQLite, profils, tâches, croix, semaines, statistiques et modèles de vue des écrans |
| `Sources/Panda` | L'application Windows (WPF) : fenêtre, écrans, thèmes clair et sombre, mascotte, animations, sons |
| `Tests/Panda.Tests` | Tests de la logique et des modèles de vue |

## Compiler, tester, lancer

Il faut le SDK .NET 11.

```
dotnet build Panda.slnx
dotnet run --project Tests/Panda.Tests
dotnet run --project Sources/Panda
```

Les réglages sont dans `config.json`, à côté de l'exécutable. Les données (base `panda.db`, dossiers `Sauvegardes` et `Journaux`) se rangent aussi à côté de l'exécutable, sauf si un autre dossier est demandé. Lancée avec `dotnet run` ou depuis Visual Studio, l'application les range dans un dossier `Données` placé deux niveaux au-dessus du dépôt (profils de `Sources/Panda/Properties/launchSettings.json`).

| Option de lancement | Effet |
|---|---|
| `--Panda:DataDirectory=<dossier>` | Range les données dans ce dossier |
| `--Panda:Demo=true` | Remplit un foyer vide avec deux profils de démonstration et quelques semaines de croix |
| `--Panda:Language=en` | Lance l'application dans cette langue : `fr`, `en`, `es`, `pt`, `de` ou `it` |
| `--Panda:Animations=false` | Coupe les animations |
| `--Panda:CaptureDirectory=<dossier>` | Enregistre une capture de chaque écran, en clair et en sombre, puis quitte |

## Publier

Le profil `Sources/Panda/Properties/PublishProfiles/Portable.pubxml` publie `Panda.exe` et `e_sqlite3.dll` (le moteur SQLite) dans `Sources\Panda\bin\publish`, pour Windows x64. Il faut .NET 11 sur le PC. Pour publier ailleurs, créer à la racine du dépôt un fichier `Local.props`, ignoré par git :

```xml
<Project>
  <PropertyGroup>
    <PandaPublishDir>D:\Applications\Panda\</PandaPublishDir>
  </PropertyGroup>
</Project>
```

```
dotnet publish Sources/Panda -p:PublishProfile=Portable
```

La publication ne remplace que ces deux fichiers : `config.json`, la base, les sauvegardes et les journaux, rangés à côté de l'exécutable, sont conservés.
## Ajouter une langue

Une langue, c'est un fichier `Strings.<code>.resx` dans `Sources/Panda.Core/Localization`, les noms du catalogue dans `Sources/Panda.Core/Catalog/catalog.json` et une ligne dans `AppLanguages`. Les tests vérifient que chaque texte et chaque nom existe dans toutes les langues.

## Vocabulaire du code

| Dans l'appli | Dans le code |
|---|---|
| Foyer | `Household` |
| Profil | `Member` |
| Catégorie | `Category` |
| Tâche | `Chore` |
| Croix | `Tick` |
| Semaine (du lundi au dimanche) | `Week` |
