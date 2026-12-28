param(
    [Parameter(Mandatory)][string]$Directory,
    [string]$IssuerId,
    [string]$AppleAppId,
    [string]$Repository = 'mooltymedia/Panda'
)

$ErrorActionPreference = 'Stop'
$bundleId = 'com.mooltymedia.panda'
$root = Split-Path $PSScriptRoot -Parent
$folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Directory).TrimEnd('\')

if (($folder + '\').StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Les clés doivent rester hors du dépôt.' }

$null = New-Item -ItemType Directory -Force $folder
$keyPath = Join-Path $folder 'cle-privee.pfx'
$passwordPath = Join-Path $folder 'mot-de-passe.txt'
$exportable = [Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable
$pfx = [Security.Cryptography.X509Certificates.X509ContentType]::Pfx

function Get-SingleFile([string]$Filter, [string]$Label) {
    $files = @(Get-ChildItem $folder -File | Where-Object Name -like $Filter)
    if ($files.Count -ne 1) { throw "Il faut un seul fichier $Filter dans $folder ($Label), trouvé : $($files.Count)." }
    $files[0].FullName
}

if (-not (Test-Path $keyPath)) { throw "Aucune clé dans $folder : indique le dossier préparé pour Cinelo." }

if (-not $IssuerId -or -not $AppleAppId) { throw 'Relance avec -IssuerId et -AppleAppId.' }
if ($IssuerId -notmatch '^[0-9a-fA-F-]{36}$') { throw "L'Issuer ID doit ressembler à 12345678-1234-1234-1234-123456789012." }
if ($AppleAppId -notmatch '^\d+$') { throw "L'Apple ID de l'application ne contient que des chiffres." }

$certificatePath = Get-SingleFile '*.cer' 'certificat Apple Distribution'
$latin = [Text.Encoding]::GetEncoding(28591)
$pattern = "<string>[A-Z0-9]+\.$([regex]::Escape($bundleId))</string>"
$profiles = @(Get-ChildItem $folder -File -Filter '*.mobileprovision' -Recurse | Where-Object { $latin.GetString([IO.File]::ReadAllBytes($_.FullName)) -match $pattern })
if ($profiles.Count -ne 1) { throw "Il faut un seul profil pour $bundleId dans $folder, trouvé : $($profiles.Count)." }
$profilePath = $profiles[0].FullName
$apiKeyPath = Get-SingleFile 'AuthKey_*.p8' 'clé App Store Connect'
$apiKeyId = [IO.Path]::GetFileNameWithoutExtension($apiKeyPath).Substring(8)
if ($apiKeyId -notmatch '^[A-Z0-9]+$') { throw "Garde le nom d'origine de la clé, AuthKey_XXXXXXXXXX.p8." }

$password = (New-Object Net.NetworkCredential '', (Get-Content $passwordPath | ConvertTo-SecureString)).Password
$own = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $keyPath, $password, $exportable
$certificate = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $certificatePath

if ($certificate.Subject -notmatch 'Apple Distribution') { throw "Ce certificat n'est pas du type Apple Distribution : $($certificate.Subject)" }
if ($certificate.GetPublicKeyString() -ne $own.GetPublicKeyString()) { throw "Ce certificat ne vient pas de la demande de ce dossier." }

$profileText = $latin.GetString([IO.File]::ReadAllBytes($profilePath))
if ($profileText -match '<key>ProvisionedDevices</key>|<key>ProvisionsAllDevices</key>') { throw "Ce profil n'est pas du type App Store Connect." }
if ($profileText -notmatch 'com\.apple\.developer\.ubiquity-kvstore-identifier') { throw "iCloud n'est pas activé pour $bundleId : l'activer, puis refaire le profil." }

$signing = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($certificate, [Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($own))
$localProps = Join-Path $root 'Local.props'
$syncServer = if (Test-Path $localProps) { ([xml](Get-Content $localProps -Raw -Encoding UTF8)).SelectSingleNode('//PandaSyncServer').InnerText }
if (-not $syncServer) { throw "L'adresse du serveur (PandaSyncServer) manque dans Local.props." }

$secrets = @(
    "PANDA_SYNC_SERVER=$syncServer"
    "IOS_CERTIFICATE=$([Convert]::ToBase64String($signing.Export($pfx, $password)))"
    "IOS_CERTIFICATE_PASSWORD=$password"
    "IOS_PROFILE=$([Convert]::ToBase64String([IO.File]::ReadAllBytes($profilePath)))"
    "APPLE_KEY=$([Convert]::ToBase64String([IO.File]::ReadAllBytes($apiKeyPath)))"
    "APPLE_KEY_ID=$apiKeyId"
    "APPLE_ISSUER_ID=$IssuerId"
)

$secretsPath = Join-Path $folder ([guid]::NewGuid().ToString('N') + '.env')
try {
    [IO.File]::WriteAllLines($secretsPath, $secrets)
    gh secret set --repo $Repository -f $secretsPath
    if ($LASTEXITCODE -ne 0) { throw "Les clés n'ont pas pu être envoyées à GitHub." }
    gh variable set APPLE_APP_ID --repo $Repository --body $AppleAppId
    if ($LASTEXITCODE -ne 0) { throw "L'identifiant de l'application n'a pas pu être envoyé à GitHub." }
}
finally {
    if (Test-Path $secretsPath) { Remove-Item $secretsPath -Force }
}

Write-Host "Clés envoyées à GitHub. Le certificat expire le $($certificate.NotAfter.ToString('dd/MM/yyyy'))."
