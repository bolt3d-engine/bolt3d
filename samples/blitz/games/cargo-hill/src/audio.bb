; audio.bb - sound effects, the engine's hum and the music, with the volume settings.

Function LoadSfx(name$)
	Local f$ = "media/sfx/" + name
	If FileType(f) <> 1 Then Return 0
	Return LoadSound(f)
End Function

Function LoadAudio()
	SndClick = LoadSfx("click.ogg") : SndMove = LoadSfx("move.ogg") : SndBack = LoadSfx("back.ogg")
	SndThud = LoadSfx("wood.ogg") : SndClang = LoadSfx("metal.ogg") : SndGlass = LoadSfx("glass.ogg")
	SndCoin = LoadSfx("coin.wav") : SndWin = LoadSfx("complete.wav") : SndFail = LoadSfx("fail.wav")
	SndBoing = LoadSfx("boing.ogg") : SndBuy = SndCoin
	SndEngine = LoadSfx("engine.wav")
	If SndEngine Then LoopSound SndEngine
End Function

Function PlaySfx(s, vol# = 1.0)
	If s = 0 Or SfxVol <= 0.001 Then Return 0
	Local ch = PlaySound(s)
	ChannelVolume ch, Min(1, vol * SfxVol)
	Return ch
End Function

; The engine's hum: rate is 0 (idle) to 1 (top speed); louder while a key drives the wheels.
Function EngineSound(rate#, onGas)
	If SndEngine = 0 Then Return
	If ChEngine = 0 Then ChEngine = PlaySound(SndEngine)
	If ChEngine = 0 Then Return
	rate = Clamp(rate, 0, 1.3)
	Local v# = 0.18 + 0.12 * onGas
	ChannelVolume ChEngine, v * SfxVol
	ChannelPitch ChEngine, 22050 * (0.8 + rate * 0.9)
End Function

Function StopEngine()
	If ChEngine <> 0 Then StopChannel ChEngine : ChEngine = 0
End Function

; Starts a tune (from media/music), unless it is already playing.
Function PlayTune(file$)
	If file = MusicFile And ChMusic <> 0 Then Return
	If ChMusic <> 0 Then StopChannel ChMusic : ChMusic = 0
	MusicFile = file
	If file = "" Then Return
	If FileType("media/music/" + file) <> 1 Then Return
	ChMusic = PlayMusic("media/music/" + file)
	If ChMusic Then ChannelVolume ChMusic, MusicVol * 0.6
End Function

; Call once a frame: PlayMusic plays once, so start the same file again when it ends.
Function UpdateMusic()
	If ChMusic = 0 Then Return
	If ChannelPlaying(ChMusic) = 0
		ChMusic = PlayMusic("media/music/" + MusicFile)
	EndIf
	If ChMusic Then ChannelVolume ChMusic, MusicVol * 0.6
End Function

Function LevelTune$(n)
	If n = 7 Then Return "night.mp3"
	If n Mod 2 = 1 Then Return "level1.mp3"
	Return "level2.mp3"
End Function
