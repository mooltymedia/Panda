# iPhone, étape par étape

Panda est signé et envoyé à TestFlight par la tâche GitHub `.github/workflows/mobile-testflight.yml`, lancée à la main. Aucun Mac n'est nécessaire. Le certificat Apple Distribution et la clé App Store Connect valent pour toutes les applications du compte : ceux de Cinelo servent aussi à Panda.

## Une seule fois

1. Sur [developer.apple.com](https://developer.apple.com/account/resources), dans "Certificates, Identifiers & Profiles" :
   - **Identifiers** : une App ID explicite `com.mooltymedia.panda`, avec **iCloud** coché, pour la copie de secours. Changer cette case oblige à refaire le profil.
   - **Profiles** : un profil de distribution **App Store Connect** pour cette App ID et le certificat existant. Télécharger le `.mobileprovision`.
2. Sur [App Store Connect](https://appstoreconnect.apple.com), **Apps** : une nouvelle app iOS, langue principale français, identifiant `com.mooltymedia.panda`, SKU `panda`. Le nom doit être libre sur l'App Store. Noter son **Apple ID**, un nombre, dans "Informations sur l'app".
3. Mettre le profil dans un sous-dossier `Panda` du dossier des clés de Cinelo, puis, depuis le dépôt :

   ```powershell
   .\Magasins\ios-keys.ps1 -Directory <dossier des clés> -IssuerId <Issuer ID> -AppleAppId <Apple ID>
   ```

Le script vérifie que les fichiers vont ensemble, puis les envoie au dépôt en secrets chiffrés, avec l'adresse du serveur lue dans `Local.props`.

## À chaque envoi

1. Lancer la tâche "Panda TestFlight" sur la branche `main`. Son numéro devient le numéro de build.
2. Attendre le mail d'Apple. La question sur le chiffrement n'est plus posée : la réponse est dans `Info.plist` (`ITSAppUsesNonExemptEncryption` à `false`), car Panda n'utilise que le chiffrement fourni par iOS. À revoir si l'application embarque un jour son propre chiffrement.
3. Ajouter la version à un groupe de test interne, puis l'installer avec l'application TestFlight de l'iPhone.

## Fiche

| Champ | Réponse |
|---|---|
| Nom | Panda Ménage à deux ; en anglais, Panda Chores for Two |
| Textes | [français](Fiche%20-%20français.md), [anglais](Fiche%20-%20anglais.md) |
| Catégorie | Style de vie |
| Âge | 13+ : tout à "Non" ou "Aucun", sauf "Concours" à "Fréquent", car le duel désigne un gagnant chaque semaine |
| Prix et pays | Gratuit, partout sauf en Chine continentale, qui demande une évaluation de sécurité |
| Sortie | Manuelle, après la validation d'Apple |
| Confidentialité | `https://panda.mooltymedia.com/confidentialite` et `https://panda.mooltymedia.com/en/privacy` |
| Captures | `Images/iphone-*` (1206 x 2622) |
| Données collectées | "Identifiant de l'utilisateur" et "Identifiant de l'appareil", pour le fonctionnement de l'application, sans lien avec l'identité et sans suivi. Le serveur garde en clair l'identifiant de foyer et celui de l'appareil, tirés au hasard. Le contenu du foyer et la copie iCloud ne comptent pas : pour [Apple](https://developer.apple.com/app-store/app-privacy-details/), une donnée est collectée si elle est gardée sous une forme lisible, et MooltyMedia ne peut pas les lire |

Note pour l'équipe de validation : l'application marche en entier sur un seul appareil, sans compte. Le partage se teste avec deux appareils, écran Foyer.
