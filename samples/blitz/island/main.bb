; The island: Bolt's tour of a tropical island, written in Blitz BASIC with the commands Bolt adds to Blitz3D
; (render to texture, mirrors, water, normal and specular maps, shadows, camera effects, instances).
; Run it from this folder (bolt run does): the media are found by relative paths.
;
;   bolt run main.bb                  the tour: 99 seconds through seven stops, then the program ends.
;                                       Space: free flight (mouse to look, W A S D to move, Q and E down and up,
;                                       Shift faster); Space again: back to the tour where it was. Esc ends.
;   bolt run main.bb --mute           the same without sound
;   bolt run main.bb --tweak fly/speed=12 --tweak sound/surf=0.4
;                                     free flight's speed and the sound's mix are tweaks (fly/..., sound/...):
;                                       bolt check main.bb --tweaks lists them; tweaks.cfg beside this file keeps them
;   bolt run main.bb -- still         the island's clock stands still: no water, flame or plant moves, only the
;                                       camera and the story (the bat, the shards: on the tour's time) (the tests' pictures)
;   bolt run main.bb -- small         in a 640 x 360 window instead of 1280 x 720
;   bolt run main.bb -- sweep         2 x 191 still frames walking from the hall into the passage, looking out and
;                                       looking back (a test checks that the light changes hands without a jump)
;   bolt run main.bb -- path          prints the tour's camera every 0.1 s (time, yaw, pitch, islandWet#) without
;                                       drawing the picture, then ends (a test bounds how fast it turns and finds
;                                       where it goes through the sea's surface)
;   bolt run main.bb -- bench         prints the time of a frame along the tour and at each stop, then ends
;   bolt run main.bb -- shots         saves a picture of each stop (shots/stop-1.bmp .. stop-7.bmp, beside this
;                                       file) on the still clock, then ends; seconds after the word add pictures
;                                       of those moments: -- shots 31.5 70 also saves shots/at-31.5.bmp, at-70.bmp
;
; The seven files:
;   src/world.bb  builds the island (MakeIsland) and keeps it alive: UpdateIsland camera,time# once a frame before
;              RenderWorld moves water, flames, drops, bubbles and the volcano's steam and does everything that
;              follows from where the camera is (the cave's darkness, which lights cast shadows, fog above and
;              under water, the sea's mirror picture). It leaves islandInto# (how far into the cave) and
;              islandWet# (how far under the sea's surface) for the others.
;   src/life.bb   the animals, made by MakeIsland and moved by UpdateIsland on the island's time: crabs, lobsters,
;              fish, gulls and deer.
;   src/home.bb   the abandoned pirate home round the walls of the cave's hall (bed, table and stools, chests,
;              crates, torn flags and sails), made by MakeIsland; nothing in it moves.
;   src/story.bb  the bat that breaks the rum bottle and leads the way out, the shards, the cup and a coconut with
;              Bolt's physics, and the blinding at the cave's mouth, made by MakeIsland and run by UpdateIsland on the
;              story's time (storyTime#, below)
;   src/disco.bb  the disco on the sea bed by the dive: a dance floor, a radio, a mirror ball and its beams, the
;              hammerhead shark and five crabs dancing to the music's beat, made by MakeIsland and moved by
;              UpdateIsland on the island's time (the beat counts from discoStart#, set here when the music starts)
;   src/tour.bb   the tour's timeline (TourAt camera,seconds#; the stops and what each shows are listed there) and
;              the camera effects, set once a frame from islandInto# and islandWet# (TourEffects).
;   main.bb       this file: the loop, free flight, and the sound.
;
; Zoom: set it with SetIslandZoom camera,zoom# (src/world.bb), never with CameraZoom: the camera that draws the sea's
; mirror picture has to zoom with it.
;
; Time: the tour's loop asks MilliSecs() once before it starts and then once a frame, nowhere else (a test puts its
; own clock in its place and counts on that). The island's time (water, flames) runs on in free flight; the tour's
; time stands still there. The story's time (storyTime#, story.bb) is the tour's, and runs on with the island's in
; free flight (with still, it stands still there); the test modes set it to the moment they show. The bat flies and
; physics steps on it, so the bottle breaks at the same moment and the shards land in the same places on any clock.
;
; Sound (more at the end of this paragraph): four loops whose loudness follows the camera (drips in the cave, the brook
; near it, wind outside, bubbles under water, where everything else is turned down) and the surf: single waves at random moments, as loud as the
; shore is near. The bottle's breaking is heard once, as it breaks (glass-break). The disco's music (dance-music-1)
; starts once as the camera comes down to within 2 m of the sea's surface near the disco and is played again when it
; ends only while the camera is under water; it is heard through the water: muffled (ChannelLowPass), quieter with
; distance, faint above the surface. Under water everything sounds as in a large wet room (WorldReverb "underwater",
; faded in with islandWet#).
; More ambience, all on the same rule (louder the nearer, off in the cave and under water): a steady surf (wave_4
; looped, loudest at the shore) under the single waves, birdsong round the palms, a gull's cry at seeded moments (one of
; four, Jitter on how many have cried: the same on every run), and the story's sounds, each once as the story's time
; passes it: the bat's wings and squeak at BAT_FLIES, the glass at BAT_HITS and the coconut's thud as it lands (a dull
; hit, hit-07 of hit-sounds). The wind loop is also heard through ChannelLowPass as the camera goes under.
;
; Media: every work in media/ is listed in CREDITS.md beside this file, with its title, author, page, licence and
; what was changed. The CC-BY ones ask for this credit: textures by Keith333, Stream Sounds by kurt, Wind Loop by
; AntumDeluge (from a recording by InspectorJ), perlin noise by CorgiCabal, dance music 1 by dogchicken, Flying
; seagull by Poly by Google and Lobster by jeremy (the last two via Poly Pizza). The rest is CC0 (Kenney, Quaternius,
; Yughues / Nobiax and others) or made for Bolt.

