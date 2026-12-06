# Movies: OpenMovie, DrawMovie, MovieWidth, MovieHeight, MoviePlaying, CloseMovie

Design: [`docs/superpowers/specs/2026-12-06-movies-design.md`](../superpowers/specs/2026-12-06-movies-design.md).
Plan: [`docs/superpowers/plans/2026-12-06-movies.md`](../superpowers/plans/2026-12-06-movies.md).
Branch `claude/movies-5ee4b7`. Nothing has been pushed or merged.

## What was built

The six movie commands of Blitz3D. Before this they compiled and stopped with `Command 'OpenMovie' is not implemented yet`.

| Part | Where |
|---|---|
| Bit buffer, demuxer, MPEG-1 video decoder (I, P and B pictures), colour conversion, `MoviePlayer` (time in, frame out) | `src/Bolt.Video` (new assembly, no `unsafe`, no package, no native code) |
| The movie's sound as a music channel read from the file's MP2 stream (NLayer decodes it) | `src/Bolt.Audio` |
| Handles, one texture per movie, sound channel, lifetime | `src/Bolt.Blitz/Runtime/Graphics/BlitzMovies.cs` |
| The six `[BlitzCommand]` methods | `src/Bolt.Blitz/Runtime/Commands/MovieCommands.cs` |
| Sample, its clip, demo test | `samples/blitz/movie.bb`, `samples/blitz/media/movie.mpg`, `DemoTests` |

`Bolt.Video` is a bounds-checked C# port of the demuxer and video decoder of pl_mpeg (MIT, Dominic Szablewski); see
[`third-party.md`](../third-party.md). The picture is decoded on the program's thread inside `DrawMovie`, converted to
RGBA only when shown, and drawn as one stretched quad through the existing GPU 2D path.

## The format decision

The owner chose MPEG-1 (`.mpg`, MPEG-1 video with MP2 sound) on 2026-12-06 over Theora, "MPEG-1 now with Theora
later" and FFmpeg, and approved the pl_mpeg port. The facts that decision rested on (two existing C# ports that are
`unsafe` or unmaintained, NLayer already shipped, no mature managed Theora decoder, a 186 MB FFmpeg package) are in the
design's table "Facts checked on 2026-12-06". Blitz3D plays what the machine's DirectShow decodes; Bolt plays one
format, the same on Windows, Linux and macOS.

## Speed gate

Release build, 640x480, 25 frames a second, 250 frames, 2 Mbit/s, groups of 12 with 2 B pictures (clip made by
`tools/MovieClips/make-gate-clip.sh`, not committed). Three runs:

| Measure | Result | Limit |
|---|---|---|
| Decode and convert every frame, per frame | 2.40 to 2.47 ms | 4.0 ms |
| One `Advance(0.99)` | 10.5 to 11.5 ms | 20 ms |
| `Advance(5.0)` after it | 9.5 to 10.2 ms | 20 ms |

Passed, so no decode thread. A later run, after the probe limit was fixed, gave 2.73 ms, 12.3 ms and 10.6 ms.

The gate clip found a defect the small test clips could not: the decoder's look-ahead kept already-read bytes until
the buffer limit of 2 MiB, so a long stream stopped after 205 of 250 frames and the player took that for the end of
the movie. It is fixed (`BitBuffer`), and the gate now asserts that every frame is shown.

## Difference from FFmpeg's decoding

Each test clip was decoded by FFmpeg when it was made, and every frame and plane is compared with Bolt's.
(Inverse transforms are not bit-exact between decoders.) The limits are mean 1.0 and largest 16.

| Clip | Frames | Mean difference | Worst plane mean | Largest |
|---|---|---|---|---|
| ipb25 | 25 | 0.451 | 0.661 | 5 |
| ionly | 10 | 0.277 | 0.432 | 3 |
| odd | 10 | 0.400 | 0.598 | 4 |
| sound30 | 30 | 0.450 | 0.648 | 5 |
| bare | 10 | 0.447 | 0.620 | 5 |

Bolt's own decoding is the same on every system (integer arithmetic throughout): `DecodingChecksumTests` asserts
SHA-256 checksums of every frame's planes and RGBA for six clips, so a run on each system checks it. Two small choices
differ from pl_mpeg:
white is 254, not 255, which is pl_mpeg's own formula; and the last reference picture is also given after trailing B
pictures, which matches FFmpeg's frame counts.

## Behaviour worth knowing

- Quantiser matrices that a repeated sequence header sets in the middle of a stream are ignored (as in pl_mpeg).
- A movie's sound keeps playing to its own end after the last frame unless `CloseMovie` is called.
- A damaged file ends the movie quietly; `DrawMovie` then gives 0. Tests cover every truncation of a clip, seeded
  corruptions, headers claiming huge sizes, and a file of start codes only.
- Limits: a side of 16 to 2048 pixels, 64 movies at once, a probe of about 1 MiB to find the first headers.

## Not done

- No comparison on real Blitz3D was made (the owner did not ask for one). Behaviour follows Blitz3D's source
  (`gxmovie.cpp`, `bbgraphics.cpp`) and its documentation.
- Non-goals of the design: other formats (AVI, MPEG-2, MP4, Theora), seeking, pausing, looping, volume of the movie's
  sound, time stamps in the stream, pixel aspect ratio.
- Picture and sound keep their own clocks and are never brought back together.
- `Origin` and `Viewport` do not apply to `DrawMovie`, as in Blitz3D's source.
- On-screen movie tests on macOS and every test on Linux: not run (see the runs below).
- After `CloseMovie` the sound reader's file can stay open for one more refill round of the music thread (about 50 ms).
- Follow-up for the owner: `Mp3Decoder.TagFits` (older than this branch, used by `PlayMusic` of files) checks an ID3v2
  tag only at offset 0, so a seekable MP3 file with bytes before a tag claiming a huge size still makes NLayer allocate
  it.

