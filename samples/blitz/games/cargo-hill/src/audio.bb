; audio.bb - sound effects, the engine's hum and the music, with the volume settings.

Function LoadSfx(name$)
	Local f$ = "media/" + name
	If FileType(f) <> 1 Then Return 0
	Return LoadSound(f)
End Function

Function LoadAudio()
	SndClick = LoadSfx("interface-sounds/click.ogg") : SndMove = LoadSfx("interface-sounds/move.ogg") : SndBack = LoadSfx("interface-sounds/back.ogg")
	SndThud = LoadSfx("100-cc0-sfx-2/wood.ogg") : SndClang = LoadSfx("100-cc0-sfx-2/metal.ogg") : SndGlass = LoadSfx("100-cc0-sfx/glass.ogg")
	SndCoin = LoadSfx("512-sound-effects/coin.wav") : SndWin = LoadSfx("512-sound-effects/complete.wav") : SndFail = LoadSfx("512-sound-effects/fail.wav")
	SndBoing = LoadSfx("100-cc0-sfx/boing.ogg") : SndBuy = SndCoin
	SndEngine = LoadSfx("engine/engine.wav")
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

; Starts a tune (its folder and file in media), unless it is already playing.
Function PlayTune(file$)
	If file = MusicFile And ChMusic <> 0 Then Return
	If ChMusic <> 0 Then StopChannel ChMusic : ChMusic = 0
	MusicFile = file
	If file = "" Then Return
	If FileType("media/" + file) <> 1 Then Return
	ChMusic = PlayMusic("media/" + file)
	If ChMusic Then ChannelVolume ChMusic, MusicVol * 0.6
End Function

; Call once a frame: PlayMusic plays once, so start the same file again when it ends.
Function UpdateMusic()
	If ChMusic = 0 Then Return
	If ChannelPlaying(ChMusic) = 0
		ChMusic = PlayMusic("media/" + MusicFile)
	EndIf
	If ChMusic Then ChannelVolume ChMusic, MusicVol * 0.6
End Function

Function LevelTune$(n)
	If n = 7 Then Return "moongate/night.mp3"
	If n Mod 2 = 1 Then Return "banjo-something/level1.mp3"
	Return "backfoot/level2.mp3"
End Function
