; hud.bb - the 2D layer over the play screen: top bar, toolbar, speed buttons, event log, tips, rocket panel.
; Everything is laid out from GraphicsWidth() and GraphicsHeight().

Const TOOL_NONE = 0, TOOL_STATION = 1, TOOL_DOME = 2, TOOL_EXTRACTOR = 3, TOOL_LINE = 4, TOOL_TRAIN = 5, TOOL_DEMOLISH = 6
Const TOP_H = 40, TB_BTN_W = 112, TB_BTN_H = 42, TB_GAP = 6, TB_MARGIN = 8
Const LOG_W = 340, SPEED_BTN_W = 38, SPEED_BTN_H = 26
Const PANEL_W = 500, PANEL_H = 200

Global Tool = TOOL_NONE
Global Speed = 1                      ; 0 paused, 1, 2, 3 ticks per frame
Global PanelTake = 0                  ; the number on the rocket panel
Global TipText$ = "", TipOk = 1       ; what the mouse would do, drawn by the cursor
Global TipX = 0, TipY = 0
Global HudMsg$ = "", HudMsgFrames = 0 ; a short message above the toolbar
Global HeadFont = 0, BodyFont = 0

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
	If HeadFont = 0
		HeadFont = LoadFont("Helvetica", 26, True)
		BodyFont = LoadFont("Helvetica", 15, True)
	EndIf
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

Function DrawPanel(x, y, w, h)
	Color 14, 18, 34 : Rect x, y, w, h, 1
	Color 84, 100, 156 : Rect x, y, w, h, 0
End Function

Function DrawButton(x, y, w, h, active, enabled = 1)
	If active Then Color 58, 84, 150 Else Color 28, 36, 62
	Rect x, y, w, h, 1
	If active Then Color 255, 214, 90 Else Color 84, 100, 156
	Rect x, y, w, h, 0
	If enabled Then Color 225, 230, 240 Else Color 120, 124, 140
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
	For i = 1 To 8
		If LogText(i) <> "" Then n = n + 1
	Next
	Return n
End Function

Function LogHeight()
	Return LogLineCount() * 18 + 12
End Function

Function PanelL()
	Return (GraphicsWidth() - PANEL_W) / 2
End Function

Function PanelT()
	Return (GraphicsHeight() - PANEL_H) / 2 - 20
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
	If InRect(mx, my, l + 150, t + 118, 40, 36) Then Return 1
	If InRect(mx, my, l + 270, t + 118, 40, 36) Then Return 2
	If InRect(mx, my, l + PANEL_W - 150, t + 118, 126, 36) Then Return 3
	Return 0
End Function

; True where a click belongs to the interface and not to the map.
Function OverHud(mx, my)
	If WaitingForPanel And GameResult = GR_NONE Then Return 1
	If my < TOP_H Or my >= ToolbarY() - 4 Then Return 1
	If mx >= GraphicsWidth() - LOG_W - 8 And my < TOP_H + 4 + LogHeight() And LogLineCount() > 0 Then Return 1
	Return 0
End Function

; ---- Drawing ----

Function DrawHud()
	Local w = GraphicsWidth(), h = GraphicsHeight()
	SetFont BodyFont
	DrawTopBar w
	DrawDebtWarning w
	DrawLog w
	DrawToolbar
	If HudMsgFrames > 0
		HudMsgFrames = HudMsgFrames - 1
		TipBox w / 2 - StringWidth(HudMsg) / 2 - 8, ToolbarY() - 34, HudMsg, 0
	EndIf
	If TipText <> "" Then TipBox TipX, TipY, TipText, TipOk
	If WaitingForPanel And GameResult = GR_NONE Then DrawRocketPanel
	If GameResult <> GR_NONE Then DrawResultBanner w
End Function

