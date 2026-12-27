# Pont MCP — Exigences et conception

> Traduction française de
> [14-mcp-bridge-requirements.md](14-mcp-bridge-requirements.md). Les deux
> fichiers sont maintenus ensemble : toute modification de l'un est reportée
> dans l'autre.

Ce document spécifie le module de MutagenMon qui permet à Claude Code, exécuté
sur un serveur Linux distant, d'appeler des serveurs MCP stdio exécutés sur le
PC Windows du développeur (Enterprise Architect en premier), au travers d'un
tunnel SSH ouvert par le PC.

**Statut : non implémenté.** Poursuit la numérotation des FR à partir de la
FR-68 de
[07-session-management-requirements.md](07-session-management-requirements.md),
à partir de FR-69.

## Contexte

Un prototype PowerShell (`ea-mcp.ps1`) relaie un socket Unix distant vers le
serveur MCP EA de Sparx Systems Japan (`MCP3.exe`), avec un processus par
connexion. Il a été testé sous Linux avec un serveur MCP simulé seulement, pas
sous Windows avec EA. MutagenMon s'exécute déjà dans la session interactive du
développeur dès l'ouverture de session, ce qu'exige l'accès à l'instance EA
ouverte ; il peut donc héberger ce relais et l'étendre à plusieurs serveurs MCP.

## Architecture

```
Serveur Linux                                  PC du développeur
Claude Code ── "ea"     ─┐                   ┌─ relais ── MCP3.exe
                         ├─ bridge.sock ═SSH═┤  (MutagenMon)
Claude Code ── "delphi" ─┘                   └─ relais ── autre serveur MCP stdio
```

- Un seul processus `ssh` porte un seul transfert distant : un socket Unix sur
  le serveur Linux vers un port TCP de bouclage sur le PC.
- Chaque connexion sur le socket est indépendante. Sa première ligne nomme le
  serveur MCP voulu ; tous les octets suivants sont relayés sans changement.
- Chaque connexion a son propre processus de serveur MCP.

## Exigences

### Configuration

- FR-69.1 : `config_mutagenmon.json` comporte une clé de type objet,
  `McpBridge` :

  | Membre | Type | Défaut | Signification |
  |---|---|---|---|
  | `Enabled` | booléen | `false` | Active le module |
  | `SshPath` | chaîne | `C:\Windows\System32\OpenSSH\ssh.exe` | Binaire `ssh` du tunnel, distinct du `SshPath` de premier niveau |
  | `Host` | chaîne | `""` | Hôte ou alias SSH du serveur distant |
  | `RemoteSocket` | chaîne | `""` | Chemin absolu du socket Unix sur le serveur distant |
  | `Port` | entier | `0` | Port de bouclage sur le PC ; `0` laisse le système en choisir un libre |
  | `RetrySeconds` | entier | `10` | Délai avant la relance du tunnel |
  | `NotifyTunnelFailure` | booléen | `true` | Notification quand le tunnel échoue |
  | `McpServers` | tableau | `[]` | Serveurs MCP : `Name`, `Exe`, `Arguments`, `Enabled` (défaut `true`) |

- FR-69.2 : Une clé `McpBridge` absente, ou `Enabled` = `false`, signifie
  qu'aucun port n'est ouvert et qu'aucun processus n'est démarré.
- FR-69.3 : La configuration est invalide quand `Host` est vide,
  `RemoteSocket` ne commence pas par `/`, `Port` est hors de 0–65535, un
  serveur MCP a un `Exe` vide, ou un nom de serveur MCP ne respecte pas
  `^[A-Za-z0-9_-]{1,64}$` ou est utilisé deux fois (sans tenir compte de la
  casse). Une configuration invalide laisse le module arrêté, journalise la
  raison et l'affiche dans la vue d'état. Elle n'empêche jamais MutagenMon de
  démarrer.

### Tunnel

