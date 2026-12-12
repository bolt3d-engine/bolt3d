# Dustline: a micro colony-economy game — design

Working title "Dustline" (my call; easy to change). A small strategy/economy game for Bolt (Blitz3D BASIC),
built around Kenney's **Space Kit** (CC0, 150 models).

## Intent

A rocket lands on a barren planet every day. It brings colonists and takes away whatever resources you have
loaded onto it. You lay monorail lines from the landing pad to outposts near resource deposits, send colonists out
to work, and haul cargo back before the rocket leaves. Selling cargo earns money. Every colonist costs a daily wage.
Grow too slowly and you miss the target; take in more people than you can put to work and wages push you into debt.

The fun is a **gamble repeated every day**: each colonist is a cost first and a gain only once they are housed,
delivered and producing. A session is one random map, about 20–40 minutes.

## Goals

- One random map per game, a clear target, a clear way to lose.
- A loop that is easy to read: people go out by monorail, cargo comes back, the rocket pays.
- Shows the Space Kit models well in 3D.
- A finished small game as AGENTS.md defines one: menu, settings, pause, win/lose screens, credits, saved settings
  and best result.

## Non-goals (v1)

- Hand-made scenarios or campaigns (may come later, once the loop is proven fun).
- Rovers or road vehicles. Monorail only.
- Laying track tile by tile, signals, train collisions.
- Saving a game in progress.
- Multiplayer.

## Anti-goals

- Not a lookalike of any existing transport game: no borrowed names, screen layouts or look.
- No fiddly micromanagement. The player decides *where to expand and how many to take in*; individual colonists
  and cargo units move on their own.
- The player must never lose without understanding why: every departure of colonists, every payday and every
  shortfall is shown on screen with its reason.

## Constraints

- Bolt / Blitz3D BASIC, run with `bolt run`. Always a window; fixed mode list (default 1280x720).
- Assets: Kenney Space Kit (CC0). Audio from a CC0 Kenney sound pack if used. Everything credited in `CREDITS.md`
  and on a credits screen anyway.
- Lives in `samples/blitz/games/dustline/` like the other games: `main.bb`, `src/*.bb`, `media/`, `CREDITS.md`, `README.md`.
- Must be verifiable without watching: an `-- autotest` mode (see Testing).

## Approaches considered

| Approach | Trade-off | Decision |
|---|---|---|
| **A. 3D tile grid with the Kenney models**, tilted camera (pan, zoom, rotate in 90° steps), click to build | Grid keeps building, pathfinding and map generation simple; shows the 3D models | **Chosen** |
| B. Flat 2D, models rendered to images at load | Slightly easier UI and picking; looks flat, wastes the kit | Rejected |
| C. 3D on free (non-grid) terrain | More natural; track placement and routing much harder | Rejected: too big for a micro game |

Track laying, decided with the user: **station-to-station lines**. The player picks station A, then station B; the
track lays itself along the cheapest grid path (A*, avoiding obstacles), with the cost shown before confirming.
Rejected: laying track tile by tile (slower to play and to build).

## The game, as decided

Decided by the user:

- A **day** is the unit of time. **One rocket per day.**
- The rocket brings colonists; **colonists are needed for expansion** (sites need workers).
- Colonists **produce resources at sites**; resources are **loaded onto the rocket**, which earns **money**.
- **Colonists are paid every day.** If there isn't enough money, **some colonists leave**, which hurts the economy.
- **Being in debt loses the game.**
- **Win by reaching a target.**
- **One random map** per game.

My calls (proposed in conversation, not objected to; still open to change):

- A day lasts **120 s** at normal speed; controls for pause, 1×, 2×, 3×.
- **The rocket's day:** it lands at the start of the day, stays until 75% of the day, then lifts off with whatever
  cargo is on the pad. Cargo is sold when it lifts off.
- **The player chooses how many colonists to take** when the rocket lands (0 up to the number offered), limited by
  free housing. The offer grows over the game.
- **Payday** is at the end of the day, after the rocket has left, so the bill is visible in advance.
- **Debt rule:** at payday all wages are charged, even if money goes below zero. If money is below zero after
  payday, a share of colonists leaves (see Numbers). **Two paydays in a row ending below zero lose the game.**
  One bad day is a warning, shown loudly.