; Money, day, rocket, colonists and the coming payday; on a narrow window the same in shorter words.
Function DrawTopBar(w)
	Local x = 12, i, lbl$, short, gap, bill = PaydayBill()
	Local tDay$, tRocket$, tPop$, tPay$, room
	DrawPanel 0, 0, w, TOP_H
	SetFont HeadFont
	If Money < 0 Then Color 255, 100, 90 Else Color 255, 214, 90
	Text x, TOP_H / 2, MoneyText(Money), 0, 1
	x = x + StringWidth(MoneyText(Money)) + 24
	SetFont BodyFont
	room = SpeedBtnX(0) - 12 - x
	For short = 0 To 1
		If short = 0
			tDay = "Day " + Day + " of " + DEADLINE_DAY
			If RocketOnPad Then tRocket = "Lift-off in " + TimeText(ROCKET_LEAVES - DayTick) Else tRocket = "Next rocket in " + TimeText(DAY_TICKS - DayTick)
			tPop = Population() + " / " + TARGET_POP + " colonists"
			tPay = "Payday " + MoneyText(-bill)
			gap = 24
		Else
			tDay = "Day " + Day + "/" + DEADLINE_DAY
			If RocketOnPad Then tRocket = "Lift-off " + TimeText(ROCKET_LEAVES - DayTick) Else tRocket = "Rocket " + TimeText(DAY_TICKS - DayTick)
			tPop = Population() + "/" + TARGET_POP
			tPay = "Pay " + MoneyText(-bill)
			gap = 12
		EndIf
		If StringWidth(tDay + tRocket + tPop + tPay) + 3 * gap <= room Then Exit
	Next
	Color 225, 230, 240
	Text x, TOP_H / 2, tDay, 0, 1
	x = x + StringWidth(tDay) + gap
	If RocketOnPad And ROCKET_LEAVES - DayTick < 900 Then Color 255, 170, 80
	Text x, TOP_H / 2, tRocket, 0, 1
	x = x + StringWidth(tRocket) + gap
	Color 225, 230, 240
	Text x, TOP_H / 2, tPop, 0, 1
	x = x + StringWidth(tPop) + gap
	; the bill turns red when there is not enough money to pay it
	If bill > Money Then Color 255, 100, 90 Else Color 225, 230, 240
	Text x, TOP_H / 2, tPay, 0, 1
	Color 225, 230, 240
	For i = 0 To 3
		DrawButton SpeedBtnX(i), (TOP_H - SPEED_BTN_H) / 2, SPEED_BTN_W, SPEED_BTN_H, Speed = i
		If i = 0 Then lbl = "||" Else lbl = i + "x"
		Text SpeedBtnX(i) + SPEED_BTN_W / 2, TOP_H / 2, lbl, 1, 1
	Next
End Function

Function DrawDebtWarning(w)
	If Money >= 0 Then Return
	Local t$ = "IN DEBT: colonists leave at payday"
	If DebtStreak >= 1 Then t = t + " - one more payday in debt ends the game"
	Local tw = StringWidth(t) + 24
	Color 150, 24, 24 : Rect (w - tw) / 2, TOP_H + 4, tw, 26, 1
	Color 255, 120, 110 : Rect (w - tw) / 2, TOP_H + 4, tw, 26, 0
	Color 255, 240, 235
	Text w / 2, TOP_H + 17, t, 1, 1
End Function

Function DrawLog(w)
	Local i, y, n = LogLineCount(), s$
	If n = 0 Then Return
	Local x = w - LOG_W - 8, top = TOP_H + 4
	; below the debt banner, which is centred and may reach this far right on a small window
	If Money < 0 And x < (w + 400) / 2 Then top = TOP_H + 34
	DrawPanel x, top, LOG_W, n * 18 + 12
	y = top + 6
	For i = 1 To 8
		If LogText(i) <> "" Then
			s = LogText(i)
			While StringWidth(s) > LOG_W - 16 : s = Left(s, Len(s) - 1) : Wend
			If i = 8 Then Color 255, 244, 200 Else Color 175, 184, 210
			Text x + 8, y, s
			y = y + 18
		EndIf
	Next
