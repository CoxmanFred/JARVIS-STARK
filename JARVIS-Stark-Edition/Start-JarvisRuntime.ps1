$ErrorActionPreference = "Stop"

$runtime = Join-Path $PSScriptRoot "assistant-runtime"
$entry = Join-Path $runtime "jarvis14.py"
$logDirectory = Join-Path $env:LOCALAPPDATA "JARVIS\logs"
$logFile = Join-Path $logDirectory "runtime-startup.log"

New-Item -ItemType Directory -Force $logDirectory | Out-Null
Start-Transcript -Path $logFile -Append | Out-Null

try {
    Write-Host "=== JARVIS STARK - moteur vocal complet ===" -ForegroundColor Cyan

    if (!(Test-Path $entry)) {
        throw "Le moteur vocal Jarvis est introuvable : $entry. Réinstalle JARVIS STARK avec le dernier installateur."
    }

    $uv = Get-Command uv -ErrorAction SilentlyContinue
    if (!$uv) {
        throw "uv n'est pas installé. Ouvre un terminal puis exécute : winget install --id astral-sh.uv -e ; ferme et rouvre ta session Windows, puis relance JARVIS."
    }

    # Première installation : créer une configuration locale sans écraser celle de l'utilisateur.
    $configFile = Join-Path $runtime "config.yaml"
    $exampleFile = Join-Path $runtime "config.example.yaml"
    if (!(Test-Path $configFile)) {
        if (!(Test-Path $exampleFile)) {
            throw "Le fichier config.example.yaml est absent du moteur embarqué."
        }

        $configText = Get-Content $exampleFile -Raw
        $configText = [regex]::Replace($configText, '(?m)^mode:\s*.*$', 'mode: local', 1)
        $configText = $configText.Replace('  modele: "qwen3.5:4b"', '  modele: "qwen3:8b"')
        [System.IO.File]::WriteAllText($configFile, $configText, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "Configuration locale créée : Ollama / qwen3:8b. Aucun secret cloud n'a été ajouté." -ForegroundColor Green
    }
    else {
        # Windows PowerShell 5 ajoute un BOM en UTF-8 avec Set-Content.
        # PyYAML peut refuser ce caractère lorsqu'il lit le texte en UTF-8.
        $existingConfig = [System.IO.File]::ReadAllText($configFile)
        if ($existingConfig.Length -gt 0 -and $existingConfig[0] -eq [char]0xFEFF) {
            $existingConfig = $existingConfig.Substring(1)
            [System.IO.File]::WriteAllText($configFile, $existingConfig, (New-Object System.Text.UTF8Encoding($false)))
            Write-Host "Configuration réparée : marqueur UTF-8 BOM supprimé." -ForegroundColor Green
        }
    }

    # Forcer uv à utiliser des dossiers locaux simples dans AppData et désactiver
    # la création des liens d'exécutables Python (erreur Windows os error 448).
    $uvRoot = Join-Path $env:LOCALAPPDATA "JARVIS\\uv"
    $uvCache = Join-Path $uvRoot "cache"
    $uvPython = Join-Path $uvRoot "python"
    $uvPythonBin = Join-Path $uvRoot "python-bin"
    New-Item -ItemType Directory -Force $uvCache, $uvPython, $uvPythonBin | Out-Null
    $env:UV_CACHE_DIR = $uvCache
    $env:UV_PYTHON_CACHE_DIR = (Join-Path $uvRoot "python-cache")
    $env:UV_PYTHON_INSTALL_DIR = $uvPython
    $env:UV_PYTHON_BIN_DIR = $uvPythonBin
    $env:UV_PYTHON_INSTALL_BIN = "0"
    $env:UV_LINK_MODE = "copy"

    Push-Location $runtime
    try {
        Write-Host "Synchronisation des dépendances Python dans les dossiers locaux JARVIS..." -ForegroundColor Yellow
        & $uv.Source sync --locked --link-mode copy
        if ($LASTEXITCODE -ne 0) {
            throw "uv sync a échoué (code $LASTEXITCODE). Consulte le journal : $logFile"
        }

        Write-Host "Vérification de l'installation..." -ForegroundColor Yellow
        & $uv.Source run python scripts/doctor.py
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Le diagnostic a signalé un problème. Le démarrage va tout de même être tenté."
        }

        Write-Host "Démarrage de Jarvis. Le HUD doit s'ouvrir sur http://127.0.0.1:8770/" -ForegroundColor Green
        & $uv.Source run python jarvis14.py
        if ($LASTEXITCODE -ne 0) {
            throw "Le moteur vocal s'est arrêté avec le code $LASTEXITCODE. Consulte le journal : $logFile"
        }
    }
    finally {
        Pop-Location
    }
}
catch {
    Write-Host ""
    Write-Host "ERREUR AU DEMARRAGE : $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Journal complet : $logFile" -ForegroundColor Yellow
    Write-Host ""
    Read-Host "Appuie sur Entrée pour fermer cette fenêtre"
}
finally {
    try { Stop-Transcript | Out-Null } catch {}
}