# Command Reference Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every command in the catalog has a written help page, each implemented one with a complete example that compiles, browsable by category.

**Architecture:** Three small code tasks change the catalog's origin rule, add generated category pages and widen the page tests from Bolt's 53 commands to all commands, with a shrinking list of categories still to be written. Then the pages are written category by category from one shared writing brief; each batch removes its categories from the list. The last task empties the list and writes the report.

**Tech Stack:** C# / .NET 10, xUnit, `Bolt.Ide.Core` (help library, catalog), Markdown pages in `docs/help`.

**Spec:** `docs/superpowers/specs/2026-12-06-command-reference-design.md`

## Global Constraints

- Work only in this worktree. Nothing is pushed. Do not merge into `main`.
- Never read, run, move or change anything under `Original/`, `External/`, `My Code/`. Never fetch anything from the web.
- No text from Blitz3D's help, manual or samples. Writers do not open Blitz3D's help files at all.
- The compiler and engine are not changed by this plan (`src/` is read-only here). A command that misbehaves goes into the report's "Faults found".
- Every `dotnet` command runs with `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1`. A program run by hand uses `tools/Bolt.Cli` with `--mute`. Never kill or count processes by name; never move the mouse pointer.
- Pages: plain short sentences, British spelling, for a beginner. Sections in this order, each only when it has something to say: opening paragraph, `## Parameters`, `## Returns`, `## Things to know`, `## See also`, `## Example`. No level-1 heading, no signature.
- Counts are read from `CommandCatalog.Default`, never typed in, except where a test below pins one. Other sessions are adding commands; if the catalog changed after a merge, the tests say which pages are missing.
- Commits end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>` (a sub-agent may name its own model).
- Before each writing batch the controller reads the weekly allowance; at 80% used it stops after the current batch and asks the owner.

## Review Focus

- A page that states what real Blitz3D does where Bolt differs: the reviewer checks each "Things to know" item against the implementing method.
- An example that compiles but does not show the command (the command is called once with no visible result): the reviewer runs one example in five with `--mute` and reads the rest.
- A first sentence cut short by an abbreviation ("e.g. "): Task 3's test `FirstSentencesAreWhole`.
- An example loading a file that does not exist beside the help folder: Task 3's test `MediaPathsInCommandPagesExist`.
- A user's `help.css` or a missing `categories` folder must not break category pages: Task 2's test `CategoryPage_WithoutIntroductionFile`.

---

### Task 1: A command is Bolt's when Blitz3D does not have its name

**Files:**
- Modify: `tools/Bolt.Ide.Core/Catalog/CommandCatalog.cs`, `tools/Bolt.Ide.Core/Catalog/Categories.cs`
- Test: `tests/Bolt.Ide.Tests/Core/CommandCatalogTests.cs`, `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs`

**Interfaces:**
- Produces: `CommandInfo.Origin == CommandOrigin.Bolt` exactly when `CommandTable.Blitz3D.TryGet(name, out _)` is false. Category titles: `BodyCommands` → `"Physics 2D"`; `PhysicsCommands` and `JointCommands` → `"Physics 3D"`.

- [ ] **Step 1: Failing tests** in `CommandCatalogTests`: replace `Catalog_Has53BoltCommands` with `Catalog_BoltCommandsAreThoseBlitz3DLacks` (for every command, `Origin == Bolt` equals `!CommandTable.Blitz3D.TryGet(name)`; `Get("CreateBody").Origin == Bolt`; `Get("EntityBody").Origin == Bolt`; `Get("LightShadows").Origin == Bolt`; `Get("Cls").Origin == Blitz3D`) and add `Catalog_PhysicsCategories` (`Get("CreateBody").Category == "Physics 2D"`, `Get("EntityBody").Category == "Physics 3D"`, `Get("CreateHingeJoint").Category == "Physics 3D"`; no category is titled `Body`, `Joint` or `Physics`). `Bolt.Ide.Tests` may need `InternalsVisibleTo` already present for `CommandTable`; if `CommandTable` is not visible, compare against the names in the embedded resource `Bolt.Blitz.blitz3d-commands.txt` as `TableReturnsValue` does.
- [ ] **Step 2:** Run `dotnet test tests/Bolt.Ide.Tests --filter "FullyQualifiedName~CommandCatalogTests"`; the two new tests fail.
- [ ] **Step 3:** In `CommandCatalog.Build`, set the origin from the Blitz3D table, not from `bound.IsExtension`. Add the three titles to `Categories.fixedTitles`.
- [ ] **Step 4:** `HelpContentTests.BoltHasFiftyThreeCommands` and the other tests there that run over `BoltCommands` now see 113 commands and fail for the 60 without pages. Give `HelpContentTests` a static `PendingCategories` (a `HashSet<string>` of category titles whose pages are not written yet), start it with `"Physics 2D"` and `"Physics 3D"`, and make `BoltCommands` skip commands in pending categories. Rename the count test to `BoltHasOneHundredAndThirteenCommands` counting all Bolt commands (113), pending or not. In `docs/help/index.md` change nothing yet.
- [ ] **Step 5:** Run all of `tests/Bolt.Ide.Tests`; green. Commit: `Catalog: a command is Bolt's when Blitz3D lacks its name; physics categories`.

