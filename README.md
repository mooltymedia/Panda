# Panda

Le ménage à deux, en points et dans la bonne humeur : chacun coche les tâches qu'il a faites, elles rapportent des points, et la semaine désigne son gagnant.

L'application est en cours de construction. Pour l'instant le dépôt contient le socle : le catalogue des tâches, la base locale et le calcul des points, des semaines et des statistiques.

## Organisation

| Dossier | Contenu |
|---|---|
| `Sources/Panda.Core` | Catalogue français et anglais, base SQLite, profils, tâches, croix, semaines, statistiques |
| `Tests/Panda.Tests` | Tests de toute cette logique |

## Compiler et tester

Il faut le SDK .NET 11.

```
dotnet build Panda.slnx
dotnet run --project Tests/Panda.Tests
```

## Vocabulaire du code

| Dans l'appli | Dans le code |
|---|---|
| Foyer | `Household` |
| Profil | `Member` |
| Catégorie | `Category` |
| Tâche | `Chore` |
| Croix | `Tick` |
| Semaine (du lundi au dimanche) | `Week` |
