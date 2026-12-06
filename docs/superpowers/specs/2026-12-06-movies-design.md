# Movies: design

Date: 2026-12-06. Branch: `claude/movies-5ee4b7`. Status: approved by the owner on 2026-12-06; catch-up rule amended after the final review (see docs/reports/movies.md).

## Intent

Blitz3D has six movie commands (`OpenMovie`, `CloseMovie`, `DrawMovie`, `MovieWidth`, `MovieHeight`,
`MoviePlaying`). Bolt compiles them but stops with `Command 'OpenMovie' is not implemented yet`. Blitz3D plays
whatever DirectShow on that Windows machine decodes, which cannot be reproduced on Linux and macOS. Bolt gets one
movie format that plays the same on Windows, Linux and macOS (Intel and Apple silicon), with no native files.

## Decided by the owner

- The format is **MPEG-1**: `.mpg` files holding MPEG-1 video and MPEG audio layer II (MP2) in an MPEG program
  stream (2026-12-06, chosen over Theora, "MPEG-1 now with Theora later" and FFmpeg).

## Facts checked on 2026-12-06 (the basis of that choice)

| Claim | What was found |
|---|---|
| A managed MPEG-1 decoder exists | Two C# ports of pl_mpeg. `PlMpegNet` 0.5.3 (NuGet, MIT, 64 KB, 1.2K downloads): machine-converted, `unsafe`, raw pointers and `malloc`. `PLMpegSharp` (GitHub, MIT, 6 commits, no package). Neither is fit for hostile files or worth a dependency. |
| A small decoder could be ported | `pl_mpeg` (github.com/phoboslab/pl_mpeg, MIT, one header of about 3000 lines, 957 stars): demuxer, MPEG-1 video, MP2 audio. Its README: MPEG-2 video is not supported; presentation time stamps are ignored. |
| MP2 audio | NLayer 3.0.1, already shipped, decodes layers I to III. |
| A managed Theora decoder exists | `TheoraSharp` 0.1.0-beta.2 (NuGet, 84 downloads; repository LGPL-2.1, "development snapshot"). Not mature. Native libtheora (BSD) has no maintained package with binaries for all four systems. |
| FFmpeg | Bindings MIT (2.7 MB). The one ready LGPL binary package for six systems is 186 MB. |

## Goals

- The six commands with Blitz3D's signatures and documented behaviour, identical on the three systems.
- The picture reaches the screen through the existing GPU 2D path (one texture, one quad). No software 2D.
- A movie never stalls, crashes or hangs the program, whatever the file holds.
- Every test runs without a real clock, a sound device or FFmpeg.

## Non-goals

- Other formats: `.avi` (Cinepak, Indeo, DivX, ...), MPEG-2, MP4, Theora. `OpenMovie` returns 0 for them.
- Seeking, pausing, looping, volume control of the movie's sound (Blitz3D has none of these).
- Audio other than MPEG layer I/II/III in the program stream.
- Honouring the stream's time stamps or pixel aspect ratio (see "Known limits").

## Anti-goals

- No `unsafe` code, no native library, no new NuGet package.
- No decoded frame is read back from the GPU or drawn on the CPU.
- No test that makes sound, needs a network, or needs FFmpeg at test time.

## Approaches considered

**Where the picture is decoded**

1. *(chosen)* On the program's thread, inside `DrawMovie`: only the frame due now is decoded and converted. Simple,
   deterministic under a manual clock, memory fixed at four frames. Relies on MPEG-1 being cheap (gate below).
2. A decode thread with a queue of finished frames. Smoother on slow machines with large movies; costs a queue of
   RGBA frames, locks, and tests that depend on thread timing. Kept as the fallback if the gate fails.
3. Uploading the three planes and converting colour in a shader. Needs a new shader and draw path beside the sprite
   batch; rejected because the frame must go through the existing 2D path.

**Where the decoder comes from**

1. *(chosen)* Bolt's own bounds-checked C# port of pl_mpeg's demuxer and video decoder (MIT, recorded in
   `docs/third-party.md`); sound through NLayer.
2. The `PlMpegNet` package: unsafe generated code, memory corruption possible on hostile files. Rejected.
3. Copying `PLMpegSharp`: hand port with almost no history or tests; no safer than porting from the original.

**Where the sound is decoded**

1. *(chosen)* As an ordinary music stream on the audio device's thread, with its own reader on the file. It keeps
   playing when the program draws slowly, and mute and the null backend work as for `PlayMusic`.
2. Feeding sound from `DrawMovie`. The sound would stutter whenever the program is slow. Rejected.

## Architecture

```
src/Bolt.Video/            new project, no dependencies, no GL, no unsafe
  MpegDemuxer              program stream -> video packets / audio packets; also accepts a bare video stream
  MpegVideoDecoder         MPEG-1 video -> frames (Y, Cb, Cr planes), I, P and B pictures
  MpegAudioStream          a read-only Stream of the audio elementary stream, for NLayer
  MoviePlayer              file + clock value in -> "the frame for time t" as RGBA pixels; end of movie
src/Bolt.Audio/            one new entry: play MPEG audio from a Stream as a music channel
src/Bolt.Blitz/Runtime/
  Graphics/BlitzMovies     the run's movies: handles, textures, sound channels, lifetime
  Commands/MovieCommands   the six [BlitzCommand] methods
```

