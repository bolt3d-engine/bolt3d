# Linux and macOS pass

First run of Bolt's tests off Windows, 2026-12-03. Machines: `fedora` (Fedora, x64, Wayland desktop on a 3840x2160
display at scale 2, .NET SDK 10.0.404) and `mac` (macOS, ARM64, .NET SDK 10.0.203). Starting point: `main` 9ae95bf.
Windows results are unchanged by everything below.

## Windowless projects

`Bolt.Tests`, `Bolt.Audio.Tests` and `Bolt.Blitz.Tests` now pass on both machines (1384 + 217 + 2378 passed; the
skips are the same opt-in tests as on Windows, plus the tests that need real Blitz3D's media).

| Test | Where | Cause | What was done |
|---|---|---|---|
| `FileCommandsTests`: `CreateDir_makes_one_level…`, `DeleteDir_removes_empty…`, `ChangeDir_moves_the_run_only…`, `ReadDir_and_NextFile…`, `ReadDir_lists_the_three_entries…` | both | The test built its own paths with `\` (`P("sub\\f")`), which is one file name off Windows. The commands were right. | Test helper `P` accepts `\`. |
| `FileCommandsTests.Unopenable_names_open_as_0` | both | `WriteFile "a?b"` made a file: `?` is an ordinary character off Windows. | Engine: names with characters Windows refuses are refused everywhere (documented). |
| `FileCommandsTests.DeleteFile_deletes_files_only_and_not_open_ones` | both | Unix deletes a file that is open. | Engine: `DeleteFile` leaves a file the run has open (documented). |
| `FileCommandsTests.Writing_to_a_file_that_cannot_be_written_does_not_throw` | both | Unix deletes a read-only file (the directory decides); the test then could not find it. | Engine: `DeleteFile` leaves a read-only file, as Windows does (documented). |
| `AnimatorTests` x3 (`…as_on_Blitz3D`) | both | Last-digit differences: 6.46443 recorded, 6.464436 here (prints 6.46444). `MathF.Sin/Cos/Atan2` come from glibc and Apple's libm instead of the Windows C runtime. | Off Windows x64 every recorded number gets the tolerance the test already gives its `~` values (`ReferenceMaths`). Windows stays exact. |
| `EntityTests.AlignToVector_of_a_rotated_entity` (al3), `EntityTests.Turn_move_and_delta_at_pitch_90` | mac | The same on ARM64: -18.435 recorded, -18.43495 here; -180 recorded, 180 here. | The same. |
| `CollideLoopTests.S13_ten_hits_in_one_update…` | mac | The same, magnified by ten collisions in a row: at most 0.382757 recorded against 0.3827482 (2.4e-5). | The same (tolerance 1e-4, as for its `~` values). |
| `Music_whose_queue_can_no_longer_be_asked_about_ends_and_lets_its_file_go` | both | The test proved "the decoder holds the file" by a delete that must fail; Unix deletes open files. The engine was right. | The test (and two more that passed without checking anything off Windows) now asks by opening the file for itself alone, which fails on every system while the decoder holds it. Windows also keeps the delete check. |
| `XLoaderTests.Material_textures_go_through_the_world_texture_filters`; also `XLoaderTests`/`Loader3dsTests.A_corpus_model_loads_as_on_Blitz3D` (5 models: "surfaces 3" recorded, 1 here) | fedora | A model file names `MASKED_skin.png`, the file is `masked_skin.png`: not found where case counts, so the surfaces lost their textures and merged. Known work, listed in `blitz-differences.md`. | Engine: `FileNames.MatchExistingCase` (moved from the Blitz layer into the engine) is used for model textures and `Include` files too. |
| `Loader3dsTests.Every_3ds_file_of_the_samples…` | fedora | The test searched `*.3ds`; the files are `.3DS`. | The test's search (and the `.wav`, `.md2`, `.bb` corpus searches) ignores case. |
| `OracleTests.TheSameFileIncludedTwiceIsCheckedAndBlitzIncludesItOnce` | fedora | The oracle's safety check reads the supplied files as the file system has them; `Include "OK.bb"` for `ok.bb` exists only where case does not count. The oracle itself runs only on Windows. | The test expects "not among the supplied files" where case counts and the old result elsewhere. |

New behaviour, decided here and written in `docs/blitz-differences.md` ("File names on Linux and macOS"): either
separator, any case (as written first, then the first match by character code), drive letters dropped
(`C:\games\a.png` is `/games/a.png`), characters Windows refuses are refused, `DeleteFile` keeps Windows' refusals for
the run's own open files and read-only files. Tests: `FileCommandsTests.A_drive_letter_is_dropped_where_there_are_no_drives`,
`A_name_in_another_case_finds_the_file_and_the_first_in_name_order_when_there_are_two`.

Note: the corpus tests run on both machines (the tests fetch the corpus once into each machine's own data folder).
`mac`'s file system ignores case, so the name-case failures showed only on `fedora`.
