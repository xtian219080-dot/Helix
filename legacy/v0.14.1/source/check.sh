#!/bin/sh
set -eu
python3 build.py
d=$(mktemp -d)
trap 'rm -rf "$d"' EXIT
gcc -O1 -fshort-wchar -ffunction-sections -fdata-sections -Wl,--gc-sections -fsanitize=address,undefined test.c -o "$d/test"
ASAN_OPTIONS=detect_leaks=0 "$d/test"
