#!/usr/bin/env bash
# Sets the version (major.minor.patch) in Directory.Build.props, the only place that holds it: the DLLs, the .version file
# and the name of the zip follow from it.
set -euo pipefail

version=$1
file=Directory.Build.props

sed -i -E "s|<Version>[^<]*</Version>|<Version>${version}</Version>|" "$file"
grep -F "<Version>$version</Version>" "$file"
