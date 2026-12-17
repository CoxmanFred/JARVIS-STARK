$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$app = Join-Path $root 'JARVIS.App\JARVIS.App.csproj'
$out = Join-Path $root 'publish'

Write-Host '=== JARVIS STARK EDITION - BUILD WINDOWS ===' -ForegroundColor Cyan
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Le SDK .NET 8 est requis uniquement pour compiler le projet. Installez-le depuis https://dotnet.microsoft.com/download/dotnet/8.0 puis relancez ce script.'
}

dotnet publish $app -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $out
if ($LASTEXITCODE -ne 0) { throw 'Échec de dotnet publish.' }

$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    Write-Warning 'Inno Setup non trouvé : application autonome publiée dans le dossier publish, mais le Setup.exe ne sera pas créé.'
    Write-Host "Application : $out\JARVIS.exe"
    exit 0
}
& $iscc.Source (Join-Path $root 'installer\JARVIS.iss')
if ($LASTEXITCODE -ne 0) { throw 'Échec de création de l’installateur Inno Setup.' }
Write-Host 'Build terminé. Consultez le dossier dist.' -ForegroundColor Green
