# Panda

Le ménage à deux, en points et dans la bonne humeur : chacun coche les tâches qu'il a faites, elles rapportent des points, et la semaine désigne son gagnant.

L'application est en cours de construction. Le dépôt contient le socle et l'application Windows, qui fonctionne sur un seul PC avec deux profils. Le foyer partagé entre plusieurs appareils et les versions mobiles viendront ensuite.

## Les écrans

| Écran | Ce qu'on y fait |
|---|---|
| Accueil | Le duel de la semaine, les catégories et les tâches : un clic sur une tâche = une croix pour le profil choisi, un clic droit pour ajouter un commentaire |
| Semaine | Les croix jour par jour, filtrées par profil, avec la possibilité d'en supprimer une |
| Classement | Les points par semaine, le cumul et qui fait quoi par catégorie |
| Foyer | Les profils, la langue, le thème, les sons, les animations, et les catégories et tâches à masquer, noter ou ajouter |

## Organisation

| Dossier | Contenu |
|---|---|
| `Sources/Panda.Core` | Catalogue français et anglais, base SQLite, profils, tâches, croix, semaines, statistiques, textes des deux langues et modèles de vue des écrans |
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
| `--Panda:Language=en` | Lance l'application en anglais |
| `--Panda:Animations=false` | Coupe les animations |
| `--Panda:CaptureDirectory=<dossier>` | Enregistre une capture de chaque écran, en clair et en sombre, puis quitte |

## Vocabulaire du code

| Dans l'appli | Dans le code |
|---|---|
| Foyer | `Household` |
| Profil | `Member` |
| Catégorie | `Category` |
| Tâche | `Chore` |
| Croix | `Tick` |
| Semaine (du lundi au dimanche) | `Week` |
