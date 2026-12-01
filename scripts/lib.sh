# Shared by the release scripts: source it, don't run it.

die() { echo "error: $*" >&2; exit 1; }

# A release version: 1.2.3, or a pre-release like 1.3.0-rc.1. Use unquoted: [[ "$v" =~ $VERSION_RE ]]
VERSION_RE='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

# The newest release tag (pre-releases skipped), or nothing before the first release.
latest_release_tag() { git tag --list 'v[0-9]*' --sort=-v:refname | grep -v -- - | head -1 || true; }

# Python regex for CHANGELOG.md's Unreleased section; group 1 is its body. Use with re.S | re.M.
export UNRELEASED_RE='^## \[Unreleased\]\n(.*?)(?=^## \[|^\[[^\]]+\]: |\Z)'
