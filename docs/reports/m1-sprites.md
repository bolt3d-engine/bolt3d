# Sprite batching baseline (Task D5b)

**Nothing was optimised in this task, by design.** Blitz images use deliberately naive batching (the owner's direction: simple now, a clear place to improve later). This report records where that stands today and lists what could be improved later. No file under `src/` was changed.

## The short version

- Drawing 10,000 sprites of one image takes about **0.8 ms** a frame from a Blitz program, which is **1.18x** the same loop written straight against the engine (0.66 ms). Naive batching is working: the 10,000 sprites go to the GPU in 3 batches (the batch buffer holds 4,096 quads).
- The expensive case is **many different images**: 10,000 sprites cycling through 64 images take about **4.4 ms**, five times slower than one image, because every sprite starts a new batch (10,001 draw calls). The Blitz layer adds almost nothing there (1.05x); the cost is in the engine, and it is the same cost a C# program has.
- Frames of one `LoadAnimImage` sheet batch as well as one image does (4 calls for 10,000 sprites, 0.73 ms). Sheets are the cheap way to draw many different pictures today.
- A game-like frame (tiled background, 5,000 sprites from 8 images, 500 rectangles, 200 texts) takes about **2.1 ms**, 1.07x the engine. Almost all of it is the 4,370 batches that come from picking one of 8 images at random for each sprite.
- Nothing measured looks broken. One thing is unexplained and is listed under "Open question" below.

## Machine and method

- Intel Core Ultra 9 275HX (24 logical CPUs), NVIDIA GeForce RTX 5070 Ti Laptop GPU (the display also has Intel graphics; the window ran on the default adapter, which was not checked), Windows 11 (10.0.26300), .NET 10.0.6. **The tool was a Release build** (it prints which kind it is; a Debug build prints "numbers invalid"). Process priority High, pinned to logical CPU 12 as in the speed report.
- Each case is a Blitz program compiled in **release mode** (`BlitzRunOptions.Debug = false`), `Graphics 1280,720,0,2`, drawing every frame with `Cls`, the sprites, then `Flip False` (no pacing, vertical sync off). 60 warm-up frames, then 300 measured frames, then `End`.
- **Time per frame is taken on the host, not with `MilliSecs()`.** `MilliSecs()` has 1 ms resolution, which is as large as the whole frame here. The programs call small probe commands (defined in the bench tool) that read a high resolution timer just before each `Flip`. A frame's time is the gap between two such readings, so it includes `Cls`, the drawing, sending the last batch to the GPU, the present and the window's event handling. The table shows the **median** of the 300 frames. (The Blitz programs also print `MilliSecs()` over all 300 frames: it matches the "mean" figures below.)
- Draw calls (batches) and quads per frame come from the engine's own `Frame.DrawCalls` and `Frame.QuadsDrawn`, read just before `Flip`. The bench tool can reach the open frame because `Bolt.Blitz` already shares its internals with `BlitzBench`; no change to `src/` was needed.
- The **engine-direct baseline** is C# in the same tool: a real `Window` at the same size, a 1280x720 render target drawn into with `Frame.DrawTexture` (the same two-step as the Blitz display: draw into a surface, then draw that surface to the window each frame), the same warm-up and frame counts, the same timer. Sprite positions use the same ranges but not the same numbers (Blitz's `Rnd` is its own generator).
- The images are small BMP files the tool generates into a temporary directory at run time (coloured discs on black, black as the mask) and deletes afterwards. Nothing binary is committed.
- Run it with `dotnet run -c Release --project tools/BlitzBench -- --sprites --cpu 12`. It opens a window for about 2 seconds per program and takes 10 seconds in all.
- **Three full runs** were made. Numbers below are the median of the three runs.

## Results

| Case | Blitz ms/frame | Engine-direct ms/frame | Ratio | Draw calls (Blitz / engine) | Quads (Blitz / engine) |
|---|---:|---:|---:|---:|---:|
| 1. 10,000 `DrawImage` of one 32x32 image | 0.78 | 0.66 | 1.18 | 4 / 3 | 10,001 / 10,000 |
| 2. 10,000 `DrawImage` cycling through 64 images | 4.36 | 4.17 | 1.05 | 10,001 / 10,000 | 10,001 / 10,000 |
| 3. 10,000 `DrawImage` of frames of one `LoadAnimImage` sheet (64 frames) | 0.73 | 0.52 | 1.41 | 4 / 3 | 10,001 / 10,000 |
| 4. Game-like frame (see below) | 2.11 | 1.98 | 1.07 | 4,370 / 4,397 | 7,915 / 7,740 |

Case 1 in **debug compile mode** (information only): 0.68 ms a frame, with the same 4 calls and 10,001 quads. That is not slower than release mode here (the difference is inside the run-to-run noise): debug mode adds a little work to each statement, and next to a draw call that is too small to see.

Notes on reading the table:

- The extra call and quad on the Blitz side in cases 1 to 3 is `Cls`, which the engine-direct loop does with the device's clear instead of a quad.
- The three runs of each Blitz figure: case 1 0.76 / 0.78 / 1.09; case 2 4.10 / 4.73 / 4.36; case 3 0.68 / 0.73 / 0.73; case 4 2.03 / 2.17 / 2.11. Case 1 is the least steady (the middle run is the one the table shows).
- Case 4 is: `TileBlock` of a 64x64 image (240 tiles), 5,000 `DrawImage` each taking one of 8 images **at random**, 500 filled `Rect`s, 200 `Text` calls of "Score 12345", in that order. The engine side uses `DrawTexture`, `DrawRectangle` and the engine's default font, whose glyph count differs a little (hence 7,915 against 7,740 quads); the text is therefore not an exact like-for-like.
- **Medians against means.** These frames are very short (under a millisecond for cases 1 and 3), the GPU works behind the program's back, and a median hides the occasional long frame. Over the 300 frames the means (runs 2 and 3) were: case 1 Blitz 1.2-1.9 ms, engine 0.8-1.0 ms; case 2 Blitz 5.4-5.8, engine 4.5-4.7; case 3 Blitz 1.0-1.4, engine 0.6; case 4 Blitz 2.6-2.8, engine 2.1-2.2. So a sustained rate is somewhat slower than the medians in the cheap cases, and Blitz's mean sits further above the engine's than its median does. The medians are the figure the brief asked for; the means are here so nobody reads 0.78 ms as a promise.

### What the CPU spent in the draw loop

The probe also times only the drawing loop (after `Cls`, up to the flush). This is the CPU cost of issuing the calls, without waiting for the GPU:

| Case | Blitz loop ms | Engine loop ms | Blitz ns per draw | Engine ns per draw |
|---|---:|---:|---:|---:|
| 1 | 0.46 | 0.39 | 46 | 39 |
| 2 | 3.98 | 3.71 | 398 | 371 |
| 3 | 0.44 | 0.26 | 44 | 26 |

So the **Blitz layer adds roughly 7 nanoseconds per `DrawImage`** over a direct `DrawTexture` in case 1 (about 15%), and **roughly 18 ns in case 3**. Both include a few calls' worth of noise (case 1 had one run at 0.83 ms). In case 3 the extra is probably the frame bounds check and the source rectangle for a sheet frame; that was not profiled. For scale: one draw call in case 2 costs about 370 ns in the engine, 50 times the Blitz layer's share.

## What breaks batches today

The engine's batcher keeps adding quads to the current batch and sends it to the GPU when something changes. These are the things that change it, and how each case meets them:

- **A different texture.** Every Blitz image is one texture (all frames of a sheet share one), so drawing image A, then image B, starts a new batch.
- **A different blend mode.** `DrawImage` blends, `DrawBlock` does not, so alternating the two on one image splits batches.
- **Any other kind of drawing in between.** Rectangles, ovals, lines and `Plot` use the engine's white texture; text uses the font's texture. A fill or a `Text` between two sprites ends the sprite batch, and the next sprite starts another.
- **Changing the drawing target** (`SetBuffer` to an image and back), and the **re-bake** of an image that was drawn into (it sends what is pending first, so the old pixels are not used).
- **The batch buffer filling.** It holds 4,096 quads, then sends and starts again.

Case by case:

1. **One image.** Nothing in the loop changes the texture, so the only breaks are the buffer filling: 10,000 quads is 3 batches, plus the `Cls` quad's own batch (it uses the white texture) = 4 calls.
2. **64 images in turn.** Every sprite is a different texture from the one before: 10,000 batches, plus `Cls`. The buffer-fill limit never matters.
3. **Frames of one sheet.** All frames are rectangles of the same texture, so it is as good as case 1: 4 calls. The cost of a different picture here is only a different source rectangle.
4. **Game-like frame.** 4,370 calls: one for `Cls`, one for the tiles (one texture, 240 quads), about 4,365 for the sprites (each sprite picks one of 8 images at random, so the next sprite has the same image only one time in eight), and one each for the rectangles and the text. If the 500 rectangles or the 200 texts were drawn between the sprites (a HUD drawn in the middle of the frame, say) each would split the sprite batch again. Here they come after the sprites, which is the friendliest order.

## Improvements for later, ranked

None of these is implemented. The gains are rough estimates from the numbers above (one draw call is about 0.37 microseconds of CPU in the engine, with the GPU mostly keeping up at these sizes); they have not been tried.

1. **Draw sprites of a few images from one texture: an atlas for small loaded images.** Pack the small images a program loads into shared textures so that different images are different source rectangles of one texture, the way frames of a sheet already are. This is the big one: case 2 would go from about 4.4 ms to about the case 3 figure, **0.7 ms (roughly 80% less, 6x faster)**, and case 4's 4,370 calls would fall to a handful, taking its frame from about 2.1 ms to **roughly 0.6 ms (about 70% less)**. What it takes: a packer at `LoadImage`/`CreateImage` time (images are different sizes and are sometimes drawn into, which means a drawn-into image must leave the atlas or write into it), the bake and mask logic made to work on a sub-rectangle, and a policy for when a full atlas starts another. It is the largest piece of work on the list and it changes where an image's pixels live.
2. **Not recommended: sort sprites by image inside a frame.** Not possible while Blitz draws in call order and later draws cover earlier ones, and so it is not recommended; it is listed to say why not. A safe version exists only for runs of sprites that do not overlap, which cannot be known cheaply.
3. **Reduce the per-call work in the Blitz layer.** Today a `DrawImage` looks up the image by handle, checks the frame number, clips the rectangle, checks whether the frame needs baking, and queues one quad: about 46 ns, 7 to 18 ns more than the engine alone. Caching the resolved image on its handle (or a one-entry cache of the last image used) and skipping the bake check when nothing changed could take back **perhaps 3 to 8 ns per draw: under 1% of case 1's frame, under 0.1 ms even at 10,000 draws**. Worth doing only if a profile shows it matters after the atlas work.
4. **Grow the batch buffer instead of flushing at 4,096 quads.** Case 1 would go from 4 calls to 2, saving three draw calls of the 0.37 microsecond kind: **about 1 to 2 microseconds a frame, nothing measurable**. A larger buffer helps a program that draws many thousands of quads of one texture with a memory cost per window; it does not help any of the four cases. Low priority.
5. **Clipping on the CPU instead of the scissor.** Already how it works: `DrawImage` clips the rectangle against the viewport on the CPU (a port of Blitz3D's own blit logic) and never sets a scissor, so a clipped sprite never splits a batch. Nothing to gain here; it is recorded so nobody builds it twice. (`Viewport` is the one thing a program changes that is applied as a scissor elsewhere; no case here uses it.)
6. **Draw text and rectangles in a way that does not split sprite batches** (for instance, a shared texture holding the font glyphs and a white pixel next to the sprites, so a rectangle and a letter can join a sprite batch). Case 4 has only 2 of its 4,370 calls from them, so the gain there is nothing; it matters for games that interleave a HUD with sprites. It follows from the atlas work (item 1), since the same texture could hold both.

## Open question (not proven to be a defect)

In case 1 the Blitz run's mean frame time (1.2 to 1.9 ms) was well above its median (0.78 ms) and above the engine-direct mean (0.8 to 1.0 ms), and the same shape shows in case 3. The CPU time of the draw loop itself was steady, so the extra time is somewhere in the present (`Flip`) or the host's event pump, or the GPU queue filling when frames are this cheap. It was not diagnosed: the task allowed three runs and no change to `src/`. It is not a flush per image (case 1 has 4 draw calls) and not a pixel readback per frame (the frame time would be several milliseconds higher and the loop time would show it). It deserves a look with a profiler if a later task cares about the cost of `Flip`.

## The regression guard

The guard the images task added is `A_hundred_draws_of_one_image_or_of_one_sheets_frames_are_one_batch` in `tests/Bolt.Blitz.SmokeTests/ImageTests.cs`. It checks that 100 `DrawImage` calls of one image, 100 of the frames of one sheet, and 100 `DrawBlock` calls each make exactly one draw call, through the engine counter. Nothing was added in this task.
