"""Diagnostic local JARVIS : configuration, Ollama et outils réellement chargés."""
from __future__ import annotations

import json
import urllib.request

from core import config, registre


def main() -> int:
    print("=== DIAGNOSTIC JARVIS STARK ===")
    mode = str(config.reglage("mode", "inconnu"))
    modele = str(config.reglage("ollama.modele", "non renseigne"))
    print(f"Mode configuré : {mode}")
    print(f"Modèle Ollama configuré : {modele}")

    try:
        with urllib.request.urlopen("http://127.0.0.1:11434/api/tags", timeout=2) as response:
            payload = json.loads(response.read().decode("utf-8"))
        installed = [item.get("name", "") for item in payload.get("models", [])]
        print("Ollama : accessible")
        print("Modèles présents : " + (", ".join(installed) if installed else "aucun"))
        if mode == "local" and modele not in installed and not any(
            name.split(":")[0] == modele.split(":")[0] for name in installed
        ):
            print("ATTENTION : le modèle configuré n'apparait pas dans Ollama.")
    except Exception as exc:
        print(f"Ollama : inaccessible ({exc})")

    print("\nChargement des outils...")
    registre.charger_outils()
    all_tools = registre.tous()
    local_names = {schema["name"] for schema in registre.schemas_api(local_seulement=True)}
    print(f"Outils chargés : {len(all_tools)}")
    print(f"Outils exposés au modèle local : {len(local_names)}")
    print("\n--- Outils utilisables en mode local ---")
    for item in sorted(all_tools, key=lambda tool: tool.nom):
        if item.nom in local_names:
            print(f"{registre.niveau(item.nom):2}  {item.nom} — {item.description[:110]}")
    print("\n--- Outils non exposés au modèle local ---")
    excluded = sorted(item.nom for item in all_tools if item.nom not in local_names)
    print(", ".join(excluded) if excluded else "aucun")
    print("\nN1 = action courante ; N2 = confirmation ou autorisation locale mémorisée ; N3 = confirmation à chaque fois.")
    print("Diagnostic terminé. Aucun outil n'a été exécuté.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
