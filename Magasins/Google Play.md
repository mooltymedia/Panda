# Google Play, prêt à copier

## Fiche

| Champ | Réponse |
|---|---|
| Nom | Panda Ménage à deux ; en anglais, Panda Chores for Two |
| Type, prix | Application, gratuite (elle ne pourra plus devenir payante) |
| Catégorie | Maison et décoration, ou Style de vie |
| Textes | [français](Fiche%20-%20français.md), [anglais](Fiche%20-%20anglais.md) |
| Icône | `Images/google-icon.png` |
| Image de présentation | `Images/google-banner-fr.png`, `Images/google-banner-en.png` |
| Captures de téléphone | `Images/android-fr-1` à `5`, `Images/android-en-1` à `5` |

## Contenu de l'application

| Question | Réponse |
|---|---|
| Confidentialité | `https://panda.mooltymedia.com/en/privacy` |
| Annonces | Non |
| Accès | Tout est accessible sans identifiant |
| Âge visé | 18 et plus : l'application s'adresse aux couples |
| Création de compte | Non |
| Suppression des données | Oui, dans l'application (Foyer, "Quitter et effacer du serveur") ; adresse : la page de confidentialité |
| Échanges entre utilisateurs | Seulement entre les appareils d'un même foyer, sans messagerie |

## Sécurité des données

Les données du foyer sont chiffrées de bout en bout et illisibles pour MooltyMedia : Google ne les compte pas comme collectées. En revanche, le lecteur de QR code de Google envoie des informations techniques à Google. Sa [page](https://developers.google.com/ml-kit/android-data-disclosure) cite ce composant (`play-services-code-scanner`). Proposition, à relire devant le formulaire :

| Question | Réponse |
|---|---|
| L'application collecte des données | Oui |
| Types | "Diagnostics" et "Appareil ou autres ID" |
| Pourquoi | Analyse et diagnostics |
| Facultatif | Oui, seulement si on scanne un QR code |
| Partagées avec un tiers | Non, selon Google |
| Chiffrées pendant l'envoi | Oui |

## Fichier à envoyer

1. Créer la clé d'envoi, une seule fois, hors du dépôt, et en garder une copie en lieu sûr. `keytool` demande un mot de passe :

```powershell
& "C:\Program Files\Android\openjdk\jdk-21.0.13.1\bin\keytool.exe" -genkeypair -keystore D:\Cles\panda-upload.jks -alias panda -keyalg RSA -keysize 4096 -validity 10000
```

2. Fabriquer le fichier `.aab` :

```powershell
.\Magasins\build-android-bundle.ps1 -KeyStore D:\Cles\panda-upload.jks -OutputDirectory D:\Releases
```

À chaque nouvel envoi, augmenter `ApplicationVersion` dans `Panda.Mobile.csproj`.

Un compte personnel récent doit d'abord faire un test fermé : 12 testeurs inscrits pendant 14 jours d'affilée.
