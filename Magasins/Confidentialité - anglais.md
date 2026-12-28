# Panda privacy policy

Last updated: December 28, 2026

**Panda has no account, no ads and no tracking.** Your data stays on your device unless you choose to share your household with another device. In that case it is encrypted before it leaves, and MooltyMedia, the publisher of Panda, cannot read it.

## What Panda keeps on your device

The names and colors of the two profiles, the chores, the ticks, the points and your settings.

- **Phone backup**: if Google or iCloud backup is turned on, it may include Panda's data, in your own account. MooltyMedia has no access to it.
- **Backup copy on iPhone**: since version 1.1.0, if iCloud is turned on, Panda keeps a copy of your household there (names, colors, chores, ticks, points and household settings), so you get it back after reinstalling. If your household is shared, the copy also contains its key, so that sharing comes back too. It is in your own iCloud account, fully encrypted. Its key is kept in Apple's keychain, under your account: MooltyMedia has access to neither the copy nor the key. Without iCloud Keychain, another device cannot read this copy.
- **Backup copy on Windows, Microsoft Store version**: since version 1.1.0, Panda keeps the same copy, unencrypted and without the sharing key, in the `Panda` folder of your Documents. If OneDrive backs up your Documents, it also goes to your own OneDrive account.
- **Windows**: the data is in Panda's folder, or in your Windows account's folder if you used the installer. The "About" screen shows where.

## Updates on Windows

Outside the Microsoft Store, Panda asks GitHub at each start whether a newer version exists, and only downloads it when you ask. GitHub then sees your IP address and the version of Panda, but nothing about your household ([GitHub's privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)). "Check for updates", in the Settings, turns this off. The Microsoft Store version is updated by the Store.

## If you share your household

Sharing is optional and only starts when you invite someone or join a household. Changes then go through a MooltyMedia server, which keeps:

- your household's data, end-to-end encrypted. Only the household's devices have the key, and your iCloud copy if you have an iPhone;
- a random household identifier and a random device identifier, the fingerprint of an access token, and the date and time of each upload;
- during an invitation, what is needed to connect the two devices: the fingerprint of the code, public keys and an encrypted reply. The code only works for 15 minutes, and all of this is erased within the next minute.

Like any server, it sees your IP address during the exchange. It is used to limit abuse and is not stored with the household's data. Exchanges go through Cloudflare, which protects the server: Cloudflare also sees your IP address, but cannot read your household's data, which is already encrypted on your device ([Cloudflare's privacy policy](https://www.cloudflare.com/privacypolicy/)). Nothing is sold or passed on to anyone else.

## Camera

It is only used to read the invitation QR code, when you ask for it. You can also type the code.

- **iPhone**: Panda reads the QR code on the phone. No image is kept or sent.
- **Android**: the scanner is provided by Google Play services, which processes the image on the phone. Google may receive technical information about how it works (phone model, app version, performance, installation identifier), as [Google explains](https://developers.google.com/ml-kit/android-data-disclosure).

## Deleting your data

- **On the server**: Household screen, "Stop sharing", then "Stop and erase from the server". Data is erased immediately and sharing stops on every device. Only the random identifier remains, without any data, so that this household is not created again. A server backup may keep the encrypted data a little longer.
- **Please note**: "Stop" alone, or uninstalling, does not erase the encrypted copy on the server. Erase it before uninstalling.
- **On the device**: uninstalling Panda erases its data from the phone or from the Microsoft Store version, except the backup copy. With the Windows installer, it stays in `AppData\Local\MooltyMedia\Panda`; with the portable version, in its folder: delete that folder to erase everything. The phone's full backup, Google or iCloud, is deleted in its settings.
- **The backup copy**: do this before uninstalling, in Panda's Settings, "Backup copy". On iPhone, "Erase the iCloud copy" erases every Panda copy in your account, and their keys. iCloud must be turned on, with the same account: a copy in a previous iCloud account can no longer be erased from the app. On Windows, "Erase the copy" erases those in your Documents; you can also delete their `Panda` folder. Automatic copies then stop on this device. Another device on the same account can make its own again: do this on each one.

## Questions?

Write to: mooltymedia@gmail.com

If this page changes, the date at the top changes too.
