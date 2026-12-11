; play.bb - the play screen: tools, speed, the rocket panel, and one frame of it all (PlayFrame).

Global LineFrom = 0                   ; the line tool's first station, 0 = none yet
Global HovX = -1, HovZ = -1           ; the tile under the mouse
Global HoverLock = 0                  ; 1: HovX/HovZ are set by the program (screenshots), not the mouse
Global PanelWasUp = 0

; A new game on a fresh map, with the view built and the camera on the pad.
Function PlayStart(mapSeed)
	NewGame mapSeed
	BuildView()
	HudInit()
	Tool = TOOL_NONE : Speed = 1 : LineFrom = 0 : PanelTake = 0 : PanelWasUp = 0
	TipText = "" : HudMsg = "" : HudMsgFrames = 0 : HoverLock = 0
	SetCamera PadX + 0.5, PadZ + 0.5, 14, 180
	SyncView 1
End Function

; ---- Lookups ----

; The station that has tile (x, z), 0 if none.
Function StationAt%(x, z)
	Local id
	For id = 1 To StationCount
		If StSize(id) > 0 Then If InStation(id, x, z) Then Return id
	Next
	Return 0
End Function

; The first line that ends at a station, 0 if none.
Function FirstLineAt%(st)
	Local l
	For l = 1 To MAX_LINES
		If LnLen(l) > 0 And (LnA(l) = st Or LnB(l) = st) Then Return l
	Next
	Return 0
End Function

; ---- Input ----

Function SetTool(t)
	Tool = t : LineFrom = 0 : TipText = ""
End Function

; Right click and Esc back out one step: the line's first station, then the tool.
; Returns 1 if there was something to cancel.
Function CancelStep%()
	If LineFrom > 0 Then LineFrom = 0 : Return 1
	If Tool <> TOOL_NONE Then SetTool TOOL_NONE : Return 1
	Return 0
End Function

Function ConfirmTake()
	Local n = TakeColonists(PanelTake)
	If n = 1 Then ShowMessage "1 colonist moved in" Else ShowMessage n + " colonists moved in"
	PanelWasUp = 0
End Function

; The rocket panel owns the keyboard and mouse while it is up.
Function PanelInput(click)
	Local m = PanelMax(), b = PanelButtonAt(MouseX(), MouseY())
	If KeyHit(203) Then PanelTake = PanelTake - 1
	If KeyHit(205) Then PanelTake = PanelTake + 1
	If click
		If b = 1 Then PanelTake = PanelTake - 1
		If b = 2 Then PanelTake = PanelTake + 1
	EndIf
	If PanelTake > m Then PanelTake = m
	If PanelTake < 0 Then PanelTake = 0
	If KeyHit(28) Or KeyHit(156) Or (click And b = 3) Then ConfirmTake()
End Function

; Keys and mouse for the tools, speed and the map. Returns 1 if the player asked to leave (Esc, no tool active).
Function PlayInput%()
	Local click = MouseHit(1), rclick = MouseHit(2), k, b, leave = 0, mx = MouseX(), my = MouseY()
	If WaitingForPanel And GameResult = GR_NONE
		PanelInput click
		FlushKeys
		Return 0
	EndIf
	UpdateCamera()
	For k = 1 To 6
		If KeyHit(k + 1) Then SetTool k
	Next
	If KeyHit(57) Then If Speed = 0 Then Speed = 1 Else Speed = 0
	If KeyHit(26) And Speed > 0 Then Speed = Speed - 1
	If KeyHit(27) And Speed < 3 Then Speed = Speed + 1
	If KeyHit(1) Then If CancelStep() = 0 Then leave = 1
	If rclick Then CancelStep()
	If click
		b = ToolButtonAt(mx, my)
		If b > 0 Then SetTool b
		b = SpeedButtonAt(mx, my)
		If b >= 0 Then Speed = b
	EndIf
	If HoverLock = 0
		If OverHud(mx, my) Then HovX = -1 : HovZ = -1 Else PickTile() : HovX = PickX : HovZ = PickZ
	EndIf
	AimTool click And OverHud(mx, my) = 0
	Return leave
End Function

; ---- The tools ----

; Where the tip for the tile goes: by the mouse, or over the tile when the program picked it.
Function PlaceTip()
	If HoverLock
		CameraProject Camera, HovX, 0.4, HovZ
		TipX = ProjectedX() + 16 : TipY = ProjectedY() + 12
	Else
		TipX = MouseX() + 16 : TipY = MouseY() + 18
	EndIf
End Function

Function Tip(text$, ok)
	TipText = text : TipOk = ok
	PlaceTip()
End Function

; A flat mark over a station's tiles.
Function MarkStation(st, ok)
	Local half# = StSize(st) * 0.5 - 0.05
	ShowGhostBox StX(st) + (StSize(st) - 1) * 0.5, StZ(st) + (StSize(st) - 1) * 0.5, 0.07, half, 0.03, half, ok
End Function

