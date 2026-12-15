; globals.bb - constants, types and the state every part of Cargo Hill shares.

Const LEVEL_COUNT = 8

Const KEY_ESC = 1, KEY_ENTER = 28, KEY_SPACE = 57, KEY_R = 19, KEY_P = 25, KEY_F12 = 88
Const KEY_UP = 200, KEY_DOWN = 208, KEY_LEFT = 203, KEY_RIGHT = 205
Const KEY_W = 17, KEY_A = 30, KEY_S = 31, KEY_D = 32, KEY_NUMENTER = 156, KEY_BACK = 14, KEY_TAB = 15

; results of playing a level
Const RESULT_NONE = 0, RESULT_DELIVERED = 1, RESULT_FAILED = 2

; cargo kinds
Const CARGO_CRATE = 1, CARGO_BARREL = 2, CARGO_GLASS = 3

; what a level's piece of terrain is
Const GRAVITY# = 720.0

; ---- the window ----
Global GW = 1280, GH = 720
Global WinSize = 1                  ; index into the window size table (see save.bb)

; ---- command line ----
Global AutoTest = False, QuickTest = False, ShotMode = False, CmdLevel = 0, TraceMode = False, NoSave = False
Global ShotDir$ = ""

; ---- settings and progress (save.bb) ----
Global MusicVol# = 0.7, SfxVol# = 0.8
Global Coins = 0, TotalCoinsEarned = 0
Global UpWheels = 0, UpSprings = 0, UpEngine = 0      ; 0 to 3 each
Global Unlocked = 1, GameFinished = 0
Dim BestMedal(LEVEL_COUNT)          ; 0 none, 1 bronze, 2 silver, 3 gold
Dim BestTime#(LEVEL_COUNT)
Dim BestCargo(LEVEL_COUNT)

; ---- the camera ----
Global CamX#, CamY#

; ---- input of the cart (from the keys or from the bot) ----
Global InRight, InLeft, InBoost

; ---- the cart's bodies ----
Global CartFloor, CartCab, CartBack, CartArmR, CartArmF, CartWheelR, CartWheelF
Global CartSpringR, CartSpringF, CartPinAR, CartPinAF
Global CartOnGround, CartAirFrames, CartUpsideFrames
Global CartBoost# = 1.0           ; boost fuel, 0..1
Global CartTorque#, CartTopSpeed#, CartGrip#, CartSpringHz#, CartSpringDamp#

; ---- the level being played ----
Global LvlNum, LvlName$, LvlHint$, LvlNight, LvlLength#, LvlFinishX#, LvlStartX#, LvlStartY#
Global LvlGoldTime#, LvlSilverTime#, LvlKillY#, LvlSky
Global LevelFrames, PlayResult, FailReason$
Global CargoTotal, CargoKept, CargoLost, CoinsGot
Global FinishFrames

; where the self-test's bot drives how fast (BotZone in play.bb)
Const MAX_ZONES = 64
Dim ZoneX0#(MAX_ZONES), ZoneX1#(MAX_ZONES), ZoneSpeed#(MAX_ZONES), ZoneBoost(MAX_ZONES)
Global ZoneN = 0

; ground: a line of points, each segment a line body
Const MAX_GROUND = 1500
Dim GX#(MAX_GROUND), GY#(MAX_GROUND), GLine(MAX_GROUND)
Global GN = 0
Global GCursor = 0

Type Cargo
	Field body, kind, img
	Field lost, broken, outFrames
	Field lvx#, lvy#             ; velocity last frame, for the glass
End Type

Type Prop
	Field body, img, kind        ; kind 1 bridge plank, 2 seesaw, 3 log, 4 box
	Field x#, y#
End Type

Type Coin
	Field x#, y#, got
End Type

Type Spark
	Field x#, y#, vx#, vy#, life#, r, g, b, size
End Type

Type Deco
	Field x#, y#, img, layer
End Type

Type Pin2
	Field x#, y#
End Type

; ---- images (gfx.bb) ----
Global ImgFloor, ImgCab, ImgBack, ImgArm, ImgWheel, ImgCrate, ImgBarrel, ImgGlass, ImgPlank, ImgSeesaw, ImgLog
Global ImgCoin, ImgFlag, ImgCloud1, ImgCloud2, ImgTree, ImgBush, ImgSign, ImgMoon
Global ImgCrateN, ImgBarrelN, ImgGlassN, ImgPlankN, ImgSeesawN, ImgLogN   ; night versions are drawn darker by DarkCopy

; ---- fonts and sounds ----
Global FontTitle, FontBig, FontMed, FontSmall, FontTiny
Global SndClick, SndMove, SndBack, SndThud, SndClang, SndGlass, SndCoin, SndWin, SndFail, SndBoing, SndBuy, SndLand, SndEngine
Global ChEngine, ChMusic, MusicFile$, MusicLevel#
