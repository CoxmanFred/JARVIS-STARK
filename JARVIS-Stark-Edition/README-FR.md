# JARVIS – Stark Edition (prototype Windows)

Prototype d'application Windows 11 en C# / WPF. L'application fournit une interface sombre bleu-cyan et un client de conversation pour Ollama en local.

## État réel de cette version 0.1.0

Inclus :
- application WPF Windows x64 ;
- interface Stark bleue ;
- conversation texte avec l'API locale Ollama (`http://127.0.0.1:11434/api/chat`) ;
- historique de conversation en mémoire pendant la session ;
- test de connexion Ollama ;
- raccourci vers le navigateur.

Pas encore inclus :
- microphone / reconnaissance vocale ;
- mot d'activation « JARVIS » ;
- synthèse vocale Piper ;
- contrôle général de Windows ;
- surveillance réelle des températures et de la RTX ;
- connexion à un fournisseur IA en ligne.

Ces fonctions sont des étapes suivantes, elles ne sont pas simulées dans cette version.

## Prérequis d'exécution

- Windows 11 x64 ;
- Ollama installé et lancé : https://ollama.com/download/windows ;
- modèle téléchargé : `ollama pull qwen3:8b`.

La compilation de l'application est autonome : l'utilisateur final n'a pas besoin d'installer Python, Git ou le runtime .NET. Le SDK .NET 8 et Inno Setup ne sont requis que pour fabriquer le paquet d'installation.

## Fabriquer l'installateur sur Windows

1. Installer le SDK .NET 8 : https://dotnet.microsoft.com/download/dotnet/8.0
2. Installer Inno Setup 6 : https://jrsoftware.org/isinfo.php
3. Ouvrir PowerShell dans le dossier du projet.
4. Exécuter `Set-ExecutionPolicy -Scope Process Bypass` puis `./build-windows.ps1`.
5. Le fichier `dist/JARVIS-Stark-Setup-x64.exe` sera créé.

## Fabriquer l'installateur sans installer Git

Le dossier contient un workflow GitHub Actions. Depuis un navigateur :
1. Créer un dépôt GitHub vide.
2. Importer les fichiers de cette archive via l'interface web « Add file / Upload files ».
3. Dans l'onglet Actions, autoriser les workflows si GitHub le demande.
4. Lancer « Build JARVIS Windows installer » avec « Run workflow ».
5. Télécharger l'artefact `JARVIS-Stark-Setup-x64` du workflow terminé.

Aucun Git local n'est nécessaire. GitHub compile le projet sur un runner Windows.

## Sécurité

L'application ne lance pas de commandes shell arbitraires. Les boutons actuels n'exécutent que des actions fixes. Ne pas ajouter d'exécution de commandes IA sans liste d'autorisation, validation des paramètres et confirmation utilisateur.

## Architecture

- `JARVIS.App/` : application WPF ;
- `installer/JARVIS.iss` : recette Inno Setup ;
- `build-windows.ps1` : compilation locale Windows ;
- `.github/workflows/build-windows.yml` : compilation distante via GitHub Actions.
