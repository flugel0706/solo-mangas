#Requires -Version 5.1
<#
.SYNOPSIS
    Publica a pasta site\ no branch gh-pages (GitHub Pages).

.DESCRIPTION
    O GitHub Pages so aceita / ou /docs como pasta de origem, e o site do
    Solo Mangas vive em site\. Este script monta um branch gh-pages com o
    conteudo de site\ na raiz e o envia, que e o layout que o Pages espera.

    O branch e gerado: nao guarda historico util, entao cada publicacao o
    substitui por inteiro (force push). A fonte da verdade continua sendo
    site\ no branch main.

.EXAMPLE
    .\scripts\publish-site.ps1
#>
param(
    [string]$Remote = "origin",
    [string]$Branch = "gh-pages",
    [switch]$NoPush
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$site = Join-Path $root "site"

if (-not (Test-Path -LiteralPath $site)) { throw "Pasta site\ nao encontrada em $site." }

function Invoke-Native {
    param([Parameter(Mandatory = $true)][scriptblock]$Command)
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command } finally { $ErrorActionPreference = $previous }
}

# O site vai para o branch a partir do indice do git, sem copiar a pasta:
# assim nao entra lixo de trabalho nem arquivo ignorado.
$tempIndex = Join-Path ([IO.Path]::GetTempPath()) ("solo-site-" + [Guid]::NewGuid().ToString("N") + ".index")
$env:GIT_INDEX_FILE = $tempIndex
try {
    Push-Location $root
    try {
        Invoke-Native { git read-tree --empty }
        if ($LASTEXITCODE -ne 0) { throw 'git read-tree falhou.' }

        # --work-tree aponta para site\ e o prefixo vazio poe os arquivos na raiz do branch.
        $env:GIT_WORK_TREE = $site
        Invoke-Native { git add -A -- . }
        if ($LASTEXITCODE -ne 0) { throw 'git add do site falhou.' }
        $env:GIT_WORK_TREE = $null

        $tree = (git write-tree).Trim()
        if ($LASTEXITCODE -ne 0 -or -not $tree) { throw 'git write-tree falhou.' }

        $message = "site: publica " + (Get-Date -Format "yyyy-MM-dd HH:mm")
        $commit = (git commit-tree $tree -m $message).Trim()
        if ($LASTEXITCODE -ne 0 -or -not $commit) { throw 'git commit-tree falhou.' }

        if ($NoPush) {
            Write-Host "==> Commit $commit pronto (sem push)" -ForegroundColor Yellow
            return
        }

        Invoke-Native { git push --force $Remote "${commit}:refs/heads/$Branch" }
        if ($LASTEXITCODE -ne 0) { throw "Falha ao enviar o branch $Branch." }
        Write-Host "==> $Branch atualizado: $commit" -ForegroundColor Green
    }
    finally {
        Pop-Location
    }
}
finally {
    $env:GIT_INDEX_FILE = $null
    $env:GIT_WORK_TREE = $null
    if (Test-Path -LiteralPath $tempIndex) { Remove-Item -LiteralPath $tempIndex -Force -ErrorAction SilentlyContinue }
}