End Function

Function DrawToolbar()
	Local i, x, y = ToolbarY(), name$, cost$
	For i = 1 To 6
		x = ToolbarX0() + (i - 1) * (ToolBtnW() + TB_GAP)
		Select i
			Case TOOL_STATION : name = "Station" : cost = MoneyText(COST_STATION)
			Case TOOL_DOME : name = "Dome" : cost = MoneyText(COST_DOME)
			Case TOOL_EXTRACTOR : name = "Extractor" : cost = MoneyText(COST_EXTRACTOR)
			Case TOOL_LINE : name = "Line" : cost = MoneyText(COST_TRACK) + " / tile"
			Case TOOL_TRAIN : name = "Train" : cost = MoneyText(COST_TRAIN)
			Case TOOL_DEMOLISH : name = "Demolish" : cost = "half back"
		End Select
		DrawButton x, y, ToolBtnW(), TB_BTN_H, Tool = i
		Text x + ToolBtnW() / 2, y + 13, i + " " + name, 1, 1
		Color 255, 214, 90
		Text x + ToolBtnW() / 2, y + 30, cost, 1, 1
	Next
End Function

; Text on a dark backing; green or red frame.
Function TipBox(x, y, s$, ok)
	Local tw = StringWidth(s) + 16
	If x + tw > GraphicsWidth() - 4 Then x = GraphicsWidth() - 4 - tw
	If x < 4 Then x = 4
	Color 10, 12, 24 : Rect x, y, tw, 24, 1
	If ok Then Color 110, 235, 130 Else Color 255, 100, 90
	Rect x, y, tw, 24, 0
	Color 240, 244, 250
	Text x + 8, y + 12, s, 0, 1
End Function

Function DrawRocketPanel()
	Local l = PanelL(), t = PanelT(), m = PanelMax(), b = PanelButtonAt(MouseX(), MouseY())
	DrawPanel l, t, PANEL_W, PANEL_H
	Color 255, 214, 90
	SetFont HeadFont
	Text l + 20, t + 16, "Rocket landed with " + RocketOffer + " colonists"
	SetFont BodyFont
	Color 225, 230, 240
	Text l + 20, t + 62, "Beds free: " + BedsForArrivals()
	If m < RocketOffer Then Text l + 20, t + 84, "Only " + m + " can be housed."
	Text l + 260, t + 62, "Open jobs: " + TotalOpenJobs()
	Text l + 260, t + 84, "Wage " + MoneyText(WAGE) + " a day each"
	Text l + 20, t + 136, "Take:", 0, 1
	DrawButton l + 150, t + 118, 40, 36, b = 1
	Text l + 170, t + 136, "<", 1, 1
	Color 255, 255, 255
	SetFont HeadFont
	Text l + 230, t + 136, "[ " + PanelTake + " ]", 1, 1
	SetFont BodyFont
	DrawButton l + 270, t + 118, 40, 36, b = 2
	Text l + 290, t + 136, ">", 1, 1
	DrawButton l + PANEL_W - 150, t + 118, 126, 36, b = 3
	Text l + PANEL_W - 87, t + 136, "Take (Enter)", 1, 1
	Color 150, 158, 184
	Text l + 20, t + PANEL_H - 22, "Left / Right or the mouse change the number."
End Function

Function DrawResultBanner(w)
	Local t$, h = GraphicsHeight()
	If GameResult = GR_WON Then t = "Colony founded: " + TARGET_POP + " colonists on day " + Day Else t = "Colony lost: " + LoseReason
	DrawPanel w / 2 - 260, h / 2 - 40, 520, 80
	SetFont HeadFont
	If GameResult = GR_WON Then Color 110, 235, 130 Else Color 255, 100, 90
	Text w / 2, h / 2 - 8, t, 1, 1
	SetFont BodyFont
	Color 175, 184, 210
	Text w / 2, h / 2 + 22, "Esc to leave", 1, 1
End Function
