#!/usr/bin/env bash
# Cut a release from master (after develop has been merged into it): move CHANGELOG.md's Unreleased section under
# a new version, commit, tag, push, then merge master back into develop so develop has the release commit.
# Pushing the tag starts .github/workflows/release.yml, which tests, publishes the Docker image and creates the
# GitHub Release.
#
#   scripts/release.sh 1.2.0            # asks before pushing
#   scripts/release.sh 1.3.0-rc.1       # pre-release: doesn't move :latest
#   scripts/release.sh 1.2.0 --yes      # no prompt
#   scripts/release.sh 1.2.0 --dry-run  # show the new changelog section, change nothing
set -euo pipefail

usage() { echo "usage: $0 <version> [--yes] [--dry-run] [--skip-tests]" >&2; exit 2; }
die() { echo "error: $*" >&2; exit 1; }

version="${1:-}"; [[ -n "$version" ]] || usage; shift
yes=false; dry=false; tests=true
for arg in "$@"; do
  case "$arg" in
    --yes) yes=true ;;
    --dry-run) dry=true ;;
    --skip-tests) tests=false ;;
    *) usage ;;
  esac
done

[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]] || die "'$version' isn't a version like 1.2.3"
tag="v$version"
cd "$(git rev-parse --show-toplevel)"

[[ "$(git branch --show-current)" == master ]] || die "releases are cut from master"
git diff --quiet && git diff --cached --quiet || die "commit or stash your changes first"
git fetch -q origin master --tags
[[ "$(git rev-parse HEAD)" == "$(git rev-parse origin/master)" ]] || die "master must match origin/master (pull or push first)"
git rev-parse -q --verify "refs/tags/$tag" >/dev/null && die "$tag already exists"

previous="$(git tag --list 'v[0-9]*' --sort=-v:refname | grep -v -- - | head -1 || true)"
today="$(date +%Y-%m-%d)"
repo_url="https://github.com/Cobblestone-Square-Development/Nightglass"

new_changelog="$(VERSION="$version" TODAY="$today" PREVIOUS="$previous" REPO="$repo_url" python3 - <<'PY'
import os, re, sys
version, today, previous, repo = (os.environ[k] for k in ("VERSION", "TODAY", "PREVIOUS", "REPO"))
text = open("CHANGELOG.md").read()

m = re.search(r"^## \[Unreleased\]\n(.*?)(?=^## \[|^\[[^\]]+\]: |\Z)", text, re.S | re.M)
if not m:
    sys.exit("CHANGELOG.md has no '## [Unreleased]' section")
body = m.group(1).strip()
if not body:
    sys.exit("The Unreleased section is empty: nothing to release")

released = f"## [Unreleased]\n\n## [{version}] - {today}\n\n{body}\n\n"
text = text[:m.start()] + released + text[m.end():]

# Compare links at the bottom.
text = re.sub(r"^\[Unreleased\]: .*$\n?", "", text, flags=re.M).rstrip() + "\n"
link = f"{repo}/compare/{previous}...v{version}" if previous else f"{repo}/releases/tag/v{version}"
links = f"[Unreleased]: {repo}/compare/v{version}...HEAD\n[{version}]: {link}\n"
first_link = re.search(r"^\[[^\]]+\]: ", text, re.M)
text = (text[:first_link.start()] + links + text[first_link.start():]) if first_link else (text + "\n" + links)
print(text, end="")
PY
)" || die "couldn't update CHANGELOG.md"

section() { awk -v v="$version" '/^## \[/{ if (f) exit; if (index($0, "## [" v "]") == 1) f = 1 } f' ; }
echo "──── $tag (previous: ${previous:-none}) ────"
printf '%s\n' "$new_changelog" | section
echo "────────────────────────────────────────"

if $dry; then echo "Dry run: nothing changed."; exit 0; fi

if $tests; then
  echo "Running tests…"
  dotnet test -c Release --nologo -v quiet >/dev/null || die "tests failed"
fi

printf '%s\n' "$new_changelog" > CHANGELOG.md
git add CHANGELOG.md
git commit -q -m "Release $tag"
git tag -a "$tag" -m "Nightglass $version"

if ! $yes; then
  read -r -p "Push master and $tag to origin (this publishes the release)? [y/N] " answer
  if [[ "$answer" != [yY]* ]]; then
    echo "Not pushed. To undo: git tag -d $tag && git reset --hard HEAD~1"
    exit 1
  fi
fi

git push --atomic origin master "$tag"
echo "Pushed $tag. Follow the release at $repo_url/actions/workflows/release.yml"

# Bring the release commit (the dated changelog) back into develop.
if git ls-remote --exit-code --heads origin develop >/dev/null; then
  git fetch -q origin develop
  git checkout -q -B develop origin/develop
  if git merge -q --no-edit master; then
    git push -q origin develop && echo "Merged $tag back into develop."
  else
    git merge --abort
    echo "Couldn't merge master into develop automatically; do it by hand: git checkout develop && git merge master" >&2
  fi
  git checkout -q master
fi
