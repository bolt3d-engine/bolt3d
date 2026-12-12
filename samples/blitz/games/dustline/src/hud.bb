; hud.bb - the 2D layer over the play screen: top bar, toolbar, speed buttons, event log, tips, rocket panel.
; Everything is laid out from GraphicsWidth() and GraphicsHeight().

Const TOOL_NONE = 0, TOOL_STATION = 1, TOOL_DOME = 2, TOOL_EXTRACTOR = 3, TOOL_LINE = 4, TOOL_TRAIN = 5, TOOL_DEMOLISH = 6
Const TOP_H = 44, TB_BTN_W = 104, TB_BTN_H = 82, TB_GAP = 6, TB_MARGIN = 8
Const LOG_W = 330, LOG_SHOWN = 5, SPEED_BTN_W = 38, SPEED_BTN_H = 30
Const PANEL_W = 540, PANEL_H = 268
Const ICON_W = 72, ICON_H = 42         ; the little 3D pictures on the tool buttons

; The icon strips (24 x 24 each), drawn for each background: see IconOn.
Const IC_COIN = 0, IC_DAY = 1, IC_ROCKET = 2, IC_PEOPLE = 3, IC_CRATE = 4, IC_BED = 5, IC_PAUSE = 6, IC_PLAY = 7, IC_FAST = 8, IC_NEXT = 9
Const IC_TRASH = 10, IC_WARN = 11, IC_CHECK = 12, IC_CROSS = 13, IC_GEAR = 14, IC_TROPHY = 15, IC_INFO = 16, IC_HOME = 17, IC_POWER = 18
Const IC_SOUND = 19, IC_MUSIC = 20, IC_LEFT = 21, IC_RIGHT = 22, IC_PERSON = 23, IC_WRENCH = 24, IC_COUNT = 25
Const ON_PANEL = 0, ON_BUTTON = 1, ON_ACTIVE = 2

Global Tool = TOOL_NONE
Global Speed = 1                      ; 0 paused, 1, 2, 3 ticks per frame
Global PanelTake = 0                  ; the number on the rocket panel
Global TipText$ = "", TipOk = 1       ; what the mouse would do, drawn by the cursor
Global TipX = 0, TipY = 0
Global HudMsg$ = "", HudMsgFrames = 0 ; a short message above the toolbar
Global HeadFont = 0, BodyFont = 0, BigFont = 0, SmallFont = 0
Dim IconStrip(2), FrameArt(2)
Dim ToolPic(6, 1)                      ; a picture for each tool, on a resting and on a chosen button

; ---- Text ----

; 1250 -> "$1,250", -200 -> "-$200".
Function MoneyText$(n)
	Local s$, out$ = "", i, k = 0
	s = Str(Abs(n))
	For i = Len(s) To 1 Step -1
		If k > 0 And k Mod 3 = 0 Then out = "," + out
		out = Mid(s, i, 1) + out
		k = k + 1
	Next
	If n < 0 Then Return "-$" + out
	Return "$" + out
End Function

; Ticks as m:ss of game time.
Function TimeText$(ticks)
	Local secs = Ceil(ticks / 60.0), r = secs Mod 60
	If r < 10 Then Return (secs / 60) + ":0" + r
	Return (secs / 60) + ":" + r
End Function

Function HudInit()
	If HeadFont <> 0 Then Return
	HeadFont = LoadFont("media/ui-pack-sci-fi/kenney-future.ttf", 22)
	BodyFont = LoadFont("Helvetica", 16, True)
	SmallFont = LoadFont("Helvetica", 14, True)
	BigFont = LoadFont("media/ui-pack-sci-fi/kenney-future.ttf", 36)
	IconStrip(ON_PANEL) = LoadAnimImage("media/game-icons/icons_panel.png", 24, 24, 0, IC_COUNT)
	IconStrip(ON_BUTTON) = LoadAnimImage("media/game-icons/icons_button.png", 24, 24, 0, IC_COUNT)
	IconStrip(ON_ACTIVE) = LoadAnimImage("media/game-icons/icons_active.png", 24, 24, 0, IC_COUNT)
	FrameArt(ON_PANEL) = LoadAnimImage("media/ui-pack-sci-fi/frame_panel.png", 16, 16, 0, 4)
	FrameArt(ON_BUTTON) = LoadAnimImage("media/ui-pack-sci-fi/frame_button.png", 16, 16, 0, 4)
	FrameArt(ON_ACTIVE) = LoadAnimImage("media/ui-pack-sci-fi/frame_active.png", 16, 16, 0, 4)
	MaskImage FrameArt(0), 255, 0, 255 : MaskImage FrameArt(1), 255, 0, 255 : MaskImage FrameArt(2), 255, 0, 255
	MakeToolPics()
