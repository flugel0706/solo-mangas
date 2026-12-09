#Requires -Version 5.1
<#
.SYNOPSIS
    Publica a pasta site\ no Cloudflare Pages (projeto solo-mangas).

.DESCRIPTION
    Upload direto: nao roda build, nao consome os 500 builds/mes do plano free
    e nao tem limite de deploys. O site fica em https://solo-mangas.pages.dev.

    Requisitos: Node.js instalado e login feito uma vez com `npx wrangler login`.
    O DNS/dominio proprio (opcional) e configurado no painel do Pages.

.EXAMPLE
    .\scripts\publish-cloudflare.ps1
#>
param(
    [string]$Project = "solo-mangas",
    [string]$Branch = "main"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$site = Join-Path $root "site"

if (-not (Test-Path -LiteralPath (Join-Path $site "index.html"))) {
    throw "Site nao encontrado em $site (index.html ausente)."
}

function Invoke-Native {
    param([Parameter(Mandatory = $true)][scriptblock]$Command)
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command } finally { $ErrorActionPreference = $previous }
}

Push-Location $root
try {
    Invoke-Native { npx --yes wrangler pages deploy $site --project-name $Project --branch $Branch --commit-dirty=true }
    if ($LASTEXITCODE -ne 0) { throw "Falha no deploy para o Cloudflare Pages (exit $LASTEXITCODE)." }
    Write-Host "==> Publicado: https://$Project.pages.dev" -ForegroundColor Green
}
finally {
    Pop-Location
}