; Shows what the active tool would do on the hovered tile (a ghost and a tip) and, with click, does it.
Function AimTool(click)
	Local ok, st, ln, cost, id
	TipText = ""
	If Tool = TOOL_NONE Or HovX < 0 Then HideGhosts() : Return
	HideGhosts()
	Select Tool
		Case TOOL_STATION
			ok = CanStation(HovX, HovZ)
			ShowGhostBox HovX, HovZ, TRACK_H + 0.1, 0.4, 0.12, 0.4, ok
			If ok Then Tip "Station " + MoneyText(COST_STATION), 1 Else Tip LastRefusal, 0
			If click Then If ok Then BuildStation HovX, HovZ : ShowMessage "Station built" Else ShowMessage LastRefusal
		Case TOOL_DOME
			ok = CanDome(HovX, HovZ)
			ShowGhostDome HovX, HovZ, ok
			If ok Then Tip "Dome " + MoneyText(COST_DOME) + ": housing for " + DOME_HOUSING, 1 Else Tip LastRefusal, 0
			If click Then If ok Then BuildDome HovX, HovZ : ShowMessage "Dome built" Else ShowMessage LastRefusal
		Case TOOL_EXTRACTOR
			ok = CanExtractor(HovX, HovZ)
			ShowGhostBox HovX, HovZ, 0.3, 0.3, 0.3, 0.3, ok
			If ok Then Tip "Extractor " + MoneyText(COST_EXTRACTOR) + " (" + ResourceName(Deposit(HovX, HovZ)) + ")", 1 Else Tip LastRefusal, 0
			If click Then If ok Then BuildExtractor HovX, HovZ : ShowMessage "Extractor built" Else ShowMessage LastRefusal
		Case TOOL_LINE
			AimLine click
		Case TOOL_TRAIN
			st = StationAt(HovX, HovZ)
			If st = 0 Then Return
			ln = FirstLineAt(st)
			If ln = 0
				MarkStation st, 0
				Tip "No line at this station", 0
			Else
				ok = CanTrain(ln)
				MarkStation st, ok
				If ok Then Tip "Train on line " + ln + " " + MoneyText(COST_TRAIN), 1 Else Tip LastRefusal, 0
				If click Then If ok Then BuyTrain ln : ShowMessage "Train bought for line " + ln Else ShowMessage LastRefusal
			EndIf
		Case TOOL_DEMOLISH
			id = Occupant(HovX, HovZ)
			If id = 0 Then Return
			If BKind(id) = B_STATION And BStation(id) = 1
				Tip "The landing pad stays", 0
			Else
				Tip "Demolish (half the price back)", 0
				ShowGhostBox HovX, HovZ, 0.5, 0.45, 0.45, 0.45, 0
				If click Then If Demolish(HovX, HovZ) Then ShowMessage "Demolished" Else ShowMessage LastRefusal
			EndIf
	End Select
End Function

; The line tool: click a station, then another to build between them.
Function AimLine(click)
	Local st = StationAt(HovX, HovZ), cost, ok, id
	If LineFrom = 0
		If st = 0 Then Tip "Click a station to start a line", 0 : Return
		MarkStation st, 1
		Tip "Start a line here", 1
		If click Then LineFrom = st
		Return
	EndIf
	MarkStation LineFrom, 1
	If st = 0 Or st = LineFrom Then Tip "Now click the station it goes to", 1 : Return
	cost = LineCost(LineFrom, st)
	If cost < 0 Then Tip "No way to lay track between them", 0 : MarkStation st, 0 : Return
	ok = (Money >= cost)
	ShowPathMarks PathLen, ok
	If ok Then Tip "Line " + MoneyText(cost) + " with its first train", 1 Else Tip "Line " + MoneyText(cost) + ": not enough money", 0
	If click
		id = BuildLine(LineFrom, st)
		If id > 0 Then LineFrom = 0 : ShowMessage "Line " + id + " built" Else ShowMessage LastRefusal
	EndIf
End Function

; ---- The frame ----

Function PlayTicks()
	Local i
	For i = 1 To Speed : SimTick() : Next
	If WaitingForPanel And PanelWasUp = 0 Then PanelTake = PanelMax() : PanelWasUp = 1
End Function

; Draws the world and the interface on top (the caller flips).
Function PlayRender()
	SyncView
	RenderWorld
	DrawHud()
End Function

; Draws the world with the interface and saves it to shots/<name>.bmp.
Function SaveHudShot(name$)
	CreateDir "shots"
	PlayRender()
	SaveBuffer BackBuffer(), "shots/" + name + ".bmp"
End Function

; One frame of the play screen. Returns 1 when the player pressed Esc with no tool active.
Function PlayFrame%()
	Local leave = PlayInput()
	PlayTicks()
	PlayRender()
	Return leave
End Function

; The whole game until the window closes or Esc (a pause menu replaces this exit later).
Function PlayMain()
	Local s = Seed
	If SeedGiven = 0 Then s = (MilliSecs() Mod 99999) + 1
	PlayStart s
	Repeat
		If PlayFrame() Then End
		Flip
	Forever
End Function
