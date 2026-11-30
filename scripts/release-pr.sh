#!/usr/bin/env bash
# Keep one "release" pull request open from develop into master, and merge it with a descriptive commit.
#
# The title suggests the next version from CHANGELOG.md's Unreleased section (Removed/BREAKING → major,
# Added/Changed → minor, otherwise patch) and sums up what's in it, e.g.
#   Release v1.1.0: Mimic rework, TV pairing fixes + 2 more
# The body is the Unreleased changelog plus the pull requests merged into develop since master.
# .github/workflows/release-pr.yml runs `--update` on every push to develop, so the PR is always current.
#
#   scripts/release-pr.sh                  # preview the title and body, change nothing
#   scripts/release-pr.sh --update         # open the release PR, or refresh its title and body
#   scripts/release-pr.sh --merge [1.2.0]  # merge it; the commit is "<title> (#N)" with the changelog as its body.
#                                          # Pass the version you're about to release if it isn't the suggested one.
# Then cut the release from master: scripts/release.sh <version>
set -euo pipefail

usage() { echo "usage: $0 [--update | --merge [version]]" >&2; exit 2; }
die() { echo "error: $*" >&2; exit 1; }

mode=preview; version=""
case "${1:-}" in
  "") ;;
  --update) mode=update; [[ $# -eq 1 ]] || usage ;;
  --merge) mode=merge; version="${2:-}"; [[ $# -le 2 ]] || usage ;;
  *) usage ;;
esac
[[ -z "$version" || "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]] || die "'$version' isn't a version like 1.2.3"

cd "$(git rev-parse --show-toplevel)"
git fetch -q origin master develop --tags

if git diff --quiet origin/master origin/develop; then
  echo "develop has nothing master doesn't: no release pull request needed."
  exit 0
fi

work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
previous="$(git tag --list 'v[0-9]*' --sort=-v:refname | grep -v -- - | head -1 || true)"

# Pull requests merged into develop since master: merge commits ("Merge pull request #12 from …") and squash
# merges ("Title (#12)") on develop's first-parent line.
git log --first-parent --format=%s origin/master..origin/develop \
  | sed -nE 's/^Merge pull request #([0-9]+) from .*/\1/p; s/.*\(#([0-9]+)\)$/\1/p' > "$work/numbers"
gh pr list --state merged --base develop --limit 200 --json number,title,author > "$work/prs.json"
git show origin/develop:CHANGELOG.md > "$work/CHANGELOG.md"

WORK="$work" PREVIOUS="$previous" VERSION="$version" python3 - <<'PY'
import json, os, re, sys

work, previous, forced = os.environ["WORK"], os.environ["PREVIOUS"], os.environ["VERSION"]
TITLE_MAX = 72

# ---- Unreleased section of the changelog, by heading ----
text = open(f"{work}/CHANGELOG.md").read()
m = re.search(r"^## \[Unreleased\]\n(.*?)(?=^## \[|^\[[^\]]+\]: |\Z)", text, re.S | re.M)
unreleased = m.group(1).strip() if m else ""
sections, current = {}, None
for line in unreleased.splitlines():
    if h := re.match(r"^### +(.+?)\s*$", line):
        current = h.group(1).strip().lower()
        sections.setdefault(current, [])
    elif current and re.match(r"^- ", line):          # top-level bullets only
        sections[current].append(line[2:].strip())

# ---- Pull requests since master ----
wanted = [int(n) for n in open(f"{work}/numbers").read().split()]
by_number = {p["number"]: p for p in json.load(open(f"{work}/prs.json"))}
prs = [by_number[n] for n in reversed(list(dict.fromkeys(wanted))) if n in by_number]   # oldest first
def is_dependency(pr):
    return pr["author"].get("is_bot") or pr["title"].startswith("Bump ")

# ---- Version ----
def parse(tag):
    return [int(x) for x in re.match(r"v?(\d+)\.(\d+)\.(\d+)", tag).groups()] if tag else None
prev = parse(previous)
breaking = bool(sections.get("removed")) or "BREAKING" in unreleased
if forced:
    version, reason = forced, "chosen when merging"
elif not prev:
    version, reason = "0.1.0", "first release"
elif breaking and prev[0] > 0:
    version, reason = f"{prev[0] + 1}.0.0", "major: the changelog has Removed or BREAKING entries"
elif breaking or any(sections.get(k) for k in ("added", "changed", "deprecated")):
    which = [k.capitalize() for k in ("added", "changed", "deprecated", "removed") if sections.get(k)]
    version, reason = f"{prev[0]}.{prev[1] + 1}.0", f"minor: the changelog has {' and '.join(which)} entries"
else:
    version, reason = f"{prev[0]}.{prev[1]}.{prev[2] + 1}", "patch: fixes and maintenance only"

# ---- Title: short highlights that fit ----
def lead(entry):
    """'**Roles (wave 1):** Mimic, …' → 'Roles (wave 1)'; 'Fix the timer: it …' → 'Fix the timer'."""
    if b := re.match(r"\*\*(.+?)\*\*", entry):
        s = b.group(1)
    else:
        s = re.split(r": |\. |; | — | \(", entry, maxsplit=1)[0]
    return re.sub(r"[`*_]", "", s).strip().rstrip(":.")

highlights = [lead(e) for k in ("added", "changed", "fixed", "removed", "deprecated", "security")
              for e in sections.get(k, [])]
if not highlights:                                   # nothing in the changelog: describe the pull requests
    highlights = [lead(re.sub(r"\s*\(replaces #\d+\)", "", p["title"])) for p in prs if not is_dependency(p)]
    if any(is_dependency(p) for p in prs):
        highlights.append("dependency updates")
highlights = list(dict.fromkeys(h for h in highlights if h))

head = f"Release v{version}"
title = head
for i in range(len(highlights), 0, -1):              # as many highlights as fit, then "+ N more"
    rest = len(highlights) - i
    candidate = f"{head}: {', '.join(highlights[:i])}" + (f" + {rest} more" if rest else "")
    if len(candidate) <= TITLE_MAX:
        title = candidate
        break
else:
    if highlights:                                   # even the first is too long: cut it at a word
        first = f"{head}: {highlights[0]}"
        title = first[:TITLE_MAX - 1].rsplit(" ", 1)[0] + "…"

# ---- Body and merge commit ----
pr_lines = "\n".join(f"- #{p['number']} {p['title']}" + (" (Dependabot)" if p["author"].get("is_bot") else "")
                     for p in prs) or "- (none found)"
changes = f"## Changelog\n\n{unreleased}" if unreleased else "## Changelog\n\n(nothing under Unreleased)"
commit_body = f"{changes}\n\n## Pull requests\n\n{pr_lines}\n"

warning = ""
if not unreleased:
    warning = ("> [!WARNING]\n> CHANGELOG.md's **Unreleased** section is empty, so `scripts/release.sh` will refuse to "
               "release. Add entries on `develop` first; this pull request updates itself.\n\n")
since = f"since {previous}" if previous else "so far"
body = f"""Everything on `develop` {since}. Merging this moves it into `master`; nothing is published until a
version tag is pushed.

**Suggested version: {version}** ({reason}).

{warning}{commit_body}
---
To merge with this title and the changelog as the merge commit, then release:

```bash
scripts/release-pr.sh --merge {version}
git checkout master && git pull && scripts/release.sh {version}
```

<sub>Kept up to date by `.github/workflows/release-pr.yml` on every push to `develop`; edits to the title or body are overwritten.</sub>
"""

for name, value in (("title", title), ("body.md", body), ("commit.md", commit_body), ("version", version)):
    open(f"{work}/{name}", "w").write(value if name != "title" and name != "version" else value + "\n")
PY

title="$(<"$work/title")"
version="$(<"$work/version")"
existing="$(gh pr list --state open --base master --head develop --json number --jq '.[0].number // empty')"

case "$mode" in
  preview)
    echo "Title: $title"
    echo "──── body ────"
    cat "$work/body.md"
    echo "──────────────"
    echo "${existing:+Open release PR: #$existing. }Nothing changed (use --update or --merge)."
    ;;

  update)
    if [[ -n "$existing" ]]; then
      gh pr edit "$existing" --title "$title" --body-file "$work/body.md" >/dev/null
      echo "Updated #$existing: $title"
    else
      gh pr create --base master --head develop --title "$title" --body-file "$work/body.md"
    fi
    ;;

  merge)
    [[ -n "$existing" ]] || die "no open pull request from develop into master (run with --update first)"
    gh pr edit "$existing" --title "$title" --body-file "$work/body.md" >/dev/null
    subject="$title (#$existing)"
    echo "Merging #$existing as: $subject"
    # --match-head-commit: refuse if develop moved since we read it.
    gh pr merge "$existing" --merge --subject "$subject" --body-file "$work/commit.md" \
      --match-head-commit "$(git rev-parse origin/develop)"
    echo "Merged. Next: git checkout master && git pull && scripts/release.sh $version"
    ;;
esac
