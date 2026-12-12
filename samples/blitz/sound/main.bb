; sound - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: loading and playing sounds. LoadSound reads a file; PlaySound starts it and gives back a channel, which you can
; ask about (ChannelPlaying) and change (ChannelVolume, ChannelPan, ChannelPitch), pause, resume or stop. SoundVolume,
; SoundPan and SoundPitch set how new channels of one sound start. LoopSound makes a sound repeat, and PlayMusic streams
; a long piece from a file.
; Keys: 1 to 6 play the six sound effects; L starts and stops the looping fire; M starts and stops the music; P pauses
; and resumes the music; Left and Right pan the music; Up and Down change its volume; W and S change its pitch; Esc quits.
; Run it with --mute to see it work without a sound.
;
; Media (see samples/blitz/CREDITS.md):
;   Interface Sounds (click, pickup, whoosh) and 50 RPG sound effects (hit, footstep, coins), by Kenney, CC0,
;     https://opengameart.org/content/interface-sounds and https://opengameart.org/content/50-rpg-sound-effects
;   Crystal Cave (song18), by cynicmusic, CC0, https://opengameart.org/content/crystal-cave-song18
;   Fireplace Sound loop, by PagDev, CC0, https://opengameart.org/content/fireplace-sound-loop
;   All were shortened or converted for Bolt.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/sound/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt sound example"

Const KEY_ESC = 1, KEY_L = 38, KEY_M = 50, KEY_P = 25, KEY_W = 17, KEY_S = 31
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

; Six short sound effects, kept in an array so that the keys 1 to 6 can use them in a loop.
Dim effect(6)
Dim effectFile$(6)
Dim effectName$(6)
Dim effectChannel(6)
effectFile(1) = "media/interface-sounds/click.ogg" : effectFile(2) = "media/interface-sounds/pickup.ogg" : effectFile(3) = "media/interface-sounds/whoosh.ogg"
effectFile(4) = "media/rpg-sounds/hit.ogg" : effectFile(5) = "media/rpg-sounds/footstep.ogg" : effectFile(6) = "media/rpg-sounds/coins.ogg"
effectName(1) = "click" : effectName(2) = "pickup" : effectName(3) = "whoosh"
effectName(4) = "hit" : effectName(5) = "footstep" : effectName(6) = "coins"
For i = 1 To 6
	effect(i) = LoadSound(effectFile(i))
Next

; The fire is a sound that repeats. LoopSound is set once, before it is played.
fire = LoadSound("media/fireplace/fire.ogg")
LoopSound fire
SoundVolume fire, 0.5                   ; 0 is silent, 1 is full; this is the volume new channels start at
fireChannel = 0

; The music is not loaded: PlayMusic streams the file while it plays.
musicChannel = 0
musicPaused = False
volume# = 0.6
pan# = 0.0                              ; -1 is the left speaker, 0 the middle, 1 the right
pitch = 44100                           ; the music's own rate; a higher number plays it faster and higher

; Draws a bar that shows a value from 0 to 1 inside a box.
Function Meter(x, y, w, value#)
	Color 90, 90, 100
	Rect x, y, w, 12, False
	Color 120, 200, 140
	Rect x + 1, y + 1, (w - 2) * value, 10, True
End Function

While Not KeyHit(KEY_ESC)
	; Keys 1 to 6 play an effect. Each PlaySound makes a new channel, so the same sound can overlap itself.
	For i = 1 To 6
		If KeyHit(i + 1) Then effectChannel(i) = PlaySound(effect(i))
	Next

	If KeyHit(KEY_L)
		If ChannelPlaying(fireChannel)
			StopChannel fireChannel
		Else
			fireChannel = PlaySound(fire)
		EndIf
	EndIf

	If KeyHit(KEY_M)
		If ChannelPlaying(musicChannel)
			StopChannel musicChannel
			musicPaused = False
		Else
			musicChannel = PlayMusic("media/crystal-cave/crystal_cave.ogg")
			ChannelVolume musicChannel, volume
			ChannelPan musicChannel, pan
			ChannelPitch musicChannel, pitch
		EndIf
	EndIf

	If KeyHit(KEY_P) And ChannelPlaying(musicChannel)
		musicPaused = Not musicPaused
		If musicPaused Then PauseChannel musicChannel Else ResumeChannel musicChannel
	EndIf

	; These keys change the music while it plays. The volume and pan stay between their limits.
	If KeyDown(KEY_UP) Then volume = volume + 0.01
	If KeyDown(KEY_DOWN) Then volume = volume - 0.01
	If KeyDown(KEY_RIGHT) Then pan = pan + 0.02
	If KeyDown(KEY_LEFT) Then pan = pan - 0.02
	If KeyDown(KEY_W) Then pitch = pitch + 300
	If KeyDown(KEY_S) Then pitch = pitch - 300
	If volume < 0 Then volume = 0
	If volume > 1 Then volume = 1
	If pan < -1 Then pan = -1
	If pan > 1 Then pan = 1
	If pitch < 11025 Then pitch = 11025
	If pitch > 88200 Then pitch = 88200
	If musicChannel <> 0
		ChannelVolume musicChannel, volume
		ChannelPan musicChannel, pan
		ChannelPitch musicChannel, pitch
	EndIf

	Cls
	Color 255, 255, 255
	Text 20, 14, "Sound: effects, a loop and music"
	Color 170, 170, 190
	Text 20, 34, "1-6 effects   L fire loop   M music   P pause   Left/Right pan   Up/Down volume   W/S pitch   Esc quit"

	; One row for each effect, lit while its channel is playing.
	For i = 1 To 6
		y = 80 + (i - 1) * 30
		If ChannelPlaying(effectChannel(i)) Then Color 255, 220, 90 Else Color 130, 130, 140
		Text 40, y, i + "  " + effectName(i)
		If ChannelPlaying(effectChannel(i)) Then Text 200, y, "playing"
	Next

	If ChannelPlaying(fireChannel) Then Color 255, 150, 60 Else Color 130, 130, 140
	Text 40, 280, "L  fire (loops)"
	If ChannelPlaying(fireChannel) Then Text 200, 280, "playing, and it will not stop by itself"

	If ChannelPlaying(musicChannel) Then Color 140, 200, 255 Else Color 130, 130, 140
	Text 40, 320, "M  music: Crystal Cave"
	If musicPaused
		Text 300, 320, "paused"
	ElseIf ChannelPlaying(musicChannel)
		Text 300, 320, "playing"
	EndIf

	Color 200, 200, 210
	Text 40, 380, "Volume" : Meter 160, 382, 300, volume
	Text 40, 410, "Pan" : Meter 160, 412, 300, (pan + 1) / 2
	Text 40, 440, "Pitch" : Meter 160, 442, 300, (pitch - 11025) / 77175.0
	Text 480, 380, Int(volume * 100) + " %"
	Text 480, 410, Left(Str(pan), 5)
	Text 480, 440, pitch + " Hz"
	Flip
Wend
End
