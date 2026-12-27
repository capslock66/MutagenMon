# Task Plan: Pont MCP dans MutagenMon

## Goal
MutagenMon permet à Claude Code, sur un serveur Linux distant, d'utiliser
plusieurs serveurs MCP stdio du PC du développeur (EA en premier) au travers
d'un seul tunnel SSH, comme spécifié dans
`requirements/14-mcp-bridge-requirements.md` (FR-69 à FR-74).

## Next Step
Le développeur relit les requirements et les décisions ci-dessous ; la phase 2
ne démarre ensuite que sur demande explicite.

## Current Phase
Phase 1

## Règles de travail
- Aucune phase ne démarre sans demande explicite du développeur.
- Branche `claude/mcp-bridge` ; commit uniquement sur demande.
- Chaque phase d'implémentation met à jour `requirements/UserTests.md`.
- Compiler et tester chaque `.csproj` séparément avec `-m:1` (pas la `.sln`).
- Logique Core dans `MutagenMon.Core/McpBridge/` ; pas d'interface à
  implémentation unique, testabilité par mocks ou points d'extension par
  sous-classe dans les tests.
- Style C# de `CLAUDE.md` ; aucun reformatage du code existant.

## Phases

### Phase 1: Requirements
- [x] 1.1 Analyse de faisabilité
- [x] 1.2 Écrire `requirements/14-mcp-bridge-requirements.md` et l'indexer
- [ ] 1.3 Validation par le développeur
- **Status:** in_progress

### Phase 2: Spike Windows (PC du développeur, code jetable)
Lève les quatre hypothèses des requirements avant tout code produit.
- [ ] 2.1 OpenSSH de Windows : `-R <socket>:127.0.0.1:<port>` crée un socket utilisable
- [ ] 2.2 Relever les lignes de `ssh -v` en cas de succès et de transfert refusé (FR-70.3)
- [ ] 2.3 Entrée cliente `sh` + `socat` : envoi du nom, comportement quand le PC ferme
- [ ] 2.4 `MCP3.exe` avec flux redirigés et sans fenêtre, EA ouvert
- [ ] 2.5 Si l'OpenSSH de Windows échoue : réessayer avec le `ssh` de Git, réviser FR-69.1 et FR-74.4
- **Status:** pending

### Phase 3: Relais Core (FR-71, FR-72.1 à 72.3)
- [ ] 3.1 Lecture de la première ligne avec limites et délai, transmission des octets restants
- [ ] 3.2 Écoute, un processus par connexion, deux copies avec flush, vidage de stderr
- [ ] 3.3 Limite de connexions et séquence d'arrêt
- [ ] 3.4 Tests sous Linux avec un faux serveur MCP : écho, nom inconnu, nom tardif,
      gros messages, deux connexions simultanées, l'une fermée pendant que
      l'autre travaille
- **Status:** pending

### Phase 4: Tunnel et durée de vie des processus (FR-70, FR-72.4, FR-72.7)
- [ ] 4.1 Superviseur du tunnel : arguments, états, relance
- [ ] 4.2 Job Object Windows contenant uniquement les processus enfants
- [ ] 4.3 Relance après la sortie de veille
- [ ] 4.4 Tests : liste des arguments, transitions d'état avec un faux `ssh`
- **Status:** pending

### Phase 5: Configuration et cycle de vie de l'application (FR-69, FR-72.5, FR-72.6)
- [ ] 5.1 Options `McpBridge`, validation, tests
- [ ] 5.2 Préserver l'objet lors du Save de l'éditeur de configuration (FR-73.3)
- [ ] 5.3 Démarrage, arrêt, sortie, redémarrage automatique, mise à jour, reload seulement si modifié
- [ ] 5.4 Mettre à jour `requirements/06-configuration-reference.md`
- **Status:** pending

### Phase 6: Interface utilisateur (FR-73, FR-70.5)
- [ ] 6.1 Section « MCP bridge » dans l'éditeur de configuration
- [ ] 6.2 Onglet « MCP » : état du tunnel, serveurs MCP, connexions
- [ ] 6.3 Notification de panne
- **Status:** pending

### Phase 7: Pilote et documentation
- [ ] 7.1 Documenter la configuration du serveur distant (sshd, socat, `~/.claude.json`, smoke test)
- [ ] 7.2 Pilote : EA 32 bits et `.eapx`, deux sessions Claude Code, veille et
      réveil, démarrage au logon, EA fermé puis rouvert, second développeur
- [ ] 7.3 Test de plantage : tuer MutagenMon, aucun processus `ssh` ou de serveur MCP restant
- [ ] 7.4 Marquer les requirements comme implémentés dans `requirements/README.md`
- **Status:** pending

## Decisions Made
| Décision | Justification |
|----------|---------------|
| Un seul tunnel SSH, nom du serveur MCP sur la première ligne de chaque connexion | Un seul port ; ajouter un serveur MCP ne coupe pas le tunnel (convenu avec le développeur) |
| Connexions parallèles, un processus chacune | EA et une future compilation Delphi ne doivent pas se bloquer |
| La licence Sparx n'est pas un point ouvert | Appréciation du développeur : chacun interroge son propre EA depuis sa propre session |
| MutagenMon passe lui-même `-R` | Aucune entrée `~/.ssh/config` à maintenir (confirmé par le développeur) |
| L'icône de la zone de notification n'est pas touchée ; y refléter l'état du pont reste un point ouvert | Elle signifie l'état de synchronisation ; à décider plus tard, éventuellement comme bonus en fin de développement (FR-73.4) |
| Le périmètre comprend la liste des serveurs MCP (`McpServers`) et son éditeur | Plusieurs serveurs MCP sont prévus (confirmé par le développeur) |
| Le serveur MCP Delphi est hors périmètre | Il sera écrit plus tard par le développeur |

## Errors Encountered
| Erreur | Résolution |
|--------|------------|
