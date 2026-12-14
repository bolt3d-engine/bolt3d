; soundfx - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: Bolt's sound effects. ChannelLowPass muffles a channel, ChannelHighPass thins it, WorldReverb puts everything
; in a room, and ChannelReverb keeps one sound out of that room. These commands do not run on real Blitz3D.
; Keys: 1 to 7 choose the room; Left and Right muffle the music less or more; Down and Up change how loud the reverb
; is; T thins the music (four steps); D keeps the beep dry or lets it into the room; Esc quits.
; Run it with --mute to see it work without a sound. "-- autotest" goes through a few settings by itself and ends.
;
; Media (see samples/blitz/CREDITS.md):
;   Crystal Cave (song18), by cynicmusic, CC0, https://opengameart.org/content/crystal-cave-song18
;   Interface Sounds (pickup), by Kenney, CC0, https://opengameart.org/content/interface-sounds
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/soundfx/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt sound effects"

Const KEY_ESC = 1, KEY_T = 20, KEY_D = 32, KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

Dim room$(7)
room(1) = "" : room(2) = "bathroom" : room(3) = "concerthall" : room(4) = "cave"
room(5) = "stonecorridor" : room(6) = "underwater" : room(7) = "sewerpipe"

beep = LoadSound("media/interface-sounds/pickup.ogg")
musicChannel = 0

current = 1                 ; the room
mix# = 1.0                  ; how loud the reverb is
muffle# = 0.0               ; ChannelLowPass
thin# = 0.0                 ; ChannelHighPass
dry = False                 ; the beep stays out of the room

autotest = Instr(CommandLine(), "autotest") > 0
frame = 0
nextBeep = 30

While Not KeyHit(KEY_ESC)
	For i = 1 To 7
		If KeyHit(i + 1) Then current = i
	Next
	If KeyDown(KEY_RIGHT) Then muffle = muffle + 0.01
	If KeyDown(KEY_LEFT) Then muffle = muffle - 0.01
	If KeyDown(KEY_UP) Then mix = mix + 0.01
	If KeyDown(KEY_DOWN) Then mix = mix - 0.01
	If KeyHit(KEY_T)
		thin = thin + 0.25
		If thin > 0.75 Then thin = 0
	EndIf
	If KeyHit(KEY_D) Then dry = Not dry

	If autotest
		frame = frame + 1
		If frame = 40 Then current = 4
		If frame = 80 Then current = 6 : muffle = 0.9
		If frame = 120 Then mix = 0.5 : thin = 0.5 : dry = True
	EndIf

	If muffle < 0 Then muffle = 0
	If muffle > 1 Then muffle = 1
	If mix < 0 Then mix = 0
	If mix > 1 Then mix = 1

	; The music plays once through, so it is started again when it ends. A new channel starts with no filters,
	; which is why they are set every frame.
	If Not ChannelPlaying(musicChannel) Then musicChannel = PlayMusic("media/crystal-cave/crystal_cave.ogg")
	ChannelLowPass musicChannel, muffle
	ChannelHighPass musicChannel, thin
	WorldReverb room(current), mix

	; A beep now and then: the reverb is easiest to hear after a short sound.
	nextBeep = nextBeep - 1
	If nextBeep <= 0
		channel = PlaySound(beep)
		If dry Then ChannelReverb channel, 0
		nextBeep = 90
	EndIf

	Cls
	Color 255, 255, 255
	Text 20, 14, "Sound effects: muffling and rooms"
	Color 170, 170, 190
	Text 20, 34, "1-7 room   Left/Right muffle   Down/Up reverb   T thin   D dry beep   Esc quit"

	For i = 1 To 7
		If i = current Then Color 255, 220, 90 Else Color 130, 130, 140
		name$ = room(i)
		If name = "" Then name = "no reverb"
		Text 40, 60 + i * 26, i + "  " + name
	Next

	Color 200, 200, 210
	Text 40, 300, "Muffle (ChannelLowPass)" : Meter 300, 302, 300, muffle
	Text 40, 330, "Thin (ChannelHighPass)" : Meter 300, 332, 300, thin
	Text 40, 360, "Reverb loudness" : Meter 300, 362, 300, mix
	If dry Then Text 40, 400, "The beep is dry (ChannelReverb 0)" Else Text 40, 400, "The beep is in the room"
	If nextBeep > 75 Then Color 255, 220, 90 : Oval 620, 396, 20, 20
	Flip

	If autotest
		If frame = 39 Or frame = 79 Or frame = 119 Or frame = 159 Then Report current, mix, muffle, thin, dry
		If frame = 100 And Instr(CommandLine(), "shot") > 0 Then SaveBuffer FrontBuffer(), "shot.bmp"
		If frame >= 160 Then Exit
	EndIf
Wend
End

; Draws a bar that shows a value from 0 to 1 inside a box.
Function Meter(x, y, w, value#)
	Color 90, 90, 100
	Rect x, y, w, 12, False
	Color 120, 200, 140
	Rect x + 1, y + 1, (w - 2) * value, 10, True
	Color 200, 200, 210
	Text x + w + 12, y - 2, Int(value * 100) + " %"
End Function

Function Report(current, mix#, muffle#, thin#, dry)
	name$ = room(current)
	If name = "" Then name = "none"
	Print "room " + name + "  mix " + Int(mix * 100) + "  muffle " + Int(muffle * 100) + "  thin " + Int(thin * 100) + "  dry " + dry
End Function
