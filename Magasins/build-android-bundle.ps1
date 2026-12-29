param(
    [Parameter(Mandatory)][string]$KeyStore,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$KeyAlias = 'panda'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Sources\Panda.Mobile\Panda.Mobile.csproj'
$keyPath = (Resolve-Path $KeyStore).Path

if ($keyPath.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'La clé doit rester hors du dépôt.' }

$localProps = Join-Path $root 'Local.props'
if (-not (Test-Path $localProps) -or -not ([xml](Get-Content $localProps -Raw -Encoding UTF8)).SelectSingleNode('//PandaSyncServer').InnerText) { throw "L'adresse du serveur (PandaSyncServer) manque dans Local.props." }

$version = ([xml](Get-Content "$root\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
$code = dotnet msbuild $project -p:TargetFramework=net11.0-android -getProperty:ApplicationVersion
if ($LASTEXITCODE -ne 0 -or $code -notmatch '^[1-9]\d*$') { throw "Le numéro Android est illisible : $code" }
$output = (New-Item -ItemType Directory -Force $OutputDirectory).FullName
$target = Join-Path $output "Panda-$version-android-$code.aab"
if (Test-Path $target) { throw "Le fichier existe déjà : $target" }

if (-not $env:PANDA_KEY_PASSWORD) {
    $secret = Read-Host 'Mot de passe de la clé' -AsSecureString
    $env:PANDA_KEY_PASSWORD = (New-Object Net.NetworkCredential '', $secret).Password
    $clear = $true
}

$work = Join-Path $env:TEMP ('panda-aab-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
try {
    dotnet publish $project -f net11.0-android -c Release -p:AndroidPackageFormat=aab -p:AndroidKeyStore=true "-p:AndroidSigningKeyStore=$keyPath" "-p:AndroidSigningKeyAlias=$KeyAlias" -p:AndroidSigningStorePass=env:PANDA_KEY_PASSWORD -p:AndroidSigningKeyPass=env:PANDA_KEY_PASSWORD --artifacts-path $work -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'La fabrication a échoué.' }
    $bundle = Get-ChildItem (Join-Path $work 'publish') -Recurse -Filter '*-Signed.aab' | Select-Object -First 1
    if (-not $bundle) { throw 'Aucun fichier signé.' }
    Copy-Item $bundle.FullName $target
}
finally {
    if ($clear) { Remove-Item Env:PANDA_KEY_PASSWORD }
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

Get-Item $target | Select-Object Name, Length