End Function

; Photographs the kit's models for the tool buttons, each before the colour of the button it goes on. The scene in
; view is taken down first (BuildView puts up a new one).
Function MakeToolPics()
	Local root, cam, lamp, t, on, e, i
	FreeView()
	AntiAlias True
	AmbientLight 120, 120, 135
	root = CreatePivot()
	lamp = CreateLight(1, root) : RotateEntity lamp, 45, -30, 0 : LightColor lamp, 190, 182, 170
	cam = CreateCamera(root)
	CameraViewport cam, 0, 0, ICON_W * 2, ICON_H * 2
	CameraZoom cam, 3.2
	For t = 1 To 5
		e = CreatePivot(root)
		Select t
			Case TOOL_STATION
				PicPart "platform_small", e, 0, -0.05, 0, 0, 1, 1 : PicPart "gate_simple", e, 0, 0.05, 0, 0, 0.9, 0.85
			Case TOOL_DOME
				PaintDome()
				PicPart "hangar_roundGlass", e, 0, 0.1, 0, 0, 0.36, 0.45
				For i = 0 To 4
					lamp = CopyEntityInstance(BushTemplate(), e) : ShowEntity lamp
					ScaleEntity lamp, 0.1, 0.12, 0.1 : PositionEntity lamp, Cos(i * 72) * 0.25, 0.48, Sin(i * 72) * 0.22
				Next
			Case TOOL_EXTRACTOR
				PicPart "platform_small", e, 0, -0.05, 0, 0, 1, 1 : PicPart "structure", e, -0.14, 0.05, 0, 0, 0.5, 0.85
				PicPart "machine_barrel", e, 0.32, 0.05, 0.1, 0, 0.6, 0.65 : PicPart "chimney_detailed", e, 0.3, 0.05, -0.28, 0, 0.45, 0.36
			Case TOOL_LINE
				PicPart "monorail_trackStraight", e, 0, 0.4, 0.45, 0, 1, 1 : PicPart "monorail_trackCornerSmall", e, 0, 0.4, -0.55, 90, 1, 1
				PicPart "monorail_trackSupport", e, 0, 0, 0.45, 0, 1, 0.8
			Case TOOL_TRAIN
				PicPart "monorail_trainFront", e, 0, 0.1, -0.5, 0, 0.75, 0.75 : PicPart "monorail_trainFlat", e, 0, 0.1, 0.3, 0, 0.75, 0.75
		End Select
		RotateEntity e, 0, 35, 0
		PositionEntity cam, 0, 2.5, -3.6
		RotateEntity cam, 32, 0, 0
		PositionEntity e, 0, -0.15, 0
		For on = 0 To 1
			If on Then CameraClsColor cam, 44, 108, 168 Else CameraClsColor cam, 34, 46, 78
			RenderWorld
			ToolPic(t, on) = CreateImage(ICON_W * 2, ICON_H * 2)
			GrabImage ToolPic(t, on), 0, 0
			ResizeImage ToolPic(t, on), ICON_W, ICON_H
		Next
		FreeEntity e
	Next
	FreeEntity root
End Function

