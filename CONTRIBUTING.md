# Contributing

## Branches and pull requests

- Create a short-lived branch from `main` using `feat/<name>`, `fix/<name>`, `docs/<name>`, or `chore/<name>`.
- Open a pull request (PR) into `main`. Keep changes focused and describe how you tested them.
- Use a Conventional Commit title such as `fix: handle interrupted downloads` or `feat(tray): show last test time`. Use `!` before the colon for breaking changes and explain them in the PR.
- Run `dotnet test -c Release` and `dotnet build src/InternetMonitor.Windows -c Release` locally.
- Wait for the required checks to pass. Request a review when another maintainer is available. The branch rules allow a solo maintainer to merge without an approving review.
- Squash merge PRs. Delete the feature branch after merging.

## Versioning

Use Semantic Versioning: `MAJOR.MINOR.PATCH`. Before 1.0, document any breaking change clearly in the changelog and increment the minor version. After 1.0, increment major for breaking changes, minor for compatible features, and patch for fixes.

The application version lives in `Directory.Build.props`. For a release PR, update that value and move the relevant Unreleased entries into a dated version section in `CHANGELOG.md`. After the PR merges, tag the merge commit on `main` as `vX.Y.Z`, matching the version exactly. Build the portable Windows x64 package using the command in README and attach it to the GitHub release. Run the Windows smoke tests before publishing.

## Testing

Unit tests use simulated HTTP responses and do not require internet access. See [Windows smoke tests](docs/windows-smoke-tests.md) for tray, startup, sleep, and notification checks. Keep tests deterministic and avoid committing test output or published executables.