- FR-70.1 : Le tunnel est un processus `ssh` démarré sans shell ni fenêtre,
  avec `-N -o BatchMode=yes -o ExitOnForwardFailure=yes
  -o ServerAliveInterval=30 -o ServerAliveCountMax=3 -o ConnectTimeout=15
  -R <RemoteSocket>:127.0.0.1:<port> -- <Host>`. Aucune entrée dédiée dans
  `~/.ssh/config` n'est requise.

  | Paramètre | Rôle |
  |---|---|
  | `-N` | N'exécute aucune commande distante : la connexion ne porte que le transfert |
  | `-o BatchMode=yes` | Ne pose jamais de question (mot de passe, phrase secrète, clé d'hôte) : `ssh` échoue, la clé d'hôte doit donc être déjà connue |
  | `-o ExitOnForwardFailure=yes` | `ssh` se termine quand le transfert est refusé, au lieu de rester connecté sans lui |
  | `-o ServerAliveInterval=30` | Envoie un message de maintien après 30 secondes sans données du serveur |
  | `-o ServerAliveCountMax=3` | Ferme la connexion après 3 messages sans réponse (lien mort détecté en 90 secondes environ) |
  | `-o ConnectTimeout=15` | Abandonne une tentative de connexion après 15 secondes |
  | `-R <RemoteSocket>:127.0.0.1:<port>` | Crée le socket Unix sur le serveur Linux et transfère ses connexions au relais sur le PC |
  | `--` | Termine les options, pour que `Host` ne soit jamais lu comme une option |
- FR-70.2 : Quand le processus se termine, il est relancé après
  `RetrySeconds`, sans limite, tant que le module est actif.
- FR-70.3 : L'état du tunnel est `Stopped`, `Connecting`, `Connected` ou
  `Retrying`. Un processus `ssh` en cours d'exécution ne suffit pas à signifier
  `Connected` : cet état exige la preuve que le transfert distant a été
  accepté.
- FR-70.4 : Après une sortie de veille, le tunnel est relancé immédiatement.
- FR-70.5 : Une seule notification est émise par panne, quand
  `NotifyTunnelFailure` vaut `true` et que le tunnel n'a pas été `Connected`
  pendant trois tentatives consécutives.

### Relais

- FR-71.1 : Le relais écoute uniquement sur `127.0.0.1`.
- FR-71.2 : La première ligne d'une connexion, terminée par LF (un CR qui
  précède est ignoré), est le nom du serveur MCP. La ligne est limitée à 128 octets
  et doit arriver dans les 10 secondes.
- FR-71.3 : Le nom sert uniquement à retrouver une entrée active de `McpServers`
  (sans tenir compte de la casse). Rien de ce qui est reçu du réseau n'est
  utilisé comme chemin, argument ou commande.
- FR-71.4 : Un nom inconnu ou désactivé, une première ligne absente ou tardive,
  ou un serveur MCP qui ne peut pas démarrer ferme la connexion et journalise un
  avertissement.
- FR-71.5 : Les octets sont copiés dans les deux sens sans interprétation, et
  chaque bloc est vidé (flush) immédiatement. Les octets reçus après la
  première ligne dans la même lecture sont transmis au serveur MCP.
- FR-71.6 : Les connexions sont servies en parallèle : un appel long sur une
  connexion n'en retarde jamais une autre.
- FR-71.7 : Au plus 16 connexions sont ouvertes en même temps ; les suivantes
  sont fermées avec un avertissement.

### Durée de vie des processus

- FR-72.1 : Quand une connexion se ferme, l'entrée standard du serveur MCP est
  fermée ; l'arbre de processus est tué s'il n'est pas terminé après
  5 secondes.
- FR-72.2 : Quand un processus de serveur MCP se termine, sa connexion est fermée.
- FR-72.3 : La sortie d'erreur standard de chaque processus enfant est lue en
  continu.
- FR-72.4 : Aucun processus `ssh` ou de serveur MCP ne survit à MutagenMon, y compris
  quand MutagenMon plante ou est tué. MutagenMon lui-même ne fait jamais partie
  du mécanisme qui le garantit, afin qu'un redémarrage automatique ou un script
  de mise à jour ne soit pas tué avec lui.
- FR-72.5 : La sortie, le redémarrage automatique et la mise à jour (FR-66.7)
  arrêtent le tunnel, ferment toutes les connexions et arrêtent tous les
  processus de serveurs MCP.
- FR-72.6 : « Reload config & restart » ne redémarre le module que si l'objet
  `McpBridge` a changé. Sinon, les connexions ouvertes sont conservées.
