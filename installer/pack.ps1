<#
.SYNOPSIS
    Publica DynamiCloud autocontenido (win-x64) y genera el instalador y los paquetes de actualización con Velopack.

.EXAMPLE
    ./installer/pack.ps1 -Version 0.0.2
    ./installer/pack.ps1 -Version 0.0.3 -OutputDir artifacts/releases

.NOTES
    Salida: <OutputDir>/DynamiCloud-win-Setup.exe, paquetes .nupkg y releases.win.json.
    La carpeta artifacts/ está excluida de git.
    Firma: sin certificado todavía (ver docs/INSTALLER.md). No pedir nunca desactivar SmartScreen.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string] $Version,

    [string] $OutputDir = "artifacts/releases",

    [string] $Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    if (-not $dotnet) { $dotnet = "C:\Program Files\dotnet\dotnet.exe" }

    $publishDir = Join-Path "artifacts/publish" $Runtime

    Write-Host "==> Restaurando herramientas (vpk)"
    & $dotnet tool restore
    if ($LASTEXITCODE) { throw "dotnet tool restore falló" }

    Write-Host "==> Publicando $Version ($Runtime, autocontenido)"
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    & $dotnet publish src/DynamiCloud.App/DynamiCloud.App.csproj `
        -c Release -r $Runtime --self-contained true `
        -p:Version=$Version -p:PublishSingleFile=false `
        -o $publishDir
    if ($LASTEXITCODE) { throw "dotnet publish falló" }

    # Notas de la versión (docs/releases/<versión>.md), si existen.
    $notesFile = Join-Path $root "docs/releases/$Version.md"
    $releaseNotes = if (Test-Path $notesFile) { @('--releaseNotes', $notesFile) } else { @() }

    Write-Host "==> Empaquetando con Velopack"
    & $dotnet vpk pack `
        --packId DynamiCloud `
        --packVersion $Version `
        --packDir $publishDir `
        --mainExe DynamiCloud.exe `
        --packTitle DynamiCloud `
        --packAuthors AlejandroBast `
        --icon (Join-Path $root "assets\branding\dynamicloud.ico") `
        --shortcuts StartMenuRoot `
        @releaseNotes `
        --runtime $Runtime `
        --outputDir $OutputDir
    if ($LASTEXITCODE) { throw "vpk pack falló" }

    Write-Host "==> Listo: $OutputDir"
    Get-ChildItem $OutputDir | Format-Table Name, Length
}
finally {
    Pop-Location
}
