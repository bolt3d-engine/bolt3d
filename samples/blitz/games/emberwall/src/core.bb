; core.bb - Emberwall: globals, settings, saved progress, sound, music, fonts and the little UI toolkit.

; ---------------------------------------------------------------- game states
Const ST_INTRO = 1, ST_AUTHOR = 2, ST_LOADING = 3, ST_TITLE = 4, ST_MENU = 5, ST_SETTINGS = 6, ST_CREDITS = 7
Const ST_SHOP = 8, ST_BATTLE = 9, ST_PAUSE = 10, ST_WON = 11, ST_LOST = 12, ST_ENDING = 13, ST_CONFIRM = 14

Const KEY_ESC = 1, KEY_1 = 2, KEY_2 = 3, KEY_3 = 4, KEY_4 = 5, KEY_P = 25, KEY_ENTER = 28, KEY_SPACE = 57
Const KEY_F1 = 59, KEY_F2 = 60, KEY_F3 = 61, KEY_F4 = 62, KEY_Q = 16, KEY_E = 18, KEY_TAB = 15

Const VW = 1280, VH = 720          ; the virtual screen every layout is written for

Global GW = 1280, GH = 720, sc# = 1.0
Global gameState = 0, prevState = 0, stateTime# = 0, settingsReturn = ST_MENU
Global frameNo = 0
Global DT# = 1.0 / 60.0

; input, read once a frame
Global mx, my, mHitL, mHitR, mDownL, mDownR, mWheel, mWheelLast, anyKeyHit
Global uiClicked                    ; a button took this frame's click

; fonts
Global fontTitle, fontHuge, fontBig, fontMed, fontSmall, fontTiny

; command line switches (all off by default)
Global cheats = 0, autoTest = 0, autoShots = 0, autoPhase = 0, autoLevel = 0, autoTimer# = 0
Global startLevelArg = 0, aiOnly = 0, noDefenders = 0, perfT = 0, quickTest = 0, fixedSeed = 0

; ---------------------------------------------------------------- settings
Global setMusic# = 0.6, setSfx# = 0.8, setSwap = 0, setShake = 1, setSize = 0, setNumbers = 1, setBars = 1

Function LoadSettings()
	f = ReadFile("settings.cfg")
	If f = 0 Then Return
	While Not Eof(f)
		l$ = ReadLine(f)
		p = Instr(l$, "=")
		If p > 0
			k$ = Lower(Trim(Left(l$, p - 1)))
			v$ = Trim(Mid(l$, p + 1))
			Select k$
				Case "music" : setMusic = Clamp(Float(v$), 0, 1)
				Case "sound" : setSfx = Clamp(Float(v$), 0, 1)
				Case "swapmouse" : setSwap = Int(v$) <> 0
				Case "shake" : setShake = Int(v$) <> 0
				Case "window" : setSize = Int(Clamp(Int(v$), 0, 2))
				Case "numbers" : setNumbers = Int(v$) <> 0
				Case "bars" : setBars = Int(v$) <> 0
			End Select
		EndIf
	Wend
	CloseFile f
End Function

Function SaveSettings()
	f = WriteFile("settings.cfg")
	If f = 0 Then Return
	WriteLine f, "; Emberwall settings"
	WriteLine f, "music=" + setMusic
	WriteLine f, "sound=" + setSfx
	WriteLine f, "swapmouse=" + setSwap
	WriteLine f, "shake=" + setShake
	WriteLine f, "window=" + setSize
	WriteLine f, "numbers=" + setNumbers
	WriteLine f, "bars=" + setBars
	CloseFile f
End Function

Function WindowW(s)
	Select s
		Case 1 : Return 1600
		Case 2 : Return 1920
	End Select
	Return 1280
End Function

Function WindowH(s)
	Select s
		Case 1 : Return 900
		Case 2 : Return 1080
	End Select
	Return 720
End Function

; ---------------------------------------------------------------- maths
Function Clamp#(v#, lo#, hi#)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
End Function

Function Lerp#(a#, b#, t#)
	Return a + (b - a) * t
End Function

Function Dist2D#(x1#, z1#, x2#, z2#)
	Return Sqr((x1 - x2) * (x1 - x2) + (z1 - z2) * (z1 - z2))
End Function

Function Smooth#(t#)
	t = Clamp(t, 0, 1)
	Return t * t * (3 - 2 * t)
