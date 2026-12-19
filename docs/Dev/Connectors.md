# Connector packages v1

A package is a directory containing connector.json, the executable named by that
manifest, and all its runtime dependencies. Keep the directory intact. Register
the executable with Connector Registration -> REGISTER EXE. Registration reads
metadata only; it never starts the selected executable. Registration references
the unpacked directory and does not install, copy, or delete it.

The manifest fields are schemaVersion (1), id (stable identifier), displayName,
version, executable (a filename in the same directory), protocol, and transport.
gameIds and capabilities describe supported uses. The first supported runtime
transport is game-oasis.cgos-stdio.v1 with protocol CGOS. Unknown transport or
schema versions are rejected instead of being launched as CGOS.

Registering an existing ID updates its path and metadata without duplicating it.
Registration data contains no server credentials. A removed registration stays
removed after restart; only an absent registration document triggers initial
bundled registration. Moving a package requires re-registering its new path.
The manifest and executable are checked again before starting a connection.

The optional `logFolder` is a single folder name under the Game Oasis log root.
Connectors that write logs under that root can declare it to appear in the
application settings LOG page. Existing bundled registrations inherit the
declaration supplied by their package integration. Connectors with their own
independent log locations can omit the field.

Bundled registration defaults, the bundled GUI manifest lookup, and the
connector-specific host services are supplied by the game integration. OasisGo
supplies the CGOS registration and its legacy update publisher. The registration
catalog and ADD BUNDLED action work with the supplied connector definitions.

## game-oasis.cgos-stdio.v1

Game Oasis starts the registered executable using the existing CGOS Host CLI:
--host, --port, --account, --login-name, --password, --engine-command,
--engine-option, --human, --admin, --log-directory, and parent-process identity.
Refer to the host --help for the exact accepted options. Passwords remain
per-user settings and are not embedded in connector.json or release archives.
The current v1 CLI still passes credentials as process arguments, as the bundled
host did; OS process inspection may expose them. Do not reuse valuable passwords.

stdin accepts exit/shutdown control and the existing resign/move commands.
stdout includes versioned @kifuwarabe-cgos-v1 JSON Lines records: setup, play,
gameover, runtime. Diagnostic text remains compatible with the legacy host.

For CGOS player connections the host retries temporary TCP failures and EOF after
login. The reconnect schedule is provided by
[`GameOasis.Shared.Connections.FibonacciReconnect`](../../GameOasis.Shared/Connections/FibonacciReconnect.cs),
also used by the CSA connector. Waits are 1, 1, 2, 3, 5, 8, … minutes with 0–10%
jitter. The first retry after 30 days is the last. A successful login clears the
sequence. Authentication rejection, invalid input and engine errors end the CGOS
connection. A disconnect or parent shutdown cancels a pending retry.

During the wait, a `runtime` notification with `state: "reconnecting"` carries
the next attempt's UTC timestamp in `detail` (round-trip ISO 8601). The GUI
shows the remaining time. If a game was in progress, play is suspended and
SGF autosave, when enabled, preserves an `-interrupted.sgf` snapshot. A new
server `setup` supplies the authoritative position and moves after reconnect.
The canonical serialization lives in FormalAdapter.Cgos/Observability/
CgosNotificationJsonLines.cs. The parent process is watched to avoid orphaned
connections. --connector-info returns connector.json as one JSON line without
connecting to any server. This is not USI or a game-engine registration.

CGOS-specific administration and board projection remain in the existing adapter.
The registration manifest is reusable, while additional connector transports
(such as CSA) require their own implemented runtime adapter.

## Publishing

Run Scripts/Publish-CgosConnector.ps1 to build the standalone Windows x64 connector
and an optional all-in-one Go package with GUI, engine, and bundled connector.
Both archives include their .NET runtime. The script writes only fresh directories
under out/, emits SHA256 files, and never copies local settings or personal files.
This independent release uses tag cgos-connector-v1.0.0 and must not become the
latest platform release: existing updater clients use the platform's latest tag.
