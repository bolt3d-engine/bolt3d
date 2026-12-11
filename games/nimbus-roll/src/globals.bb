; globals.bb - constants, types and shared state of Nimbus Roll.

Const GAME_TITLE$ = "Nimbus Roll"
Const GAME_VERSION$ = "1.0"
Const LEVEL_COUNT = 10

; Keyboard scancodes
Const KEY_ESC = 1, KEY_ENTER = 28, KEY_SPACE = 57, KEY_UP = 200, KEY_DOWN = 208, KEY_LEFT = 203, KEY_RIGHT = 205
Const KEY_W = 17, KEY_A = 30, KEY_S = 31, KEY_D = 32, KEY_Q = 16, KEY_E = 18, KEY_P = 25, KEY_R = 19
Const KEY_BACKSPACE = 14, KEY_TAB = 15, KEY_F12 = 88, KEY_NUMENTER = 156

; Actions that can be bound to keys (settings: controls)
Const ACT_FORWARD = 1, ACT_BACK = 2, ACT_LEFT = 3, ACT_RIGHT = 4, ACT_JUMP = 5, ACT_CAMLEFT = 6, ACT_CAMRIGHT = 7, ACT_RESPAWN = 8
Const ACT_COUNT = 8
Dim ActionKey(ACT_COUNT)
Dim ActionName$(ACT_COUNT)

; World scale
Const CELL# = 2.0          ; a map cell is 2 x 2 units
Const HSTEP# = 0.5          ; one height step
Const SLAB# = 1.2          ; thickness of the floating floor
Const WALL_H# = 1.6        ; height of a maze wall above its floor
Const BALL_R# = 0.4        ; the ball's radius
Const GRAVITY# = 20.0

; Ball kinds
Const BALL_NORMAL = 0, BALL_LIGHT = 1, BALL_HEAVY = 2

; Program modes (from the command line)
Global AutoTest = False          ; "autotest": runs every screen and every level by itself, then ends
Global ShotMode = False          ; "shots": saves screenshots while running the autotest
Global ShotDir$ = ""
Global CmdLevel = 0            ; "level N": jumps straight into a level
Global TraceMode = False
Global ShowEnding = False        ; "ending" with "autotest": only the ending
Global BriefTest = False         ; "brief": the autotest plays each level for 3 seconds only
Global FastTest = False          ; "fast": the autotest simulates several steps per drawn frame

; Display
Global ScreenW = 1280, ScreenH = 720
Global FrameCount = 0            ; frames drawn since the start

; Fonts
Global FontTitle, FontBig, FontMenu, FontSmall, FontTiny

; Settings (saved)
Global SetMusicVol = 70, SetSfxVol = 80           ; 0..100
Global SetMouseSens = 5                           ; 1..10
Global SetInvertCam = 0, SetAutoCam = 1, SetMouseLook = 1
Global SetResolution = 3                          ; index into the mode list
Global SetQuality = 2                             ; 0 low, 1 medium, 2 high
Global SetShowTimer = 1

Const RES_COUNT = 5
Dim ResW(RES_COUNT), ResH(RES_COUNT)

; Progress (saved)
Global Unlocked = 1                               ; levels 1..Unlocked can be played
Dim BestTime#(LEVEL_COUNT)                        ; 0 = never finished
Dim BestScore(LEVEL_COUNT)
Dim BestGems(LEVEL_COUNT)
Global GameFinished = 0

; Save files
Global SaveDir$ = ""

; Level names (filled when the level list is read)
Dim LevelName$(LEVEL_COUNT)
Dim LevelBlurb$(LEVEL_COUNT)

; Results of the last level played
Global ResultTime#, ResultGems, ResultGemsTotal, ResultScore, ResultLives, ResultNewBest