Include "src/world.bb"
Include "src/life.bb"
Include "src/home.bb"
Include "src/story.bb"
Include "src/disco.bb"
Include "src/tour.bb"

Const KEY_ESC=1, KEY_SPACE=57, KEY_W=17, KEY_A=30, KEY_S=31, KEY_D=32, KEY_Q=16, KEY_E=18, KEY_SHIFT=42

Global camera
Global dripsChannel, brookChannel, windChannel, bubblesChannel
Global surfChannel, birdsChannel       ; the steady surf on the shore, the birdsong round the palms
Dim gullSound(3)
Global nextGull#                       ; the island time of the next gull's cry
Global gullsCried, gullChannel         ; how many have cried (seeds the next one); the one that last cried
Global flapSound, squeakSound, thudSound ; the story's one-shots: the bat's wings and squeak, the coconut's landing
Global flapChannel, squeakChannel, thudChannel, glassChannel
Global flapHeard, squeakHeard, thudHeard ; whether each has been played since the story began
Dim waveSound(3)
Global nextWave#             ; the island time at which the next wave breaks
Global waveChannel           ; the wave that last broke: turned up and down with the loops while it sounds
Global glassSound, glassHeard ; the bottle breaking (story.bb), and whether it has been played since the story began
Global discoChannel          ; the disco's music (disco.bb), while it plays
Global discoMusic=True       ; False once PlayMusic has given no channel (no sound device, no file): not asked again
Global lastCamY#             ; the camera's height in the frame before: is it going down?
Global flyFocus#             ; the depth of field easing out in free flight
Global flying                ; free flight
Global flyPitch#, flyYaw#
Global splash                ; the loading card is shown while the island is built (Splash)
Global soundsMade            ; MakeSounds has run (behind the loading card, in a plain run)

words$=Lower(CommandLine())
If Instr(words,"small") Then Graphics3D 640,360,0,2 Else Graphics3D 1280,720,0,2
SetBuffer BackBuffer()
AppTitle "Bolt: the island"

