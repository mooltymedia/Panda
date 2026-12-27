param(
    [Parameter(Mandatory)][string]$SourceDirectory,
    [string]$OutputDirectory,
    [string]$Edge = (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

if (-not $OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'Images' }

$source = (Resolve-Path $SourceDirectory).Path
$icon = Join-Path (Split-Path $PSScriptRoot) 'Sources\Panda.Mobile\Resources\AppIcon'
$work = Join-Path ([IO.Path]::GetTempPath()) ('panda-images-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work, $OutputDirectory | Out-Null

$titles = [ordered]@{
    home      = @{ fr = 'Le ménage à deux,|en points'; en = 'Chores for two,|with points' }
    chores    = @{ fr = "Un appui,|c'est coché"; en = "One tap,|it's done" }
    bravo     = @{ fr = 'Chaque semaine|a son gagnant'; en = 'Every week|has its winner' }
    ranking   = @{ fr = 'Vos semaines|en un coup d''œil'; en = 'Your weeks|at a glance' }
    household = @{ fr = 'Chacun son appareil,|un seul foyer'; en = 'Two devices,|one household' }
}
$phones = [ordered]@{ iphone = @(1206, 2622); android = @(1080, 1920) }
$windowsScenes = 'home', 'ranking', 'household'
$base = "*{margin:0;box-sizing:border-box}html,body{overflow:hidden}body{font-family:'Segoe UI';font-weight:700;color:#1e2430;position:relative;background:linear-gradient(160deg,#dff5e6 0%,#a9e6bf 100%);text-align:center}b{color:#1f8257;font-weight:900}"

function Get-FileUrl([string]$path) { ([Uri]$path).AbsoluteUri }

function New-StoreImage([string]$name, [int]$width, [int]$height, [string]$style, [string]$body, [switch]$Alpha) {
    $page = Join-Path $work "$name.html"
    $raw = Join-Path $work "$name.png"
    $html = "<!DOCTYPE html><html><head><meta charset='utf-8'><style>${base}html,body{width:${width}px;height:${height}px}$style</style></head><body>$body</body></html>"
    [IO.File]::WriteAllText($page, $html, (New-Object Text.UTF8Encoding $false))
    $arguments = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', '--allow-file-access-from-files', "--user-data-dir=`"$work\edge`"", "--window-size=$width,$($height + 200)", '--virtual-time-budget=3000', "--screenshot=`"$raw`"", (Get-FileUrl $page))
    Start-Process $Edge -ArgumentList $arguments -Wait -WindowStyle Hidden
    if (-not (Test-Path $raw)) { throw "Image non créée : $name" }
    $format = if ($Alpha) { [Drawing.Imaging.PixelFormat]::Format32bppArgb } else { [Drawing.Imaging.PixelFormat]::Format24bppRgb }
    $image = [Drawing.Image]::FromFile($raw)
    $bitmap = New-Object Drawing.Bitmap $width, $height, $format
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.DrawImage($image, (New-Object Drawing.Rectangle 0, 0, $width, $height), 0, 0, $width, $height, [Drawing.GraphicsUnit]::Pixel)
    $graphics.Dispose(); $image.Dispose()
    $bitmap.Save((Join-Path $OutputDirectory "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    "$name ${width}x$height"
}

try {
    $position = 0
    foreach ($scene in $titles.Keys) {
        $position++
        foreach ($language in 'fr', 'en') {
            $lines = $titles[$scene][$language].Split('|')
            foreach ($phone in $phones.Keys) {
                $capture = Join-Path $source "$phone-$language-$scene.png"
                if (-not (Test-Path $capture)) { Write-Warning "Capture absente : $phone-$language-$scene"; continue }
                $width, $height = $phones[$phone]
                $style = "h1{font-size:$([int]($width * 0.082))px;line-height:1.16;padding-top:$([int]($height * 0.045))px}img{width:$([int]($width * 0.78))px;margin-top:$([int]($height * 0.035))px;border-radius:$([int]($width * 0.075))px;border:$([int]($width * 0.012))px solid #1e2430;box-shadow:0 30px 90px rgba(20,64,43,.35)}"
                New-StoreImage "$phone-$language-$position-$scene" $width $height $style "<h1>$($lines[0])<br><b>$($lines[1])</b></h1><img src='$(Get-FileUrl $capture)'>"
            }

            $capture = Join-Path $source "windows-$language-$scene.png"
            if ($windowsScenes -notcontains $scene) { continue }
            if (-not (Test-Path $capture)) { Write-Warning "Capture absente : windows-$language-$scene"; continue }
            $style = 'h1{font-size:64px;line-height:1.1;padding-top:44px}img{height:850px;margin-top:36px;border-radius:18px;box-shadow:0 24px 80px rgba(20,64,43,.35)}'
            New-StoreImage "windows-$language-$position-$scene" 1920 1080 $style "<h1>$($lines[0]) <b>$($lines[1])</b></h1><img src='$(Get-FileUrl $capture)'>"
        }
    }

    $layers = "<img src='$(Get-FileUrl (Join-Path $icon 'appicon.svg'))'><img src='$(Get-FileUrl (Join-Path $icon 'Full\appiconfg.svg'))'>"
    foreach ($logo in @{ Name = 'google-icon'; Size = 512 }, @{ Name = 'windows-icon'; Size = 300 }) {
        New-StoreImage $logo.Name $logo.Size $logo.Size "body{background:#63CE8B}img{position:absolute;left:0;top:0;width:$($logo.Size)px;height:$($logo.Size)px}" $layers -Alpha
    }

    $taglines = @{ fr = 'Le ménage à deux, en points<br>et dans la bonne humeur'; en = 'Chores for two, with points<br>and a smile' }
    foreach ($language in 'fr', 'en') {
        $style = 'body{text-align:left}img{position:absolute;left:70px;top:70px;width:360px;height:360px;border-radius:84px}h1{position:absolute;left:490px;top:120px;font-size:120px;line-height:1;font-weight:900}p{position:absolute;left:496px;top:264px;font-size:34px;line-height:1.35}'
        New-StoreImage "google-banner-$language" 1024 500 $style "<img src='$(Get-FileUrl (Join-Path $icon 'appicon.svg'))'><img src='$(Get-FileUrl (Join-Path $icon 'Full\appiconfg.svg'))'><h1>Panda</h1><p>$($taglines[$language])</p>"
    }
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