### Task 2: Category pages and the index

**Files:**
- Modify: `tools/Bolt.Ide.Core/Help/HelpLibrary.cs`, `tools/Bolt.Ide/Help/MarkdownView.cs` (the `Crumbs` line), `docs/help/index.md`
- Create: `docs/help/categories/` (one introduction file per category, see step 4)
- Test: `tests/Bolt.Ide.Tests/Core/HelpLibraryTests.cs`, `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs`, `tests/Bolt.Ide.Tests/Ui/HelpTests.cs`

**Interfaces:**
- Produces:
  - `public static string HelpLibrary.CategorySlug(string title)`: lower case, each run of characters other than letters and digits becomes one `-`, trimmed (`"3D world"` → `"3d-world"`, `"Not implemented"` → `"not-implemented"`).
  - `public string HelpLibrary.PageIdForCategory(string title)` → `"category:" + CategorySlug(title)`.
  - `HelpLibrary.Get("category:<slug>")` returns a page titled with the category's title, `Category == null`, `Origin == None`, whose blocks are: the blocks of `docs/help/categories/<slug>.md` if that file exists, then one unordered list with an item per command of the category in catalog order: a `LinkRun(name, "command:" + name)` followed by `": " + FirstSentence(name)` when the command has a written page. An unknown slug gives the "Not found" page.
  - `HelpLibrary.Resolve(from, "category:<slug>")` → `HelpTargetKind.Page` with the id `category:<slug>` when the slug is a category's, else `Missing`. Case of the slug is ignored.
  - Files under `docs/help/categories/` are not pages: not in `AllPageIds`, not in `Search`, and `Get("categories/<slug>")` is "Not found". `Search` gains one candidate per category (title, `category:<slug>`).
  - `HelpPage` keeps `Category` as the title; `MarkdownView.Crumbs` makes the category a link to `PageIdForCategory(category)` (the word "Help" stays a link to `index`).
  - A command without a written page (`Generate`): "Not implemented yet." when it applies, then one paragraph linking to its category page. No list of neighbours.

- [ ] **Step 1: Failing tests** in `HelpLibraryTests`: `CategorySlug_Examples` (the two above and `"Camera effects"` → `"camera-effects"`); `CategoryPage_ListsEveryCommandOfTheCategory` (for `"Maths"`: title `Maths`, links equal the category's command names in order); `CategoryPage_ShowsIntroductionThenList` (temporary help folder with `categories/maths.md` holding one paragraph: it is the first block); `CategoryPage_WithoutIntroductionFile` (no `categories` folder: the list alone, no exception); `CategoryPage_UnknownSlug_IsNotFound`; `Resolve_CategoryLink` (`category:3D-World` resolves to `category:3d-world`; `category:nope` is `Missing`); `IntroductionFilesAreNotPages`; `Search_FindsCategory` (`"camera eff"` finds `category:camera-effects`). Replace `GeneratedPage_ForCommandWithoutFile`'s neighbour-list assertions with: the page's only link targets its category page. In `Ui/HelpTests`: the category line of `command:AddCameraEffect` contains a link whose target is `category:camera-effects`.
- [ ] **Step 2:** Run them; they fail.
- [ ] **Step 3:** Implement the interface above.
- [ ] **Step 4:** Write `docs/help/categories/<slug>.md` for every category in `CommandCatalog.Default.Categories`: two to four sentences on what the commands of the category are for and in what order a beginner meets them. No heading. For `not-implemented`: what the group is and that such a call does not compile. For the six categories of Bolt's first 53 commands, reuse the paragraphs that stand under their headings in `index.md` today.
- [ ] **Step 5:** Rewrite the section "Bolt's own commands" of `docs/help/index.md` as `## Commands by category`: one sentence, then a list with one item per category, `[Title](category:<slug>): one line.`, the lines of Bolt's own categories ending "(Bolt's own)". State the count of Bolt's commands as 113. In `HelpContentTests` replace `IndexLinksEveryLanguagePageAndBoltCommand` by `IndexLinksEveryLanguagePageAndCategory` and `IndexHasOneSectionPerCategoryOfBoltsCommands` by `EveryCategoryHasAnIntroduction` (a file per slug, non-empty, no heading, and no file for a slug that is no category).
- [ ] **Step 6:** Run all of `tests/Bolt.Ide.Tests`; green. Commit: `Help: a page per category, linked from the index and from each command page`.

