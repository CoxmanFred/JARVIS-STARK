$ErrorActionPreference = "Stop"
$runtime = Join-Path $PSScriptRoot "assistant-runtime"
$entry = Join-Path $runtime "jarvis14.py"

if (!(Test-Path $entry)) {
    throw "Le moteur vocal Jarvis source est introuvable : $entry"
}

$uv = Get-Command uv -ErrorAction SilentlyContinue
if (!$uv) {
    throw "uv n'est pas installé. Installe-le avec : winget install --id astral-sh.uv -e"
}

Push-Location $runtime
try {
    if (!(Test-Path ".venv")) {
        Write-Host "Préparation du moteur Jarvis et de ses dépendances Python 3.13..."
        & $uv.Source sync
        if ($LASTEXITCODE -ne 0) { throw "Échec de l'installation des dépendances Python." }
    }

    Write-Host "Démarrage du moteur vocal Jarvis..."
    & $uv.Source run python jarvis14.py
    if ($LASTEXITCODE -ne 0) { throw "Le moteur vocal s'est arrêté avec le code $LASTEXITCODE." }
}
finally {
    Pop-Location
}
