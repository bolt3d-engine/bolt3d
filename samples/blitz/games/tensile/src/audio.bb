; audio.bb - sound effects and music with the volume settings.

Function LoadSfx(name$)
	Local s = LoadSound("media/" + name)
	Return s
End Function

Function LoadAudio()
	sClick = LoadSfx("interface-sounds/click.wav") : sHover = LoadSfx("interface-sounds/hover.wav")
	sStep = LoadSfx("100-cc0-sfx-2/step.wav") : sJump = LoadSfx("100-cc0-sfx-2/jump.wav") : sLand = LoadSfx("100-cc0-sfx-2/land.wav")
	sRopeFire = LoadSfx("rpg-sound-pack/rope_fire.wav") : sRopeAttach = LoadSfx("100-cc0-sfx-2/rope_attach.wav") : sRopeRelease = LoadSfx("100-cc0-sfx/rope_release.wav")
	sPulse = LoadSfx("sci-fi-sounds/pulse.wav") : sCharge = LoadSfx("sci-fi-sounds/charge.wav")
	sImpact = LoadSfx("100-cc0-sfx-2/impact.wav") : sBreak = LoadSfx("sci-fi-sounds/break.wav")
	sButton = LoadSfx("100-cc0-sfx-2/button.wav") : sDoor = LoadSfx("sci-fi-sounds/door.wav")
	sHum = LoadSfx("100-cc0-sfx-2/hum.ogg") : If sHum Then LoopSound sHum
	sComplete = LoadSfx("interface-sounds/complete.wav") : sGrab = LoadSfx("interface-sounds/grab.wav") : sDrop = LoadSfx("interface-sounds/drop.wav")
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
	If FileType("media/" + file) <> 1 Then Return
	chMusic = PlayMusic("media/" + file)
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
		chMusic = PlayMusic("media/" + gMusicFile)
		If chMusic = 0 Then Return
	EndIf
	; fades in slowly, out a little faster
	If gMusicLevel < gMusicVol Then gMusicLevel = Approach(gMusicLevel, gMusicVol, dt * 0.5) Else gMusicLevel = Approach(gMusicLevel, gMusicVol, dt * 0.8)
	ChannelVolume chMusic, gMusicLevel * 0.7
End Function
