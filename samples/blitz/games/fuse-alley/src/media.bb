; media.bb - the pictures, sounds and music, loaded once behind the loading screen, and the sounds a frame calls for.

; Frames of media/bomb-party/sheet.png (make-sheet.py there says how it was cut).
Const FR_FLOOR = 0
Const FR_EDGE = 1
Const FR_BLOCK = 2
Const FR_CRATE = 3
Const FR_BOMB = 4                ; 6 frames
Const FR_FLAME = 10              ; middle, row, left end, right end, column, top end, bottom end
Const FR_PU_BOMB = 17
Const FR_PU_FLAME = 18
Const FR_PU_SPARK = 19
Const FR_PLAYER = 20             ; 14 frames for each of the four

Global Sheet
Global SndBoom, SndDrop, SndPickup, SndOut, SndTick, SndWin, SndClick
Global MusicChannel, MusicFile$

; Loads one group a call (n = 1 to MEDIA_STEPS), so the loading screen can draw between them.
Const MEDIA_STEPS = 3
Function LoadMediaStep(n)
	Select n
		Case 1
			Sheet = LoadAnimImage("media/bomb-party/sheet.png", 32, 32, 0, 76)
			If Sheet = 0 Then RuntimeError "media/bomb-party/sheet.png is missing"
		Case 2
			SndBoom = LoadSound("media/512-sound-effects/boom.wav")
			SndDrop = LoadSound("media/512-sound-effects/drop.wav")
			SndPickup = LoadSound("media/512-sound-effects/pickup.wav")
			SndOut = LoadSound("media/512-sound-effects/out.wav")
			SndTick = LoadSound("media/512-sound-effects/tick.wav")
			SndWin = LoadSound("media/512-sound-effects/win.wav")
			SndClick = LoadSound("media/512-sound-effects/click.wav")
		Case 3
			LoadMazes()
	End Select
End Function

Function Sound(s)
	If s = 0 Then Return
	ch = PlaySound(s)
	ChannelVolume ch, SoundLevel()
End Function

; Plays a music file, again from its start when it ended (music plays once in Bolt). Call every frame.
Function KeepMusic(file$)
	If file <> MusicFile
		If MusicChannel <> 0 Then StopChannel MusicChannel
		MusicChannel = 0
		MusicFile = file
	EndIf
	If MusicFile = "" Then Return
	If MusicChannel = 0 Or (Not ChannelPlaying(MusicChannel))
		MusicChannel = PlayMusic(MusicFile)
	EndIf
	If MusicChannel <> 0 Then ChannelVolume MusicChannel, MusicLevel()
End Function

; The sounds of what changed since the last frame. It compares what every machine sees, so a guest hears the same
; bangs and pick-ups as the host without being told.
Global SeenBombs, SeenFlames, SeenAlive, SeenPower, SeenCount
Function SoundsOfFrame()
	flames = 0
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			If Flame(x, y) > 0 Then flames = flames + 1
		Next
	Next
	power = 0
	For p = 1 To MAX_PLAYERS
		power = power + PBombs(p) + PRange(p) + PSpeed(p)
	Next
	count = 0
	If Phase = PH_COUNT Then count = 3 - PhaseFrame * 3 / COUNT_FRAMES
	If Phase = PH_PLAY Or Phase = PH_COUNT
		If BombCount > SeenBombs Then Sound(SndDrop)
		If flames > SeenFlames Then Sound(SndBoom)
		If AliveCount() < SeenAlive Then Sound(SndOut)
		If power > SeenPower And SeenPower > 0 Then Sound(SndPickup)
		If count <> SeenCount And count > 0 Then Sound(SndTick)
	EndIf
	SeenBombs = BombCount : SeenFlames = flames : SeenAlive = AliveCount() : SeenPower = power : SeenCount = count
End Function
