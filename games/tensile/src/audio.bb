; audio.bb - sound effects and music with the volume settings.

Function LoadSfx(name$)
	Local s = LoadSound("media/sfx/" + name)
	Return s
End Function

Function LoadAudio()
	sClick = LoadSfx("click.wav") : sHover = LoadSfx("hover.wav")
	sStep = LoadSfx("step.wav") : sJump = LoadSfx("jump.wav") : sLand = LoadSfx("land.wav")
	sRopeFire = LoadSfx("rope_fire.wav") : sRopeAttach = LoadSfx("rope_attach.wav") : sRopeRelease = LoadSfx("rope_release.wav")
	sPulse = LoadSfx("pulse.wav") : sCharge = LoadSfx("charge.wav")
	sImpact = LoadSfx("impact.wav") : sBreak = LoadSfx("break.wav")
	sButton = LoadSfx("button.wav") : sDoor = LoadSfx("door.wav")
	sHum = LoadSfx("hum.ogg") : If sHum Then LoopSound sHum
	sComplete = LoadSfx("complete.wav") : sGrab = LoadSfx("grab.wav") : sDrop = LoadSfx("drop.wav")
End Function

Function PlaySfx(s, vol# = 1.0)
	If s = 0 Then Return 0
	If gSfxVol <= 0.001 Then Return 0
	Local ch = PlaySound(s)
	ChannelVolume ch, Min(1, vol * gSfxVol)
	Return ch
End Function

; Starts a music file (looping), fading from the one playing.
Function Music(file$)
	If file = gMusicFile Then Return
	If chMusic <> 0 Then StopChannel chMusic : chMusic = 0
	gMusicFile = file
	If file = "" Then Return
	If FileType("media/music/" + file) <> 1 Then Return
	chMusic = PlayMusic("media/music/" + file)
	gMusicLevel = 0
	If chMusic Then ChannelVolume chMusic, 0
End Function

; The room hum of a chamber (on), or none (off).
Function Hum(on)
	If on
		If chHum = 0 And sHum <> 0 Then chHum = PlaySound(sHum)
		If chHum Then ChannelVolume chHum, 0.18 * gSfxVol
	ElseIf chHum <> 0
		StopChannel chHum : chHum = 0
	EndIf
End Function

Function UpdateMusic(dt#)
	If chMusic = 0 Then Return
	If ChannelPlaying(chMusic) = 0
		; PlayMusic plays once: start the same file over, so it loops
		chMusic = PlayMusic("media/music/" + gMusicFile)
		If chMusic = 0 Then Return
	EndIf
	Local target# = gMusicVol
	If gMusicLevel < target Then gMusicLevel = Min(target, gMusicLevel + dt * 0.5)
	If gMusicLevel > target Then gMusicLevel = Max(target, gMusicLevel - dt * 0.8)
	ChannelVolume chMusic, gMusicLevel * 0.7
End Function