Function PicPart(name$, parent, x#, y#, z#, yaw#, sx#, sy#)
	Local e = KitInstance(name, parent)
	PositionEntity e, x, y, z : RotateEntity e, 0, yaw, 0 : ScaleEntity e, sx, sy, sx
End Function

Function ShowMessage(text$)
	HudMsg = text : HudMsgFrames = 180
End Function

; A message for something done (with its sound), and the message for a refused action.
Function ShowDone(text$)
	ShowMessage text
	PlaySfx SFX_BUILD
End Function

Function ShowRefusal()
	ShowMessage LastRefusal
	PlaySfx SFX_REFUSE
End Function

; ---- Boxes ----

; A box in the style of the sci-fi interface art: its four corners are pictures, the rest is drawn between them.
Function DrawFrame(kind, x, y, w, h)
	Local r = 16, lr, lg, lb
	Select kind
		Case ON_PANEL : Color 16, 22, 40 : lr = 92 : lg = 128 : lb = 190
		Case ON_BUTTON : Color 34, 46, 78 : lr = 78 : lg = 104 : lb = 160
		Case ON_ACTIVE : Color 44, 108, 168 : lr = 150 : lg = 220 : lb = 255
	End Select
	Rect x + r, y + 2, w - 2 * r, h - 4, 1
	Rect x + 2, y + r, w - 4, h - 2 * r, 1
	If kind = ON_PANEL Then Color 6, 9, 18 Else Color 10, 14, 28
	Rect x + r, y, w - 2 * r, 2, 1 : Rect x + r, y + h - 2, w - 2 * r, 2, 1
	Rect x, y + r, 2, h - 2 * r, 1 : Rect x + w - 2, y + r, 2, h - 2 * r, 1
	Color lr, lg, lb
	Rect x + r, y + 2, w - 2 * r, 2, 1 : Rect x + r, y + h - 4, w - 2 * r, 2, 1
	Rect x + 2, y + r, 2, h - 2 * r, 1 : Rect x + w - 4, y + r, 2, h - 2 * r, 1
	DrawImage FrameArt(kind), x, y, 0 : DrawImage FrameArt(kind), x + w - r, y, 1
	DrawImage FrameArt(kind), x, y + h - r, 2 : DrawImage FrameArt(kind), x + w - r, y + h - r, 3
End Function

Function DrawPanel(x, y, w, h)
	DrawFrame ON_PANEL, x, y, w, h
End Function

Function DrawButton(x, y, w, h, active, enabled = 1)
	If active Then DrawFrame ON_ACTIVE, x, y, w, h Else DrawFrame ON_BUTTON, x, y, w, h
	If enabled Then Color 235, 240, 250 Else Color 120, 128, 150
End Function

Function DrawIcon(ic, x, y, background = 0)
	DrawBlock IconStrip(background), x, y, ic
End Function

; A bar filled from the left by share k.
Function DrawBar(x, y, w, h, k#, r, g, b)
	If k < 0 Then k = 0
	If k > 1 Then k = 1
	Color 6, 9, 18 : Rect x, y, w, h, 1
	Color 40, 52, 86 : Rect x + 1, y + 1, w - 2, h - 2, 1
	Color r, g, b : Rect x + 1, y + 1, (w - 2) * k, h - 2, 1
End Function

Function InRect(px, py, x, y, w, h)
	Return px >= x And px < x + w And py >= y And py < y + h
End Function

; ---- Where things are ----

; The toolbar button width: 112, less on a window too narrow for six of them (640 wide).
Function ToolBtnW%()
	Local w = (GraphicsWidth() - 2 * TB_MARGIN - 5 * TB_GAP) / 6
	If w > TB_BTN_W Then w = TB_BTN_W
	Return w
End Function

Function ToolbarX0()
	Return (GraphicsWidth() - (6 * ToolBtnW() + 5 * TB_GAP)) / 2
End Function

Function ToolbarY()
	Return GraphicsHeight() - TB_BTN_H - TB_MARGIN
End Function

Function ToolButtonAt(mx, my)
	Local i
	For i = 1 To 6
		If InRect(mx, my, ToolbarX0() + (i - 1) * (ToolBtnW() + TB_GAP), ToolbarY(), ToolBtnW(), TB_BTN_H) Then Return i
	Next
	Return 0
End Function

Function SpeedBtnX(i)
	Return GraphicsWidth() - 4 * (SPEED_BTN_W + 4) - 4 + i * (SPEED_BTN_W + 4)
End Function

; The speed button (0 pause, 1..3) at a point, -1 if none.
Function SpeedButtonAt(mx, my)
	Local i
	For i = 0 To 3
		If InRect(mx, my, SpeedBtnX(i), (TOP_H - SPEED_BTN_H) / 2, SPEED_BTN_W, SPEED_BTN_H) Then Return i
	Next
	Return -1
End Function

Function LogLineCount()
	Local i, n = 0
	For i = 9 - LOG_SHOWN To 8
		If LogText(i) <> "" Then n = n + 1
	Next
	Return n
End Function

Function LogHeight()
	Return LogLineCount() * 18 + 16
End Function

Function PanelL()
	Return (GraphicsWidth() - PANEL_W) / 2
End Function

Function PanelT()
	Return (GraphicsHeight() - PANEL_H) / 2 - 10
End Function

Function PanelMax%()
	Local m = BedsForArrivals()
	If m > RocketOffer Then m = RocketOffer
	If m < 0 Then m = 0
	Return m
End Function

; Rocket panel buttons: 1 = less, 2 = more, 3 = confirm; 0 = none.
Function PanelButtonAt(mx, my)
	Local l = PanelL(), t = PanelT()
	If InRect(mx, my, l + 24, t + 190, 48, 48) Then Return 1
	If InRect(mx, my, l + 176, t + 190, 48, 48) Then Return 2
	If InRect(mx, my, l + PANEL_W - 224, t + 190, 200, 48) Then Return 3
	Return 0
End Function

; True where a click belongs to the interface and not to the map.
Function OverHud(mx, my)
	If WaitingForPanel And GameResult = GR_NONE Then Return 1
	If my < TOP_H + 4 Or my >= ToolbarY() - 4 Then Return 1
	If mx >= GraphicsWidth() - LOG_W - 8 And my < LogTop() + LogHeight() And LogLineCount() > 0 Then Return 1
	Return 0
End Function

; ---- Drawing ----

Function DrawHud()
	Local w = GraphicsWidth(), h = GraphicsHeight()
	DrawChips
	SetFont BodyFont
	DrawTopBar w
	DrawDebtWarning w
	DrawLog w
	DrawToolbar
	If WaitingForPanel = 0 Then DrawGuide
	If HudMsgFrames > 0
		HudMsgFrames = HudMsgFrames - 1
		TipBox w / 2 - StringWidth(HudMsg) / 2 - 8, ToolbarY() - 36, HudMsg, 1
	EndIf
	If TipText <> "" Then TipBox TipX, TipY, TipText, TipOk Else DrawInfo
	If WaitingForPanel And GameResult = GR_NONE Then If RocketDown() Then DrawRocketPanel
	If GameResult <> GR_NONE Then DrawResultBanner w
End Function

; One field of the top bar: an icon and a text after it. Returns where the next field starts.
Function BarField%(x, ic, s$, r, g, b, gap)
	DrawIcon ic, x, 10
	Color r, g, b
	Text x + 30, 22, s, 0, 1
	Return x + 30 + StringWidth(s) + gap
End Function

; Money, day, rocket, colonists and the coming payday; on a narrow window the same in fewer words.
Function DrawTopBar(w)
	Local x, i, short, gap, bill = PaydayBill(), on
	Local tDay$, tRocket$, tPop$, tPay$, room
	Color 16, 22, 40 : Rect 0, 0, w, TOP_H, 1
	; the day runs along the lower edge; the notch is when the rocket leaves
	Color 40, 52, 86 : Rect 0, TOP_H, w, 4, 1
	If RocketOnPad Then Color 255, 170, 70 Else Color 110, 150, 230
	Rect 0, TOP_H, w * (DayTick / Float(DAY_TICKS)), 4, 1
	Color 255, 255, 255 : Rect w * ROCKET_LEAVES / DAY_TICKS, TOP_H - 2, 2, 8, 1
	SetFont HeadFont
	If Money < 0
		x = BarField(10, IC_COIN, MoneyText(Money), 255, 100, 90, 16)
	Else
		x = BarField(10, IC_COIN, MoneyText(Money), 255, 214, 90, 16)
	EndIf
	SetFont BodyFont
	room = SpeedBtnX(0) - 8 - x
	For short = 0 To 2
		gap = 26
		tDay = "Day " + Day + " of " + DEADLINE_DAY
		If RocketOnPad Then tRocket = "Lift-off in " + TimeText(ROCKET_LEAVES - DayTick) Else tRocket = "Rocket in " + TimeText(DAY_TICKS - DayTick)
		tPop = Population() + " / " + TARGET_POP + " colonists"
		tPay = "Payday " + MoneyText(-bill)
		If short >= 1
			tDay = Day + "/" + DEADLINE_DAY
			tRocket = TimeText((ROCKET_LEAVES - DayTick) * RocketOnPad + (DAY_TICKS - DayTick) * (1 - RocketOnPad))
			tPop = Population() + "/" + TARGET_POP
			gap = 16
		EndIf
		If short = 2 Then tPay = MoneyText(-bill) : gap = 7
		If StringWidth(tDay + tRocket + tPop + tPay) + 4 * 30 + 3 * gap <= room Then Exit
	Next
	x = BarField(x, IC_DAY, tDay, 235, 240, 250, gap)
	If RocketOnPad And ROCKET_LEAVES - DayTick < 900 Then x = BarField(x, IC_ROCKET, tRocket, 255, 170, 80, gap) Else x = BarField(x, IC_ROCKET, tRocket, 235, 240, 250, gap)
	x = BarField(x, IC_PEOPLE, tPop, 235, 240, 250, gap)
	; the bill turns red when there is not enough money to pay it
	If bill > Money Then x = BarField(x, IC_WARN, tPay, 255, 110, 100, gap) Else x = BarField(x, IC_HOME, tPay, 235, 240, 250, gap)
	For i = 0 To 3
		on = (Speed = i)
		DrawButton SpeedBtnX(i), (TOP_H - SPEED_BTN_H) / 2, SPEED_BTN_W, SPEED_BTN_H, on
		DrawIcon IC_PAUSE + i, SpeedBtnX(i) + 7, 10, ON_BUTTON + on
	Next
End Function

Function DrawDebtWarning(w)
	If Money >= 0 Then Return
	Local t$ = "In debt: colonists leave at payday"
	If DebtStreak >= 1 Then t = t + ". One more payday in debt ends the game"
	Local tw = StringWidth(t) + 24
	Color 150, 24, 24 : Rect (w - tw) / 2, TOP_H + 10, tw, 28, 1
	Color 255, 120, 110 : Rect (w - tw) / 2, TOP_H + 10, tw, 28, 0
	Color 255, 240, 235
	Text w / 2, TOP_H + 24, t, 1, 1
End Function

Function LogTop%()
	; below the debt banner, which is centred and may reach this far right on a small window
	If Money < 0 And GraphicsWidth() - LOG_W - 8 < GraphicsWidth() / 2 + 290 Then Return TOP_H + 44
	Return TOP_H + 12
End Function

Function DrawLog(w)
	Local i, y, n = LogLineCount(), s$, x = w - LOG_W - 8, top = LogTop()
	If n = 0 Then Return
	; on a small window only the newest lines, or it would cover the map
	DrawPanel x, top, LOG_W, LogHeight()
	SetFont SmallFont
	y = top + 8
	For i = 9 - LOG_SHOWN To 8
		If LogText(i) <> ""
			s = LogText(i)
			While StringWidth(s) > LOG_W - 22 : s = Left(s, Len(s) - 1) : Wend
			If i = 8 Then Color 255, 244, 200 Else Color 160, 172, 206
			Text x + 11, y, s
			y = y + 18
		EndIf
	Next
	SetFont BodyFont
End Function

Function DrawToolbar()
	Local i, x, y = ToolbarY(), name$, cost$, price, on, bw = ToolBtnW()
	For i = 1 To 6
		x = ToolbarX0() + (i - 1) * (bw + TB_GAP)
		Select i
			Case TOOL_STATION : name = "Station" : price = COST_STATION : cost = MoneyText(COST_STATION)
			Case TOOL_DOME : name = "Dome" : price = COST_DOME : cost = MoneyText(COST_DOME)
			Case TOOL_EXTRACTOR : name = "Extractor" : price = COST_EXTRACTOR : cost = MoneyText(COST_EXTRACTOR)
			Case TOOL_LINE : name = "Line" : price = COST_TRACK : cost = MoneyText(COST_TRACK) + " / tile"
			Case TOOL_TRAIN : name = "Train" : price = COST_TRAIN : cost = MoneyText(COST_TRAIN)
			Case TOOL_DEMOLISH : name = "Demolish" : price = -99999 : cost = "half back"
		End Select
		on = (Tool = i)
		DrawButton x, y, bw, TB_BTN_H, on
		If i = TOOL_DEMOLISH
			DrawIcon IC_TRASH, x + bw / 2 - 12, y + 12, ON_BUTTON + on
		Else
			DrawBlock ToolPic(i, on), x + (bw - ICON_W) / 2, y + 5
		EndIf
		SetFont SmallFont
		Color 150, 170, 215 : If on Then Color 225, 245, 255
		Text x + 9, y + 6, i
		Color 235, 240, 250
		Text x + bw / 2, y + 54, name, 1, 1
		If Money < price Then Color 255, 110, 100 Else Color 255, 214, 90
		Text x + bw / 2, y + 69, cost, 1, 1
	Next
	SetFont BodyFont
End Function

; Text on a dark backing; green or red frame.
Function TipBox(x, y, s$, ok)
	Local tw = StringWidth(s) + 18
	If x + tw > GraphicsWidth() - 4 Then x = GraphicsWidth() - 4 - tw
	If x < 4 Then x = 4
	If y > ToolbarY() - 30 Then y = ToolbarY() - 30
	Color 10, 14, 28 : Rect x, y, tw, 26, 1
	If ok Then Color 110, 235, 130 Else Color 255, 100, 90
	Rect x, y, tw, 26, 0 : Rect x, y, 4, 26, 1
	Color 240, 244, 250
	Text x + 11, y + 13, s, 0, 1
End Function

; ---- Labels over stations: the crates and the people waiting there ----

Function DrawChips()
	Local st, n, p, j, x, y, s$, tw, half#
	If CamDist > 34 Or WaitingForPanel Then Return
	SetFont SmallFont
	For st = 1 To StationCount
		If StSize(st) > 0
			If st = 1 Then n = PadCargo(1) + PadCargo(2) + PadCargo(3) Else n = StationCargo(st)
			p = 0
			For j = 0 To MAX_STATIONS : p = p + Waiting(st, j) : Next
			If n > 0 Or p > 0
				half = (StSize(st) - 1) * 0.5
				CameraProject Camera, StX(st) + half, 0.2, StZ(st) + half + 0.8 + half
				x = ProjectedX() : y = ProjectedY()
				If ProjectedZ() > 0 And y > TOP_H + 10 And y < ToolbarY() - 30
					s = ""
					If n > 0 Then If st = 1 Then s = n + " = " + MoneyText(CargoValue()) Else s = n + "/" + STATION_STORE
					tw = 8
					If n > 0 Then tw = tw + 26 + StringWidth(s)
					If p > 0 Then tw = tw + 26 + StringWidth(p)
					If n > 0 And p > 0 Then tw = tw + 6
					x = x - tw / 2
					Color 16, 22, 40 : Rect x, y, tw, 24, 1
					If st > 1 And n >= STATION_STORE Then Color 255, 150, 50 Else Color 78, 104, 160
					Rect x, y, tw, 24, 0
					If n > 0
						DrawBlockRect IconStrip(ON_PANEL), x + 2, y + 1, 0, 1, 24, 22, IC_CRATE
						Color 235, 240, 250
						If st > 1 And n >= STATION_STORE Then Color 255, 170, 80
						Text x + 28, y + 12, s, 0, 1
						x = x + 32 + StringWidth(s)
					EndIf
					If p > 0
						DrawBlockRect IconStrip(ON_PANEL), x + 2, y + 1, 0, 1, 24, 22, IC_PERSON
						Color 235, 240, 250
						Text x + 28, y + 12, p, 0, 1
					EndIf
				EndIf
			EndIf
		EndIf
	Next
	SetFont BodyFont
End Function

; What the rocket will pay for the crates at the pad.
Function CargoValue%()
	Return PadCargo(RES_ICE) * PRICE_ICE + PadCargo(RES_ORE) * PRICE_ORE + PadCargo(RES_CRYSTAL) * PRICE_CRYSTAL
End Function

; ---- The card about what is under the mouse ----

Dim InfoLine$(5), InfoTone(5)           ; tone: 0 plain, 1 good, 2 bad, 3 dim
Global InfoCount = 0, InfoTitle$ = ""

Function AddInfo(s$, tone = 0)
	If InfoCount < 5 Then InfoLine(InfoCount) = s : InfoTone(InfoCount) = tone : InfoCount = InfoCount + 1
End Function

Function PriceOf%(res)
	If res = RES_ICE Then Return PRICE_ICE
	If res = RES_ORE Then Return PRICE_ORE
	Return PRICE_CRYSTAL
End Function

Function Titled$(s$)
	Return Upper(Left(s, 1)) + Mid(s, 2)
End Function

; The train nearest to a point of the screen, within 26 pixels; 0 if none.
Function TrainUnder%(mx, my)
	Local id, i, d#, best = 0, bd# = 26
	For id = 1 To TrainCount
		If TrLine(id) <> 0 And TrCar(id, 0) <> 0
			For i = 0 To TRAIN_CARS - 1
				CameraProject Camera, EntityX(TrCar(id, i), True), RAIL_TOP + 0.15, EntityZ(TrCar(id, i), True)
				d = Sqr((ProjectedX() - mx) * (ProjectedX() - mx) + (ProjectedY() - my) * (ProjectedY() - my))
				If d < bd Then bd = d : best = id
			Next
		EndIf
	Next
	Return best
End Function

; Fills the card for a building, a train, or a deposit. With nothing to say InfoCount stays 0.
Function MakeInfo(x, z, train)
	Local b, st, n, j, d, left, i
	InfoCount = 0 : InfoTitle = ""
	If train > 0
		InfoTitle = "Train"
		AddInfo "Riders " + TrainPassengers(train) + " of " + TRAIN_SEATS
		AddInfo "Crates " + TrainCargoCount(train) + " of " + TRAIN_CARGO
		AddInfo "Upkeep " + MoneyText(UPKEEP_TRAIN) + " a day", 3
		Return
	EndIf
	If InMap(x, z) = 0 Then Return
	b = Occupant(x, z)
	If b = 0
		If Deposit(x, z) <> 0
			InfoTitle = Titled(ResourceName(Deposit(x, z))) + " deposit"
			AddInfo "A crate sells for " + MoneyText(PriceOf(Deposit(x, z)))
			AddInfo "Extractors reach " + EXTRACTOR_RANGE + " tiles from a station", 3
		EndIf
		Return
	EndIf
	st = BStation(b)
	Select BKind(b)
		Case B_EXTRACTOR
			InfoTitle = Titled(ResourceName(BRes(b))) + " extractor"
			Select ExtractorState(b)
				Case EX_WORKING : AddInfo "Working: " + ExtractorRate(b) + " crates a day", 1
				Case EX_IDLE : AddInfo "Stopped: no workers", 2
				Case EX_FULL : AddInfo "Stopped: the station is full", 2
			End Select
			AddInfo "Workers " + BWorkers(b) + " of " + EXTRACTOR_WORKERS
			If ExtractorState(b) = EX_IDLE Then AddInfo "House more colonists at its station", 3
			If ExtractorState(b) = EX_FULL Then AddInfo "Add a train to take crates away", 3
			AddInfo "A crate sells for " + MoneyText(PriceOf(BRes(b))), 3
		Case B_DOME
			InfoTitle = "Dome"
			left = StResidents(st)
			If st = 1 Then left = left - BASECAMP_HOUSING
			For i = 1 To b - 1
				If BKind(i) = B_DOME And BStation(i) = st Then left = left - DOME_HOUSING
			Next
			If left < 0 Then left = 0
			If left > DOME_HOUSING Then left = DOME_HOUSING
			AddInfo "Beds in use " + left + " of " + DOME_HOUSING
			If left = 0 Then AddInfo "Empty: waiting for colonists", 3
		Case B_STATION
			n = 0
			For j = 0 To MAX_STATIONS : n = n + Waiting(st, j) : Next
			If st = 1
				InfoTitle = "Landing pad"
				AddInfo "Crates for the rocket " + (PadCargo(1) + PadCargo(2) + PadCargo(3)) + ", worth " + MoneyText(CargoValue())
			Else
				InfoTitle = "Station"
				If NextLine(1, st) = 0 Then AddInfo "No line to the landing pad", 2
				If StationCargo(st) >= STATION_STORE Then AddInfo "Crates " + StationCargo(st) + " of " + STATION_STORE + ": full", 2 Else AddInfo "Crates " + StationCargo(st) + " of " + STATION_STORE
			EndIf
			AddInfo "Residents " + StResidents(st) + ", beds " + StationHousing(st)
			If OpenJobs(st) > 0 Then AddInfo "Open jobs " + OpenJobs(st), 3
			If n > 0 Then AddInfo "Waiting for a train " + n, 3
	End Select
End Function

Function DrawInfo()
	Local i, w = 0, h, x = 8, y
	If Tool <> TOOL_NONE Or WaitingForPanel Then Return
	If HoverLock Then MakeInfo HovX, HovZ, 0 Else If HovX < 0 Then Return Else MakeInfo HovX, HovZ, TrainUnder(MouseX(), MouseY())
	If InfoCount = 0 Then Return
	SetFont HeadFont : w = StringWidth(InfoTitle)
	SetFont BodyFont
	For i = 0 To InfoCount - 1
		If StringWidth(InfoLine(i)) > w Then w = StringWidth(InfoLine(i))
	Next
	w = w + 32 : h = 46 + InfoCount * 20
	y = ToolbarY() - h - 10
	DrawPanel x, y, w, h
	SetFont HeadFont : Color 255, 214, 90
	Text x + 16, y + 10, InfoTitle
	SetFont BodyFont
	For i = 0 To InfoCount - 1
		Select InfoTone(i)
			Case 1 : Color 110, 235, 130
			Case 2 : Color 255, 120, 105
			Case 3 : Color 150, 164, 200
			Default : Color 235, 240, 250
		End Select
		Text x + 16, y + 36 + i * 20, InfoLine(i)
	Next
End Function

; ---- The first steps: one line of advice until the first crates reach the pad ----

Function GuideText$()
	Local b, stations = 0, joined = 0, ex = 0, domes = 0, working = 0, st
	If Day > 4 Then Return ""
	For st = 2 To StationCount
		If StSize(st) > 0 Then stations = stations + 1 : joined = joined + (NextLine(1, st) > 0)
	Next
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR Then ex = ex + 1 : working = working + (BWorkers(b) > 0)
		If BKind(b) = B_DOME Then domes = domes + 1
	Next
	If stations = 0 And ex = 0 Then Return "Build a station beside blue ice (key 1)"
	If stations > 0 And joined = 0 Then Return "Join the station to the landing pad (key 4)"
	If ex = 0 Then Return "Build an extractor on the ice (key 3)"
	If domes = 0 Then Return "Build a dome by the station for workers (key 2)"
	If working = 0 Then Return "Workers come with the next rocket"
	Return ""
End Function

Function DrawGuide()
	Local s$ = GuideText(), w
	If s = "" Or GameResult <> GR_NONE Then Return
	w = StringWidth(s) + 52
	DrawPanel 8, TOP_H + 12, w, 38
	DrawIcon IC_INFO, 18, TOP_H + 19
	Color 235, 240, 250
	Text 46, TOP_H + 31, s, 0, 1
End Function

; ---- The rocket panel ----

Function DrawRocketPanel()
	Local l = PanelL(), t = PanelT(), m = PanelMax(), b = PanelButtonAt(MouseX(), MouseY()), i, x, n = RocketOffer, sp
	DrawPanel l, t, PANEL_W, PANEL_H
	SetFont HeadFont
	DrawIcon IC_ROCKET, l + 20, t + 16
	Color 255, 214, 90
	Text l + 52, t + 28, "Day " + Day + ": " + n + " colonists landed", 0, 1
	; a figure for each of them: those you take in blue, those who fly back dark
	sp = (PANEL_W - 56) / n
	If sp > 30 Then sp = 30
	For i = 0 To n - 1
		x = l + 24 + i * sp
		If i < PanelTake
			DrawFrame ON_ACTIVE, x, t + 52, 28, 34 : DrawBlockRect IconStrip(ON_ACTIVE), x + 4, t + 57, 2, 0, 20, 24, IC_PERSON
		Else
			DrawFrame ON_BUTTON, x, t + 52, 28, 34
		EndIf
	Next
	SetFont BodyFont
	DrawIcon IC_BED, l + 20, t + 100
	If m < n Then Color 255, 170, 80 Else Color 235, 240, 250
	Text l + 52, t + 112, "Free beds " + BedsForArrivals(), 0, 1
	DrawIcon IC_WRENCH, l + 200, t + 100
	If TotalOpenJobs() < PanelTake Then Color 255, 170, 80 Else Color 235, 240, 250
	Text l + 232, t + 112, "Open jobs " + TotalOpenJobs(), 0, 1
	DrawIcon IC_COIN, l + 372, t + 100
	Color 235, 240, 250
	Text l + 404, t + 112, "Wage " + MoneyText(WAGE) + " a day", 0, 1
	SetFont SmallFont
	Color 150, 164, 200
	If m = 0
		Text l + 24, t + 138, "No free beds. Build domes before the next rocket."
	ElseIf m < n
		Text l + 24, t + 138, "Only " + m + " can be housed. Build domes for more."
	ElseIf PanelTake > TotalOpenJobs()
		Text l + 24, t + 138, "More people than jobs: the idle ones still draw wages."
	Else
		Text l + 24, t + 138, "Everyone you take has a bed and a job."
	EndIf
	Text l + 24, t + 160, "Left and Right change the number, Enter takes them in."
	DrawButton l + 24, t + 190, 48, 48, b = 1
	DrawIcon IC_LEFT, l + 36, t + 202, ON_BUTTON + (b = 1)
	DrawButton l + 176, t + 190, 48, 48, b = 2
	DrawIcon IC_RIGHT, l + 188, t + 202, ON_BUTTON + (b = 2)
	SetFont BigFont
	Color 255, 255, 255
	Text l + 124, t + 214, PanelTake, 1, 1
	DrawButton l + PANEL_W - 224, t + 190, 200, 48, 1
	DrawIcon IC_CHECK, l + PANEL_W - 208, t + 202, ON_ACTIVE
	SetFont HeadFont
	Color 255, 255, 255
	If PanelTake = 0 Then Text l + PANEL_W - 108, t + 214, "Take none", 1, 1 Else Text l + PANEL_W - 108, t + 214, "Take " + PanelTake, 1, 1
	SetFont BodyFont
End Function

Function DrawResultBanner(w)
	Local t$, h = GraphicsHeight(), tw
	If GameResult = GR_WON Then t = "Colony founded: " + TARGET_POP + " colonists on day " + Day Else t = "Colony lost: " + LoseReason
	SetFont HeadFont
	tw = StringWidth(t) + 60
	DrawPanel (w - tw) / 2, h / 2 - 40, tw, 80
	If GameResult = GR_WON Then Color 110, 235, 130 Else Color 255, 100, 90
	Text w / 2, h / 2 - 8, t, 1, 1
	SetFont BodyFont
	Color 160, 172, 206
	Text w / 2, h / 2 + 20, "Esc to leave", 1, 1
End Function
