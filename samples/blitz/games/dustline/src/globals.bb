; globals.bb - Dustline: the constants and the globals every part shares.

; ---- Numbers (money, production, speeds) ----
Const START_MONEY = 2000, COST_TRACK = 25, COST_STATION = 300, COST_DOME = 200, COST_EXTRACTOR = 250
Const COST_TRAIN = 400, UPKEEP_TRAIN = 20, WAGE = 15
Const PROD_ICE = 3, PROD_ORE = 2, PROD_CRYSTAL = 1
Const PRICE_ICE = 10, PRICE_ORE = 20, PRICE_CRYSTAL = 45
Const TRAIN_SPEED# = 2.0            ; tiles per second
Const TRAIN_SEATS = 6, TRAIN_CARGO = 10
Const OFFER_DAY1 = 4
Const LEAVE_SHARE# = 0.2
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