End Function

; ---------------------------------------------------------------- sound
Const SND_FIREBALL = 1, SND_EXPLODE = 2, SND_BOULDER = 3, SND_WIND = 4, SND_METEOR = 5, SND_ARROW = 6
Const SND_SWORD = 7, SND_CATAPULT = 8, SND_WALLHIT = 9, SND_GATEHIT = 10, SND_GOBLIN = 11, SND_TROLL = 12
Const SND_BURN = 13, SND_CLICK = 14, SND_COIN = 15, SND_LEVELUP = 16, SND_FUSE = 17, SND_WITCH = 18, SND_HORN = 19
Const SND_COUNT = 19
Dim snd(SND_COUNT), sndLast(SND_COUNT), sndVol#(SND_COUNT)

Global musicCh = 0, musicName$ = "", musicLoop = 0

; The first of name.ogg, name.wav, name.mp3 that exists, or "".
Function FindMedia$(base$)
	If FileType(base$ + ".ogg") = 1 Then Return base$ + ".ogg"
	If FileType(base$ + ".wav") = 1 Then Return base$ + ".wav"
	If FileType(base$ + ".mp3") = 1 Then Return base$ + ".mp3"
	Return ""
End Function

Function LoadSfx(id, name$, vol# = 1.0)
	p$ = FindMedia("media/" + name$)
	If p$ <> "" Then snd(id) = LoadSound(p$)
	sndVol(id) = vol
End Function

Function LoadAllSounds()
	LoadSfx SND_FIREBALL, "fireball/fireball", 0.7
	LoadSfx SND_EXPLODE, "100-cc0-sfx/explosion", 0.8
	LoadSfx SND_BOULDER, "75-cc0-breaking-sfx/boulder", 0.9
	LoadSfx SND_WIND, "wind/wind", 0.9
	LoadSfx SND_METEOR, "meteor/meteor", 1.0
	LoadSfx SND_ARROW, "bow-and-arrow/arrow", 0.45
	LoadSfx SND_SWORD, "80-cc0-rpg-sfx/sword", 0.5
	LoadSfx SND_CATAPULT, "catapult/catapult", 0.7
	LoadSfx SND_WALLHIT, "75-cc0-breaking-sfx/wallhit", 0.6
	LoadSfx SND_GATEHIT, "75-cc0-breaking-sfx/gatehit", 0.8
	LoadSfx SND_GOBLIN, "goblins/goblin", 0.55
	LoadSfx SND_TROLL, "troll/troll", 0.8
	LoadSfx SND_BURN, "fire-crackling/burn", 0.5
	LoadSfx SND_CLICK, "ui-sounds/click", 0.7
	LoadSfx SND_COIN, "80-cc0-rpg-sfx/coin", 0.5
	LoadSfx SND_LEVELUP, "level-up/levelup", 0.8
	LoadSfx SND_FUSE, "fuse/bomb_fuse", 0.4
	LoadSfx SND_WITCH, "witch-cackle/witch", 1.0
	LoadSfx SND_HORN, "war-horns/horn", 0.8
End Function

; Plays a sound effect at the sound volume; the same sound at most once every 4 frames.
Function PlaySfx(id, vol# = 1.0)
	If id < 1 Or id > SND_COUNT Then Return
	If snd(id) = 0 Then Return
	If frameNo - sndLast(id) < 4 And sndLast(id) > 0 Then Return
	sndLast(id) = frameNo
	ch = PlaySound(snd(id))
	ChannelVolume ch, Clamp(vol * sndVol(id) * setSfx, 0, 1)
End Function

; The file of a music track, or "" when there is none.
Function TrackFile$(name$)
	Select name$
		Case "menu" : Return "media/for-the-king/menu.ogg"
		Case "battle1" : Return "media/battle-theme-a/battle1.ogg"
		Case "battle2" : Return "media/epic-march/battle2.ogg"
		Case "boss" : Return "media/dark-descent/boss.ogg"
		Case "victory" : Return "media/fanfare/victory.ogg"
		Case "defeat" : Return "media/defeat-theme/defeat.ogg"
	End Select
	Return ""
End Function

; Starts a music track (see TrackFile), unless it already plays. loop: start it over when it ends.
Function PlayTrack(name$, loopIt = 1)
	If name$ = musicName$ And musicCh <> 0
		If ChannelPlaying(musicCh) Then Return
	EndIf
	StopTrack()
	musicName$ = name$
	musicLoop = loopIt
	p$ = TrackFile(name$)
	If p$ = "" Then Return
	musicCh = PlayMusic(p$)
	If musicCh <> 0 Then ChannelVolume musicCh, setMusic
End Function

Function StopTrack()
	If musicCh <> 0
		If ChannelPlaying(musicCh) Then StopChannel musicCh
	EndIf
	musicCh = 0
	musicName$ = ""
End Function

Function UpdateMusic()
	If musicCh = 0 Then Return
	ChannelVolume musicCh, setMusic
	If Not ChannelPlaying(musicCh)
		If musicLoop
			p$ = TrackFile(musicName$)
			If p$ <> "" Then musicCh = PlayMusic(p$) : ChannelVolume musicCh, setMusic
		EndIf
	EndIf
End Function

; ---------------------------------------------------------------- fonts
Function LoadFonts()
	tf$ = "media/pixtura12/title.ttf"
	If FileType(tf$) <> 1 Then tf$ = "Georgia"
	bf$ = "Georgia"            ; a system serif: the pixel fonts are too wide for the panels
	fontTitle = LoadFont(tf$, Int(96 * sc))
	fontHuge = LoadFont(tf$, Int(56 * sc))
	fontBig = LoadFont(tf$, Int(36 * sc))
	fontMed = LoadFont(bf$, Int(22 * sc), True)
	fontSmall = LoadFont(bf$, Int(18 * sc), True)
	fontTiny = LoadFont(bf$, Int(15 * sc))
End Function

; ---------------------------------------------------------------- input
Function ReadInput()
	mx = MouseX() : my = MouseY()
	a = MouseHit(1) : b = MouseHit(2)
	da = MouseDown(1) : db = MouseDown(2)
	If setSwap
		mHitL = b : mHitR = a : mDownL = db : mDownR = da
	Else
		mHitL = a : mHitR = b : mDownL = da : mDownR = db
	EndIf
	z = MouseZ()
	mWheel = z - mWheelLast
	mWheelLast = z
	anyKeyHit = GetKey() <> 0
	uiClicked = 0
End Function

; Menus are clicked with the left button whatever the swap setting: these read the real button.
Function UIClick()
	If setSwap Then Return mHitR
	Return mHitL
End Function

; ---------------------------------------------------------------- drawing in virtual coordinates
Function VX(x#)
	Return Int(x * sc)
End Function

Function VY(y#)
	Return Int(y * sc)
End Function

Function VRect(x#, y#, w#, h#, solid = 1)
	Rect Int(x * sc), Int(y * sc), Int(w * sc + 0.5), Int(h * sc + 0.5), solid
End Function

; Text with a dark shadow. cx, cy centre it.
Function SText(x#, y#, s$, cx = 0, cy = 0, r = 255, g = 255, b = 255, shadow = 2)
	If cx = 2 Then x = x - StringWidth(s$) / sc : cx = 0
	If shadow > 0
		Color 0, 0, 0
		Text Int(x * sc) + shadow, Int(y * sc) + shadow, s$, cx, cy
	EndIf
	Color r, g, b
	Text Int(x * sc), Int(y * sc), s$, cx, cy
End Function

; A vertical gradient panel with a bevelled gold-brown border.
Function Panel(x#, y#, w#, h#, r1 = 52, g1 = 40, b1 = 34, r2 = 30, g2 = 22, b2 = 20)
	px = VX(x) : py = VY(y) : pw = VX(w) : ph = VY(h)
	Color 20, 14, 10
	Rect px - 3, py - 3, pw + 6, ph + 6
	Color 150, 112, 60
	Rect px - 2, py - 2, pw + 4, ph + 4, 0
	steps = ph / 4 + 1
	For i = 0 To steps - 1
		t# = Float(i) / steps
		Color Lerp(r1, r2, t), Lerp(g1, g2, t), Lerp(b1, b2, t)
		yy = py + i * 4
		hh = 4
		If yy + hh > py + ph Then hh = py + ph - yy
		If hh > 0 Then Rect px, yy, pw, hh
	Next
	Color 96, 72, 44
	Rect px, py, pw, ph, 0
End Function

Function MouseIn(x#, y#, w#, h#)
	Return mx >= VX(x) And mx < VX(x + w) And my >= VY(y) And my < VY(y + h)
End Function

; A button; returns True on the frame it is clicked. enabled 0 draws it greyed out.
Function Button(x#, y#, w#, h#, label$, enabled = 1, fnt = 0)
	hover = MouseIn(x, y, w, h) And enabled
	If hover
		Panel x, y, w, h, 120, 84, 40, 80, 50, 24
	ElseIf enabled
		Panel x, y, w, h, 84, 60, 36, 52, 36, 24
	Else
		Panel x, y, w, h, 50, 46, 44, 36, 34, 32
	EndIf
	If fnt = 0 Then fnt = fontMed
	SetFont fnt
	If enabled
		If hover Then SText x + w / 2, y + h / 2, label$, 1, 1, 255, 230, 160 Else SText x + w / 2, y + h / 2, label$, 1, 1, 240, 220, 190
	Else
		SText x + w / 2, y + h / 2, label$, 1, 1, 120, 115, 110
	EndIf
	If hover And UIClick() And uiClicked = 0
		uiClicked = 1
		PlaySfx SND_CLICK
		Return True
	EndIf
	Return False
End Function

; A horizontal bar: value of max, with colours.
Function Bar(x#, y#, w#, h#, value#, maxv#, r, g, b)
	Color 16, 12, 10
	VRect x - 2, y - 2, w + 4, h + 4
	Color 50, 44, 40
	VRect x, y, w, h
	f# = 0
	If maxv > 0 Then f = Clamp(value / maxv, 0, 1)
	Color r, g, b
	If f > 0 Then VRect x, y, w * f, h
	Color Min(255, r + 60), Min(255, g + 60), Min(255, b + 60)
	If f > 0 Then VRect x, y, w * f, h * 0.3
End Function

Function Min(a, b)
	If a < b Then Return a
	Return b
End Function

; A slider 0..1; returns the new value.
Function Slider#(x#, y#, w#, value#)
	Color 20, 16, 12
	VRect x, y + 8, w, 8
	Color 200, 150, 70
	VRect x, y + 8, w * value, 8
	Color 240, 210, 150
	VRect x + w * value - 6, y, 12, 24
	If mDownL Or (setSwap And mDownR)
		If MouseIn(x - 10, y - 6, w + 20, 36)
			value = Clamp((mx / sc - x) / w, 0, 1)
		EndIf
	EndIf
	Return value
End Function

; Word-wrapped text in the current font, in a column w wide; returns the height used (virtual pixels).
Function WrapText#(x#, y#, w#, s$, r = 235, g = 225, b = 205, cx = 0)
	lineH# = FontHeight() / sc + 2
	yy# = y
	words$ = s$ + " "
	cur$ = ""
	While Len(words$) > 0
		p = Instr(words$, " ")
		wd$ = Left(words$, p - 1)
		words$ = Mid(words$, p + 1)
		If wd$ = "|"
			WrapLine x, yy, w, cur$, r, g, b, cx : yy = yy + lineH : cur$ = ""
		ElseIf StringWidth(cur$ + " " + wd$) / sc > w And cur$ <> ""
			WrapLine x, yy, w, cur$, r, g, b, cx
			yy = yy + lineH
			cur$ = wd$
		Else
			If cur$ = "" Then cur$ = wd$ Else cur$ = cur$ + " " + wd$
		EndIf
	Wend
	If cur$ <> "" Then WrapLine x, yy, w, cur$, r, g, b, cx : yy = yy + lineH
	Return yy - y
End Function

Function WrapLine(x#, y#, w#, s$, r, g, b, cx)
	If cx Then SText x + w / 2, y, s$, 1, 0, r, g, b, 1 Else SText x, y, s$, 0, 0, r, g, b, 1
End Function

; The pointer: a small gold ring, or a target cross in battle.
Function DrawPointer(battle)
	If battle
		Color 255, 200, 90
		Oval mx - VX(14), my - VY(14), VX(28), VY(28), 0
		Line mx - VX(20), my, mx - VX(8), my
		Line mx + VX(8), my, mx + VX(20), my
		Line mx, my - VY(20), mx, my - VY(8)
		Line mx, my + VY(8), mx, my + VY(20)
	Else
		Color 30, 20, 10
		Oval mx - 1, my - 1, VX(12) + 2, VY(12) + 2
		Color 250, 210, 120
		Oval mx, my, VX(12), VY(12)
	EndIf
End Function
