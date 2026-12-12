; audio.bb - sound effects and music. Every file is optional: a missing one is silent.

Global SndClick, SndMove, SndBounce, SndFall, SndCheckpoint, SndGoal, SndGem, SndTeleport, SndBumper
Global SndDoor, SndSwitch, SndCrack, SndGameOver, SndJump, SndRoll, SndWind, SndLife, SndTick, SndChange
Global MusicChannel = 0, MusicFile$ = "", MusicFade# = 1.0
Global RollChannel = 0, WindChannel = 0

Function LoadSfx(name$)
	For i = 1 To 3
		Select i
			Case 1 : f$ = "media/" + name + ".ogg"
			Case 2 : f$ = "media/" + name + ".wav"
			Case 3 : f$ = "media/" + name + ".mp3"
		End Select
		If FileType(f) = 1
			s = LoadSound(f)
			If s Then Return s
		EndIf
	Next
	Return 0
End Function

Function LoadAudio()
	SndClick = LoadSfx("interface-sounds/click")
	SndMove = LoadSfx("interface-sounds/move")
	SndBounce = LoadSfx("interface-sounds/bounce")
	SndFall = LoadSfx("512-sound-effects/fall")
	SndCheckpoint = LoadSfx("100-cc0-sfx/checkpoint")
	SndGoal = LoadSfx("lively-meadow/goal")
	SndGem = LoadSfx("512-sound-effects/gem")
	SndTeleport = LoadSfx("512-sound-effects/teleport")
	SndBumper = LoadSfx("100-cc0-sfx/bumper")
	If Not SndBumper Then SndBumper = SndBounce
	SndDoor = LoadSfx("100-cc0-sfx/door")
	SndSwitch = LoadSfx("100-cc0-sfx/switch")
	SndCrack = LoadSfx("100-cc0-sfx-2/crack")
	SndGameOver = LoadSfx("512-sound-effects/gameover")
	SndJump = LoadSfx("512-sound-effects/jump")
	SndRoll = LoadSfx("noise-loops/roll")
	SndWind = LoadSfx("noise-loops/wind")
	SndLife = LoadSfx("512-sound-effects/life")
	If Not SndLife Then SndLife = SndCheckpoint
	SndTick = LoadSfx("interface-sounds/tick")
	SndChange = SndTeleport
	If SndRoll Then LoopSound SndRoll
	If SndWind Then LoopSound SndWind
End Function

; Plays a sound effect at the sound volume, with an extra volume (0..1) and pitch factor (1 = as recorded).
Function Sfx(s, vol# = 1.0, pitch# = 1.0)
	If s = 0 Or SetSfxVol = 0 Then Return 0
	ch = PlaySound(s)
	ChannelVolume ch, vol * SetSfxVol / 100.0
	Return ch
End Function

Function MenuSfx(s)
	Sfx(s, 0.7)
End Function

; The file of a tune: the names the level files and the screens use.
Function TuneFile$(name$)
	Select name
		Case "logo" : Return "media/logo-sting/logo.mp3"
		Case "menu" : Return "media/heavenly-loop/menu.ogg"
		Case "level1" : Return "media/flowerbed-fields/level1.ogg"
		Case "level2" : Return "media/sky-blue-street/level2.ogg"
		Case "level3" : Return "media/blue-meadow/level3.ogg"
		Case "ending" : Return "media/lively-meadow/ending.mp3"
	End Select
	Return ""
End Function

; Starts a music file looping (does nothing when it already plays).
Function PlayTune(name$)
	f$ = TuneFile(name)
	If FileType(f) <> 1
		StopTune()
		Return
	EndIf
	If f = MusicFile And MusicChannel <> 0
		If ChannelPlaying(MusicChannel) Then Return
	EndIf
	StopTune()
	MusicChannel = PlayMusic(f)
	MusicFile = f
	MusicFade = 1.0
	UpdateMusicVolume()
End Function

Function StopTune()
	If MusicChannel <> 0 Then StopChannel MusicChannel
	MusicChannel = 0
	MusicFile = ""
End Function

Function UpdateMusicVolume()
	If MusicChannel <> 0 Then ChannelVolume MusicChannel, MusicFade * SetMusicVol / 100.0
End Function

; Called once a frame: keeps looping music going (some files do not loop by themselves).
Function UpdateMusic()
	If MusicChannel <> 0 And MusicFile <> ""
		If Not ChannelPlaying(MusicChannel)
			f$ = MusicFile
			MusicChannel = PlayMusic(f)
			UpdateMusicVolume()
		EndIf
	EndIf
End Function

; The rolling rumble and the wind follow the ball.
Function UpdateLoops(rollVol#, rollPitch#, windVol#)
	If SndRoll
		If RollChannel = 0 Then RollChannel = PlaySound(SndRoll)
		ChannelVolume RollChannel, rollVol * SetSfxVol / 100.0
	EndIf
	If SndWind
		If WindChannel = 0 Then WindChannel = PlaySound(SndWind)
		ChannelVolume WindChannel, windVol * SetSfxVol / 100.0
	EndIf
End Function

Function StopLoops()
	If RollChannel <> 0 Then StopChannel RollChannel
	If WindChannel <> 0 Then StopChannel WindChannel
	RollChannel = 0 : WindChannel = 0
End Function
