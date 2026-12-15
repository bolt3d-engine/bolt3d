; globals.bb - Dustline: the constants and the globals every part shares.

; ---- The economy: tweaks, read once at the start, so that a run can try other values without editing the code
; (bolt run main.bb --tweak cost/wage=20 -- autotest shows what they do to the bots' games). Named in capitals as
; the constants they were: nothing changes them during a run. ----
Global START_MONEY = TweakInt("money/start", 2000, 500, 10000)
Global COST_TRACK = TweakInt("cost/track", 25, 5, 100)              ; a tile of line
Global COST_STATION = TweakInt("cost/station", 300, 50, 1000)
Global COST_DOME = TweakInt("cost/dome", 200, 50, 1000)
Global COST_EXTRACTOR = TweakInt("cost/extractor", 250, 50, 1000)
Global COST_TRAIN = TweakInt("cost/train", 400, 100, 2000)
Global UPKEEP_TRAIN = TweakInt("cost/train-upkeep", 20, 0, 100)     ; a train, a day
Global WAGE = TweakInt("cost/wage", 15, 0, 60)                      ; a colonist, a day
Global PROD_ICE = TweakInt("production/ice", 3, 1, 10)              ; crates a worker makes a day
Global PROD_ORE = TweakInt("production/ore", 2, 1, 10)
Global PROD_CRYSTAL = TweakInt("production/crystal", 1, 1, 10)
Global PRICE_ICE = TweakInt("price/ice", 10, 1, 100)                ; what the rocket pays for a crate
Global PRICE_ORE = TweakInt("price/ore", 20, 1, 100)
Global PRICE_CRYSTAL = TweakInt("price/crystal", 45, 1, 200)
Global TRAIN_SPEED# = Tweak("train/speed", 2.0, 0.5, 6)              ; tiles per second
Global OFFER_DAY1 = TweakInt("rocket/first-offer", 4, 1, 12)        ; colonists on day 1, one more every two days
Global LEAVE_SHARE# = Tweak("colony/leave-share", 0.2, 0, 1)         ; who leaves at a payday in debt

; ---- Numbers fixed by the code (sizes of arrays and of the models) ----
Const TRAIN_SEATS = 6, TRAIN_CARGO = 10
Const MAP_N = 32
Const DOME_HOUSING = 6, BASECAMP_HOUSING = 6, EXTRACTOR_WORKERS = 4
Const STATION_STORE = 30                 ; cargo a station (not the pad) holds before its extractors stop
Const DOME_RANGE = 2, EXTRACTOR_RANGE = 3
Const TARGET_POP = 100, DEADLINE_DAY = 30
Const DAY_TICKS = 7200              ; one tick = 1/60 game-second; a day = 120 s at 1x
Const ROCKET_LEAVES = 5400          ; 75% of a day

; ---- Resources and limits ----
Const RES_ICE = 1, RES_ORE = 2, RES_CRYSTAL = 3
Const MAX_STATIONS = 32, MAX_LINES = 48, MAX_TRAINS = 64, MAX_BUILDINGS = 256

; ---- Run switches (command line) ----
Global AutoTest = 0          ; "autotest": plays by bot, then ends
Global AutoQuick = 0         ; "autotest quick": a shorter run
Global SelfTestMode = 0      ; "selftest": runs the checks, then ends
Global ShotMode = 0          ; "shots": saves screenshots on the way
Global TraceOn = 0           ; "trace": prints a line for each change of screen and each rocket panel (for the keyboard smoke test)
Global SeedGiven = 0         ; 1 when "seed N" was on the command line
Global ShotW = 0, ShotH = 0       ; "shots small": the window size for screenshots, 0 = the usual
Global ShotPrefix$ = ""      ; "shots small": screenshots get a prefix so both sizes can sit side by side
Global Seed = 1              ; "seed N": the map and the bot's choices

; ---- Stations (placed by SetStation; path.bb and the build code read them) ----
Dim StX(MAX_STATIONS), StZ(MAX_STATIONS), StSize(MAX_STATIONS)   ; top-left tile and side (2 for the pad, else 1)
Global StationCount = 0

; ---- Colonists waiting at a station, by destination station (destination 0 = no home yet) ----
Dim Waiting(MAX_STATIONS, MAX_STATIONS)

; ---- Stations by id (a free id has StSize = 0; the pad is station 1; declared here as trains.bb reads them) ----
Dim StBuilding(MAX_STATIONS), StResidents(MAX_STATIONS), StIncoming(MAX_STATIONS)
Dim StCargo(MAX_STATIONS, 3)

; ---- Lines by id (free: LnLen = 0) ----
Dim LnA(MAX_LINES), LnB(MAX_LINES), LnLen(MAX_LINES), LnTrains(MAX_LINES)
Dim LnTileX(MAX_LINES, MAP_N * MAP_N), LnTileZ(MAX_LINES, MAP_N * MAP_N)
