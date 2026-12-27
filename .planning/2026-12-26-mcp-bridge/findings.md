# Constats et décisions

## Besoins
- Pont entre Claude Code sur `robbie` et les serveurs MCP stdio du PC du
  développeur, EA en premier, portage de `ea-mcp.ps1` en .NET dans MutagenMon.
- Plus tard : un serveur MCP de compilation Delphi, appelé en parallèle d'EA.

## Résultats de l'analyse

### Prototype
- Référence (artefact privé) : https://claude.ai/artifact/Mu3FmVWqGdYMsBJPXRUKgV
- Chaîne : Claude Code → `socat` → `~/.ea-mcp/ea.sock` → transfert distant SSH →
  `ea-mcp.ps1` sur `127.0.0.1:8765` → un `MCP3.exe` par connexion.
- Testé sous Linux avec un serveur MCP simulé seulement.

### Points d'intégration dans MutagenMon
- `App.OnStartup` construit un hôte générique ; `RebuildAfterReloadAsync`
  recrée les services à la main, donc un service hébergé n'est pas reconstruit
  par un reload.
- `ShutdownAsync` arrête l'hôte ; `SelfRestart` démarre le nouveau processus
  avant la fin de l'ancien.
- `MutagenMonitorConfigEditorView.ReadFromUi` reconstruit tout l'objet
  d'options et `ConfigLoader.Save` le sérialise : une clé absente du formulaire
  est perdue.
- `ScriptRunner` est le modèle pour le lancement de processus, la gestion des
  flux et l'arrêt forcé.
- `SshServers` liste déjà les hôtes connus.
- Un `BackgroundService` qui lève une exception arrête l'hôte par défaut.
- Le `SshPath` configuré est le `ssh` de Git, qui n'utilise pas le service
  `ssh-agent` de Windows.

## Décisions techniques
| Décision | Justification |
|----------|---------------|
| `ssh` du système, pas SSH.NET | À notre connaissance, SSH.NET ne sait pas transférer un socket Unix distant |
| Copies explicites lecture/écriture/flush | Une copie tamponnée vers l'entrée du processus peut bloquer le protocole |
| Job Object pour les seuls enfants | Le redémarrage automatique et le script de mise à jour doivent survivre |

## Problèmes rencontrés
| Problème | Résolution |
|----------|------------|
| `MutagenMon.App/MutagenMon.App_m03gurpg_wpftmp.csproj` (fichier temporaire WPF) est suivi par git | Signalé, hors périmètre |

## Ressources
- `requirements/14-mcp-bridge-requirements.md`
