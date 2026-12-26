# NPLN protocol: Splatoon 3

This file is a translation of [NPLN.md](NPLN.md). The Russian text is the original and prevails if the two ever differ.

The RunX server for Splatoon 3 (`0100c2500fc20000`). NPLN is gRPC over HTTP/2 inside a TLS connection, protobuf messages, one tenant per game. The description is built from the open protocol documentation, from the fact ledger of OpenPak npln (see [provenance](../legal/SOURCE_PROVENANCE.md)) and from tests with a real gRPC client. On 26 December 2026 the server was checked on a real console: the game entered the online lobby and created a matchmaking ticket (section "Check on a real console").

## How the game reaches the server

1. **DNS.** The tenant name is pointed at the RunX server by the `*.nintendo.net` line in the console's DNS block file (`atmosphere/hosts/emummc.txt`). The console module replaces nothing for this game.
2. **The game builds the TLS connection itself.** It takes the list of root certificates from the console TLS service, but makes connections with its own TLS implementation and verifies the certificate by its own rules. The server name remains a Nintendo name, for which no public certificate exists, so scheme B is used: the proxy presents a certificate signed by the RunX root for the NPLN names (ports 443 and 7575, `deploy/Caddyfile`), and console module 0.2.25 adds the RunX root to the root certificate list the TLS service hands to the game. Certificate verification in the game stays enabled, no third-party game patch is needed (checked on a real console on 26 December 2026); the legal side of scheme B: see "Legal blockers".
3. **gRPC.** From there the game speaks gRPC with the tenant name in the authority header. The proxy passes these requests to the host over HTTP/2 without encryption. The session service listens on a separate port: the game receives its address and port in the session document.

Before any NPLN, the game asks the Vermillion services over JSON. Without them it never reaches the tenant:

| Request to `gw.hac.lp1.vermillion.srv.nintendo.net` | RunX answer |
|---|---|
| `POST /v1/devices/initialize`, `PUT /v1/devices/penne-id` | `204` with no content |
| `GET /v1/devices/vermillion-device-id` | `{"vermillionDeviceId": "…"}`: 16 bytes in base64, no slash, derived from the device id in the request agent |
| `GET /v1/accounts/config` | `{"payload": "…"}`: base64 of a JSON with `online_license.is_available: true` (the pass to online play) |
| `GET /v1/accounts/<other>` | the same envelope with an empty object; a `404` restarted the game's setup from the beginning |

## Server design

The `RunX.Npln` module runs inside the host and listens over HTTP/2 only. The ports are set by the Kestrel configuration in [deploy/compose.yaml](../../deploy/compose.yaml): `5081` for the tenant services, `5082` for the session service, `3478/udp` for latency measurement. `7575` (proxy) and `3478/udp` (host) are published. Details: [deploy/README.md](../../deploy/README.md) (in Russian).

Rules shared by every call:

- **Metadata.** `npln-tenant-id` is mandatory, another value gets `Unimplemented`, as on the real server. The alias `tenants/current` in request fields is replaced by the tenant.
- **Response header.** Every response carries `npln-grpc-type` (`Unary`, `ServerStreaming`, `ClientStreaming`, `BidirectionalStreaming`). It is sent before the body, so a "not found" answer always follows the headers: the game expects this.
- **Errors.** An error is a gRPC status plus an `nn.npln.errdetails.NError` detail in a trailer. The game reads the detail code: a full pool answers `FAILED_PRECONDITION_GAME_SESSION_IS_FULL`, a wrong room password `PERMISSION_DENIED_GAME_SESSION_WRONG_PASSWORD`, an absent resource `NOT_FOUND_GENERIC` with the message `NotFound. reason: "<Kind>:"<name>" Not Found`.
- **Resource names.** The game parses resource names itself and aborts (2162-0001) on a name that does not parse. All names are built in one place, in one form.
- **Logging.** The method name, kind, status code and duration are written. Player names, external profile identifiers, tokens and document contents are never logged.

## Identity and tokens

The game presents the console profile token issued by the RunX account server (BaaS). The server verifies its signature with the account server key, its lifetime and that it belongs to this game, then finds the profile in that server's store: a profile not linked to a RunX account gets `Unauthenticated` with the code `INVALID_ACCOUNT` (the game offers to link an account instead of a network error).

- Tenant user name: `u-` and 20 lowercase base32 characters from a hash of the profile's external identifier. The account name is derived from it in the same form as the real one.
- Access token: an ES256 JWT with the header `{"alg":"ES256","jku":"jwkSets/nplnAccessToken","kid":…}` and the claims `exp`, `iat`, `iss`, `sub`, `npln` (`aid`, `app_id`, `authorization`, `ext_id`, `ext_id_type`, `tid`). The game reads its rights from the claims. Lifetime is 8 hours.
- The refresh token is random and is used once. The signing key lives in the process memory: after a host restart the game gets a new token at the next sign-in.

