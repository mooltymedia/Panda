# Magasins

Tout ce qu'il faut pour les fiches de l'App Store, de Google Play et du Microsoft Store.

| Élément | Où |
|---|---|
| Textes | [français](Fiche%20-%20français.md), [anglais](Fiche%20-%20anglais.md) |
| Confidentialité | [français](Confidentialité%20-%20français.md), [anglais](Confidentialité%20-%20anglais.md) |
| Images | `Images`, créées par `build-images.ps1` |
| Étapes | [App Store](App%20Store.md), [Google Play](Google%20Play.md), [Microsoft Store](Microsoft%20Store.md) |

## Ce qui manque avant la première sortie

- Le paragraphe sur les mises à jour Windows, à ajouter aux pages `https://panda.mooltymedia.com/confidentialite` et `https://panda.mooltymedia.com/en/privacy`. Tout changement de texte se fait ici et sur le site.
- Les captures d'iPhone.
- Une relecture des textes espagnols, portugais, allemands et italiens de l'application.

## Refaire les images

Poser les captures dans un dossier, sous les noms `android-fr-home.png`, `iphone-en-ranking.png`, `windows-fr-household.png`, etc. (écrans `home`, `chores`, `bravo`, `ranking`, `household` ; pour Windows, `home`, `ranking` et `household`), puis :

```powershell
.\Magasins\build-images.ps1 -SourceDirectory <dossier>
```

Il faut Microsoft Edge. Les captures ne montrent que le foyer de démonstration.