- FR-72.7 : Un `Port` configuré encore occupé (instance précédente en cours
  d'arrêt) est réessayé toutes les `RetrySeconds`.

### Interface utilisateur

- FR-73.1 : La fenêtre d'état comporte un onglet « MCP » : état du tunnel avec
  la dernière erreur, serveurs MCP configurés et connexions ouvertes (serveur MCP,
  identifiant de processus, heure d'ouverture).
- FR-73.2 : L'éditeur de la configuration du moniteur
  ([09-mutagen-monitor-config-editor-requirements.md](09-mutagen-monitor-config-editor-requirements.md))
  permet de modifier chaque membre de `McpBridge`, liste des serveurs
  MCP comprise. `Host` propose les entrées de `SshServers` et accepte du texte
  libre.
- FR-73.3 : L'enregistrement de la configuration ne perd ni ne réinitialise
  jamais l'objet `McpBridge`.
- FR-73.4 : Le module ne modifie pas l'icône de la zone de notification ni
  son info-bulle, qui ne rapportent que l'état de synchronisation
  ([03-tray-icon-requirements.md](03-tray-icon-requirements.md)).
  **Point ouvert :** l'affichage de l'état du pont par l'icône sera décidé plus
  tard, éventuellement comme bonus en fin de développement.

### Journalisation, sécurité et fiabilité

- FR-74.1 : Les changements d'état du tunnel, ainsi que l'ouverture et la fin
  de chaque connexion (nom du serveur MCP, identifiant de processus, durée, raison)
  sont journalisés.
- FR-74.2 : Le contenu échangé avec un serveur MCP (entrée et sortie standard)
  n'est jamais journalisé. Les lignes de la sortie d'erreur standard sont
  journalisées au niveau `Debug`, tronquées à 500 caractères.
- FR-74.3 : Aucune défaillance du module n'arrête MutagenMon, ne retarde
  l'interrogation des sessions ni ne bloque le thread d'interface.
- FR-74.4 : Aucun identifiant secret n'est stocké (NFR-9). La clé SSH est
  fournie par `ssh-agent` ou n'a pas de phrase secrète.

## Configuration du serveur distant (manuelle, hors MutagenMon)

- `socat` installé ; `sshd` avec `AllowStreamLocalForwarding yes` et
  `StreamLocalBindUnlink yes`.
- Un compte Linux par développeur, et un dossier de socket en mode `700`.
- Une entrée par serveur MCP dans `~/.claude.json`, par exemple :

  ```json
  "ea": {
    "type": "stdio",
    "command": "sh",
    "args": ["-c", "{ echo ea; cat; } | socat - UNIX-CONNECT:$HOME/.ea-mcp/bridge.sock"]
  }
  ```

  L'entrée du prototype, qui n'envoie pas de nom de serveur MCP, n'est pas
  compatible.

## Notes de sécurité

- Tout programme local du PC peut se connecter au port de bouclage tant que le
  module fonctionne.
- Tout processus du compte distant, ainsi que les administrateurs du serveur
  Linux, peut utiliser chaque serveur MCP configuré avec les droits Windows du
  développeur.
- Un serveur MCP qui compile des projets peut exécuter du code sur le PC (événements
  de compilation). Un tel serveur MCP doit se limiter à des dossiers de projets
  connus.

## Hors périmètre

- L'écriture de serveurs MCP (le serveur MCP de compilation Delphi est un projet
  séparé).
- Le transport HTTP.
- Plusieurs hôtes distants à la fois.
- La configuration automatique du serveur distant.

## Hypothèses à vérifier avant l'implémentation

1. Le client OpenSSH de Windows sait demander un transfert distant de socket
   Unix.
2. Il existe un signe fiable, indépendant de la version, que le transfert a été
   accepté (candidat : la sortie de `ssh -v`).
3. L'entrée `sh` + `socat` ci-dessus signale à Claude Code une connexion fermée
   par le PC. `cat` risque de maintenir le pipeline en vie jusqu'à la demande
   suivante ; un petit script client peut être nécessaire.
4. `MCP3.exe` fonctionne quand ses flux standard sont redirigés par un
   processus sans fenêtre.