`Bolt.Video` knows nothing of Blitz, OpenGL or sound devices, so it is tested with byte arrays and plain numbers.
`MoviePlayer` takes the time as an argument (`Advance(double seconds)`); the clock is the caller's.

## Behaviour

Source of truth: `bbgraphics.cpp` and `gxmovie.cpp` in the Blitz3D source, and the Blitz3D documentation.

| Command | Behaviour |
|---|---|
| `OpenMovie(file$)` | Resolves the name by the usual path rules. Returns 0 when the file is missing or is not a playable movie. Otherwise the movie starts playing at once (picture clock and sound) and its handle is returned. |
| `DrawMovie(movie,x=0,y=0,w=-1,h=-1)` | `w<0` means the movie's width, `h<0` its height. If the movie has ended: draws nothing, returns 0. Otherwise brings the movie to the current time; if that passes the last frame, the movie ends: draws nothing, returns 0. Otherwise draws the current frame stretched to the rectangle and returns 1. |
| `MovieWidth`, `MovieHeight` | The picture size in pixels from the stream's sequence header. |
| `MoviePlaying(movie)` | 1 from `OpenMovie` until a `DrawMovie` reaches the end, as in Blitz3D (it does not look at the clock). |
| `CloseMovie movie` | Stops the sound, frees the texture and closes the file. A number that is not an open movie is ignored, as in Blitz3D. |

