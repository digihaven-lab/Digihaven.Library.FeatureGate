# Contributing

Thank you for your interest in Digihaven.Library.FeatureGate. Bug reports, ideas and pull requests are welcome.

## Before you start

- **Bugs, ideas and documentation problems**: open an
  [issue](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/issues/new/choose) and pick the matching form
  (bug report, feature request or documentation). The bug form asks for the version, your `FeatureGate` configuration
  (without secrets), what you expected, what happened and the logs.
- **Security issues**: don't open a public issue. Follow [SECURITY.md](SECURITY.md).
- **Larger changes**: open an issue first, to agree on the approach before writing code.

## Making a change

1. Fork the repository and create a branch. In this repository, a branch name must start with one of these prefixes,
   otherwise GitHub refuses to create it:

   | Prefix      | For                                                       |
   |-------------|-----------------------------------------------------------|
   | `feature/`  | a new feature (sub-folders allowed: `feature/http/retry`) |
   | `fix/`      | a bug fix (sub-folders allowed)                           |
   | `hotfix/`   | an urgent fix of a released version                       |
   | `refactor/` | a refactoring without behaviour change                    |
   | `docs/`     | documentation only                                        |
   | `chore/`    | maintenance (build, CI, dependencies)                     |

   After `hotfix/`, `refactor/`, `docs/` and `chore/`, use a single segment (`docs/http-clients`, not
   `docs/readme/http`). The prefix is the kind of branch; the commit messages still use the Conventional Commits types
   (`feat:`, `fix:`...).
2. Build and test, following [docs/development.md](docs/development.md):
   ```
   dotnet build -c Release
   dotnet test -c Release
   ```
   Also run them in Debug. Warnings are errors, and the build fails below 90% line or branch coverage.
3. Follow the conventions:
    - **Architecture**: hexagonal with DDD, one project per layer and per adapter. No adapter references another, and
      the architecture tests check it. See [docs/development.md](docs/development.md).
    - **Tests**: every non-trivial class has a unit test class at the mirrored path
      (`UnitTests/<namespace without the root>/<Class>Tests.cs`). Name tests `Method_Scenario_ExpectedResult`. Add
      integration tests for new integration points.
    - **Behaviour**: a remote failure must never throw to the caller; log it and fall back to appsettings. Time goes
      through `TimeProvider`, randomness through `IRandomSource`.
    - **Documentation**: update the README and [docs/rules-and-constraints.md](docs/rules-and-constraints.md) when
      behaviour or a rule changes.
4. Write **[Conventional Commits](https://www.conventionalcommits.org)** messages: `feat(scope): ...`, `fix: ...`,
   `docs: ...`, and `feat!: ...` or a `BREAKING CHANGE:` footer for breaking changes. The changelog is generated from
   them, and the pull request pipeline rejects other messages. Never edit `CHANGELOG.md` by hand.
5. **Sign your commits** (GPG, SSH or S/MIME,
   see [signing commits](https://docs.github.com/authentication/managing-commit-signature-verification/signing-commits)):
   `master` only accepts verified commits.
6. Open a pull request against `master`, and tick the contributor licence agreement box in its description. `master`
   only changes through pull requests:
    - **1 approval** is required, including the code owners' approval where they are defined. A new push dismisses the
      approvals given before it.
    - Every review **conversation must be resolved** before merging.
    - **GitHub code quality** findings of severity "error" block the merge.
    - The history stays **linear**: merge with **Squash and merge** (preferred: one Conventional Commit per pull
      request, signed by GitHub) or **Rebase and merge**. Merge commits are refused.
    - Nobody can push directly to `master`, force-push it or delete it.

## Contributor licence agreement

The library is licensed under the [PolyForm Small Business License 1.0.0](LICENSE.md), and digihaven-lab also sells
commercial licences to larger organisations. To keep both possible, contributions need the following agreement. **By
submitting a contribution** (code, tests, documentation or anything else) to this repository, **you agree that**:

1. **Origin**: you wrote the contribution, or have the right to submit it, and it contains no third-party material under
   terms incompatible with this agreement.
2. **Copyright licence**: you grant digihaven-lab a perpetual, worldwide, non-exclusive, royalty-free, irrevocable
   licence to use, copy, modify, distribute, sublicense and relicense your contribution, as part of this library or of
   works based on it, including under the PolyForm Small Business License and under the commercial licences
   digihaven-lab grants.
3. **Patent licence**: you grant digihaven-lab, and everyone who receives the library from digihaven-lab, a licence
   under any of your patent claims that your contribution infringes, on the same terms.
4. **Ownership**: you keep the copyright of your contribution. This agreement only grants rights; it doesn't transfer
   them.
5. **No warranty**: your contribution is provided as is, without warranty, unless you agree otherwise in writing.

For questions about this agreement, write to [contact@digihaven.fr](mailto:contact@digihaven.fr).
