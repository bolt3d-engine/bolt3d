; audio.bb - sound effects and music. PlaySfx plays an effect at the sound volume; UpdateMusic keeps the track for the
; current screen playing (looped) at the music volume. Nothing here runs until LoadAudio has: the simulation stays silent.

Const SFX_CLICK = 0, SFX_BUILD = 1, SFX_REFUSE = 2, SFX_LAND = 3, SFX_LIFTOFF = 4, SFX_PAYDAY = 5, SFX_LEAVE = 6, SFX_WIN = 7, SFX_LOSE = 8
Const SFX_COUNT = 9
Const TRACK_NONE = 0, TRACK_MENU = 1, TRACK_GAME = 2

Dim SfxHandle(SFX_COUNT - 1)
Global AudioReady = 0               ; 1 once LoadAudio ran
Global MusicTrack = TRACK_NONE      ; the track playing now
Global MusicChannel = 0

; ---- Files (Kenney Sci-fi Sounds and Interface Sounds, CC0; two music tracks, see CREDITS.md) ----

Function SfxFile$(i)
	Select i
		Case SFX_CLICK : Return "interface-sounds/click_002"
		Case SFX_BUILD : Return "sci-fi-sounds/impactMetal_000"
		Case SFX_REFUSE : Return "interface-sounds/error_004"
		Case SFX_LAND : Return "sci-fi-sounds/spaceEngineLow_002"
		Case SFX_LIFTOFF : Return "sci-fi-sounds/thrusterFire_000"
		Case SFX_PAYDAY : Return "interface-sounds/confirmation_002"
		Case SFX_LEAVE : Return "sci-fi-sounds/doorClose_001"
		Case SFX_WIN : Return "sci-fi-sounds/computerNoise_003"
		Case SFX_LOSE : Return "sci-fi-sounds/lowFrequency_explosion_000"
	End Select
	Return ""
End Function

Function SfxPath$(i)
	Return "media/" + SfxFile(i) + ".ogg"
End Function

Function MusicPath$(track)
	If track = TRACK_MENU Then Return "media/drifting-beyond-the-stars/drifting.ogg"
	If track = TRACK_GAME Then Return "media/spacelife-14/spacelifeNo14.ogg"
	Return ""
End Function

; ---- Loading ----

; Loads effect i (a missing file leaves handle 0: that effect stays silent).
Function LoadSfx(i)
	SfxHandle(i) = LoadSound(SfxPath(i))
End Function

Function LoadAudio()
	Local i
	For i = 0 To SFX_COUNT - 1 : LoadSfx i : Next
	AudioReady = 1
End Function

; ---- Effects ----

Function PlaySfx(i)
	If AudioReady = 0 Or SfxHandle(i) = 0 Then Return
	SoundVolume SfxHandle(i), SoundVol
	PlaySound SfxHandle(i)
End Function

; ---- Music ----

; The track a screen plays: the game's during play and pause (and the settings opened from pause), else the menu's.
Function TrackFor%(s)
	Select s
		Case ST_PLAY, ST_PAUSE : Return TRACK_GAME
		Case ST_SETTINGS : If SettingsBack = ST_PAUSE Then Return TRACK_GAME
	End Select
	Return TRACK_MENU
End Function

; Call every frame: switches the track on a change of screen, restarts a track that ended, applies the music volume.
Function UpdateMusic()
	Local want
	If AudioReady = 0 Or State = ST_LOADING Then Return
	want = TrackFor(State)
	If want <> MusicTrack
		If MusicChannel <> 0 Then StopChannel MusicChannel
		MusicChannel = 0 : MusicTrack = want
	EndIf
	If MusicChannel = 0 Or ChannelPlaying(MusicChannel) = 0 Then MusicChannel = PlayMusic(MusicPath(MusicTrack))
	If MusicChannel <> 0 Then ChannelVolume MusicChannel, MusicVol
End Function

; ---- Events of the play screen: the view layer calls this after each tick; the simulation itself makes no sound ----

Global WatchRocket = 0, WatchLog = 0

Function AudioWatchReset()
	WatchRocket = RocketOnPad : WatchLog = LogCount
End Function

Function AudioWatch()
	Local t$
	If AudioReady = 0 Then Return
	If RocketOnPad <> WatchRocket
		If RocketOnPad = 1 Then PlaySfx SFX_LAND Else PlaySfx SFX_LIFTOFF
		WatchRocket = RocketOnPad
	EndIf
	If LogCount <> WatchLog
		t = LogText(8)
		If Left(t, 7) = "Payday:" Then PlaySfx SFX_PAYDAY
		If Instr(t, "colonists left") > 0 Then PlaySfx SFX_PAYDAY : PlaySfx SFX_LEAVE
		WatchLog = LogCount
	EndIf
End Function
