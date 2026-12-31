# Développer Panda

Panda se compose d'une application Windows, d'une application mobile (Android et iPhone) et d'un petit serveur qui permet de partager un foyer entre plusieurs appareils. Sans serveur, l'application fonctionne sur un seul appareil avec deux profils.

## Les écrans

| Écran | Ce qu'on y fait |
|---|---|
| Accueil | Le duel de la semaine, les catégories et les tâches : un clic sur une tâche = une croix. Chaque appareil garde son profil, affiché à gauche, et ne coche que pour lui |
| Semaine | Les croix jour par jour, filtrées par profil, avec la possibilité d'en supprimer une |
| Classement | Les points par semaine, le cumul et qui fait quoi par catégorie |
| Foyer | Les profils, le partage du foyer avec un autre appareil, et les catégories et tâches à masquer, noter ou ajouter |

Deux petits boutons en bas à gauche ouvrent les Réglages (langue, thème clair ou sombre, sons, animations, recherche des mises à jour) et l'À propos (aussi avec F1). Échap les referme.

L'application existe en français, anglais, espagnol, portugais, allemand et italien. Au premier lancement, elle prend la langue de Windows si elle fait partie de la liste, l'anglais sinon.

## Organisation

| Dossier | Contenu |
|---|---|
| `Sources/Panda.Core` | Catalogue des tâches et textes dans les six langues, base SQLite, profils, tâches, croix, semaines, statistiques et modèles de vue des écrans |
| `Sources/Panda.Core/Sync` | Le partage du foyer : chiffrement, code d'invitation, file des changements à envoyer, échanges avec le serveur |
| `Sources/Panda.Core/Updates` | La mise à jour de l'application Windows : recherche sur GitHub, téléchargement vérifié, remplacement des fichiers |
| `Sources/Panda` | L'application Windows (WPF) : fenêtre, écrans, thèmes clair et sombre, mascotte, animations, sons |
| `Sources/Panda.Mobile` | L'application mobile (.NET MAUI) : les mêmes écrans et les mêmes modèles de vue, mis en page pour un téléphone |
| `Sources/Panda.Server` | Le serveur du foyer partagé (ASP.NET Core, base SQLite) |
| `Installateur` | L'installateur Windows (Inno Setup) et le script qui fabrique les fichiers d'une version |
| `Tests/Panda.Tests` | Tests de la logique, des modèles de vue, du serveur et de la synchronisation entre deux appareils |

## Compiler, tester, lancer

Il faut le SDK .NET 11 et, pour le projet mobile, les outils MAUI (`dotnet workload restore` à la racine du dépôt). Sans eux, compiler les projets un par un (`dotnet build Sources/Panda`).

```
dotnet build Panda.slnx
dotnet run --project Tests/Panda.Tests
dotnet run --project Sources/Panda
```

Les réglages sont dans `config.json`, à côté de l'exécutable. Les données (base `panda.db`, dossiers `Sauvegardes` et `Journaux`) se rangent aussi à côté de l'exécutable, sauf si un autre dossier est demandé (`DataDirectory`) : `config.json` indique alors seulement ce dossier, et les réglages choisis dans l'application sont enregistrés dans le `config.json` du dossier des données. Lancée avec `dotnet run` ou depuis Visual Studio, l'application les range dans un dossier `Données` placé deux niveaux au-dessus du dépôt (profils de `Sources/Panda/Properties/launchSettings.json`).

| Option de lancement | Effet |
|---|---|
| `--Panda:DataDirectory=<dossier>` | Range les données dans ce dossier |
| `--Panda:Demo=true` | Remplit un foyer vide avec deux profils de démonstration et quelques semaines de croix |
| `--Panda:Language=en` | Lance l'application dans cette langue : `fr`, `en`, `es`, `pt`, `de` ou `it` |
| `--Panda:Animations=false` | Coupe les animations |
| `--Panda:SyncServer=<adresse>` | Adresse du serveur du foyer partagé (voir plus bas) |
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

Le profil `Complete.pubxml` publie une version qui contient .NET ; il sert à l'installateur, au zip portable et au paquet du Microsoft Store. Les fiches, les images et les scripts des magasins sont dans [Magasins](../Magasins/README.md).

### Sortir une version

