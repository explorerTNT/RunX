# RunX Network

[![CI](https://github.com/explorerTNT/RunX/actions/workflows/ci.yml/badge.svg)](https://github.com/explorerTNT/RunX/actions/workflows/ci.yml)

**English** | [По-русски](README.md)

> **RunX Network** is an open project that aims to let a Nintendo Switch running Atmosphère play selected supported games online through RunX's own servers instead of Nintendo's. It is a work in progress: nobody can play through RunX yet. It is an independent server infrastructure with its own accounts, devices and sessions.
>
> RunX is not an official Nintendo product and is not affiliated with, sponsored by or endorsed by Nintendo Co., Ltd.
>
> The project does not distribute games, game images, firmware, system files, keys or certificates. Users are responsible themselves for the legality of the software they use.
>
> Access to RunX will be free of charge and will not offer paid features, statuses or advantages. Voluntary financial support, if it is ever organised, is meant to cover infrastructure costs and does not grant in-game or network advantages.

This file is a translation of [README.md](README.md). The Russian text is the original and prevails if the two ever differ.

## Development status

State as of 23 December 2026. The last check on a real console: 23 December 2026.

| Component | Status |
|---|---|
| NEX protocol core (`RunX.Protocol`) | Written, covered by tests. Not checked with the real game |
| Server on a Linux VPS (Docker): reverse proxy, Let's Encrypt certificate | Deployed |
| Game session connections (NEX): WebSocket transport, handshake, tickets, address registration | Written, covered by tests with a client simulator. Rooms and player matching are not written, and the layer is not wired into the host: no NEX server runs on RunX yet |
| RunX accounts and device registration | Written, covered by tests. Stored in the process memory: PostgreSQL is not connected yet, a server restart erases the accounts |
| System layer: services the console passes before online play | Verified on a real console: connection test, device authentication, linking a RunX account to a console profile, the profile page, friends, membership |
| System menus: single sign-on, the shop, the Nintendo Switch Online app, news | Partly, see "What already works" below |
| Console module (C++, Atmosphère) | Build 0.2.25 is verified on a console on 26 December 2026, the [source code is public](https://github.com/explorerTNT/runx-module) (GPL-2.0). Real game sessions have not been verified |
| Splatoon 3 connects to RunX (NPLN protocol) | Verified on a real console on 26 December 2026: the game accepted the RunX certificate for the tenant name (the RunX root in the console certificate list, certificate verification enabled) and calls the NPLN server, no change in the game was needed |
| Splatoon 3 enters the online lobby through RunX | Yes, on the project owner's console on 26 December 2026, without an error window: the game data list is signed with the RunX key and the game data verification-key patch is installed on that console. A matchmaking ticket is created and cancelled; the match itself has not been verified |
| Admin panel | Shows real RunX accounts, consoles with their link and last-seen time, rooms and tickets (in the repository; appears on the server with the next restart). Account actions and a persistent audit log are not done yet |
| Super Smash Bros. Ultimate connects to RunX | Not verified |
| A match between two consoles | Not verified |
| Public service | None |

In plain words: the project owner's console connects to RunX, links a RunX account to a console profile and works with it in the system menus. No match can be played through RunX yet: Splatoon 3 on the owner's console enters the online lobby and starts searching for a match, but the match is unverified and there is no second console. The scheme with the RunX root has so far been verified only on the project owner's console. There is no public service: during development each contributor runs the RunX server on their own machine.

### What already works

Verified on a real console on 23 December 2026:

- the console passes the connection test and talks only to the RunX server; the Let's Encrypt certificate is verified the usual way, no custom certificate authority is needed;
- a RunX account is linked to a console profile in two ways: with a link code from the admin panel, and without a computer through the RunX Link homebrew app; the RunX nickname is visible in the console settings;
- the profile page opens, and the RunX server answers the requests for account data, membership and the friend list;
- every RunX account counts as having an active membership (decision of the project owner, 23 December 2026).

Deployed, but not confirmed on a console:

- RunX pages in place of the shop and of the Nintendo Switch Online app;
- single sign-on: the server answers with a redirect for the shop, the licences and the Nintendo Switch Online app, but the console does not accept the answer yet;
- the NPLN server for Splatoon 3: sign-in, schedule, player records, rooms and matching ([protocol description](docs/protocols/NPLN.en.md)).

Not working yet:

- the QR code parameter on the profile page: the handler is not written on the server;
- news: its data is signed with a Nintendo key that the project does not use;
- matches: no game has been played through RunX yet.

Details by stage and check: the [roadmap](docs/architecture/ROADMAP.md) and the [system layer](docs/architecture/SYSTEM_LAYER.md) (both in Russian).

`RunX Network` is a working title. It has not been checked against trademarks or domains and may change.

## Connection principles

- The console talks only to RunX and sends nothing to Nintendo servers.
- The RunX server answers with an ordinary public certificate, and the console verifies it the usual way. No custom certificate authority is installed on the console, certificate verification is not disabled, the console system software is not modified.
- RunX uses no Nintendo keys, certificates or data.
- Details: the [console connection model](docs/architecture/CONNECTION_MODEL.md) (in Russian).

## Project boundaries

**Planned for the MVP:**

- own RunX accounts and device registration;
- presence statuses and friend lists;
- matchmaking and game rooms;
- server adapters for selected games;
- administrative tools, monitoring and audit.

**Out of scope, permanently:**

- cloud saves and moving saves between consoles;
- Nintendo Switch 2, Nintendo Account and the official Nintendo infrastructure;
- a store, buying and issuing games;
- distributing ROM, NSP/XCI, firmware, system files, keys or certificates;
- paid accounts, VIP statuses and paid advantages.

## Disclaimer

> RunX Network is an independent unofficial project not affiliated with Nintendo Co., Ltd. The project is not sponsored, supported or endorsed by Nintendo. References to Nintendo Switch and game titles are used only to indicate intended compatibility. All respective trademarks belong to their owners.

## Contributing

The project is volunteer-run: participation is not paid. There is one developer at the moment, so small, clear and tested changes are especially welcome.

- Tasks for new contributors: the [`good first issue`](https://github.com/explorerTNT/RunX/labels/good%20first%20issue) label. Tasks waiting for someone to take them: [`help wanted`](https://github.com/explorerTNT/RunX/labels/help%20wanted).
- You may write in Russian or in English. The rules: [CONTRIBUTING.en.md](CONTRIBUTING.en.md), [по-русски](CONTRIBUTING.md).
- Only the project owner can check a change on a real console. Server tasks are verified by tests and need no console.
- Console module: [runx-module](https://github.com/explorerTNT/runx-module) (C++, GPL-2.0), a prototype in development.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Build, tests and run

```bash
dotnet build RunX.slnx
dotnet test RunX.slnx
dotnet run --project src/RunX.Host
```

About 1960 tests in seven projects (`RunX.UnitTests`, `RunX.ProtocolTests`, `RunX.IntegrationTests`, `RunX.SecurityTests`, `RunX.AdminTests`, `RunX.ConsoleServicesTests`, `RunX.NplnTests`); a full run takes a few minutes. The server builds and runs on macOS and Linux. The same checks run on Linux on GitHub for every change.

The host starts on `http://localhost:5080`. Setting up the admin panel is described in [docs/operations/ADMIN.md](docs/operations/ADMIN.md) (in Russian).

## Repository layout

```text
RunX/
├── src/                      # platform modules
│   ├── RunX.Host/            # dependency composition and startup
│   ├── RunX.Contracts/       # shared contracts
│   ├── RunX.Identity/        # accounts, credentials, sessions
│   ├── RunX.Devices/         # devices, linking and revocation
│   ├── RunX.Protocol/        # transport abstractions
│   ├── RunX.Presence/        # statuses and heartbeat
│   ├── RunX.Matchmaking/     # rooms and player matching
│   ├── RunX.GameAdapters/    # adapters for specific games
│   ├── RunX.ConsoleServices/ # services the console passes before online play
│   ├── RunX.Npln/            # NPLN server for Splatoon 3
│   ├── RunX.Admin/           # admin panel and audit
│   └── RunX.Infrastructure/  # configuration and logging; PostgreSQL is planned
├── tests/                    # UnitTests, ProtocolTests, IntegrationTests, SecurityTests, AdminTests, ConsoleServicesTests, NplnTests
├── docs/                     # architecture, protocols, operations, security, legal
├── deploy/                   # deployment configuration
├── scripts/                  # build and maintenance scripts
├── .github/                  # CI, issue and pull request templates
├── RunX.slnx                 # solution file
├── AGENTS.md                 # rules for AI agents
├── COMMUNITY_RULES.md        # community rules
├── CONTRIBUTING.md           # contributing, in Russian
├── SECURITY.md               # vulnerability reporting
├── CODE_OF_CONDUCT.md        # code of conduct
├── LICENSE                   # GPL-3.0
├── README.md                 # project README, in Russian
└── README.en.md              # English translation
```

## Documentation and rules

- [Contributing](CONTRIBUTING.en.md) ([по-русски](CONTRIBUTING.md)): how to propose a change, code and dependency provenance rules, use of AI.
- [Security](SECURITY.md): how to report a vulnerability.
- [Code of conduct](CODE_OF_CONDUCT.md) and [community rules](COMMUNITY_RULES.md).
- [Code and decision provenance](docs/legal/SOURCE_PROVENANCE.md) and [dependencies with licences](docs/legal/DEPENDENCY_LICENSES.md).
- [Roadmap](docs/architecture/ROADMAP.md): stages and acceptance.
- [Console connection model](docs/architecture/CONNECTION_MODEL.md) and [system layer](docs/architecture/SYSTEM_LAYER.md): how the console works with the RunX server.
- [RunX accounts](docs/architecture/ACCOUNTS.md).
- [NPLN protocol, Splatoon 3](docs/protocols/NPLN.en.md): the server, assumptions and open questions.
- [Project site](https://explorertnt.github.io/RunX/) (in Russian): about the project, the readiness scale from the roadmap, what already works. Sources in `site/`, numbers in `site/progress.json`.
- [AGENTS.md](AGENTS.md): context and rules for AI agents.

Documents other than this file and `CONTRIBUTING.en.md` are written in Russian.

## Project rules

- Documentation is written in Russian, which is the primary language. English translations live in paired `*.en.md` files; README and CONTRIBUTING are translated so far. If the two differ, the Russian text is correct.
- Code comments, issues, pull requests and commit messages may be written in Russian or in English.
- Technical identifiers are written in English.
- The em dash is not used: use a comma, a colon, brackets or a plain hyphen instead.

## Licence

The whole repository, both code and documentation, is distributed under the [GNU General Public License version 3](LICENSE) (GPL-3.0): anyone who distributes the project or works derived from it must release their source code under the same licence.

Exception: the NPLN protocol schema in `src/RunX.Npln/proto/` and the tool `deploy/bcat/tools/build_list.py` are distributed under the GNU Affero General Public License version 3 (AGPL-3.0-only). It is compatible with GPL-3.0 under paragraph 13 of both licences; the full text is in `src/RunX.Npln/proto/LICENSE`.

The licence text is given in the official English original because only that text has legal force.

Users interacting with the RunX server over a network are offered the source code of the deployed version: a link to the repository is in the admin panel and on the project site.

## Acknowledgements

The NPLN protocol schema comes from the open project OpenPak (repository `npln`). What the console sends to its services and accepts in the answers was taken from the public OpenPak repositories: its contributors measured it on real consoles and published it. RunX thanks the OpenPak contributors. The full list of borrowings and sources: [docs/legal/SOURCE_PROVENANCE.md](docs/legal/SOURCE_PROVENANCE.md) (in Russian).
