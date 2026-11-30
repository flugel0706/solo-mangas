#Requires -Version 5.1
<#
.SYNOPSIS
    Gera o par de chaves RSA usado para assinar o manifesto de atualizacao.

.DESCRIPTION
    A chave privada fica FORA do repositorio, em
    %APPDATA%\SoloMangas\update-signing-key.dpapi, protegida por DPAPI
    (escopo do usuario). A chave publica deve ser colada em
    src/SoloMangas/UpdateService.cs (constante UpdatePublicKeyXml).

.EXAMPLE
    .\scripts\new-update-key.ps1
#>
param(
    [string]$KeyFile = (Join-Path $env:APPDATA "SoloMangas\update-signing-key.dpapi")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Security

$rsa = [System.Security.Cryptography.RSA]::Create()
try {
    $rsa.KeySize = 2048
    $privateXml = $rsa.ToXmlString($true)
    $publicXml = $rsa.ToXmlString($false)
} finally {
    $rsa.Dispose()
}

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $KeyFile) | Out-Null
$bytes = [System.Text.Encoding]::UTF8.GetBytes($privateXml)
$protected = [System.Security.Cryptography.ProtectedData]::Protect(
    $bytes,
    $null,
    [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
[System.IO.File]::WriteAllBytes($KeyFile, $protected)

Write-Output "Chave privada (DPAPI): $KeyFile"
Write-Output "Chave publica para colar em UpdateService.cs:"
Write-Output $publicXml
