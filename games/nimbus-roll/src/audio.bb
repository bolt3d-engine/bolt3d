; audio.bb - sound effects and music. Every file is optional: a missing one is silent.

Global SndClick, SndMove, SndBounce, SndFall, SndCheckpoint, SndGoal, SndGem, SndTeleport, SndBumper
Global SndDoor, SndSwitch, SndCrack, SndGameOver, SndJump, SndRoll, SndWind, SndLife, SndTick, SndChange
Global MusicChannel = 0, MusicFile$ = "", MusicFade# = 1.0
Global RollChannel = 0, WindChannel = 0

Function LoadSfx(name$)
	For i = 1 To 3
		Select i
			Case 1 : f$ = "media/sfx/" + name + ".ogg"
			Case 2 : f$ = "media/sfx/" + name + ".wav"
			Case 3 : f$ = "media/sfx/" + name + ".mp3"
		End Select
		If FileType(f) = 1
			s = LoadSound(f)
			If s Then Return s
		EndIf
	Next
	Return 0
End Function

Function LoadAudio()
	SndClick = LoadSfx("click")
	SndMove = LoadSfx("move")
	SndBounce = LoadSfx("bounce")
	SndFall = LoadSfx("fall")
	SndCheckpoint = LoadSfx("checkpoint")
	SndGoal = LoadSfx("goal")
	SndGem = LoadSfx("gem")
	SndTeleport = LoadSfx("teleport")
	SndBumper = LoadSfx("bumper")
	If Not SndBumper Then SndBumper = SndBounce
	SndDoor = LoadSfx("door")
	SndSwitch = LoadSfx("switch")
	SndCrack = LoadSfx("crack")
	SndGameOver = LoadSfx("gameover")
	SndJump = LoadSfx("jump")
	SndRoll = LoadSfx("roll")
	SndWind = LoadSfx("wind")
	SndLife = LoadSfx("life")
	If Not SndLife Then SndLife = SndCheckpoint
	SndTick = LoadSfx("tick")
	SndChange = LoadSfx("change")
	If Not SndChange Then SndChange = SndTeleport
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

; Starts a music file looping (does nothing when it already plays).
Function PlayTune(name$)
	f$ = "media/music/" + name + ".ogg"
	If FileType(f) <> 1 Then f = "media/music/" + name + ".mp3"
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
