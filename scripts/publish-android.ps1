#Requires -Version 5.1
<#
.SYNOPSIS
    Publica uma versao Android do Solo Mangas no GitHub e no site.

.DESCRIPTION
    O APK e construido fora deste script (gradle assembleRelease, no projeto
    android). Este script:
      1. valida o APK e o nome da versao;
      2. copia para dist\android-<versao> com o nome do asset;
      3. calcula SHA-256 e tamanho;
      4. escreve o site\update-android.json usado pelo atualizador do app;
      5. cria a tag android-<versao> no HEAD e envia;
      6. cria a release com o APK e o SHA256SUMS;
      7. commita o manifesto e publica o site no gh-pages.

    A release Android NAO e marcada como latest: o "latest" do repositorio e a
    versao Windows, usada pelo update.json do desktop.

.PARAMETER Version
    Versao do app, sem "v". Padrao: 1.2.0.

.PARAMETER VersionCode
    versionCode do AndroidManifest (BuildConfig). Padrao: 7.

.PARAMETER ApkPath
    Caminho do APK release assinado.

.PARAMETER NotesFile
    Arquivo markdown com as notas da release. O primeiro paragrafo tambem vira
    o campo "notes" do update-android.json.

.EXAMPLE
    .\scripts\publish-android.ps1 -Version 1.2.0 -VersionCode 7 `
        -ApkPath "..\apps\mangeek-pc\android\app\build\outputs\apk\release\app-release.apk" `
        -NotesFile "docs\releases\android-1.2.0.md"
#>
param(
    [string]$Version = '1.2.0',
    [int]$VersionCode = 7,
    [string]$ApkPath = '',
    [string]$NotesFile = '',
    [string]$Repo = 'flugel0706/solo-mangas'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Invoke-Native([scriptblock]$Block) {
    # O git escreve avisos no stderr (CRLF, detach de HEAD). Com
    # ErrorActionPreference=Stop isso viraria excecao sem ser erro de verdade.
    $anterior = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & $Block 2>&1 | ForEach-Object { Write-Host $_ }
    $ErrorActionPreference = $anterior
}

# ---------------------------------------------------------------- validacao
if (-not $ApkPath) {
    # O projeto Android fica fora do repo do site: web\solo-mangas -> apps\mangeek-pc
    $raizProjetos = Split-Path -Parent (Split-Path -Parent $root)
    $ApkPath = Join-Path $raizProjetos 'apps\mangeek-pc\android\app\build\outputs\apk\release\app-release.apk'
}
if (-not (Test-Path -LiteralPath $ApkPath)) {
    throw "APK nao encontrado: $ApkPath"
}
$apk = (Resolve-Path -LiteralPath $ApkPath).Path
Write-Host "==> APK: $apk ($((Get-Item $apk).Length) bytes)" -ForegroundColor Cyan

$notes = ''
if ($NotesFile -and (Test-Path -LiteralPath $NotesFile)) {
    $notes = (Get-Content -LiteralPath $NotesFile -Raw -Encoding UTF8).Trim()
}
if (-not $notes) { $notes = "Versao $Version" }

# O campo notes do manifesto e curto: usa o primeiro paragrafo de texto.
$summary = ($notes -split "(\r?\n){2,}")[0]
if ($summary.StartsWith('#')) {
    $linhas = @($notes -split "`r?`n" | Where-Object { $_.Trim() -ne '' -and -not $_.StartsWith('#') })
    $summary = if ($linhas.Count -gt 0) { $linhas[0].Trim() } else { "Versao $Version" }
}
$summary = ($summary -replace '\s+', ' ').Trim()

# ---------------------------------------------------------------- artefatos
$tag = "android-$Version"
$assetName = "Solo-Mangas-$Version-android.apk"
$dist = Join-Path $root "dist\android-$Version"
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$releaseApk = Join-Path $dist $assetName
Copy-Item -LiteralPath $apk -Destination $releaseApk -Force

$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $releaseApk).Hash
$size = (Get-Item $releaseApk).Length
Write-Host "==> sha256 $hash" -ForegroundColor Cyan

$sums = Join-Path $dist "SHA256SUMS-android-$Version.txt"
"$($hash.ToLowerInvariant())  $assetName" | Set-Content -LiteralPath $sums -Encoding ASCII

$manifestPath = Join-Path $root 'site\update-android.json'
$manifest = [ordered]@{
    versionCode = $VersionCode
    versionName = $Version
    apkUrl      = "https://github.com/$Repo/releases/download/$tag/$assetName"
    sha256      = $hash
    size        = $size
    notes       = $summary
}
[IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding($false)))
Write-Host "==> site\update-android.json escrito (versionCode $VersionCode)" -ForegroundColor Cyan

# ---------------------------------------------------------------- git
Invoke-Native { git add -A }
git diff --cached --quiet
if ($LASTEXITCODE -ne 0) {
    Invoke-Native { git -c user.name="flugel0706" -c user.email="flugel0706@users.noreply.github.com" commit -m "release: Android $Version" }
    Invoke-Native { git push origin main }
    if ($LASTEXITCODE -ne 0) { throw 'Falha no git push.' }
}

$tagExists = (git tag --list $tag) -contains $tag
if (-not $tagExists) {
    Invoke-Native { git tag -a $tag -m "Solo Mangas Android $Version" }
    Invoke-Native { git push origin $tag }
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao enviar a tag.' }
    Write-Host "==> Tag $tag criada" -ForegroundColor Cyan
}

# ---------------------------------------------------------------- release
$eapAnterior = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$null = gh release view $tag --repo $Repo 2>$null
$releaseExiste = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = $eapAnterior
if ($releaseExiste) {
    Write-Host "==> Release $tag ja existe; assets preservados" -ForegroundColor Yellow
} else {
    $title = "Solo Mang" + [char]0x00E1 + "s Android $Version"
    $ghArgs = @('release', 'create', $tag, '--repo', $Repo, '--title', $title)
    if ($NotesFile -and (Test-Path -LiteralPath $NotesFile)) { $ghArgs += @('--notes-file', (Resolve-Path -LiteralPath $NotesFile).Path) }
    else { $ghArgs += @('--generate-notes') }
    $ghArgs += @($releaseApk, $sums)
    $result = gh @ghArgs 2>&1
    $result | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar a release.' }
}

# ---------------------------------------------------------------- site
$siteScript = Join-Path $root 'scripts\publish-site.ps1'
if (Test-Path -LiteralPath $siteScript) {
    & $siteScript
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o site (gh-pages).' }
}

# O endereco divulgado agora e o Cloudflare Pages: publica o mesmo site\
# la tambem, para o dominio ao vivo nao ficar para tras.
$cloudflareScript = Join-Path $root 'scripts\publish-cloudflare.ps1'
if (Test-Path -LiteralPath $cloudflareScript) {
    & $cloudflareScript
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o site (Cloudflare Pages).' }
}

Write-Host ""
Write-Host "Release: https://github.com/$Repo/releases/tag/$tag" -ForegroundColor Green
Write-Host "Site:    https://solo-mangas.pages.dev" -ForegroundColor Green
Write-Host "Espelho: https://flugel0706.github.io/solo-mangas/" -ForegroundColor Green
