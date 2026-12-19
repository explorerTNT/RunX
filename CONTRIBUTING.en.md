# Contributing to RunX Network

**English** | [По-русски](CONTRIBUTING.md)

This file is a translation of [CONTRIBUTING.md](CONTRIBUTING.md). The Russian text is the original and prevails if the two ever differ.

The project is developed by one person, so small, clear and tested changes are especially welcome. Only the project owner can check a change on a real console: pick tasks that are verified by tests, and describe anything that needs a console.

## Language

| Material | Language |
|---|---|
| Documentation | Russian, which is the primary text. The English translation lives in a paired `*.en.md` file |
| Issues and pull requests | Russian or English |
| Code comments and XML documentation | Russian or English, one language per file |
| Commit messages | Russian or English |
| Class names, method names and other technical identifiers | English |

- A change to the Russian original comes with an update to the English translation, if one already exists. If the two differ, the Russian text is correct.
- The em dash is not used in any language: use a comma, a colon, brackets or a plain hyphen instead.
- Not every document is translated yet. Help with translations is welcome: tasks with the `documentation` label.

## Where to start

1. Tasks for new contributors: the [`good first issue`](https://github.com/explorerTNT/RunX/labels/good%20first%20issue) label. Tasks waiting for someone to take them: [`help wanted`](https://github.com/explorerTNT/RunX/labels/help%20wanted).
2. Write in a task comment that you are taking it, so that the work is not done twice. Ask questions about a task in the same comment thread.
3. Project context and rules: the [roadmap](docs/architecture/ROADMAP.md) (in Russian) and [AGENTS.md](AGENTS.md).
4. Build the project and run the tests locally, see below.

## Proposing a change

1. Fork the repository and create a separate branch.
2. Make the change and add tests where they apply.
3. Make sure the build, the tests and the format check pass:

   ```bash
   dotnet build RunX.slnx
   dotnet test RunX.slnx
   dotnet format RunX.slnx --verify-no-changes
   ```

4. Open a pull request and fill in the template.
5. Write the commit message as a short statement of what was done: «Добавить …», «Исправить …» or «Add …», «Fix …».

The same checks run automatically on GitHub for every change. A pull request is accepted once all checks pass.

Report bugs and ideas through issues. Report vulnerabilities privately only, see [SECURITY.md](SECURITY.md).

## What is not accepted

These materials are not accepted in issues, pull requests, code or tests:

- games and game files: ROM, NSP, XCI, game images;
- firmware, console system files, keys and certificates;
- tools for loading pirated copies of games;
- ways to circumvent technical protection measures of copyright;
- Nintendo credentials, tokens and certificates;
- material obtained by unauthorised access to other people's systems or in breach of non-disclosure agreements;
- dumps containing passwords, tokens, private keys or personal data.

No Nintendo keys, certificates or other data are added to protocol implementations. Captured traffic of real sessions never gets into tests: tests are written on our own data.

## Code provenance

- An own implementation is preferred over copying someone else's code base.
- If code or text is borrowed, check the licence of that particular material: the licence of a repository or a site does not always extend to its wiki, documentation and separate files.
- Keep the copyright and licence notices that the material's licence requires.
- Name the source in the pull request and add an entry to [SOURCE_PROVENANCE.md](docs/legal/SOURCE_PROVENANCE.md).
- Do research only on your own systems and test bench, or with the owner's permission.

## Third-party dependencies

- Add a dependency only when it is really needed: each one requires support and updates.
- Check the package licence: it must be compatible with GPL-3.0 (for example MIT, BSD, Apache-2.0).
- Do not add packages that send data to third-party telemetry and analytics services.
- Add the package, its version and licence to [DEPENDENCY_LICENSES.md](docs/legal/DEPENDENCY_LICENSES.md).

## Secrets and personal data

- Do not commit keys, passwords, tokens, certificates or production configuration.
- Do not use real personal data in code and tests, only your own synthetic data.
- Do not log passwords, tokens, keys, serial numbers or full request bodies with personal data; keep network identifiers in logs to a minimum.
- Revoke or replace a secret that got into the commit history: simply removing the commit does not solve the problem. Report such cases privately through the channel in [SECURITY.md](SECURITY.md).

## Use of AI

Allowed, with three conditions:

- The author of a pull request is responsible for the proposed code in the same way as for hand-written code: understands it, can explain every decision and has checked it with tests. Unverified generation is not accepted.
- If a tool reproduced someone else's code, the rules of the «Code provenance» section apply: the source and licence are named in the pull request.
- Secrets, personal data, logs of real console requests and production configuration are never passed to AI tools.

At the moment the server code is mostly written by an AI agent from the project owner's assignments and checked by the owner. The rule is the same for all contributors.

## Documentation

- Documents live in `docs/` by section: `architecture`, `protocols`, `operations`, `security`, `legal`.
- Every design document has three mandatory sections, «Не входит в MVP» (out of the MVP), «Юридические блокеры» (legal blockers) and «Открытые вопросы» (open questions): they limit the scope of work.
- The English translation of a document lives next to the original, in a file with the `.en.md` suffix, and is updated together with it.
- Legal documents (terms of service, personal data policy, consent) are checked against the laws in force before publication, and the document says that no lawyer has reviewed it.
