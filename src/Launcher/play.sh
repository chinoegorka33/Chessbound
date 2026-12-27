#!/bin/sh
set -eu
cd "$(dirname "$0")"
if [ ! -x ./ClassicChess ]; then
    chmod u+x ./ClassicChess
fi
exec ./ClassicChess "$@"
