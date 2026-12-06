#!/usr/bin/env bash
# Makes the clip the movie speed gate measures with (docs/superpowers/specs/2026-12-06-movies-design.md): 640x480,
# 25 frames a second, 10 seconds, a test pattern with noise, 2 Mbit/s, groups of 12 pictures with 2 B pictures.
# Not committed. Usage: bash tools/MovieClips/make-gate-clip.sh <output.mpg>
set -euo pipefail
ffmpeg -hide_banner -loglevel error -y -f lavfi -i "testsrc2=size=640x480:rate=25:duration=10"   -vf "noise=alls=20:allf=t" -c:v mpeg1video -b:v 2M -minrate 2M -maxrate 2M -bufsize 1M -g 12 -bf 2 -f mpeg "$1"
ls -l "$1"