### Task 3: Page rules for every command

**Files:**
- Test: `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs`
- Create: `docs/superpowers/plans/2026-12-06-command-reference-writing-brief.md`

**Interfaces:**
- Consumes: `PendingCategories` from Task 1.
- Produces: the rules below run over `WrittenCommands` = every catalog command whose category is not pending, plus every command of a pending category whose page file already exists. `PendingCategories` starts as every category except the six of Bolt's first 53 commands (Camera effects, Placement, Platform, Render, Shadow, Surface). Each later task removes its categories. The writing brief is what every writer and reviewer of Tasks 4 to 6 reads.

- [ ] **Step 1:** Change the tests to run over `WrittenCommands` and add the new rules. Names and assertions:
  - `EveryWrittenCommandHasAPage`: a file for each; no file whose name is not a command; no file for a command in a pending category is required, but one that exists is checked.
  - `CommandPagesHaveNoTitleOrSignature`, `CommandPagesNameTheirParameters`, `CommandPageSectionsAreInOrder`: as today, over `WrittenCommands`; `Returns` is required exactly when `ReturnsValue` only for implemented commands; `Parameters` is optional on a not-implemented page.
  - `ImplementedCommandPagesHaveAnExample`: at least one fenced block whose first info word is `bb`, standing after a heading `Example`.
  - `NotImplementedPagesSaySo`: contains the sentence `Bolt does not have this command.`; no `bb` block.
  - `EveryBbBlockOnACommandPageCompiles`: every `bb` block of a command page, `run` or not, through `CompileCheck.Check` as a file `samples/blitz/tutorials/help-block.bb` (so `../media/…` resolves as it does for the Run button); the failure names page and block.
  - `MediaPathsInCommandPagesExist`: every quoted string in a `bb` block that starts with `../` names an existing file under `samples/blitz`; no quoted string ends in a media extension (`.png .bmp .jpg .tga .wav .ogg .mp3 .b3d .x .3ds .md2 .ttf`) without starting with `../media/` or `../sprites/`, unless the block itself creates the file (the string also follows a `Save` or `Write` command in the block) .
  - `RunnableBlocksOpenNoLargeWindowAndPlayNoSound`: command pages 640 x 480 at most and `Graphics3D` allowed; tutorials and other pages as today; no `Sound` or `Music` in any `run` block.
  - `SeeAlsoNamesCommands`: `See also` is required; every item is one code span naming an existing command other than the page's own; two to six items (one to six on a not-implemented page, where the section is optional).
  - `FirstSentencesAreWhole`: `library.FirstSentence(name)` is not null, ends with `.`, is at least 20 characters, does not start with the command's name, and the page's first paragraph contains none of `e.g.`, `i.e.`, `etc.`.
  - `PendingCategoriesAreRealAndShrinking`: every entry is a catalog category.
