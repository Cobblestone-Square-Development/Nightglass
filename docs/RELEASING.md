# Releasing

`:latest` and the versioned images only change when a release is cut. Pushing to a branch runs CI (tests +
an image build) but publishes nothing.

## Branches

| Branch | What's on it |
|---|---|
| `master` | Released code only. Every release tag is on `master`; the deploy guide downloads files from here. |
| `develop` | The next release, collecting finished features. |
| `feature/…`, `fix/…` | One change each, branched from `develop` and merged back with a pull request. |

```
feature/close-room ──PR──▶ develop ──PR "Release 1.1.0"──▶ master ──scripts/release.sh 1.1.0──▶ v1.1.0
```

1. `git checkout -b feature/thing develop`, do the work, add a changelog line, open a pull request into `develop`.
2. CI runs on the pull request; merge when it's green.
3. A release pull request from `develop` into `master` is kept open for you (below). When `develop` is ready to
   ship, merge it with `scripts/release-pr.sh --merge`.
4. Cut the release from `master` (below). The script merges the release commit back into `develop` for you.

Urgent fix to a release: branch `fix/…` from `master`, pull request into `master`, release a patch; the release
script then carries it into `develop`.

## As you work

Add a line to the **Unreleased** section of `CHANGELOG.md` for anything a player or self-hoster would notice,
under **Added**, **Changed**, **Fixed** or **Removed**. CI checks that the section exists.

## The release pull request

`.github/workflows/release-pr.yml` runs `scripts/release-pr.sh --update` on every push to `develop`, which opens
one pull request from `develop` into `master` (or refreshes it). Its title suggests the next version and sums up
what's in it, e.g. `Release v1.1.0: Roles (wave 2), Spectator view + 1 more`:

- **Version:** from the Unreleased changelog. Removed or `BREAKING` → major, Added or Changed → minor,
  anything else → patch. It's a suggestion; you choose the real number when you release.
- **Highlights:** the bold lead-in (or first clause) of each changelog entry. With an empty changelog it uses
  the pull request titles, with Dependabot's grouped as "dependency updates".
- **Body:** the Unreleased changelog and the pull requests merged into `develop` since `master`. It warns when the
  changelog is empty, since `release.sh` won't release without entries.

Don't edit the title or body by hand; the next push to `develop` overwrites them. To merge:

```bash
scripts/release-pr.sh                 # preview the title and body
scripts/release-pr.sh --merge         # merge with the suggested version
scripts/release-pr.sh --merge 2.0.0   # or the version you're about to release
```

The merge commit is the title plus the pull request number (`Release v1.1.0: … (#14)`), with the changelog and the
list of pull requests as its body. Merging with the GitHub button works too, but uses GitHub's default commit text.

## Cutting a release

From an up-to-date, clean `master` (with `develop` merged in):

```bash
scripts/release.sh 1.2.0 --dry-run   # preview the changelog section
scripts/release.sh 1.2.0             # runs the tests, commits "Release v1.2.0", tags, asks, pushes
```

Pushing the tag runs `.github/workflows/release.yml`, which:

1. checks the tag is on `master` and the changelog has a `## [1.2.0]` entry,
2. runs the tests,
3. publishes `ghcr.io/cobblestone-square-development/nightglass` as `:1.2.0`, `:1.2`, `:1` and `:latest` (Intel/AMD + ARM),
4. creates the GitHub Release with that changelog section as its notes.

## Checking an image yourself

`scripts/smoke-test.sh IMAGE [VERSION]` starts an image and checks `/health` (and the version), the home page,
and every script and stylesheet the page loads. CI runs it on every pull request and the release workflow runs
it before publishing anything.

```bash
scripts/smoke-test.sh ghcr.io/cobblestone-square-development/nightglass:1.0.2 1.0.2
```

## Dependency updates

Dependabot opens weekly pull requests into `develop` for GitHub Actions, NuGet packages and the Docker base
images. Major .NET versions (e.g. 10 → 11) are skipped: that upgrade is done by hand in one go (target
framework, `global.json`, Docker images and `Microsoft.*` packages together).

## Which number?

[Semantic Versioning](https://semver.org): `MAJOR.MINOR.PATCH`.

- **Patch** (1.2.0 → 1.2.1): fixes only.
- **Minor** (1.2.1 → 1.3.0): new features or roles; existing setups keep working.
- **Major** (1.3.0 → 2.0.0): something a self-hoster must act on (a changed setting, port or required step).

## Pre-releases

`scripts/release.sh 1.3.0-rc.1` publishes only `:1.3.0-rc.1` and marks the GitHub Release as a pre-release, so
`:latest` and `:1` don't move. Handy for trying a build on your own server first.

## If a release goes wrong

- **Workflow failed before publishing** (tests, changelog check): fix on `master`, delete the tag
  (`git push --delete origin v1.2.0 && git tag -d v1.2.0`), and release again.
- **Bad image already published**: don't reuse the number. Fix it and release the next patch (1.2.1).
  Self-hosters on `:latest` or `:1` get the fix with `docker compose pull`.