sweep=(Instr(words,"sweep")>0)
shots=(Instr(words,"shots")>0)
still=(Instr(words,"still")>0 Or sweep Or shots)
; the loading card, in a plain run only: the test modes count their frames from the first, so they build unseen
splash=(Instr(words,"still")+Instr(words,"path")+sweep+shots+Instr(words,"bench")=0)
Splash "",0
MakeIsland still
camera=CreateCamera()
CameraRange camera,0.1,1300
Splash "Plotting the tour",0.9
MakeTour
MakeEffects camera,still
If splash Then Splash "Tuning the sounds",0.95 : MakeSounds : Splash "",1 : splash=False
Flip      ; building drew into textures (the water's cube maps): the first frame shown starts clean

If Instr(words,"path")
	For n=0 To tourEnd*10
		TourAt camera,n/10.0
		storyTime=n/10.0
		UpdateIsland camera,5
		Print (n/10.0)+" "+EntityYaw(camera)+" "+EntityPitch(camera)+" "+islandWet
	Next
	End
EndIf

If sweep
	; the test: the stretch of the cave where the light changes hands, 0.1 rings a frame, the clock standing still,
	; once looking out along the passage and once looking back into the hall; in the Delay the test takes its picture
	For pass=0 To 1
		For n=0 To 190
			; on the cave's axis, but in the hall up to 1.8 m to its north side: clear of the barrel and the bottle,
			; which would sweep through the picture
			ring#=39-n*0.1
			CaveAxis ring+0.5
			aheadX#=wallX : aheadZ#=wallZ
			CaveAxis ring
			span#=Dist(wallX,wallZ,aheadX,aheadZ)
			aside#=1.8*SmoothStep(30,36,ring)
			PositionEntity camera,wallX+(aheadZ-wallZ)/span*aside,CAVE_FLOOR+1.6,wallZ-(aheadX-wallX)/span*aside
			CaveAxis ring-5+pass*10
			PositionEntity tourLook,wallX,CAVE_FLOOR+1.3,wallZ
			PointEntity camera,tourLook
			UpdateIsland camera,5
			TourEffects 0
			RenderWorld
			Flip
			Delay 1
		Next
	Next
	End
EndIf

If Instr(words,"bench")
	; the frame time at every second of the tour (30 frames each after 10 to settle, not waiting for the screen),
	; printed as the mean and the worst second of each leg of 10 seconds, and at the seven stops
	For leg=0 To 9
		total#=0 : worst#=0
		For second=leg*10 To leg*10+9
			TourAt camera,second
			storyTime=second
			For frame=1 To 40
				If frame=11 Then start=MilliSecs()
				UpdateIsland camera,MilliSecs()/1000.0 : TourEffects tourFocus : RenderWorld : Flip False
			Next
			ms#=(MilliSecs()-start)/30.0
			total=total+ms
			If ms>worst Then worst=ms
		Next
		Print "tour "+(leg*10)+" to "+(leg*10+10)+" s: "+(total/10)+" ms a frame, at worst "+worst
	Next
	For n=1 To 7
		TourAt camera,stopTime(n)
		storyTime=stopTime(n)
		For frame=1 To 340
			If frame=41 Then start=MilliSecs()
			UpdateIsland camera,MilliSecs()/1000.0 : TourEffects tourFocus : RenderWorld : Flip False
		Next
		Print "stop "+n+": "+((MilliSecs()-start)/300.0)+" ms a frame"
	Next
	End
EndIf

If Instr(words,"shots")
	; a picture of every stop, and of any other moments given after the word (in seconds: shots 31.5 70), saved
	; into shots/ beside this file as stop-1.bmp .. stop-7.bmp and at-31.5.bmp; the island's clock stands still
	CreateDir "shots"
	For n=1 To 7
		Shot stopTime(n),"shots/stop-"+n+".bmp"
	Next
	rest$=Mid(words,Instr(words,"shots")+5)+" "
	While Len(rest)>0
		cut=Instr(rest," ")
		word$=Left(rest,cut-1)
		rest=Mid(rest,cut+1)
		If word<>"" And Instr("0123456789.",Left(word,1))>0 Then Shot Float(word),"shots/at-"+word+".bmp"
	Wend
	End
EndIf

If soundsMade=False Then MakeSounds
start=MilliSecs()
previous=start
tourTime#=0
Repeat
	now=MilliSecs()
	seconds#=(now-previous)/1000.0
	previous=now

	If KeyHit(KEY_SPACE) Then ToggleFlight
	If flying
		Fly seconds
	Else
		tourTime=tourTime+seconds
		TourAt camera,tourTime
	EndIf
	; the story's time: the tour's, running on with the island's in free flight (story.bb)
	If Not (flying And still) Then storyTime=storyTime+seconds

	islandTime#=(now-start)/1000.0
	If still Then islandTime=5
	UpdateIsland camera,islandTime
	If flying Then TourEffects flyFocus Else TourEffects tourFocus
	UpdateSounds (now-start)/1000.0
	RenderWorld
	Flip
Until KeyHit(KEY_ESC) Or tourTime>=tourEnd
End

; ---------------------------------------------------------------- shots

; the tour at t seconds, drawn a few times on the still clock (shadow maps and the sea's mirror settle), saved
Function Shot(t#,file$)
	Local frame
	TourAt camera,t
	storyTime=t
	For frame=1 To 3
		UpdateIsland camera,5
		TourEffects tourFocus
		RenderWorld
		If frame<3 Then Flip False
	Next
	SaveBuffer BackBuffer(),file
	Flip False
	Print "shot "+t+" s: "+file
End Function

; ---------------------------------------------------------------- the loading card

; a frame of the loading card: what is being built and how far along (0 to 1), on Bolt's GUI; nothing while splash
; is off. Building may draw into textures, so the buffer it had is given back.
Function Splash(what$,done#)
	If Not splash Then Return
	Local was=GraphicsBuffer()
	SetBuffer BackBuffer()
	ClsColor 10,22,30 : Cls : ClsColor 0,0,0
	GuiBegin
	GuiPanel "splash",0,0,440,124,"center"
	GuiLabel "Bolt: the island","title"
	GuiLabel what,"muted"
	GuiProgress done
	GuiEndPanel
	GuiEnd
	Flip
	SetBuffer was
End Function

; ---------------------------------------------------------------- free flight

; into free flight from where the tour has the camera, or back to the tour
Function ToggleFlight()
	flying=Not flying
	If flying
		flyPitch=EntityPitch(camera) : flyYaw=EntityYaw(camera)
		flyFocus=tourFocus
		HidePointer
		MoveMouse GraphicsWidth()/2,GraphicsHeight()/2
		MouseXSpeed() : MouseYSpeed()      ; forget how far the mouse had moved
	Else
		ShowPointer
		storyTime=tourTime      ; the story ran on in free flight: back to the tour's moment (UpdateStory starts it again)
	EndIf
End Function

; one frame of free flight: the mouse turns the camera, the keys move it along its own axes
Function Fly(seconds#)
	If seconds>0.1 Then seconds=0.1
	; the tour's zoom and depth of field ease away over about half a second
	SetIslandZoom camera,Lerp(islandZoom,1,seconds*5)
	flyFocus=Lerp(flyFocus,0,seconds*5)
	If flyFocus<0.01 Then flyFocus=0
	; how the flight feels: tweaks, so that it can be tuned without editing
	Local turn#=Tweak("fly/turn",0.15,0.05,0.5)        ; degrees for each pixel the mouse moves
	flyYaw=flyYaw-MouseXSpeed()*turn
	flyPitch=Clamp(flyPitch+MouseYSpeed()*turn,-89,89)
	MoveMouse GraphicsWidth()/2,GraphicsHeight()/2
	RotateEntity camera,flyPitch,flyYaw,0
	Local speed#=Tweak("fly/speed",6,1,30)*seconds    ; metres a second
	If KeyDown(KEY_SHIFT) Then speed=speed*Tweak("fly/fast",5,1,20)
	MoveEntity camera,(KeyDown(KEY_D)-KeyDown(KEY_A))*speed,(KeyDown(KEY_E)-KeyDown(KEY_Q))*speed,(KeyDown(KEY_W)-KeyDown(KEY_S))*speed
End Function

; ---------------------------------------------------------------- sound

; a loop, playing silently until UpdateSounds turns it up; 0 without the file
Function StartLoop(file$)
	Local sound=LoadSound("media/"+file)
	If sound=0 Then Return 0
	LoopSound sound
	SoundVolume sound,0
	Return PlaySound(sound)
End Function

Function MakeSounds()
	Local i
	soundsMade=True
	dripsChannel=StartLoop("cave-drips/cave_drips.ogg")
	brookChannel=StartLoop("brook/brook.ogg")
	windChannel=StartLoop("wind/wind.ogg")
	bubblesChannel=StartLoop("bubble-sounds/bubbles_1.ogg")
	For i=0 To 3
		waveSound(i)=LoadSound("media/beach-waves/wave_"+(i+1)+".ogg")
	Next
	nextWave=2
	glassSound=LoadSound("media/glass-break/glass-break.ogg")
	; steady surf under the single waves (wave_4, looped), birdsong, gulls' cries and the story's one-shots
	surfChannel=StartLoop("beach-waves/wave_4.ogg")
	birdsChannel=StartLoop("birdsong/birds.ogg")
	gullSound(0)=LoadSound("media/seagull-sounds/seagull-ambient-1.ogg")
	gullSound(1)=LoadSound("media/seagull-sounds/seagull-ambient-3.ogg")
	gullSound(2)=LoadSound("media/seagull-sounds/seagull-ambient-5.ogg")
	gullSound(3)=LoadSound("media/seagull-sounds/seagull-ambient-7.ogg")
	nextGull=3
	flapSound=LoadSound("media/wings-flap/wings-flap-3.ogg")
	squeakSound=LoadSound("media/bat-screeches/bat-01.ogg")
	thudSound=LoadSound("media/hit-sounds/hit-07.ogg")   ; a short, dull hit: the coconut landing on sand
End Function

; a one-shot's loudness by the camera's distance from where it sounds: full up to near, then falling off (not in the cave
; unless it is there, not under water)
Function SoundNear(channel,sx#,sy#,sz#,volume#,near#)
	If channel=0 Then Return
	Local d#=Dist3(EntityX(camera,True),EntityY(camera,True),EntityZ(camera,True),sx,sy,sz)
	Loudness channel,volume/(1+(d/near)^2)*(1-islandWet)
End Function

Function Loudness(channel,volume#)
	If channel Then ChannelVolume channel,Clamp(volume,0,1)
End Function

; how loud everything is for a camera where UpdateIsland found this one, at island time t. The loudness of each sound
; at its loudest is a tweak (sound/...): try another mix with bolt run main.bb --tweak sound/surf=0.4

Function UpdateSounds(t#)
	Local x#=EntityX(camera,True), y#=EntityY(camera,True), z#=EntityZ(camera,True)
	Local dry#=1-islandWet
	Local outside#=1-SmoothStep(0,8,islandInto)
	Local i,d#,nearest#=1000000

	; drips: in the cave, loudest in the hall
	Loudness dripsChannel,Tweak("sound/drips",1,0,1)*Lerp(0.25,1,SmoothStep(8,INTO_HALL,islandInto))*SmoothStep(0,4,islandInto)*dry

	; the brook: by how near its nearest point is (it runs through the cave too)
	For i=0 To brookCount-1
		d=(x-brookX(i))^2+(y-brookY(i))^2+(z-brookZ(i))^2
		If d<nearest Then nearest=d
	Next
	Loudness brookChannel,Tweak("sound/brook",0.9,0,1)/(1+nearest/36)*dry

	; wind: outside, more the higher the camera is (wind-high from 40 m up)
	Loudness windChannel,Lerp(Tweak("sound/wind",0.2,0,1),Tweak("sound/wind-high",0.44,0,1),Clamp(y/40,0,1))*outside*dry

	; bubbles: under water
	Loudness bubblesChannel,Tweak("sound/bubbles",0.8,0,1)*islandWet

	; the disco's music, from the radio on the sea bed: it starts as the camera comes down to within 2 m of the surface
	; near the disco, and starts again when it ends only while the camera is under water (so never on the way up, and
	; in free flight it keeps going round only down there), within sound/disco-heard metres of the disco. Heard through
	; water: muffled, quieter the further the disco, and quiet above the surface. A new channel starts unmuffled, so the
	; filter is set every frame.
	d=Dist3(x,y,z,discoX,discoY,discoZ)
	If discoMusic And d<Tweak("sound/disco-heard",60,10,200) And (Not ChannelPlaying(discoChannel)) And (islandWet>0 Or (y<2 And y<lastCamY))
		discoChannel=PlayMusic("media/dance-music-1/dance.mp3")
		If discoChannel=0 Then discoMusic=False
		; the disco dances to it (disco.bb), on the music's own beat (the dance jumps once as it starts, seen from far
		; off); on the still clock it stays 0
		If Not islandStill Then discoStart=t
	EndIf
	lastCamY=y
	Loudness discoChannel,Lerp(0.15,1,islandWet)/(1+(d/14)^2)
	If discoChannel Then ChannelLowPass discoChannel,Lerp(0.95,0.8,islandWet)
	; under water everything sounds as in a large wet room
	WorldReverb "underwater",0.8*islandWet

	; the story's one-shots, each once as the story's time passes its moment (again if the story starts again), as loud
	; as it is near the camera (SoundNear): the bat's wings and squeak at take-off, the glass as the bottle breaks, the
	; coconut's thud as it lands (it falls from its crown to the ground under the story's gravity)
	If storyTime<BAT_FLIES Then flapHeard=False : squeakHeard=False
	If (Not flapHeard) And storyTime>=BAT_FLIES And storyTime<BAT_FLIES+1
		If flapSound Then flapChannel=PlaySound(flapSound)
		flapHeard=True
	EndIf
	If (Not squeakHeard) And storyTime>=BAT_FLIES+0.3 And storyTime<BAT_FLIES+1.3
		If squeakSound Then squeakChannel=PlaySound(squeakSound)
		squeakHeard=True
	EndIf
	SoundNear flapChannel,batX,batY,batZ,0.7,8
	SoundNear squeakChannel,batX,batY,batZ,0.6,8
	If storyBroken And (Not glassHeard) And glassSound Then glassChannel=PlaySound(glassSound)
	glassHeard=storyBroken
	SoundNear glassChannel,EntityX(bottleE,True),EntityY(bottleE,True),EntityZ(bottleE,True),0.9,8
	Local fall#=coconutY-GroundY(coconutX,coconutZ)
	If fall<0 Then fall=0
	Local landsAt#=COCONUT_DROPS+Sqr(2*fall/9.8)
	If storyTime<landsAt Then thudHeard=False
	If (Not thudHeard) And storyTime>=landsAt And storyTime<landsAt+1
		If thudSound Then thudChannel=PlaySound(thudSound)
		thudHeard=True
	EndIf
	SoundNear thudChannel,coconutX,GroundY(coconutX,coconutZ),coconutZ,1*outside,10

	; the steady surf: loudest at the shore, in the shallows and on the beach (under the single waves below)
	Local shore#=1/(1+(GroundY(x,z)/5)^2)
	Loudness surfChannel,Tweak("sound/surf",0.28,0,1)*shore*outside*dry
	; birdsong: round the palms (the one by the brook's mouth stands for them), not high above them
	d=Dist(x,z,coconutX,coconutZ)
	Loudness birdsChannel,Tweak("sound/birds",0.44,0,1)/(1+(d/45)^2)*(1-0.6*Clamp(y/60,0,1))*outside*dry
	; wind, the surf and the birds sound dull under water as they fade out
	If windChannel Then ChannelLowPass windChannel,0.8*islandWet
	If surfChannel Then ChannelLowPass surfChannel,0.8*islandWet
	If birdsChannel Then ChannelLowPass birdsChannel,0.8*islandWet

	; gulls: a cry at a seeded moment (Jitter on how many have cried), one of four, loud near the beach
	If t>=nextGull
		gullsCried=gullsCried+1
		nextGull=t+2.5+6*Jitter(gullsCried+9100)
		i=Floor(Jitter(gullsCried+9200)*4) : If i>3 Then i=3
		If gullSound(i) Then gullChannel=PlaySound(gullSound(i))
	EndIf
	SoundNear gullChannel,beachX,GroundY(beachX,beachZ)+10,beachZ,Tweak("sound/gulls",0.8,0,1)*outside,40

	; surf: a wave now and then, louder the nearer the shore is (where the ground is near the sea's level)
	If t>=nextWave
		nextWave=t+Rnd(2.5,6)
		i=Rand(0,3)
		If waveSound(i) Then waveChannel=PlaySound(waveSound(i))
	EndIf
	; the wave that is sounding follows the camera like the loops (a channel that has ended takes no harm)
	Loudness waveChannel,Tweak("sound/waves",0.8,0,1)/(1+(GroundY(x,z)/5)^2)*outside*dry
End Function