## Services

| Group | Services | State |
|---|---|---|
| Sign-in | `auth.v1.Auth`, `auth.v1.UserService` | all calls; covered by tests |
| Friends and presence | `friends.v1.Friends`, `friends.v1.PresenceService`, `messaging.v1.Messaging`, `toyohr.v1.LobbyMessaging`, `maintenance.v1.MaintenanceScheduleService` | all calls; streams are held by keep-alive signals, presence does not answer client acknowledgements |
| Schedule | `toyohr.v1.Schedule`, `toyohr.v1.FestService`, `globalcounter.v1.GlobalCounterService`, `leaderboard.v1.LeaderboardService` | all calls; the rotation is generated and renewed by the server; no Splatfests are held |
| Player records | `ugcstore.v1.Ugcstore`, `ugcstore.v1.Screening`, `toyohr.v1.CloudSave`, `GameRecord`, `CoopScenario`, `UserScreening`, `Replay`, `Locker`, `Canola` | all calls except attachment addresses (drawings, photos, replays): they answer `Unimplemented` until the host has an upload route |
| Rooms and matching | `matchmaking.v1.GameSessionService`, `matchmaking.v1.Matchmaker`, `gamesync.v1.Gamesync` | all calls; consoles exchange signals through the document store, the game connects to another console directly or through TURN |

The order in which a real console enters the lobby (measured in OpenPak npln) is fixed by a single scenario, `BootSequenceTests`: sign-in, latency servers, lobby mail, friend activation, presence, maintenance, violations, five schedule selects, friends, save record, matching parameters, presence subscription, locker.

The stores are in the process memory for now: after a host restart the player documents, saves, rooms, presence and message queues are gone. This is enough for a console check; a public launch needs PostgreSQL.

## Check on a real console (26 December 2026)

The project owner's console: firmware 22.5.0, Atmosphère 1.11.2, game build `28C4287A`, module 0.2.25, scheme B.

- **Sign-in.** The game accepts the RunX certificate for the tenant name and signs in: `Auth/IssuePrearrangedUserToken`, `GameSessionService/ListLatencyMeasurementServers`, `Friends/ActivateUser`, `LobbyMessaging/SendMessage`, the schedules (`SelectVsSchedules`, `SelectLeagueSchedules`, `SelectCoopSchedules`, `SelectSeasonSchedules`, `SelectVsParams`), `Locker/SelectDocuments`, `CloudSave/GetSaveRecord` (NotFound before the first record), then `CreateSaveRecord` and `WriteSaveRecord`, `FestService/SelectFestSchedule`, `Canola/SelectDocuments`, `Ugcstore/RunQuery`, `GameRecord/InitializeAttributes`.
- **Lobby.** The game enters the online lobby and opens the match search. In the lobby it calls `Ugcstore/GetDocument` and `RunQuery`, `GameRecord/CreateFestPowerMeasurement`, `CloudSave/ChangeUserName`, `CloudSave/WriteSaveRecord`.
- **Match search.** `Matchmaker/CreateMatchmakingTicket`, 13 seconds later `Matchmaker/CancelMatchmakingTicket`, then the stream `Matchmaker/TrackMatchmakingTicket`, all with status 0. According to the project owner the search was running, there were no opponents online and the ticket was cancelled by the owner; the match has not been checked, there is no second console.
- **Readiness for a match (checked from outside on 26 December 2026).** The latency responder on `3478/udp` answers a Binding Request with a 32-byte response carrying the same transaction id (about 170 ms from the owner's network, 2 of 20 UDP probes lost); the session port `7575` on the RunX name answers over HTTP/2 with a Let's Encrypt chain that verifies against a root store. TURN is not configured, a single STUN server is handed out. With one console the next check is a Private Battle (a room started by its host); by OpenPak's data a regular battle forms only with a full roster, and without a referee verdict the readiness countdown ends in a communication error.
- **Private Battle (26 December 2026, 18:32 UTC).** `GameSessionService/CreateGameSessionCreationTicket` created a `private_match_config` room and the `TrackGameSessionCreationTicket` stream completed. The game then opened a second connection to the session address under the name `gamesync.npln.nintendo.net` and called `Gamesync/IssueToken`, and the server answered `Unimplemented`: the interceptor demanded the `npln-tenant-id` header, which the game does not send on that second connection. The game showed `2321-4992` and returned to the lobby. Fix: for the `gamesync` service the header is optional, a foreign value is still rejected (test `IssueToken_NeedsNoTenantHeader_ButRejectsAForeignTenant`). The fix waits for a host restart and a console check. The expected flow after it (OpenPak measurements): `IssueToken`, the `KeepUserSession` stream, session document subscriptions, `WriteDocuments`.
- **Game data (BCAT).** Right after `SelectFestSchedule` the game syncs the directory of its own region by name (`jp-default`, `us-default`, `eu-default`, `ap-default`). The list has to be a signed container, so the BCAT verification-key patch is installed on the owner's console (the owner's decision), and the proxy serves a signed list with empty directories ([deploy/bcat/README.md](../../deploy/bcat/README.md), in Russian). With this list the error window at sign-in is gone.
- **Clock.** The console never requested `/v1/time`; a clock about 4 minutes behind did not prevent entering the lobby and creating a ticket.
## What follows measurements and what is assumed

