# Application shutdown and restart

Game Oasis coordinates shutdown and restart independently of the game or
protocol. Connector GUI modules may implement
`GameOasis.Shared.LocalApplications.IApplicationLifecycleParticipant`.
The Windows league scheduler implements the same interface.

## Shutdown

When exiting the lobby, Game Oasis lists active activities and their current
matches. A participant supplies the two choices it supports, waiting for the
match boundary and resigning or discarding the identified match. The match ID
must be checked again before issuing a resignation. A human-controlled game
which requires further input needs an explicit resignation or a return to the
game before exiting.

After confirmation, the platform stops accepting new connection requests,
saves the restart targets, asks each participant to stop and polls progress.
Each participant owns the actual game/server shutdown and waits for its result
and record saving before reporting completion. A connector that implements
`drain-after-game` stops its matchmaking loop at the current game's boundary.
A legacy connector can still be disconnected through the connection registry
when it has no active game.

## Restart journal and startup

`application-resume.json` belongs to the lobby's data directory. The document
contains a schema version, a ready flag, participant IDs and resume targets.
Targets contain stable references to registered destinations, entries, engines
and identities. Credentials are resolved from their existing configuration
stores by each participant. The `autoResume` flag is independent of the saved
selection: a stopped or cancelled connection restores its choices at the next
startup without connecting.

The platform writes the journal atomically before shutdown and sets its ready
flag only after every activity has stopped. A profile-specific file lease
prevents two lobby instances from consuming the same journal. An unfinished
shutdown leaves the journal ineligible for automatic restart.

At startup Game Oasis consumes the ready journal, calls each participant's
resume method and polls progress. A completed item disappears. The user may
cancel a pending or failed item and the participant confirms termination before
the item is removed. When the list is empty, Game Oasis returns to the lobby.

The league scheduler stores system suspension separately from manual pauses and
exclusions. Resume clears the system suspension and keeps the existing
reservation, completed results, schedule and interval. Cancelling a league's
restart creates a manual pause. A participant may report unavailable clock
information when its playroom has no live clock reporting mechanism. League
match requests can include an optional `progressPath`. Playrooms may call
`LocalLeague.ReportProgress` with the two remaining times in seconds and the
move number; the scheduler removes this transient file after the match.
