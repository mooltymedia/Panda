# Google Play, prêt à copier

## Fiche

| Champ | Réponse |
|---|---|
| Nom | Panda Ménage à deux ; en anglais, Panda Chores for Two |
| Type, prix | Application, gratuite (elle ne pourra plus devenir payante) |
| Catégorie | Maison et intérieur |
| Textes | [français](Fiche%20-%20français.md), [anglais](Fiche%20-%20anglais.md) |
| Icône | `Images/google-icon.png` |
| Image de présentation | `Images/google-banner-fr.png`, `Images/google-banner-en.png` |
| Captures de téléphone | `Images/android-fr-1` à `5`, `Images/android-en-1` à `5` |

## Contenu de l'application

| Question | Réponse |
|---|---|
| Confidentialité | `https://panda.mooltymedia.com/en/privacy` |
| Annonces | Non |
| Accès | Limité : le partage du foyer demande une invitation, sans compte ; instructions en anglais données à Google |
| Classification d'âge | Tout public (PEGI 3) |
| Images créées avec l'IA | Signalées : icône, bannières et captures |
| Âge visé | 18 et plus : l'application s'adresse aux couples |
| Création de compte | Non |
| Suppression des données | Oui, dans l'application (Foyer, "Quitter et effacer du serveur") ; adresse : la page de confidentialité |
| Échanges entre utilisateurs | Seulement entre les appareils d'un même foyer, sans messagerie |

## Sécurité des données

Le contenu du foyer est chiffré de bout en bout et illisible pour MooltyMedia : Google ne le compte pas comme collecté. Les identifiants techniques du partage sont à déclarer. Le lecteur de QR code de Google envoie aussi des informations techniques à Google : sa [page](https://developers.google.com/ml-kit/android-data-disclosure) cite ce composant (`play-services-code-scanner`).

| Type de donnée | D'où elle vient | Pourquoi |
|---|---|---|
| ID utilisateur | Identifiant du foyer | Fonctionnement de l'application |
| Appareil ou autres ID | Identifiant de l'appareil, lecteur de QR code | Fonctionnement de l'application, analyse |
| Diagnostics | Lecteur de QR code | Analyse |

Pour les trois : collectées, non partagées avec un tiers, chiffrées pendant l'envoi, facultatives (seulement si on partage le foyer ou si on scanne un QR code).

## Fichier à envoyer

1. Créer la clé d'envoi, une seule fois, hors du dépôt, depuis le dossier du dépôt, et en garder une copie en lieu sûr. `keytool` demande un mot de passe :

```powershell
& "C:\Program Files\Android\openjdk\jdk-21.0.13.1\bin\keytool.exe" -genkeypair -keystore ..\..\Clés\Android\panda-upload.jks -alias panda -keyalg RSA -keysize 4096 -validity 10000
```

2. Fabriquer le fichier `.aab` :

```powershell
.\Magasins\build-android-bundle.ps1 -KeyStore ..\..\Clés\Android\panda-upload.jks -OutputDirectory D:\Releases
```

À chaque nouvel envoi, augmenter `<Version>` dans `Directory.Build.props` : le numéro interne d'Android se calcule tout seul et termine le nom du fichier, par exemple `Panda-1.3.0-android-10300.aab`.

Un compte personnel récent doit d'abord faire un test fermé : 12 testeurs inscrits pendant 14 jours d'affilée.

## Fichier d'installation hors de Google Play

L'APK destiné à GitHub viendra de la Play Console, pas du PC : il portera la même signature que la version du magasin.

1. En préparant la version, couper la [protection automatique](https://support.google.com/googleplay/android-developer/answer/10183279) avant d'envoyer le `.aab`. Sinon, l'application installée hors du magasin renvoie vers Google Play. La protection revient d'elle-même à l'envoi suivant.
2. Dans "Tous les app bundles", ouvrir la version, onglet "Téléchargements", et prendre l'APK signé et non protégé.
3. L'essayer sur un vrai téléphone avant de le joindre à la release.