- [ ] **Step 2:** Run. The 53 existing pages fail the example, see-also and compile rules: that is expected. Put the six Bolt categories into `PendingCategories` too for now, so the suite is green with nothing written under the new rules; Task 4 takes them out.
- [ ] **Step 3:** Write the writing brief. It holds, in this order: who the reader is; the page shape with one whole model page (write a fresh one for `Rect`, checked by the tests by temporarily un-pending `Draw` locally, then delete the page again or keep it for Task 5's first batch); the rules of the spec's section "The page" and "A page for a command that is not implemented", word for word in meaning; where facts come from (the spec's list, with the paths); how to check a doubt (`dotnet run --project tools/Bolt.Cli -- <file> --mute`, files kept in the scratch folder the controller names); what never to do (the Global Constraints above); the media files that exist (list `samples/blitz/media` and `samples/blitz/sprites`); the report each writer leaves (pages written, statements they could not confirm, faults found with a program that shows each); the reviewer's checklist (every "Things to know" item traced to code; copied or hollow text; one example in five run; first sentence reads well alone in a completion list).
- [ ] **Step 4:** Run all of `tests/Bolt.Ide.Tests`; green. Commit: `Help tests: page rules for every command; writing brief`.

### Task 4: The 53 existing pages under the new rules

**Files:**
- Modify: `docs/help/commands/*.md` for the six Bolt categories; `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs` (remove the six from `PendingCategories`)

- [ ] **Step 1:** Remove the six categories from `PendingCategories`; run `HelpContentTests`; note the failures.
- [ ] **Step 2:** For each page: keep its prose where it is right, bring it under the brief's rules, and replace its example by a complete runnable program (the three pages without one get one). `EffectTexture`'s example uses a file from `samples/blitz/media`.
- [ ] **Step 3:** Run `HelpContentTests`; green. Run five of the examples with `--mute`. Commit: `Help: Bolt's first 53 command pages get complete examples`.

### Task 5: The pages, batch by batch

Each row is one task with its own writer, its own review and its own commit. The steps are the same for every row.

| Batch | Categories | Pages (about) |
|---|---|---|
| 5.1 | Draw, Text, Console | 19 |
| 5.2 | Graphics (first half by name) | 21 |
| 5.3 | Graphics (second half) | 20 |
| 5.4 | Image (first half) | 16 |
| 5.5 | Image (second half) | 16 |
| 5.6 | Pixel | 12 |
| 5.7 | Input (first half) | 21 |
| 5.8 | Input (second half) | 20 |
| 5.9 | Maths | 17 |
| 5.10 | String | 18 |
| 5.11 | System | 13 |
| 5.12 | Bank | 13 |
| 5.13 | File | 17 |
| 5.14 | Stream | 17 |
| 5.15 | Audio | 19 |
| 5.16 | Entity (first half) | 24 |
| 5.17 | Entity (second half) | 23 |
| 5.18 | Mesh (first half) | 23 |
| 5.19 | Mesh (second half) | 23 |
| 5.20 | Camera, Light | 16 |
| 5.21 | Brush | 11 |
| 5.22 | Texture | 18 |
| 5.23 | 3D world | 21 |
| 5.24 | Animation, Md2, Loading | 18 |
| 5.25 | Collision | 20 |
| 5.26 | Pick | 15 |
| 5.27 | Sprite, Terrain | 18 |
| 5.28 | Physics 2D (first half) | 19 |
| 5.29 | Physics 2D (second half) | 19 |
| 5.30 | Physics 3D | 22 |

A category split in two leaves `PendingCategories` when its second half is done. The first half is still checked meanwhile, because `WrittenCommands` also includes any command of a pending category whose page file exists (Task 3 builds it so).

**Files (each batch):**
- Create: `docs/help/commands/<Name>.md` for every command of the batch
- Modify: `docs/help/categories/<slug>.md` (only if the introduction is wrong), `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs` (`PendingCategories`)

- [ ] **Step 1:** List the batch's commands from the catalog (a category's commands ordered by name; a half is the first or second half of that list).
- [ ] **Step 2:** Read the writing brief, then the implementing class of the category in `src/Bolt.Blitz/Runtime/Commands/` with its XML comments, the tests of those commands, and the category's part of `docs/blitz-differences.md`.
- [ ] **Step 3:** Write the pages.
- [ ] **Step 4:** Remove a finished category from `PendingCategories`. Run `dotnet test tests/Bolt.Ide.Tests --filter "FullyQualifiedName~HelpContentTests|FullyQualifiedName~HelpLibraryTests"`; green.
- [ ] **Step 5:** Run at least one example in five with `--mute` and look at what it does; fix what does not show its command.
- [ ] **Step 6:** Write the batch report (the brief says what it holds). Commit: `Help: pages for <categories>`.

### Task 6: The commands Bolt does not have

**Files:**
- Create: `docs/help/commands/<Name>.md` for every command whose category is "Not implemented"
- Modify: `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs`

- [ ] **Step 1:** List them from the catalog (48 on 2026-12-06; other sessions may have implemented some since, and those then belong to their category's rules and get a full page).
- [ ] **Step 2:** Write each page as the brief's "not implemented" shape. What the command is for is written from general knowledge of the command's name, signature and family (network, movies, DLL calls, BSP maps, and so on) and from `docs/reports/command-coverage.md`; "what to use instead" only where Bolt has something.
- [ ] **Step 3:** Remove "Not implemented" from `PendingCategories`; it is now empty. Replace `PendingCategories` and its uses by nothing: `WrittenCommands` is every command. Run all of `tests/Bolt.Ide.Tests`; green. Commit: `Help: pages for the commands Bolt does not have; every command has a page`.

### Task 7: Guide and report

**Files:**
- Modify: `docs/ide.md` ("What F1 shows", "Where a command's page comes from", "A command page", and a new "A category's introduction"), `README.md` (one line on the reference)
- Create: `docs/reports/command-reference.md`

- [ ] **Step 1:** Bring the guide up to date with Tasks 1 to 3 (origin rule, category pages, page rules, the `../media/` rule for examples).
- [ ] **Step 2:** Write the report: pages per category, how many examples have a Run button and how many do not and why, "Faults found" gathered from every batch report with the program that shows each, statements writers could not confirm, what was not checked (examples are compiled by tests, run only by sample; nothing seen on Mac or Linux).
- [ ] **Step 3:** `dotnet build` (0 warnings) and all of `tests/Bolt.Ide.Tests`; green. Commit: `Command reference: guide and report`.