- **Who leaves, and when** (my call, settled after review): leavers go **at payday, at once**. They do not ride
  trains or wait for the rocket. Idle colonists go first (waiting at the pad, then housed but not working), then the
  most recent arrivals. They stop counting towards population and stop costing wages at that moment.
- **The rocket landing panel pauses the game** until the player chooses. The rocket takes all the cargo on the pad
  (no capacity limit in v1).
- **Target: a population count by a deadline**, default **100 colonists by day 30**. Shown at all times as
  "62 / 100 colonists — day 18 of 30". Reaching it on any day wins; passing the deadline loses.
- **Several resource types** with different prices and rarity: ice (common, cheap), ore (mid), crystal (rare,
  valuable, found far from the pad).

My calls on the model (to keep it readable and small):

- **Buildings**
  - **Landing pad**: placed by the map generator near the centre. It is a station. New colonists wait here.
    It holds a small base camp (housing 6) so the first colonists have somewhere to live.
  - **Outpost station**: built by the player on any free tile. Lines connect stations.
  - **Habitat dome**: built within 2 tiles of a station; houses 6 colonists, who belong to that station.
  - **Extractor**: built on a deposit tile within 3 tiles of a station; needs workers (up to 4) drawn from that
    station's residents. Each extractor produces one resource type (that of its deposit).
- **Monorail lines**: a line joins two stations. Building it lays track (cost per tile) and comes with one train.
  More trains can be bought for a line. Trains shuttle back and forth. Track may share tiles with other lines;
  trains pass through each other (no collisions).
- **Movement**: colonists travel from the pad to stations with free housing; cargo travels from stations toward the
  pad. With several hops, each station sends things along the line whose other end is fewer hops from the pad
  (breadth-first distance on the station graph), so transfers work without the player setting routes.
- **Population** counts every colonist on the planet (housed, waiting at the pad, or on a train). Departing
  colonists stop counting when they leave.

## Numbers (starting values; to be tuned in one constants file)

| What | Value |
|---|---|
| Start money | $2,000 |
| Track | $25 per tile |
| Station | $300 |
| Dome | $200 |
| Extractor | $250 |
| Extra train | $400; upkeep $20/day per train |
| Wage | $15 per colonist per day |
| Production | per worker per day: ice 3, ore 2, crystal 1 |
| Price | per unit: ice $10, ore $20, crystal $45 |
| Train | speed 2 tiles/s; carries 6 colonists and 10 cargo |
| Colonist offer | 4 on day 1, rising by about 1 every 2 days |
| Leaving in debt | 20% of colonists (rounded up) leave |
| Map | 32 × 32 tiles: ground, impassable rocks/craters (~30%: rocks and craters about 15% each; the balance is tuned on this), deposits (ice common near the pad, crystal rare and far) |

## Screens and controls

- **Title / main menu**: New game, Settings, Credits, Quit. Shows best result.
- **Play**: the map; a top bar with money, day and time to rocket lift-off, population vs target, debt warning;
  a toolbar with Station, Dome, Extractor, Line, Train, Demolish; speed buttons. A short event log at the side
  explains everything that happens ("Payday: −$420", "3 colonists left: unpaid wages", "Rocket sold 40 ore for $800").
- **Rocket landing**: a small panel: "Rocket landed with 7 colonists. Housing free: 5. Take: [ 5 ]".
- **Pause** (Esc): Resume, Settings, Quit to menu.
- **Win / lose**: why, day reached, final numbers; New game or Menu.
- **Settings**: music and sound volume, window size (from the fixed mode list), saved to a file.
- **Credits**: same contents as `CREDITS.md`.
- Mouse for building and the camera (WASD/arrows pan, wheel zoom, Q/E rotate). Every menu works by keyboard.
- **Saved**: settings and the best result (fewest days to win), in the game's folder. A missing or broken file must
  not crash the game.

## Testing