Changer `Version` dans `Directory.Build.props`, puis, avec [Inno Setup 6](https://jrsoftware.org/isinfo.php) :

```powershell
.\Installateur\build-release.ps1 -OutputDirectory D:\Releases -InnoSetupCompiler "<dossier d'Inno Setup>\ISCC.exe"
```

| Fichier | Pour qui |
|---|---|
| `Panda-<version>-setup.exe` | Tout le monde : s'installe sans droits d'administrateur, contient .NET. Les données vont dans `%LOCALAPPDATA%\MooltyMedia\Panda` et restent après une désinstallation |
| `Panda-<version>-portable.zip` | À décompresser où l'on veut, contient .NET. Les données restent à côté de l'exécutable |
| `Panda-<version>-portable-no-dotnet.zip` | La même chose en léger, pour un PC qui a déjà .NET 11 |

Joindre les trois fichiers, sans changer leur nom, à une version GitHub étiquetée `v<version>`.

Au démarrage, l'application demande à GitHub la dernière version publiée. Si elle est plus récente, un bandeau propose de la télécharger. Le fichier est comparé à la taille et à l'empreinte SHA-256 données par GitHub, puis installé après un clic sur "Redémarrer". `config.json` et la base ne sont jamais remplacés ; en cas d'échec, l'ancienne version est remise en place. Rien n'est demandé à GitHub dans la version du Microsoft Store, avec `CheckForUpdates` à `false`, ni quand l'application est lancée depuis le code.

## La version mobile

`Sources/Panda.Mobile` reprend les quatre écrans dans une seule page, avec une barre d'onglets en bas. L'Accueil a deux niveaux : les catégories, puis les tâches de la catégorie choisie. Un appui sur une tâche = une croix. Les Réglages et l'À propos s'ouvrent par le bouton en haut à droite ; le bouton Retour du téléphone referme le panneau ouvert, puis revient à l'Accueil.

| Cible | Usage |
|---|---|
| `net11.0-android` | L'application Android (Android 8 au minimum) |
| `net11.0-windows10.0.19041.0` | La même application dans une fenêtre de la taille d'un téléphone, pour l'essayer sur le PC sans émulateur |
| `net11.0-ios` | L'application iPhone ; elle ne se compile que sur un Mac, où elle remplace les deux autres cibles |

```
dotnet build Sources/Panda.Mobile -f net11.0-android
dotnet build Sources/Panda.Mobile -f net11.0-windows10.0.19041.0
```

Le premier produit `com.mooltymedia.panda-Signed.apk` dans `Sources/Panda.Mobile/bin/Debug/net11.0-android`, à installer avec `adb install -r` ; ajouter `-p:EmbedAssembliesIntoApk=true` pour un fichier qui se suffit à lui-même.

Un téléphone n'a pas de `config.json` à modifier : l'adresse du serveur du foyer partagé est donnée à la compilation, dans `Local.props` (ignoré par git). Sans elle, l'application mobile ne montre rien du partage.

```xml
<Project>
  <PropertyGroup>
    <PandaSyncServer>https://panda.example.org</PandaSyncServer>
  </PropertyGroup>
</Project>
```

Sur Android, les données (base, réglages) sont rangées dans le dossier privé de l'application et suivent la sauvegarde automatique du compte du téléphone. La version d'essai Windows les range dans un dossier `data` à côté de l'exécutable et accepte trois variables d'environnement : `Panda__DataDirectory`, `Panda__Demo=true` et `Panda__SyncServer`.

La tâche GitHub `.github/workflows/mobile-ios.yml`, lancée à la main, compile la version iPhone sur un Mac et parcourt les écrans dans un iPhone simulé (`Tests/Mobile/ios.yaml`), puis vérifie que le clavier se referme au premier lancement (`Tests/Mobile/ios-keyboard.yaml`). La tâche `mobile-testflight.yml` la signe et l'envoie à TestFlight ([étapes](../Magasins/App%20Store.md)).

## Le foyer partagé

Deux appareils peuvent partager le même foyer : les profils, les tâches et les croix se retrouvent des deux côtés en quelques secondes. Chaque appareil garde sa base complète et continue de fonctionner sans connexion ; les changements partent au retour du réseau.

Tant qu'aucun serveur n'est réglé, l'application ne montre rien du partage. L'adresse donnée à la compilation dans `Local.props` (`PandaSyncServer`) vaut aussi pour l'application Windows. Pour en choisir une autre, indiquer l'adresse du serveur dans `config.json` (ou avec `--Panda:SyncServer=`). L'adresse doit être en `https`, sauf pour un serveur local (`http://localhost:...`).

```json
{
  "Panda": {
    "SyncServer": "https://panda.example.org"
  }
}
```

Pour lier deux appareils :

1. Sur le premier, écran Foyer, "Inviter mon ou ma partenaire" : un QR code et un code de 8 caractères s'affichent, valables 15 minutes.
2. Sur le second, "J'ai un code d'invitation" (écran de bienvenue ou écran Foyer), scanner le QR code (sur téléphone) ou saisir le code, puis choisir son profil.

Le QR code contient seulement le code d'invitation (`PANDA:XXXX-XXXX`). Sur Android, il est lu par le lecteur de codes des services Google Play : l'application ne demande pas l'accès à l'appareil photo. Sans ces services, il reste la saisie du code. Sur iPhone, Panda le lit lui-même et demande l'accès à l'appareil photo au premier scan.

Les deux appareils doivent être ouverts en même temps pendant cette étape. Si le second appareil avait déjà des données, elles sont remplacées par celles du foyer rejoint, après une sauvegarde dans `Sauvegardes`.

Pour arrêter, écran Foyer, "Quitter le partage" : l'appareil garde ses données. "Quitter et effacer du serveur" supprime aussi la copie chiffrée ; les autres appareils quittent alors le partage tout seuls et gardent leurs données.

### Ce que voit le serveur

Les données sont chiffrées sur l'appareil (AES-GCM) avec une clé que seuls les appareils du foyer possèdent ; le serveur ne range que des paquets chiffrés, un identifiant de foyer et l'empreinte d'un jeton d'accès. La clé passe d'un appareil à l'autre par un échange de clés protégé par le code d'invitation. Quand deux appareils modifient la même chose, la modification la plus récente l'emporte.

### Lancer le serveur

```
dotnet run --project Sources/Panda.Server -- --urls http://localhost:5080
```

| Réglage (`appsettings.json`, variable d'environnement ou ligne de commande) | Effet |
|---|---|
| `Panda:DataDirectory` | Dossier de la base `panda-server.db` (`data` par défaut) |
| `Panda:TrustProxy` | `true` derrière un proxy inverse, pour lire l'adresse du client dans `X-Forwarded-For`. Si la connexion vient de Cloudflare, l'adresse est lue dans `CF-Connecting-IP` |
| `Panda:InviteMinutes` | Durée de validité d'un code d'invitation (15 par défaut) |

Le serveur limite le nombre de requêtes par adresse, en particulier les essais de codes d'invitation. Les adresses IPv6 d'une même connexion (/64) comptent pour une seule. Les plages de Cloudflare sont dans `ClientAddress.cs`, à comparer de temps en temps à la [liste officielle](https://www.cloudflare.com/ips/).

### L'installer sur un NAS ou un serveur

Avec Docker, pas d'image à construire : l'image officielle `mcr.microsoft.com/dotnet/aspnet:11.0` (x64 et ARM 64 bits) fait tourner le serveur publié, posé à côté de `Sources/Panda.Server/docker-compose.yml`.

```
dotnet publish Sources/Panda.Server -c Release -o <dossier>/app
```

Le dossier à déposer contient `docker-compose.yml`, `app` (le serveur publié) et `data` (vide au départ, il recevra la base). Lancer ensuite `docker compose up -d` dans ce dossier, ou créer un projet à partir de ce dossier dans l'outil de conteneurs du NAS.

Le serveur n'écoute que sur `127.0.0.1:5080` de la machine : il faut un proxy inverse en HTTPS devant lui (celui du NAS, nginx, Caddy...) qui transmet vers `http://localhost:5080` et laisse les requêtes ouvertes au moins 60 secondes. Pour mettre à jour : publier de nouveau, remplacer le contenu de `app`, redémarrer le conteneur. La base est dans `data` : c'est le seul dossier à sauvegarder.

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