**From measurements** (the fact ledger of OpenPak npln): exactly one signal per presence update, otherwise a loop; the friend list is split into messages of at most 4096 bytes; no violation answers "not found", a successful empty answer crashes the game; no save record answers "not found"; a new save gets the starting level 4 and the right to enter private battles without a played public battle.

**Assumptions until a console check:**

- A player with no friends receives a single friend entry: the player itself. Both an empty and an oversized friend list were measured crashing the plaza parser, and the real server answers a new account with a non-empty structure of about 99 bytes. Switched off by the `Npln:SelfFriendWhenAlone` setting. Checked on 26 December 2026: with the player's own entry the game enters the lobby and opens the match search.
- The console's network clock has to be accurate enough: the game checks it itself and closes the connection if accuracy is insufficient. The proxy answers `/v1/time` in the right format; On 26 December 2026 the owner's console clock was about 4 minutes behind and never requested `/v1/time`; entering the lobby and creating a ticket worked, whether that is enough for a match itself has not been measured.
- A public match forms only with a full roster: with one console what matters is the private battle that the host starts itself.
- A room lives while the host keeps syncing it, otherwise it closes after 2 minutes. Whether the host sends such syncs during a match has not been measured.

## Out of scope for the MVP

- A real Splatfest and its decryption key: the key belongs to Nintendo.
- League, Big Run and Challenge events in the schedule: RunX has no management API for them.
- Upload and download addresses for attachments (plaza drawings, photos, replays).
- A TURN server: matches behind a symmetric NAT need coturn with a shared secret; only STUN is handed out so far.
- Storing documents, saves, rooms and presence in PostgreSQL.
- Emulators as clients.

## Legal blockers

- **The game's connection to the server.** The game verifies the certificate by its own rules and expects a Nintendo server name. Checked on 26 December 2026: with scheme B (the RunX root in the root certificate list of the TLS service, certificate verification enabled) the game accepts the RunX certificate without any change to the game code. Changing the game code (disabling the server name comparison, and possibly certificate verification) is no longer considered: under paragraph 2 of Article 1299 of the Civil Code of the Russian Federation circumventing technical protection measures and distributing circumvention tools are prohibited (the review of the provision is in the console module README, section "Legal blockers", in Russian). Scheme B means that the console trusts RunX certificates for Nintendo names; the project owner checked Articles 1280, 1299, 1301, 1256, 1286.1 of the Civil Code of the Russian Federation, Article 7.12 of the Code of Administrative Offences, Articles 146, 272, 273 of the Criminal Code and paragraphs 87, 91, 101, 103, 108 of Plenum of the Supreme Court Ruling No. 10 on 26 December 2026; the note with questions for a lawyer is kept by the owner outside the repository. This is an interpretation and a risk assessment, not a legal opinion; a lawyer has not checked the scheme. A separate decision of the project owner: the game data (BCAT) verification-key patch has been on their console since 26 December 2026 and was included in the public distribution on 27 December 2026 (replacing a verification key may be treated as removing restrictions imposed by a technical protection measure, paragraph 2 of Article 1299 of the Civil Code of the Russian Federation; the risk was accepted by the project owner without a lawyer's consultation).
- **The protocol schema.** The `proto/` files come from OpenPak npln under AGPL-3.0-only, which is compatible with GPL-3.0 (paragraph 13 of GNU GPLv3): the source of this part must stay available to the users of the server over a network. Notices are preserved (`src/RunX.Npln/proto/NOTICE.md`, `proto/LICENSE`).

## Open questions

- Behaviour with two consoles is unverified; with one console the next check is a Private Battle (a room started by its host), not run yet.
- Whether every answer is right for game versions 11.2.0 and 11.3.0 (build `28C4287A`): checks followed a fact ledger taken from other versions too. For entering the lobby the answers are right (26 December 2026); for a match this is unverified.
- Whether the owner's console clock is accurate enough for a match: the clock is about 4 minutes behind, `/v1/time` is never requested, and this did not prevent entering the lobby.
- How the game reacts to `Unimplemented` for attachment addresses and to an empty address in a stream.
- Which answer shape `IssuePublicKey` expects, and whether the game compares `schedule_set_id` across calls.
- How long a co-op shift lasts in the real rotation, and which season fields are mandatory.
- Whether RunX needs a block list, and where it would come from.
