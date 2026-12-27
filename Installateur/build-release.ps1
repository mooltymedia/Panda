param(
    [Parameter(Mandatory)] [string]$OutputDirectory,
    [Parameter(Mandatory)] [string]$InnoSetupCompiler
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path $PSScriptRoot -Parent
$version = ([xml](Get-Content "$repository\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
$work = Join-Path ([IO.Path]::GetTempPath()) "panda-release-$([guid]::NewGuid().ToString('N'))"
$setup = Join-Path $OutputDirectory "Panda-$version-setup.exe"
$complete = Join-Path $OutputDirectory "Panda-$version-portable.zip"
$light = Join-Path $OutputDirectory "Panda-$version-portable-no-dotnet.zip"

foreach ($file in $setup, $complete, $light) {
    if (Test-Path $file) { throw "Le fichier existe déjà : $file" }
}

$localProps = "$repository\Local.props"
if (-not (Test-Path $localProps) -or -not ([xml](Get-Content $localProps -Raw -Encoding UTF8)).SelectSingleNode('//PandaSyncServer').InnerText) { throw "L'adresse du serveur (PandaSyncServer) manque dans Local.props." }

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program a échoué (code $LASTEXITCODE)." }
}

New-Item -ItemType Directory -Force $OutputDirectory, "$work\light", "$work\complete" | Out-Null

try {
    Invoke-Checked 'dotnet' @('publish', "$repository\Sources\Panda", '-p:PublishProfile=Portable', "-p:PandaPublishDir=$work/light/", '--artifacts-path', "$work\artifacts-light", '-nologo', '-v', 'q')
    Invoke-Checked 'dotnet' @('publish', "$repository\Sources\Panda", '-p:PublishProfile=Complete', "-p:PandaCompletePublishDir=$work/complete/", '--artifacts-path', "$work\artifacts-complete", '-nologo', '-v', 'q')

    foreach ($directory in "$work\light", "$work\complete") {
        if (Get-ChildItem $directory | Where-Object { $_.PSIsContainer -or $_.Name -eq 'config.json' -or $_.Name -like 'panda.db*' -or $_.Name -eq 'Panda.dll' }) { throw "Fichier inattendu dans $directory" }
    }

    Compress-Archive -Path "$work\light\*" -DestinationPath $light
    Compress-Archive -Path "$work\complete\*" -DestinationPath $complete
    Invoke-Checked $InnoSetupCompiler @('/Qp', "/DAppVersion=$version", "/DSourceDir=$work\complete", "/O$OutputDirectory", "$PSScriptRoot\Panda.iss")
}
finally {
    Remove-Item $work -Recurse -Force
}

Get-Item $setup, $complete, $light | ForEach-Object {
    [pscustomobject]@{ Name = $_.Name; Megabytes = [math]::Round($_.Length / 1MB, 1); Sha256 = (Get-FileHash $_.FullName).Hash.ToLowerInvariant() }
} | Format-Table -AutoSize -Wrap