- **Time.** The movie's time is `host.MilliSecs` now minus `host.MilliSecs` at `OpenMovie`. `BlitzMovies` reads the
  clock through one internal, replaceable source (default: the host's `MilliSecs`), because the display tests run on
  `WindowHost`, whose clock is a real stopwatch; tests set that source by hand. `WindowHost` itself is not changed. Frame `n` is shown from
  `n / rate` seconds. Calling `DrawMovie` more often than the frame rate redraws the same frame; calling it rarely
  skips frames. `DrawMovie` never waits.
- **Drawing.** One solid quad (no mask, no blending) from the whole frame to the rectangle, into the current buffer
  (back buffer, front buffer, image buffer or texture buffer). Following `gxMovie::draw`, which blits straight to the
  surface, `Origin` and `Viewport` do **not** apply; the quad is clipped to the buffer only. Stretching uses nearest
  sampling (designer's call: DirectDraw's stretch has no filter on most hardware).
- **Sound.** If the file has an audio stream NLayer can decode (mono or stereo, a rate the audio layer supports), it
  starts as a music channel at `OpenMovie`. The channel is not a Blitz handle. It is muted by `--mute` /
  `BlitzRunOptions.Mute` through `BlitzAudio`'s existing first-use path. No audio stream, an undecodable one, a closed
  device or no free voice: the movie plays silently. The sound is not looped and ends by itself.
- **Bad handle.** `DrawMovie`, `MovieWidth`, `MovieHeight`, `MoviePlaying` with a number that is not an open movie
  raise `Movie does not exist` (Blitz3D does not check and crashes). Listed in the "errors Bolt raises" table.
- **Without graphics.** `OpenMovie` before `Graphics` raises the same error the image-loading commands raise there.
- **Lifetime.** Every movie is closed when the display is set up again (`Graphics`, `Graphics3D`, `EndGraphics`) and
  at the end of the run. Blitz3D keeps its movies in the graphics object in the same way.

## Decoding and catching up

- The file is read through two `FileStream`s with small fixed buffers (picture reader, sound reader). Nothing reads
  the whole file into memory.
- `DrawMovie` computes the frame due. Pictures are decoded in stream order until that frame is the current one:
  - B pictures that would be shown before the due frame are skipped without decoding.
  - I and P pictures are decoded (later pictures need them) but not colour-converted unless shown.
  - If the due frame is more than one second ahead, the reader jumps to the first I picture at or after one second
    before the due frame, but only once it has passed two I pictures and never found them more than a second apart.
    Otherwise it decodes through, skipping B pictures as above.
- Only the shown frame is converted to RGBA (BT.601, integer arithmetic so every system gives the same pixels) and
  uploaded with `Texture.SetPixels` into the movie's one texture, created at `OpenMovie`.
- **Speed gate (first task after the decoder works):** measured in a Release build on the development machine with
  a clip made for the purpose and not committed: 640x480, 25 frames a second, 10 seconds, FFmpeg's `testsrc2` with
  added noise, 2 Mbit/s, a group of 12 pictures with 2 B pictures between references. Two numbers go in the report:
  (a) decoding every picture in stream order and converting every frame must average under 4 ms a frame;
  (b) the slowest single catch-up (`Advance` to a time 0.99 s ahead, then to 5 s ahead) must stay under 20 ms.
  If either fails, work stops and the threading choice goes back to the owner (designer's call on both limits).

## Memory bounds

- Width and height must each be 16 to 2048 and no more than `Texture.MaxSize`; otherwise `OpenMovie` returns 0.
- Per movie: three decoded frames (1.5 bytes a pixel each), one RGBA frame (4 bytes a pixel), one coded-picture
  buffer capped at 2 MB (a picture larger than that ends the movie), two file buffers of 64 KB. Worst case about
  38 MB at 2048x2048; about 2.6 MB at 640x480.
- The sound reader keeps at most one program-stream packet (up to 64 KB) beyond what the music stream already holds.
- At most 64 movies are open at once in a run; `OpenMovie` returns 0 beyond that (designer's call).

## Untrusted files

- `OpenMovie` accepts a file only if, within its first 1 MB, it finds a program-stream pack header or a video
  sequence header, then a sequence header with a legal size, a legal frame-rate code and no MPEG-2 sequence
  extension, and the first picture decodes. Anything else: 0.
- All decoding is ordinary bounds-checked C#. Sizes of arrays come only from the validated header. Every loop over
  the stream either consumes at least one byte or ends.
- Any failure while playing (end of data inside a picture, an invalid code, an index out of range, an I/O error)
  ends the movie quietly: `DrawMovie` returns 0 from then on. The run never fails because of a movie's content.
- One `DrawMovie` call reads each byte of the file at most once, so its work is bounded by the file size; the
  catch-up rule keeps the usual case to a few pictures.
- Tests: every truncation length of a small clip; a few thousand seeded random corruptions; headers claiming huge
  sizes; a file of start codes only. Each must return 0 or stop, within a time limit, without large allocations.

## Known limits (to be stated in `docs/blitz-differences.md`)

- Bolt plays MPEG-1 `.mpg` only; Blitz3D plays what the machine's DirectShow decodes. How to convert a movie with
  FFmpeg is shown (`-c:v mpeg1video -c:a mp2 -f mpeg`).
- Time stamps in the stream are ignored: frame `n` is shown at `n / rate`, and sound starts with the first frame.
  A file whose sound is deliberately offset from its picture plays with that offset lost.
- Picture and sound each follow their own clock (the host's clock and the sound card's). Over a cutscene the
  difference stays far below a frame; nothing resynchronises them.
- Pixel aspect ratio is ignored; the program chooses the rectangle.

## Testing

- **Clips.** Tiny silent and non-silent clips are made once with FFmpeg's built-in test sources (no third-party
  content, nothing downloaded) by a script kept in the repository, and committed (a few KB each). FFmpeg 9.1 is already installed on the
  development machine and has the `mpeg1video` and `mp2` encoders, so nothing is installed for this:
  I-only; I/P/B at 25 and 30 frames a second; one with MP2 sound; one odd size (not a multiple of 16); one bare
  video stream. FFmpeg is not needed to run tests.
- **Decoder.** Selected frames of each clip against reference frames produced by FFmpeg at clip-making time, with a
  small per-channel tolerance (inverse transforms differ slightly between decoders); exact equality between Bolt's
  own runs on all three systems.
- **Player.** With times passed in by hand: frame due at given times, skipping, the one-second jump, end of movie.
- **Commands** (display tests on `WindowHost` through `GraphicsRun` with the movie clock set by hand; tests that
  need no display on `TestHost` with its manual `Clock`; null audio backend): open and sizes; 0 for missing, wrong-format and
  broken files; default and given rectangles; `Origin` and `Viewport` not applied; drawing into an image buffer;
  `DrawMovie`'s result and `MoviePlaying` at the end; close, close twice, use after close; movies closed by
  `Graphics`; sound channel started, muted under `Mute`, stopped by `CloseMovie`; silent movie with no free voice.
- **Picture test.** A known frame of a clip drawn at a known rectangle, compared with a stored picture.
- **Sample.** `samples/blitz/movie.bb` with its own generated clip under `samples/blitz/media`, added to the demo
  tests.

## Documents

- `docs/blitz-differences.md`: a short "Movies" section (formats, limits above); movies removed from "Not
  implemented"; the new error in the errors table. Edits kept small: other sessions edit this file too.
- `docs/third-party.md`: a "Ported code" entry for pl_mpeg (MIT, copyright Dominic Szablewski), its licence text
  kept at the head of the ported files.
- `docs/reports/command-coverage.md`: regenerated with the project's generator.
- `docs/reports/movies.md`: what was built, the measured decode times, what was not done.

## Needs the owner's OK

1. Downloading the source to port: `pl_mpeg.h`, from `github.com/phoboslab/pl_mpeg`, MIT, one text file of roughly
   150 KB (size not yet confirmed). It stays outside the repository; only Bolt's C# port is committed.
2. Optional: one silent test on the Blitz3D oracle with a silent MPEG-1 clip of ours, to learn three things the
   source does not settle: whether `DrawMovie` waits for the next frame when called faster than the frame rate,
   and what happens with `Viewport`/`Origin` set and with a rectangle partly off the screen. Without it, Bolt
   follows the source reading above.

## Left to the builder

- Names inside `Bolt.Video`, the exact shape of the audio entry point in `Bolt.Audio`, whether NLayer needs the
  audio stream to be seekable (verify by test; make it seekable to the start if so).
- The thresholds marked as designer's call may be tuned with a stated reason.