## After the final review

- A. `DrawMovie` is a pump point, as `bbDrawMovie` ends with `gx_runtime->idle()`: a front-buffer loop without `Flip`
  is shown and a closed window ends the program.
- B. `MpegAudioStream` defuses every ID3v2 tag header in a movie's sound that claims more than 64 KiB (at any offset,
  across packets and reads): its 'I' is handed out as 0x00. NLayer recognises a tag wherever it looks for a frame and
  allocates twice the claimed size; the existing guard (`Mp3Decoder.TagFits`) needs a seekable stream. Smaller tags
  pass unchanged. Junk sound needed no byte budget: NLayer gives up after about 1.5 MB, whether 3 or 30 MiB follow.
- C. The catch-up rule for long groups of pictures (below).
- D. `DecodingChecksumTests` pins Bolt's decoding of six clips to SHA-256 values that every system must reproduce.
- E. Tests for two `DrawMovie` calls of different frames in one frame, movie sound with no free voice or a closed
  device, and motion prediction off each edge of a picture.
- F. `.mpg`, `.m1v`, `.mp2` and `.yuv` are binary in `.gitattributes`; `OpenMovie` warns once per extension in debug
  mode for an existing file it cannot play; the differences document has the new rules.

**Long groups of pictures.** The player used to jump to the first I picture at or after one second before the due
frame whenever it was more than a second behind. With I pictures further apart than a second (FFmpeg's `-g 300`, or a
single I picture) that showed a frame up to a whole group ahead, or ended the movie when no later I picture existed.
Reading forward only, the player cannot find the last I picture before a point without passing it, so it now jumps
only when the I pictures it has passed so far were never more than a second apart (at least two seen); otherwise it
decodes through, skipping B pictures. On such a file every stall costs decoding time in proportion to its length
(each I and P picture in it is decoded); this was not measured. New clip: `longgroup.mpg` (one I picture, four
seconds).

Speed gate again (Release, three runs) with the new rule, on a machine at 96 to 100% CPU from other work: 3.37 to
4.22 ms a frame, `Advance(0.99)` 12.7 to 17.2 ms, `Advance(5.0)` after it 11.2 to 16.9 ms. After 0.99 s the I
pictures 0, 12 and 24 have been passed, so `Advance(5.0)` still jumps (decoding through would take about 100 frames).
The commit before the wave, run alternately on the same busy machine, gave 4.07 to 4.48 ms, 13.7 to 21.7 ms and 13.9
to 25.4 ms, so the new rule costs nothing measurable; the per-frame figure above the 4 ms limit is the load and needs
a quiet machine to be measured again.

## The demo test

`DemoTests.Movie_plays_to_its_end_by_itself_and_draws_the_clip_twice` runs `movie.bb` muted, with the movies' clock set
to 16 ms for every pass of the sample's loop, counted by the clock's own reads (`TestClock` replaces only Blitz's
`MilliSecs`, not the movie clock, so the test sets `BlitzMovies.Clock` through the host's `RuntimeForTests`). A clock
of 16 ms per present made the picture depend on how many presents the window made while opening. The movie ends at
pass 188 and the program by itself; the picture at the Flip that ends pass 55 (frame 22) is compared with
`DemoBaselines/movie.png`.

## Runs on the three systems (2026-12-06, commit aa8eac7)

- **Windows** (`dotnet build`, 0 warnings; `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`): every project
  green (`Bolt.Video.Tests` 111, `Bolt.Audio.Tests` 221, `Bolt.Tests` 2278, `Bolt.Blitz.Tests` 2494,
  `Bolt.Blitz.SmokeTests` 1440, `Bolt.Ide.Tests` 504, `Bolt.Physics.Tests` 390) except one test of `Bolt.SmokeTests`,
  `Target_fps_holds_the_mean_frame_time_within_ten_percent(fps: 120)`, which failed in both full runs while the machine
  ran other jobs and passed both times it was run alone. It measures frame pacing and uses no movie code; the same was
  seen on a loaded Mac in `linux-macos-pass.md`.
- **macOS** (node `mac`, Apple silicon): build 0 warnings; `Bolt.Video.Tests` 111 passed (the checksums included, so
  the decoding is bit for bit the same as on Windows), `Bolt.Audio.Tests` 221, `Bolt.Blitz.Tests` 2494. **The on-screen
  tests did not run:** every test that opens a window failed at window creation (a null monitor in the window's
  `Center`), the demos older than this branch among them, so the node had no usable display that day. The movie
  commands on a Mac window are therefore not yet confirmed.
- **Linux** (node `fedora`): offline. Nothing was run there.

Speed gate measured once more by the coordinating session at 46e16db (three runs, the machine running three other
jobs): 3.36 to 3.52 ms a frame, `Advance(0.99)` 13.9 to 16.0 ms, `Advance(5.0)` after it 12.5 to 14.5 ms. Inside the
limits; the first measurement above (2.4 ms) was on a quieter machine.

## How to make clips

`bash tools/MovieClips/make-clips.sh` from the repository root makes the test clips and the sample clip from FFmpeg's
`testsrc2` and `sine` sources (no third-party content; FFmpeg needs the `mpeg1video` and `mp2` encoders). The test clips
are committed and tests do not run the script. To convert a movie of your own:
`ffmpeg -i in.avi -c:v mpeg1video -q:v 4 -c:a mp2 -f mpeg out.mpg`.
