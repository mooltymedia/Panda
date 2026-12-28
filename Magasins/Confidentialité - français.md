# Confidentialité de Panda

Dernière mise à jour : 28 décembre 2026

**Panda n'a ni compte, ni publicité, ni suivi.** Tes données restent sur ton appareil, sauf si tu choisis de partager ton foyer avec un autre appareil. Dans ce cas, elles sont chiffrées avant de partir et MooltyMedia, qui édite Panda, ne peut pas les lire.

## Ce que Panda garde sur ton appareil

Les prénoms et les couleurs des deux profils, les tâches, les croix, les points et tes réglages.

- **Sauvegarde du téléphone** : si la sauvegarde Google ou iCloud de ton téléphone est activée, elle peut contenir les données de Panda, dans ton propre compte. MooltyMedia n'y a pas accès.
- **Copie de secours sur iPhone** : depuis la version 1.1.0, si iCloud est activé, Panda y range une copie de ton foyer (prénoms, couleurs, tâches, croix, points et réglages du foyer) pour te le rendre après une réinstallation. Si ton foyer est partagé, elle contient aussi sa clé, pour retrouver le partage. Elle est dans ton propre compte iCloud, chiffrée en entier. Sa clé est rangée dans le trousseau d'Apple, sous ton compte : MooltyMedia n'a accès ni à la copie, ni à la clé. Sans le trousseau iCloud, un autre appareil ne peut pas lire cette copie.
- **Copie de secours sur Windows, version du Microsoft Store** : depuis la version 1.1.0, Panda garde la même copie, non chiffrée et sans la clé du partage, dans le dossier `Panda` de tes Documents. Si OneDrive sauvegarde tes Documents, elle va aussi dans ton propre compte OneDrive.
- **Windows** : les données sont dans le dossier de Panda, ou dans celui de ton compte Windows si tu as utilisé l'installateur. L'écran "À propos" indique où.

## Mises à jour sur Windows

Hors Microsoft Store, Panda demande à GitHub, à chaque démarrage, s'il existe une version plus récente, et la télécharge seulement si tu le demandes. GitHub voit alors ton adresse IP et la version de Panda, mais rien de ton foyer ([confidentialité de GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)). "Chercher les mises à jour", dans les Réglages, coupe cette demande. La version du Microsoft Store est mise à jour par le Store.

## Si tu partages ton foyer

Le partage est facultatif et ne commence que si tu invites quelqu'un ou si tu rejoins un foyer. Les changements passent alors par un serveur de MooltyMedia, qui garde :

- les données du foyer, chiffrées de bout en bout. Seuls les appareils du foyer ont la clé, et ta copie iCloud si tu as un iPhone ;
- un identifiant de foyer et un identifiant d'appareil tirés au hasard, l'empreinte d'un jeton d'accès, et la date et l'heure de chaque envoi ;
- pendant une invitation, de quoi mettre les deux appareils en relation : l'empreinte du code, des clés publiques et une réponse chiffrée. Le code ne marche que 15 minutes, et tout cela est effacé dans la minute qui suit.

Comme tout serveur, il voit ton adresse IP pendant l'échange. Elle sert à limiter les abus et n'est pas rangée avec les données du foyer. Les échanges passent par Cloudflare, qui protège le serveur : Cloudflare voit aussi ton adresse IP, mais ne peut pas lire les données du foyer, déjà chiffrées sur ton appareil ([confidentialité de Cloudflare](https://www.cloudflare.com/privacypolicy/)). Rien n'est vendu, ni transmis à quelqu'un d'autre.

## Appareil photo

Il sert seulement à lire le QR code d'invitation, quand tu le demandes. Tu peux aussi saisir le code à la main.

- **iPhone** : Panda lit le QR code sur le téléphone. Aucune image n'est gardée ni envoyée.
- **Android** : le lecteur est celui des services Google Play, qui analyse l'image sur le téléphone. Google peut recevoir des informations techniques sur son fonctionnement (modèle de téléphone, version de l'application, performances, identifiant d'installation), selon les [explications de Google](https://developers.google.com/ml-kit/android-data-disclosure).

## Effacer tes données

- **Sur le serveur** : écran Foyer, "Quitter le partage", puis "Quitter et effacer du serveur". L'effacement est immédiat et arrête le partage sur tous les appareils. Il reste seulement l'identifiant tiré au hasard, sans aucune donnée, pour que ce foyer ne soit pas recréé. Une copie de secours du serveur peut garder les données chiffrées un peu plus longtemps.
- **Attention** : "Quitter" seul ou la désinstallation n'effacent pas la copie chiffrée du serveur. Efface-la avant de désinstaller.
- **Sur l'appareil** : désinstaller Panda efface ses données du téléphone ou de la version du Microsoft Store, sauf la copie de secours. Avec l'installateur Windows, elles restent dans `AppData\Local\MooltyMedia\Panda` ; avec la version portable, dans son dossier : supprime ce dossier pour tout effacer. La sauvegarde complète du téléphone, Google ou iCloud, s'efface dans ses réglages.
- **La copie de secours** : fais-le avant de désinstaller, dans les Réglages de Panda, "Copie de secours". Sur iPhone, "Effacer la copie iCloud" efface toutes les copies de Panda de ton compte, et leurs clés. iCloud doit être activé, avec le même compte : la copie d'un ancien compte iCloud ne peut plus être effacée depuis l'application. Sur Windows, "Effacer la copie" efface celles de tes Documents ; tu peux aussi supprimer leur dossier `Panda`. La copie automatique s'arrête ensuite sur cet appareil. Un autre appareil du même compte peut refaire la sienne : fais-le sur chacun.

## Une question ?

Écris à : mooltymedia@gmail.com

Si cette page change, la date en haut change aussi.
