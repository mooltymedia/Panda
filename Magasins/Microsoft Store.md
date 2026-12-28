# Microsoft Store, prêt à copier

Fiche publique : https://apps.microsoft.com/detail/9P7NVN0SLQST

1. Réserver le nom dans le Partner Center (compte MooltyMedia), puis noter l'identité donnée dans "Identité du produit" (`Package/Identity/Name`).
2. Fabriquer le paquet. Le nom affiché doit être exactement le nom réservé :

```powershell
.\Magasins\Windows\build-store-package.ps1 -OutputDirectory D:\Releases -IdentityName <identité> -DisplayName "<nom réservé>"
```

3. Envoyer le `.msix`, les images `Images/windows-*` et les textes ([français](Fiche%20-%20français.md), [anglais](Fiche%20-%20anglais.md)). Microsoft signe le paquet.

| Question | Réponse |
|---|---|
| Pourquoi `runFullTrust` ? | Panda est une application de bureau WPF classique. Elle enregistre ses données sur le PC de l'utilisateur, avec une copie de secours dans le dossier `Panda` de ses Documents. |
| Prix | Gratuit |
| Catégorie | Style de vie |
| Confidentialité | `https://panda.mooltymedia.com/confidentialite` et `https://panda.mooltymedia.com/en/privacy` |

La version du Store range ses données dans son dossier `LocalState`, que Windows efface à la désinstallation. Elle contient .NET : rien d'autre à installer.
