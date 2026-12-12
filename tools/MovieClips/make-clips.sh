#!/usr/bin/env bash
# Makes the test clips of tests/Bolt.Video.Tests/Clips from FFmpeg's built-in test sources (nothing is downloaded,
# no third-party content). Needs ffmpeg with the mpeg1video and mp2 encoders. The clips are committed: tests do not
# run this script. Run it from the repository root:  bash tools/MovieClips/make-clips.sh
# The gate clip of the design's speed gate is made by make-gate-clip.sh beside this script and is not committed.
# Each .yuv file holds FFmpeg's own decoding of the clip beside it: every frame as planar 4:2:0 (Y, Cb, Cr).
set -euo pipefail
out=tests/Bolt.Video.Tests/Clips
ff() { ffmpeg -hide_banner -loglevel error -y -bitexact "$@"; }
video() { echo "-f lavfi -i testsrc2=size=$1:rate=$2:duration=$3"; }
ref() { ff -i "$1" -an -f rawvideo -pix_fmt yuv420p "${1%.*}.yuv"; }

# I, P and B pictures, 25 frames a second, one second, no sound.
ff $(video 64x48 25 1) -c:v mpeg1video -b:v 300k -g 12 -bf 2 -f mpeg "$out/ipb25.mpg"; ref "$out/ipb25.mpg"
# Intra pictures only.
ff $(video 64x48 25 0.4) -c:v mpeg1video -q:v 4 -g 1 -bf 0 -f mpeg "$out/ionly.mpg"; ref "$out/ionly.mpg"
# A size that is not a multiple of 16.
ff $(video 50x38 25 0.4) -c:v mpeg1video -b:v 300k -g 12 -bf 2 -f mpeg "$out/odd.mpg"; ref "$out/odd.mpg"
# 30 frames a second with MP2 sound (a 440 Hz tone, mono, 32 kHz).
ff $(video 64x48 30 1) -f lavfi -i "sine=frequency=440:sample_rate=32000:duration=1" \
   -c:v mpeg1video -b:v 300k -g 15 -bf 2 -c:a mp2 -b:a 64k -ac 1 -f mpeg "$out/sound30.mpg"; ref "$out/sound30.mpg"
# Four seconds, for skipping and jumping (no reference frames: compared with Bolt's own sequential decoding).
ff $(video 64x48 25 4) -c:v mpeg1video -b:v 200k -g 12 -bf 2 -f mpeg "$out/long.mpg"
# The same four seconds with a single I picture (a group longer than the clip), for catching up without jumping.
ff $(video 64x48 25 4) -c:v mpeg1video -b:v 200k -g 300 -bf 2 -f mpeg "$out/longgroup.mpg"
# A bare video stream, no program stream around it.
ff $(video 64x48 25 0.4) -c:v mpeg1video -b:v 300k -g 12 -bf 2 -f mpeg1video "$out/bare.m1v"; ref "$out/bare.m1v"
# Not playable: MPEG-2 video in a program stream.
ff $(video 64x48 25 0.2) -c:v mpeg2video -b:v 300k -f vob "$out/mpeg2.mpg"
# What a demuxer must give back, byte for byte: the video and audio streams inside two of the clips.
ff -i "$out/ipb25.mpg" -c:v copy -an -f mpeg1video "$out/ipb25.m1v"
ff -i "$out/sound30.mpg" -c:v copy -an -f mpeg1video "$out/sound30.m1v"
ff -i "$out/sound30.mpg" -c:a copy -vn -f mp2 "$out/sound30.mp2"
# The sample clip of samples/blitz/movie: 160x120, three seconds, a quiet 330 Hz tone.
ff $(video 160x120 25 3) -f lavfi -i "sine=frequency=330:sample_rate=32000:duration=3" -af volume=0.2 \
   -c:v mpeg1video -b:v 300k -g 12 -bf 2 -c:a mp2 -b:a 64k -ac 1 -f mpeg samples/blitz/movie/media/movie/movie.mpg
cp samples/blitz/movie/media/movie/movie.mpg docs/help/media/movie.mpg   # for the code on the help pages
ls -l "$out"
