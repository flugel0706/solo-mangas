#Requires -Version 5.1
<#
.SYNOPSIS
    Assina o update.json do Solo Mangas.

.DESCRIPTION
    Le o manifesto como texto UTF-8 (sem BOM), assina os bytes com
    RSA-2048/SHA-256/PKCS#1 e grava update.json.sig em base64.
    A chave privada fica fora do repositorio, em
    %APPDATA%\SoloMangas\update-signing-key.dpapi (DPAPI, escopo do usuario).

.EXAMPLE
    .\scripts\sign-update.ps1 -Manifest .\site\update.json
#>
param(
    [Parameter(Mandatory = $true)][string]$Manifest,
    [string]$KeyFile = (Join-Path $env:APPDATA "SoloMangas\update-signing-key.dpapi"),
    [string]$Out
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Security

$manifestPath = (Resolve-Path -LiteralPath $Manifest).Path
if (-not (Test-Path -LiteralPath $KeyFile)) {
    throw "Chave privada nao encontrada em $KeyFile. Rode scripts\new-update-key.ps1 uma vez."
}

$text = [System.IO.File]::ReadAllText($manifestPath, [System.Text.Encoding]::UTF8)
$protected = [System.IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $KeyFile).Path)
$plain = [System.Security.Cryptography.ProtectedData]::Unprotect(
    $protected,
    $null,
    [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
$privateXml = [System.Text.Encoding]::UTF8.GetString($plain)

$rsa = [System.Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString($privateXml)
    $bytes = (New-Object System.Text.UTF8Encoding($false)).GetBytes($text)
    $signature = $rsa.SignData(
        $bytes,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256,
        [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
} finally {
    $rsa.Dispose()
}

if (-not $Out) { $Out = "$manifestPath.sig" }
$base64 = [Convert]::ToBase64String($signature)
[System.IO.File]::WriteAllText($Out, $base64, (New-Object System.Text.UTF8Encoding($false)))

Write-Output "Assinado: $Out"
Write-Output "SHA-256 do manifesto: $((Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash)"
