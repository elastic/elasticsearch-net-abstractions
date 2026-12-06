#!/usr/bin/env bash
# Add the license header of .github/license-header.txt to every .cs and .fs file that does not start with it.
script_path="$(cd "$(dirname "$0")/.." && pwd)"
header="$script_path/.github/license-header.txt"
first_line="$(head -n 1 "$header")"

function add_license () {
    (find "$script_path" -name "$1" | grep -v "/bin/" | grep -v "/obj/") | while read -r fname; do
        if [[ "$(head -n 1 "$fname")" != "$first_line" ]]; then
            # awk joins the header with the existing file, inserting a newline between them
            awk '(NR>1 && FNR==1){print ""}1' "$header" "$fname" > "${fname}.new"
            mv "${fname}.new" "$fname"
        fi
    done
}

add_license "*.cs"
add_license "*.fs"
