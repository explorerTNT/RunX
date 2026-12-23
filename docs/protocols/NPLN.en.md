# NPLN protocol: Splatoon 3

This file is a translation of [NPLN.md](NPLN.md). The Russian text is the original and prevails if the two ever differ.

The RunX server for Splatoon 3 (`0100c2500fc20000`). NPLN is gRPC over HTTP/2 inside a TLS connection, protobuf messages, one tenant per game. No check on a real console has been run yet: everything described here is built from the open protocol documentation and from the fact ledger of an open implementation (see [provenance](../legal/SOURCE_PROVENANCE.md)), and is covered by tests with a real gRPC client.

## How the game reaches the server

1. **DNS.** The tenant name is pointed at the RunX server by the `*.nintendo.net` line in the console's DNS block file (`atmosphere/hosts/emummc.txt`). The console module replaces nothing for this game.
2. **The game builds the TLS connection itself.** It takes the list of root certificates from the console TLS service, but makes connections with its own TLS implementation and verifies the certificate by its own rules. The server name remains a Nintendo name, for which no public certificate exists, so the proxy picks the fallback RunX certificate for an unknown name (the `fallback_sni` setting). Whether the game accepts the RunX certificate under a foreign name depends on the game itself: see "Legal blockers".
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

The order in which a real console enters the lobby (measured in the open implementation) is fixed by a single scenario, `BootSequenceTests`: sign-in, latency servers, lobby mail, friend activation, presence, maintenance, violations, five schedule selects, friends, save record, matching parameters, presence subscription, locker.

The stores are in the process memory for now: after a host restart the player documents, saves, rooms, presence and message queues are gone. This is enough for a console check; a public launch needs PostgreSQL.

## What follows measurements and what is assumed

**From measurements** (the fact ledger of the open implementation): exactly one signal per presence update, otherwise a loop; the friend list is split into messages of at most 4096 bytes; no violation answers "not found", a successful empty answer crashes the game; no save record answers "not found"; a new save gets the starting level 4 and the right to enter private battles without a played public battle.

**Assumptions until a console check:**

- A player with no friends receives a single friend entry: the player itself. Both an empty and an oversized friend list were measured crashing the plaza parser, and the real server answers a new account with a non-empty structure of about 99 bytes. Switched off by the `Npln:SelfFriendWhenAlone` setting.
- The console's network clock has to be accurate enough: the game checks it itself and closes the connection if accuracy is insufficient. The proxy answers `/v1/time` in the right format; whether the clock on the owner's console is calibrated has not been measured.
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

- **The game's connection to the server.** The game verifies the certificate by its own rules and expects a Nintendo server name. For it to accept the RunX certificate, the server name comparison must be disabled in the game itself, and possibly certificate verification too. This is a change to the game code. Under paragraph 2 of Article 1299 of the Civil Code of the Russian Federation circumventing technical protection measures and distributing circumvention tools are prohibited; the review of the provision is in the console module README (section "Legal blockers", in Russian), and the current wording has not been re-checked today. This is an interpretation and a risk assessment, not a legal opinion. RunX neither distributes nor installs such changes: the decision is taken by the project owner for their own console.
- **The protocol schema.** The `proto/` files come from an open implementation under AGPL-3.0-only, which is compatible with GPL-3.0 (paragraph 13 of GNU GPLv3): the source of this part must stay available to the users of the server over a network. Notices are preserved (`src/RunX.Npln/proto/NOTICE.md`, `proto/LICENSE`).

## Open questions

- Whether the game accepts the RunX certificate under the tenant name, and whether a friend list with the player's own entry survives.
- Whether every answer is right for game versions 11.2.0 and 11.3.0 (build `28C4287A`): checks followed a fact ledger taken from other versions too.
- Whether the network clock of the owner's console is calibrated.
- How the game reacts to `Unimplemented` for attachment addresses and to an empty address in a stream.
- Which answer shape `IssuePublicKey` expects, and whether the game compares `schedule_set_id` across calls.
- How long a co-op shift lasts in the real rotation, and which season fields are mandatory.
- Whether RunX needs a block list, and where it would come from.
