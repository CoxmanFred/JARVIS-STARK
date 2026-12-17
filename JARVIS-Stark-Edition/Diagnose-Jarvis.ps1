$ErrorActionPreference = "Stop"
$runtime = Join-Path $env:LOCALAPPDATA "Programs\JARVIS Stark Edition\assistant-runtime"
$python = Join-Path $runtime ".venv\Scripts\python.exe"
$diagnostic = Join-Path $runtime "diagnostic_jarvis.py"

if (!(Test-Path $python)) {
    throw "Environnement Python JARVIS introuvable. Lance d'abord le moteur vocal complet."
}
if (!(Test-Path $diagnostic)) {
    throw "Diagnostic absent de cette installation. Il sera inclus dans le prochain installateur."
}

Push-Location $runtime
try {
    & $python $diagnostic
    if ($LASTEXITCODE -ne 0) { throw "Le diagnostic JARVIS a échoué (code $LASTEXITCODE)." }
}
finally {
    Pop-Location
}