- `-- autotest [seed]`: fixed seed, fixed time step from a frame counter, a scripted bot that builds a line and an
  outpost and takes colonists each day. Prints day by day: money, population, cargo sold, departures. Saves
  screenshots of the map, the rocket panel and the win/lose screen. Ends with exit code 0.
- `-- seed N` for a normal game on a given map.
- The normal game, with no switches, is the default.

## The Space Kit, as checked (2026-12-11)

Downloaded from kenney.nl (CC0, 150 models, 6.7 MB zip with DAE, FBX, glTF, OBJ, STL).

- **Use the `.glb` files** (one file per model, no `.mtl`). Bolt's glTF loader was relaxed on 2026-12-11 to accept
  this kit's exports, and all 153 load. Every model's node carries an export offset of (2, 0, 1.5), which
  `LoadMesh` bakes in, so after loading recentre it: `PositionMesh m, 2, 0, -1.5` (X is mirrored into Blitz's axes).
  Do this in one helper that loads every kit model. The OBJ files are already centred and are the fallback.
- Models are sized for a **1-unit tile** (`terrain` is 1 × 1). Copy only the models the game uses into
  `samples/blitz/games/dustline/media/models/`, with their `.mtl` files.
- What exists, and the suggested use:

| Game piece | Space Kit models |
|---|---|
| Ground | `terrain`, `terrain_side*` for the map edge |
| Obstacles | `crater`, `craterLarge`, `rock_largeA/B`, `meteor*` |
| Deposits | ore: `rocks_smallA` (stretched tall, tinted); ice and crystal: the kit's textures are red-orange and a tint can only darken them, so both are plain shapes in the view: ice = pale-blue blocks, crystal = glowing violet cone shards |
| Landing pad and rocket | `platform_large` + stacked `rocket_baseA`, `rocket_fuelA`, `rocket_topA` (stack offsets need fitting) |
| Station | `platform_small` / `platform_straight`, `gate_simple` |
| Habitat dome | `hangar_roundGlass` (3.3 wide: scale to 0.3 to fit its tile; `EntityAlpha` 0.45 so it reads as glass) |
| Extractor | `machine_generator`, `machine_barrel`, `structure` |
| Monorail track | `monorail_trackStraight`, `monorail_trackCornerSmall`, `monorail_trackCornerLarge`, `monorail_trackSupport`, `monorail_trackSupportCorner`, `monorail_trackSlope` (unused on a flat map) |
| Trains | `monorail_trainFront`, `monorail_trainEnd`, `monorail_trainPassenger`, `monorail_trainCargo` |

- **There is no junction or crossing piece.** Where lines meet, they meet at a station. Where track from two lines
  shares or crosses a tile, draw both pieces on it, or have the path avoid it. The builder decides.

## Left to the builder

- Module split under `src/`, data structures, the A* implementation.
- How track pieces are picked for straights and curves, and how shared or crossing tiles are drawn.
- The final choice of models within the table above; camera angles; UI drawing style.
- Map generator details within the rules above (every deposit type reachable from the pad).
- Balancing the numbers so that a careful player wins in roughly days 20–28, and taking all colonists every day
  with no plan leads to debt.
- Sound effects, if any (CC0 only).

## Update, 2026-12-12: the finished look

After playing the first version the user asked for a finished product with the same simple idea: show what works, what
has stopped and why; show goods and people moving; trains and stations facing the right way; terrain from the kit;
shadows, lights and a better interface.

- **One new rule:** a station holds 30 units. A full one stops its extractors until a train makes room. The pad has
  no limit. The balance did not move (careful bot: wins on days 23 to 26 on seeds 1 to 5).
- **The view only shows the simulation**: one crate per unit, one figure per colonist, rovers from extractor to
  station, signs over what has stopped. It never changes the result of a game. Rovers are scenery, not vehicles to
  command, so the non-goal "monorail only" stands.
- **Land:** rock tiles are mesas, boulders or crystal rocks; a canyon wall closes the map; four kinds of planet, by map.
- **Interface:** frames, icons and font from Kenney's UI Pack: Sci-fi and Game Icons; a card for what is under the
  mouse; one line of advice during the first days; a colony running behind the menus.
- **Shadows** can be turned off in Settings: they take about half of the drawing time of a large colony.
