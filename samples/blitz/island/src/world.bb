; The island: everything that stands, grows and flows on it. Included by main.bb, which opens Graphics3D first.
;
;   MakeIsland still     builds the world (still: plants and wobbling things stand still, for pictures that
;                        must not depend on the clock)
;   UpdateIsland cam,t#  once a frame before RenderWorld: t is the island's time in seconds. Moves water, flames,
;                        drops and bubbles, sets light, fog and sky for where the camera is (in the cave, under
;                        water, outside), chooses which lights cast shadows, and renders the sea's reflection.
;
; Units are metres, y up, the sea at y = 0. The ground comes from media/terrain/height.png, layers.png and scree.png,
; drawn with the other generated textures by tools/IslandMedia/make_island_media.py. The cave's axis (CavePath), the
; brook's course (BrookPath) and the volcano's middle and rim (VOLCANO_*) are the same numbers as in that script:
; change both together. The hill's top is a small extinct volcano: a crater with rock round its rim, scree (loose
; stones) on its floor and down the upper flanks, boulders, shrubs and little palms up to the rim and a thin wisp of
; steam rising from a vent (MakeVolcano, moved by UpdateSteam on the island's time). The script keeps the
; first 17 m inland from the sea's edge free of grass: a wide beach, where five parasols stand (MakeBeach); rounded
; river stones lie along the brook from the cave's mouth to the sea (MakeBrookStones), with more stones, tufts of
; grass and low bushes where it runs out over the sand (MouthStones). Every stone on the island, in the cave and on
; the sea bed too, is a copy of one of eighteen rounded shapes built from spheres (MakeStoneShapes,
; MakeRoundStone: six shapes in three colourings, StoneGroup lays a group of them), baked into one mesh for each
; kind and square of 20 m (PlaceStone): a few dozen meshes instead of a thousand entities, far cheaper to draw and to
; shadow. The brook's water flows downstream (its textures scroll in UpdateIsland) and fades into its banks and into
; the sea. For the animals: beachX#, beachZ# is the sand at the water's edge east of the brook's mouth (about 40,
; -59), and stoneX/Y/Z#(0 .. stoneCount-1) are the tops of flat-topped boulders by the brook, from the cave down.
; The animals themselves are in life.bb (MakeLife, UpdateLife, called from here), the pirate home in the hall in
; home.bb (MakeHome, called from here after MakeCaveThings), and the story (the bat, the breaking bottle, physics,
; the blinding) in story.bb (MakeStory last of all, UpdateStory storyTime# once islandInto# is known), the disco on the sea bed in disco.bb
; (DiscoPlace from MakeShallows, which keeps its seaweed and stones off the floor with KeepOffDisco; MakeDisco,
; UpdateDisco); the plants' instances are kept in plantE/plantX/plantZ so that it can clear the deer's clearing of
; them, and MoreBushes keeps that clearing free of the extra bushes it sets along the brook's banks.
;
;   SetIslandZoom cam,z# the camera's zoom. Never call CameraZoom yourself: the sea's mirror camera must zoom with
;                        the camera, so the zoom is kept here (islandZoom#). (Written before GetCameraZoom existed; it could read it back now.)
;
; Daylight: a midday sun high in the south-west (SUN_PITCH, SUN_YAW), a bright glow on the sky where it stands, and a
; brighter ambient light outside that thins to a dimmer one over the passage's first rings (MOUTH_*); the cave's
; own light (DARK_*, the torches) is not touched by it.
;
; Shadows: at most 12 shadow maps can be drawn at once, the sun takes 3 and a point light 6, and a light without
; shadows shines through rock. So every light that is on casts, and which are on follows from where the camera is
; (LightIsland): outside the cave the sun alone, in the passage the sun and the passage torch, in the hall the two
; hall torches. A torch that is out still shows its flame. The lights fade into each other as the camera moves.

Const GRID=193              ; heightmap pixels a side
Const CELL#=1.5             ; metres between them: the ground spans -144..144
Const CAVE_FLOOR#=14.0      ; the cave's flat floor
Const CAVE_SEG=48           ; faces around the cave's wall
Const POOL_R#=4.5           ; the cave pool
Const TORCHES=3
Const DROPS=10              ; the last two fall onto the barrel, beside the bottle
Const POOL_LEVEL#=13.86     ; the pool's surface: 0.14 m below the cave's floor
Const POOL_SHORE#=3.3       ; where that surface meets the bowl of the floor, from the pool's middle
Const BUBBLES=27
Const BROOK_MAX=140
Const TORCH_RANGE#=10
Const RING_MOUTH=5          ; the ring of the cave's axis where the hillside opens (the tube starts 5 rings outside)
Const RING_TORCH=10          ; the ring the passage torch stands at
Const RING_BEND=29           ; the ring where the passage opens into the hall
Const RING_POOL_END=41      ; the ring where the brook leaves the pool
Const FOREST_STOP=14         ; the forest stop (tour.bb) stands over brook point brookOutside+FOREST_STOP
Const INTO_HALL#=33           ; CaveInto# in the hall: rings from the mouth to where the hall has opened
Const DAY_R=150, DAY_G=156, DAY_B=168      ; ambient light outside: a bright midday
Const MOUTH_R=118, MOUTH_G=124, MOUTH_B=134  ; ambient light 6 rings into the passage, where the day's light has thinned
Const DARK_R=14, DARK_G=13, DARK_B=18      ; ambient light deep in the cave
Const SEA_R=28, SEA_G=104, SEA_B=122       ; the colour of deep water seen from within: fog and what the surface mirrors
Const SEA_NEAR#=0.5, SEA_FAR#=34           ; the fog range under water
Const HAZE_NEAR#=250, HAZE_FAR#=1150       ; the fog range above it
Const MIRROR_MARGIN#=0.94   ; the mirror camera's zoom as a part of the camera's: its picture shows 1/0.94 as much (MakeSea)
Const MIRROR_UNTIL#=26      ; the sea's mirror picture is drawn while the camera is less than this far into the cave
Const DEEP_R=38, DEEP_G=92, DEEP_B=104   ; the sea bed's colour where the water is deep
Const HAZE_R=172, HAZE_G=198, HAZE_B=222   ; the haze towards the horizon: the sky's colour just above it, a clear blue
Const SUN_PITCH#=50         ; how high the sun stands: midday
Const SUN_YAW#=-35          ; it shines from the south-west
Const SUN_R=255, SUN_G=250, SUN_B=240     ; its colour: a white midday sun
Const SUN_SIZE#=110         ; the sun's glow on the sky: its half width in metres, 475 m away
Const SUN_GLOW_R=190, SUN_GLOW_G=186, SUN_GLOW_B=172   ; and how bright it is, added to the sky (not too hot: as it leaves the picture the glow effect must not drop at once)
Const SUN_PALM_SIZE#=1.6   ; the forest stop's palm (SunPalm): its scale, a tall one
Const SUN_PALM_ASIDE#=1.6  ; how far to the side of the line to the sun it has its crown
Const SUN_PALM_CROWN#=7.4  ; and at what height above its foot the line meets it: below the crown's middle, in the fronds
Const SKY_TURN#=225         ; turns the sky so that the low sun painted on it lies to the side of the tour's views
Const PARASOLS=5           ; on the beach (MakeBeach)
Const SKY_R=140, SKY_G=148, SKY_B=166      ; the sky's tint, doubled (SkyFace): above 128 brightens
Const PAINTED_SUN_X#=-1, PAINTED_SUN_Y#=0.45, PAINTED_SUN_Z#=0.55   ; where the sky pack's own sun is painted (SkyFace)
Const PAINTED_SUN_DIM#=0.3, PAINTED_SUN_WIDTH#=60                 ; how much it is dimmed there, and over how many degrees
Const HORIZON_DIM#=0.1, HORIZON_WIDTH#=14                        ; the same for the pale band along the horizon

Dim ground#(192,192)        ; heights, (column from the west, row from the north)
Dim layer#(3,192,192)       ; 0 grass, 1 rock, 2 how likely a plant stands here, 3 scree (loose stones, the volcano's)
Dim vertexOf(192,192)       ; while a ground layer is built: the vertex made for a grid point, or -1

Dim caveControl#(8,3)       ; x, z, half width, half height
Dim caveX#(64) : Dim caveZ#(64) : Dim caveW#(64) : Dim caveH#(64) : Dim caveRun#(64)
Dim brookControl#(9,1)
Dim brookX#(BROOK_MAX) : Dim brookY#(BROOK_MAX) : Dim brookZ#(BROOK_MAX)
Global brookCount           ; points of the brook, from the cave pool to the sea
Global brookOutside         ; the first of them outside the cave

Dim torchLight(TORCHES-1) : Dim torchFlame(TORCHES-1,1)
Dim torchX#(TORCHES-1) : Dim torchY#(TORCHES-1) : Dim torchZ#(TORCHES-1)
Dim drop(DROPS-1) : Dim dropRing(DROPS-1) : Dim dropX#(DROPS-1) : Dim dropY#(DROPS-1) : Dim dropZ#(DROPS-1)
Dim dropPhase#(DROPS-1)                  ; when in its cycle (0 to 1) each drop is at time 0
Dim dropSize#(DROPS-1)                   ; 1 for a drop into the pool; the two by the bottle are seen from close by
Dim bumpFile$(40) : Dim bumpTexture(40)  ; the normal maps loaded so far (Bumps)
Global bumpCount
Dim bottleGlass(3)                       ; the bottle's parts: glass, glints, rum, cork (MakeBottle)
Global bottleBrush                       ; the glass's brush (the jagged foot left when it breaks is painted with it)
Dim bubble(BUBBLES-1)

Global wallX#, wallY#, wallZ#           ; what CaveWall found
Global poolX#=-10.0, poolZ#=23.0
Global goldX#=-16.3, goldZ#=23.3
Global barrelX#=-3.2, barrelZ#=20.6
Global bottleY#                          ; the height the bottle stands at
Global boatX#, boatZ#, diveX#, diveZ#    ; the wreck in the shallows and the dive spot
Global islandStill                       ; plants and wobbles stand still
Global islandWet#                        ; set by UpdateIsland: 0 above the sea .. 1 under it, changing from 6 cm above the surface to 2 cm under it
Global islandInto#                       ; set by UpdateIsland: CaveInto# of the camera
Global islandCamX#, islandCamZ#          ; set by UpdateIsland: where the camera is (for UpdateLife)
Global islandCamDX#, islandCamDZ#        ; and the way it looks, level (not of length 1)

Global sun, sunLit=True                  ; sunLit: shown and casting
Dim torchLevel#(TORCHES-1)               ; how brightly each torch lights, 0 (out: hidden, not casting) to 1
Global goldLevel#
Global islandZoom#=1                     ; the camera's zoom, set by SetIslandZoom
Global goldLight
Global bendLight                         ; a small warm light without shadows where the passage opens into the hall
Global sky, sea, seaUnder, seaClip, reflectionCamera, reflectionTexture
Global seaRipplesA, seaRipplesB, seaBumps, causticsA, causticsB, causticsOn
Global brookRipplesA, brookRipplesB, brookBumps, poolRipples, poolBumps
Global glowTexture, bubbleFrames, behind  ; behind: SceneTexture(), the picture behind whatever shows it
Global brookWater, brookInCave, poolWater
Global beachX#, beachZ#                  ; the sand at the water's edge, east of the brook's mouth: about 40, -59 (MakeBeach)
Dim stoneX#(63), stoneY#(63), stoneZ#(63) ; the tops of the larger stones along the brook, from the cave down (MakeBrookStones)
Global stoneCount
Global islandPalm                        ; the leaning palm (MakeForest), for the coconut's palm (story.bb)
Global tuft, lowBush                     ; a tuft of grass and a low bush (MakeForest), for the brook's mouth (MouthStones)
Const ROUND_STONES=6                     ; shapes of the rounded stones (MakeRoundStone): 0 and 1 flat-topped boulders
Const STONE_LAND=0, STONE_CAVE=6, STONE_SEA=12   ; the first of each kind's six: dry, wet and dark, green under the sea
Dim roundStone(3*ROUND_STONES-1)         ; (hidden; every stone on the island is a copy of one of them)
Dim roundStoneTop#(3*ROUND_STONES-1)     ; the height of each one's top above its middle, at scale 1
Const STONE_CELL#=20, STONE_CELLS=16     ; the stones' meshes: one for each kind and square of 20 m, 16 x 16 of them
Dim stoneCellMesh(2,STONE_CELLS*STONE_CELLS-1)   ; (0 until a stone is laid there)
Global stoneGrey, stoneBumps, stoneWet   ; the textures every stone wears (MakeStoneShapes)
Const PLANTS_MAX=2000
Dim plantE(PLANTS_MAX-1), plantX#(PLANTS_MAX-1), plantZ#(PLANTS_MAX-1)   ; the plants' instances (Scatter, MoreBushes)
Global plantCount
Const MORE_BUSHES=90                     ; bushes along the brook's banks (MoreBushes)
Const VOLCANO_X#=-19, VOLCANO_Z#=32      ; the middle of the crater on the hill's top (the script's numbers too)
Const VOLCANO_RIM#=11                    ; the radius of its rim's crest, about (it wobbles)
Const VOLCANO_BOULDERS=16, VOLCANO_GREEN=110  ; groups of boulders and plants on it (MakeVolcano)
Const WISPS=12, WISP_TIME#=16            ; puffs of the thin steam rising from the crater, and the seconds each takes
Dim wisp(WISPS-1)
Global wispX#, wispY#, wispZ#            ; where the steam rises from: a vent in the crater's floor

.CavePath
Data 15.95,-12.8,2.4,2.6
Data 14.0,-4.0,2.4,2.6
Data 12.0,5.0,2.2,2.4
Data 10.0,14.0,2.6,2.8
Data 4.0,19.5,5.5,4.2
Data -4.0,22.5,8.5,6.0
Data -12.0,23.5,9.0,6.5
Data -19.0,23.0,6.0,4.5
Data -24.0,22.5,0.6,0.6

.BrookPath
Data 15.95,-12.8, 18.5,-22.0, 21.0,-32.0, 25.0,-43.0, 25.0,-55.0, 30.0,-66.0
Data 34.0,-77.0, 36.5,-87.0, 38.0,-97.0, 39.0,-106.0

; file, normal map, how many, smallest and largest scale, sway, 1 = grows near the brook, 1 = casts shadows
.Plants
Data "palm-trees-v3/palm_v3_straight","palm-trees-v3/palm_v3_n.jpg",46,0.85,1.25,0.012,0,1
Data "palm-trees-v3/palm_v3_bend","palm-trees-v3/palm_v3_n.jpg",40,0.85,1.3,0.012,0,1
Data "palm-trees-v3/palm_v3_dual","palm-trees-v3/palm_v3_n.jpg",30,0.8,1.15,0.012,0,1
Data "palm-trees-v3/palm_v3_dual_bend","palm-trees-v3/palm_v3_n.jpg",26,0.9,1.3,0.012,0,1
Data "palm-trees-v3/palm_v3_trio","palm-trees-v3/palm_v3_n.jpg",22,0.8,1.1,0.012,0,1
Data "palm-tree-v2/palm_v2","palm-tree-v2/palm_v2_n.jpg",56,0.7,1.2,0.012,0,1
Data "tropical-plant/tropical_plant","tropical-plant/tropical_plant_n.jpg",70,0.8,1.5,0.03,1,1
Data "tropical-shrubs/shrub_1","tropical-shrubs/shrub_1_n.jpg",60,0.8,1.5,0.03,0,1
Data "tropical-shrubs/shrub_2","tropical-shrubs/shrub_2_n.jpg",60,0.9,1.8,0.03,1,0
Data "tropical-shrubs/shrub_3","tropical-shrubs/shrub_3_n.jpg",50,0.7,1.2,0.03,0,1
Data "tropical-shrubs/shrub_4","tropical-shrubs/shrub_4_n.jpg",60,0.8,1.5,0.03,1,0
Data "tropical-shrubs/shrub_5","tropical-shrubs/shrub_5_n.jpg",60,0.9,1.6,0.03,1,0
Data "tiny-weeds/thistle","tiny-weeds/thistle_n.jpg",70,0.7,1.3,0.05,1,0
Data "tiny-weeds/weed_2","tiny-weeds/weed_2_n.jpg",150,0.9,1.8,0.08,1,0
Data "tiny-weeds/weed_3","tiny-weeds/weed_3_n.jpg",150,0.8,1.5,0.08,1,0
Data "tiny-weeds/weed_4","tiny-weeds/weed_4_n.jpg",150,1.0,2.0,0.08,1,0
Data ""

; the parasols, in metres along the shore from where the brook meets the sea (looking out to sea, plus is to the left:
; east); the first three stand round beachX, beachZ
.Parasols
Data 6,12,19, -9,-17

; ---------------------------------------------------------------- small helpers

Function Tex(file$,flags=9)
	Local t=LoadTexture("media/"+file,flags)
	If t=0 Then RuntimeError "Missing texture media/"+file
	Return t
End Function

; a normal map as it is in its file, loaded once however many models wear it
Function Bumps(file$)
	Local i
	For i=0 To bumpCount-1
		If bumpFile(i)=file Then Return bumpTexture(i)
	Next
	bumpFile(bumpCount)=file
	bumpTexture(bumpCount)=RoleTex(file,1)
	bumpCount=bumpCount+1
	Return bumpTexture(bumpCount-1)
End Function

; a texture with a role: 1 normal map, 2 specular map, 3 distortion (each call a texture of its own, to be scaled
; and moved by itself)
Function RoleTex(file$,role)
	Local t=Tex(file)
	TextureRole t,role
	Return t
End Function

Function Model(file$)
	Local m=LoadMesh("media/"+file+".b3d")
	If m=0 Then RuntimeError "Missing model media/"+file+".b3d"
	Return m
End Function

; The glints of the sun and the torches on water. Water that shows the picture behind it is drawn unlit (lighting
; it would darken that picture a second time), so its glints are a twin of the surface: black, shiny, rippled by a
; normal map, and added to the picture. shine is how bright they are (the shininess, 0 to 1).
Function Glints(water,bumps,shine#)
	Local twin=CopyEntity(water)
	Local b=CreateBrush(0,0,0)
	BrushTexture b,bumps,0,0
	BrushShininess b,shine
	BrushBlend b,3
	BrushFX b,8
	PaintEntity twin,b
	FreeBrush b
	EntityCastShadows twin,0
	Return twin
End Function

; Catmull-Rom between p1 and p2 (the formula of the media script)
Function Spline#(p0#,p1#,p2#,p3#,t#)
	Return 0.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t)
End Function

; ---------------------------------------------------------------- the ground's numbers

Function ReadGround()
	Local image=LoadImage("media/terrain/height.png")
	If image=0 Then RuntimeError "Missing media/terrain/height.png"
	Local buffer=ImageBuffer(image)
	Local row,col,p
	LockBuffer buffer
	For row=0 To GRID-1
		For col=0 To GRID-1
			p=ReadPixelFast(col,row,buffer)
			ground(col,row)=(((p Shr 16) And 255)*256+((p Shr 8) And 255))/65535.0*64.0-16.0
		Next
	Next
	UnlockBuffer buffer
	FreeImage image

	image=LoadImage("media/terrain/layers.png")
	If image=0 Then RuntimeError "Missing media/terrain/layers.png"
	buffer=ImageBuffer(image)
	LockBuffer buffer
	For row=0 To GRID-1
		For col=0 To GRID-1
			p=ReadPixelFast(col,row,buffer)
			layer(0,col,row)=((p Shr 16) And 255)/255.0
			layer(1,col,row)=((p Shr 8) And 255)/255.0
			layer(2,col,row)=(p And 255)/255.0
		Next
	Next
	UnlockBuffer buffer
	FreeImage image

	image=LoadImage("media/terrain/scree.png")
	If image=0 Then RuntimeError "Missing media/terrain/scree.png"
	buffer=ImageBuffer(image)
	LockBuffer buffer
	For row=0 To GRID-1
		For col=0 To GRID-1
			layer(3,col,row)=(ReadPixelFast(col,row,buffer) And 255)/255.0
		Next
	Next
	UnlockBuffer buffer
	FreeImage image
End Function

; the ground's height at a place
Function GroundY#(x#,z#)
	Local c#=Clamp(x/CELL+96,0,191.999), r#=Clamp(96-z/CELL,0,191.999)
	Local ci=Floor(c), ri=Floor(r)
	Local fc#=c-ci, fr#=r-ri
	Return Lerp(Lerp(ground(ci,ri),ground(ci+1,ri),fc),Lerp(ground(ci,ri+1),ground(ci+1,ri+1),fc),fr)
End Function

Function LayerAt#(which,x#,z#)
	Local ci=Clamp(x/CELL+96,0,192), ri=Clamp(96-z/CELL,0,192)     ; the nearest grid point: a float put in an integer is rounded
	Return layer(which,ci,ri)
End Function

; walks from (x,z) in steps of (dx,dz) until the ground is no higher than y; the place is left in wallX, wallZ
Function FindGround(x#,z#,dx#,dz#,y#)
	Local i
	For i=1 To 400
		If GroundY(x,z)<=y Then Exit
		x=x+dx : z=z+dz
	Next
	wallX=x : wallZ=z
End Function

Function ReadPaths()
	Local i,k,s,a,d
	Restore CavePath
	For i=0 To 8
		For k=0 To 3 : Read caveControl(i,k) : Next
	Next
	For i=0 To 7
		a=i-1 : If a<0 Then a=0
		d=i+2 : If d>8 Then d=8
		For s=0 To 7
			k=i*8+s
			caveX(k)=Spline(caveControl(a,0),caveControl(i,0),caveControl(i+1,0),caveControl(d,0),s/8.0)
			caveZ(k)=Spline(caveControl(a,1),caveControl(i,1),caveControl(i+1,1),caveControl(d,1),s/8.0)
			caveW(k)=Spline(caveControl(a,2),caveControl(i,2),caveControl(i+1,2),caveControl(d,2),s/8.0)
			caveH(k)=Spline(caveControl(a,3),caveControl(i,3),caveControl(i+1,3),caveControl(d,3),s/8.0)
		Next
	Next
	caveX(64)=caveControl(8,0) : caveZ(64)=caveControl(8,1) : caveW(64)=caveControl(8,2) : caveH(64)=caveControl(8,3)
	caveRun(0)=0
	For k=1 To 64
		caveRun(k)=caveRun(k-1)+Dist(caveX(k-1),caveZ(k-1),caveX(k),caveZ(k))
	Next

	Restore BrookPath
	For i=0 To 9
		Read brookControl(i,0) : Read brookControl(i,1)
	Next
	; the brook: from the pool along the cave's axis to the mouth, on the cave's floor ...
	brookCount=0
	For k=RING_POOL_END To 1 Step -1
		brookX(brookCount)=caveX(k) : brookZ(brookCount)=caveZ(k) : brookY(brookCount)=CAVE_FLOOR+0.05
		brookCount=brookCount+1
	Next
	brookOutside=brookCount
	; ... then down its bed, never rising, until it meets the sea
	Local y#=CAVE_FLOOR+0.05, x#, z#, here#
	For i=0 To 8
		a=i-1 : If a<0 Then a=0
		d=i+2 : If d>9 Then d=9
		For s=0 To 7
			x=Spline(brookControl(a,0),brookControl(i,0),brookControl(i+1,0),brookControl(d,0),s/8.0)
			z=Spline(brookControl(a,1),brookControl(i,1),brookControl(i+1,1),brookControl(d,1),s/8.0)
			here=GroundY(x,z)+0.35
			If here<y Then y=here
			If y<0.03 Then y=0.03
			brookX(brookCount)=x : brookZ(brookCount)=z : brookY(brookCount)=y
			brookCount=brookCount+1
			If y<=0.03 Then Return      ; it has reached the sea
		Next
	Next
End Function

; The brook's water outside the cave was laid step by step on its bed, which leaves it in flat terraces: smooth its
; heights along its course (it still never rises, and stays above its bed).
Function SmoothBrook()
	Local pass,i,low#
	For pass=1 To 6
		For i=brookOutside+1 To brookCount-2
			brookY(i)=(brookY(i-1)+2*brookY(i)+brookY(i+1))/4
			low=GroundY(brookX(i),brookZ(i))+0.15
			If brookY(i)<low Then brookY(i)=low
			If brookY(i)>brookY(i-1) Then brookY(i)=brookY(i-1)
		Next
	Next
End Function

; ---------------------------------------------------------------- the cave's shape

; how far the wall is from the cave's axis at ring i, angle a (0 right, 90 up), as a factor of its half sizes
Function CaveBulge#(i,a#)
	Return 1+0.10*Sin(a*3+i*33)+0.07*Sin(a*5-i*51+40)+0.05*Sin(a*2+i*90)
End Function

; the cave floor's height: flat, with the pool's bowl
Function CaveFloorY#(x#,z#)
	Local d#=Dist(x,z,poolX,poolZ)
	If d<POOL_R Then Return CAVE_FLOOR-0.9*(0.5+0.5*Cos(d/POOL_R*180))
	Return CAVE_FLOOR
End Function

; the point of the cave's wall at ring i, angle a, moved towards the axis by inset (1 = on the wall); in wallX,Y,Z
Function CaveWall(i,a#,inset#)
	Local i0=i-1, i1=i+1
	If i0<0 Then i0=0
	If i1>64 Then i1=64
	Local dx#=caveX(i1)-caveX(i0), dz#=caveZ(i1)-caveZ(i0)
	Local l#=Sqr(dx*dx+dz*dz)
	Local n#=CaveBulge(i,a)*inset
	Local side#=Cos(a)*caveW(i)*n
	wallX=caveX(i)+dz/l*side
	wallZ=caveZ(i)-dx/l*side
	wallY=CAVE_FLOOR+0.3*caveH(i)+Sin(a)*caveH(i)*n
End Function

; whether a point of the ground lies in the cave's mouth (the ground there is left out)
Function InCaveMouth(x#,y#,z#)
	Local s
	If y<CAVE_FLOOR+0.25 Then Return False
	For s=0 To 13
		If y<CAVE_FLOOR+1.3*caveH(s)+0.3
			If (x-caveX(s))^2+(z-caveZ(s))^2<(caveW(s)*0.85)^2 Then Return True
		EndIf
	Next
	Return False
End Function

; the point of the cave's axis at ring r (a number with a fraction); in wallX, wallZ
Function CaveAxis(r#)
	r=Clamp(r,0,63.999)
	Local i=Floor(r)
	wallX=Lerp(caveX(i),caveX(i+1),r-i)
	wallZ=Lerp(caveZ(i),caveZ(i+1),r-i)
End Function

; How far into the cave a point is, counted in rings past the mouth: 0 outside the cave and at its mouth, rising
; without a step to INTO_HALL in the hall. It also falls to 0, over 1 to 1.5 m, through the cave's walls, floor and roof
; (so a camera on the hillside above the cave is outside),
; so that nothing that follows from it (light, shadows, sound) jumps wherever a camera goes.
Function CaveInto#(x#,y#,z#)
	Local s,best,d#,nearest#=1000000,t#,dx#,dz#,side#,inside#
	For s=0 To 64
		d=(x-caveX(s))^2+(z-caveZ(s))^2
		If d<nearest Then nearest=d : best=s
	Next
	; the place between the nearest ring and the neighbour the point lies towards
	s=best
	If s=64 Then s=63
	dx=caveX(s+1)-caveX(s) : dz=caveZ(s+1)-caveZ(s)
	t=((x-caveX(s))*dx+(z-caveZ(s))*dz)/(dx*dx+dz*dz)
	If t<0 And s>0
		s=s-1
		dx=caveX(s+1)-caveX(s) : dz=caveZ(s+1)-caveZ(s)
		t=((x-caveX(s))*dx+(z-caveZ(s))*dz)/(dx*dx+dz*dz)
	EndIf
	t=Clamp(t,0,1)
	side=Dist(x,z,caveX(s)+dx*t,caveZ(s)+dz*t)
	; the walls bulge to 1.25 times the ring's half width at most
	inside=Clamp((Lerp(caveW(s),caveW(s+1),t)*1.25+1.5-side)/1.5,0,1)
	; ... and its roof is 1.55 times the ring's half height above the floor at most
	inside=inside*Clamp(y-(CAVE_FLOOR-1.5),0,1)*Clamp(CAVE_FLOOR+1.55*Lerp(caveH(s),caveH(s+1),t)+1-y,0,1)
	Return inside*Clamp(s+t-RING_MOUTH,0,INTO_HALL)
End Function

; ---------------------------------------------------------------- sky and sea

; one face of the sky box: its corners top left, top right, bottom right, bottom left as seen from inside. A grid of
; 8 x 8 squares, so that its colour can change across it: the pack's own low sun (painted where the west and north
; faces meet, PAINTED_SUN_*, in the sky box's own directions) and its pale band along the horizon are dimmed, which
; keeps the sky towards the horizon, and the sea that mirrors it, blue instead of a white glare
Function SkyFace(file$,x0#,y0#,z0#,x1#,y1#,z1#,x2#,y2#,z2#,x3#,y3#,z3#)
	Local t=LoadTexture("media/"+file,1+16+32)
	If t=0 Then RuntimeError "Missing sky media/"+file
	Local s=CreateSurface(sky)
	Local i,j,u#,v#,x#,y#,z#,l#,a#,shade#,k
	Local px#=PAINTED_SUN_X, py#=PAINTED_SUN_Y, pz#=PAINTED_SUN_Z
	l=Sqr(px*px+py*py+pz*pz) : px=px/l : py=py/l : pz=pz/l
	For j=0 To 8
		For i=0 To 8
			u=i/8.0 : v=j/8.0
			x=Lerp(Lerp(x0,x1,u),Lerp(x3,x2,u),v) : y=Lerp(Lerp(y0,y1,u),Lerp(y3,y2,u),v) : z=Lerp(Lerp(z0,z1,u),Lerp(z3,z2,u),v)
			l=Sqr(x*x+y*y+z*z)
			a=ACos(Clamp((x*px+y*py+z*pz)/l,-1,1))
			a=a/PAINTED_SUN_WIDTH
			shade=1-PAINTED_SUN_DIM*Exp(-a*a)
			a=ASin(y/l)/HORIZON_WIDTH                    ; and the pack's pale band along the horizon, all round
			shade=shade*(1-HORIZON_DIM*Exp(-a*a))
			k=AddVertex(s,x,y,z,u,v)
			VertexColor s,k,SKY_R*shade,SKY_G*shade,SKY_B*shade
		Next
	Next
	For j=0 To 7
		For i=0 To 7
			k=j*9+i
			AddTriangle s,k,k+1,k+10 : AddTriangle s,k,k+10,k+9
		Next
	Next
	Local b=CreateBrush()
	; the pack's sky is a little grey for midday: doubled and tinted, it is a brighter, bluer sky with whiter clouds
	TextureBlend t,5
	BrushTexture b,t
	BrushFX b,1+2+8
	PaintSurface s,b
	FreeBrush b
End Function

Function MakeSky()
	sky=CreateMesh()
	SkyFace "sky/clouds_north.jpg",-1,1,1, 1,1,1, 1,-1,1, -1,-1,1
	SkyFace "sky/clouds_east.jpg",1,1,1, 1,1,-1, 1,-1,-1, 1,-1,1
	SkyFace "sky/clouds_south.jpg",1,1,-1, -1,1,-1, -1,-1,-1, 1,-1,-1
	SkyFace "sky/clouds_west.jpg",-1,1,-1, -1,1,1, -1,-1,1, -1,-1,-1
	SkyFace "sky/clouds_up.jpg",-1,1,-1, 1,1,-1, 1,1,1, -1,1,1
	ScaleEntity sky,500,500,500
	RotateEntity sky,0,SKY_TURN,0
	EntityOrder sky,10
	; the sun itself, a bright glow on the sky where the sun light comes from (it goes where the sky goes, and like the
	; sky it is drawn behind everything, so the god rays take it for sky and stream from it)
	Local disc=CreateSprite(sky)
	EntityTexture disc,glowTexture
	EntityBlend disc,3
	EntityFX disc,1+8
	EntityColor disc,SUN_GLOW_R,SUN_GLOW_G,SUN_GLOW_B
	EntityOrder disc,9
	ScaleSprite disc,SUN_SIZE,SUN_SIZE                               ; (a sprite keeps its own size under the scaled sky)
	TFormVector Sin(SUN_YAW)*Cos(SUN_PITCH),Sin(SUN_PITCH),-Cos(SUN_YAW)*Cos(SUN_PITCH),0,sky
	Local l#=Sqr(TFormedX()^2+TFormedY()^2+TFormedZ()^2)          ; (the sky's scale shortens it)
	PositionEntity disc,TFormedX()/l*0.95,TFormedY()/l*0.95,TFormedZ()/l*0.95
End Function

Function MakeSea()
	; the surface: the picture behind it (what is under water), bent by two layers of ripples that drift across
	; each other, and over it the mirrored island, strongest where the eye grazes the water
	sea=CreateMesh()
	Local s=CreateSurface(sea)
	AddVertex s,-1600,0,1600,-1600,-1600 : AddVertex s,1600,0,1600,1600,-1600
	AddVertex s,1600,0,-1600,1600,1600 : AddVertex s,-1600,0,-1600,-1600,1600
	AddTriangle s,0,1,2 : AddTriangle s,0,2,3
	UpdateNormals sea

	; The mirror picture: drawn each frame by the mirrored camera into a part of this texture that has the display's
	; shape and the texture's full height (the texture is 1024 or, for displays wider than 2:1, 2048 wide), and laid
	; over the screen. It shows a little more than the view (UpdateIsland zooms the mirror camera out by MIRROR_MARGIN; see
	; that) and the texture is scaled and moved to fit again, so that ripples near the screen's edges, which look
	; up the picture a little to one side, still find picture there.
	Local wide=1024
	If GraphicsWidth()>GraphicsHeight()*2 Then wide=2048
	Local part=512*GraphicsWidth()/GraphicsHeight()
	If part>wide Then part=wide
	reflectionTexture=CreateTexture(wide,512,1+16+32+256)
	TextureCoords reflectionTexture,2
	ScaleTexture reflectionTexture,wide/(MIRROR_MARGIN*part),1/MIRROR_MARGIN
	PositionTexture reflectionTexture,-0.5*(1-MIRROR_MARGIN)*part/wide,-0.5*(1-MIRROR_MARGIN)
	TextureFresnel reflectionTexture,0.05,3
	TextureBlend reflectionTexture,1

	seaRipplesA=RoleTex("water/sea_waves_n.jpg",3) : ScaleTexture seaRipplesA,30,30 : TextureDistortion seaRipplesA,0.007
	seaRipplesB=RoleTex("water/sea_waves_n.jpg",3) : ScaleTexture seaRipplesB,17,17 : RotateTexture seaRipplesB,70
	TextureDistortion seaRipplesB,0.005
	seaBumps=RoleTex("water/sea_waves_n.jpg",1) : ScaleTexture seaBumps,9,9 : RotateTexture seaBumps,25

	EntityTexture sea,behind,0,0
	EntityTexture sea,reflectionTexture,0,1
	EntityTexture sea,seaRipplesA,0,2
	EntityTexture sea,seaRipplesB,0,3
	EntityTexture sea,seaBumps,0,4
	EntityColor sea,170,225,225
	EntityFX sea,1
	EntityCastShadows sea,0
	Glints sea,seaBumps,1

	; seen from below: the world above, bent by the same ripples
	seaUnder=CreateMesh()
	s=CreateSurface(seaUnder)
	AddVertex s,-1600,0,1600,-1600,-1600 : AddVertex s,1600,0,1600,1600,-1600
	AddVertex s,1600,0,-1600,1600,1600 : AddVertex s,-1600,0,-1600,-1600,1600
	AddTriangle s,2,1,0 : AddTriangle s,3,2,0
	UpdateNormals seaUnder
	; where the eye grazes it from below, the surface mirrors the deep instead of showing the sky: a plain texture
	; of the water's colour, by fresnel. That leaves a bright window overhead and closes the far surface.
	Local deep=CreateTexture(8,8)
	SetBuffer TextureBuffer(deep)
	ClsColor SEA_R,SEA_G,SEA_B : Cls
	SetBuffer BackBuffer()
	ClsColor 0,0,0
	TextureBlend deep,1
	TextureFresnel deep,0,1.2
	EntityTexture seaUnder,behind,0,0
	EntityTexture seaUnder,seaRipplesA,0,1
	EntityTexture seaUnder,seaRipplesB,0,2
	EntityTexture seaUnder,deep,0,3
	EntityFX seaUnder,1
	EntityColor seaUnder,200,245,240
	EntityCastShadows seaUnder,0

	; the mirrored camera draws nothing below a plane just under the surface
	seaClip=CreatePivot()
	PositionEntity seaClip,0,-0.08,0
	reflectionCamera=CreateCamera()
	HideEntity reflectionCamera
	CameraViewport reflectionCamera,0,0,part,512
	CameraClipPlane reflectionCamera,seaClip

	; the sea bed beyond the ground's edge
	Local bed=CreateMesh()
	s=CreateSurface(bed)
	AddVertex s,-1600,-11.05,1600,-400,-400 : AddVertex s,1600,-11.05,1600,400,-400
	AddVertex s,1600,-11.05,-1600,400,400 : AddVertex s,-1600,-11.05,-1600,-400,400
	AddTriangle s,0,1,2 : AddTriangle s,0,2,3
	UpdateNormals bed
	EntityTexture bed,Tex("sand/sand.jpg")
	EntityColor bed,DEEP_R,DEEP_G,DEEP_B
	EntityCastShadows bed,0
	; no shadows on it either: within the sun's shadow distance of the camera it lay in shadow (seen from out at sea
	; as a dark arc in the water before the island); nothing stands on it that should shade it
	EntityReceiveShadows bed,0
End Function

; ---------------------------------------------------------------- the ground

; the vertex of a ground layer at a grid point, made when first asked for
Function GroundVertex(s,col,row,opacity#,r,g,b)
	If vertexOf(col,row)>=0 Then Return vertexOf(col,row)
	Local x#=(col-96)*CELL, z#=(96-row)*CELL
	Local c0=col-1, c1=col+1, r0=row-1, r1=row+1
	If c0<0 Then c0=0
	If c1>192 Then c1=192
	If r0<0 Then r0=0
	If r1>192 Then r1=192
	Local nx#=(ground(c0,row)-ground(c1,row))/((c1-c0)*CELL)
	Local nz#=(ground(col,r1)-ground(col,r0))/((r1-r0)*CELL)
	Local l#=Sqr(nx*nx+1+nz*nz)
	; the ground entity stands 4000 m down (see MakeGround), so its vertices are that much up
	Local v=AddVertex(s,x,ground(col,row)+4000,z,x,-z)
	VertexNormal s,v,nx/l,1/l,nz/l
	VertexColor s,v,r,g,b,opacity
	vertexOf(col,row)=v
	Return v
End Function

; one layer of the ground as a surface: which = -1 sand (everywhere), 0 grass, 1 rock, 4 scree (where their mask is
; not empty, see-through by the mask), 2 the light playing on the sea bed (under water), 3 the foam along the shore
Function GroundLayer(mesh,which,brush)
	Local s=CreateSurface(mesh,brush)
	Local col,row,k,c,r,use,hole,v0,v1,v2,v3
	Local a#,shade
	For row=0 To 192
		For col=0 To 192 : vertexOf(col,row)=-1 : Next
	Next
	For row=0 To 191
		For col=0 To 191
			use=(which=-1) : hole=True
			For k=0 To 3
				c=col+(k And 1) : r=row+(k Shr 1)
				If which>=0 And which<2 Then If layer(which,c,r)>0.02 Then use=True
				If which=4 Then If layer(3,c,r)>0.02 Then use=True
				If which=2 And ground(c,r)<-0.05 Then use=True
				If which=3 And ground(c,r)>-0.3 And ground(c,r)<0.15 Then use=True
				If Not InCaveMouth((c-96)*CELL,ground(c,r),(96-r)*CELL) Then hole=False
			Next
			If use And (Not hole)
				For k=0 To 3
					c=col+(k And 1) : r=row+(k Shr 1)
					Select which
					Case -1
						; wet sand is darker, and the deeper the sea bed lies the more it takes the colour of deep water
						shade=255
						If ground(c,r)<0.5 Then shade=255-60*Clamp((0.5-ground(c,r))/0.6,0,1)
						a=Clamp((-ground(c,r)-0.8)/10.0,0,1)
						v0=GroundVertex(s,c,r,1,Lerp(shade,DEEP_R,a),Lerp(shade,DEEP_G,a),Lerp(shade,DEEP_B,a))
					Case 2
						shade=255*Clamp(-ground(c,r)/1.2,0,1)*Clamp((ground(c,r)+10.5)/3.0,0,1)
						v0=GroundVertex(s,c,r,1,shade,shade,shade)
					Case 3
						; strongest just under the waterline, gone 0.2 m above and below it
						v0=GroundVertex(s,c,r,0.6*Clamp(1-Abs(ground(c,r)+0.06)/0.2,0,1),255,255,255)
					Case 1
						; rock, darker and browner round the volcano's crater
						a=SmoothStep(VOLCANO_RIM+4,VOLCANO_RIM+16,Dist((c-96)*CELL,(96-r)*CELL,VOLCANO_X,VOLCANO_Z))
						v0=GroundVertex(s,c,r,layer(1,c,r),Lerp(128,255,a),Lerp(112,255,a),Lerp(100,255,a))
					Case 4
						; the volcano's loose stones, a darker, ashen grey
						v0=GroundVertex(s,c,r,layer(3,c,r),132,124,118)
					Default
						v0=GroundVertex(s,c,r,layer(which,c,r),255,255,255)
					End Select
				Next
				v0=vertexOf(col,row) : v1=vertexOf(col+1,row) : v2=vertexOf(col+1,row+1) : v3=vertexOf(col,row+1)
				AddTriangle s,v0,v1,v2
				AddTriangle s,v0,v2,v3
			EndIf
		Next
	Next
End Function

Function MakeGround()
	; One entity, its surfaces drawn in this order: sand everywhere, then grass and rock blended over it by their
	; masks (vertex alpha), then the light on the sea bed, added. The entity's origin is far below the island so that
	; these blended surfaces count as the farthest see-through things from wherever the camera is, and are drawn
	; before every flame, drop and bubble.
	Local mesh=CreateMesh()
	PositionEntity mesh,0,-4000,0

	Local sand=Tex("sand/sand.jpg") : ScaleTexture sand,5,5
	Local sandBumps=RoleTex("sand/sand_n.jpg",1) : ScaleTexture sandBumps,5,5
	Local b=CreateBrush()
	BrushTexture b,sand,0,0 : BrushTexture b,sandBumps,0,1
	BrushFX b,2
	GroundLayer mesh,-1,b
	FreeBrush b

	Local grass=Tex("grass/grass.png") : ScaleTexture grass,3.5,3.5
	Local grassBumps=RoleTex("grass/grass_n.png",1) : ScaleTexture grassBumps,3.5,3.5
	b=CreateBrush()
	BrushTexture b,grass,0,0 : BrushTexture b,grassBumps,0,1
	BrushFX b,2+32
	GroundLayer mesh,0,b
	FreeBrush b

	; scree on the volcano's upper flanks and crater floor (the script shares each place out between grass, scree and
	; rock, so the order these surfaces are drawn in does not matter)
	Local scree=Tex("gravel/plain_rocks.jpg") : ScaleTexture scree,2.5,2.5
	Local screeBumps=RoleTex("gravel/plain_rocks_n.jpg",1) : ScaleTexture screeBumps,2.5,2.5
	b=CreateBrush()
	BrushTexture b,scree,0,0 : BrushTexture b,screeBumps,0,1
	BrushFX b,2+32
	GroundLayer mesh,4,b
	FreeBrush b

	Local rock=Tex("rock-textures/rock_cliff.jpg") : ScaleTexture rock,7,7
	Local rockBumps=RoleTex("rock-textures/rock_cliff_n.jpg",1) : ScaleTexture rockBumps,7,7
	b=CreateBrush()
	BrushTexture b,rock,0,0 : BrushTexture b,rockBumps,0,1
	BrushFX b,2+32
	GroundLayer mesh,1,b
	FreeBrush b

	; foam where the sea meets the sand: a pale band along the waterline, fading out up the beach and down the bed
	b=CreateBrush(255,255,255)
	BrushFX b,1+2+32
	GroundLayer mesh,3,b
	FreeBrush b

	; caustics: two copies of one picture, placed by the world seen from above, drifting across each other; each
	; brightens only where the other is bright too, which makes the light dance
	causticsA=Tex("caustics/caustics.png") : TextureCoords causticsA,3 : ScaleTexture causticsA,6,6 : TextureBlend causticsA,5
	causticsB=Tex("caustics/caustics.png") : TextureCoords causticsB,3 : ScaleTexture causticsB,4.3,4.3
	RotateTexture causticsB,40 : TextureBlend causticsB,5
	b=CreateBrush()
	BrushTexture b,causticsA,0,0 : BrushTexture b,causticsB,0,1
	BrushFX b,1+2+8      ; no fog: fog on an added surface adds the fog's colour, a bright band where the bed fades out
	BrushBlend b,3
	GroundLayer mesh,2,b
	FreeBrush b

	; the same light on the things lying under water: one more layer, added
	causticsOn=Tex("caustics/caustics.png") : TextureCoords causticsOn,3 : ScaleTexture causticsOn,5,5
	TextureBlend causticsOn,3
End Function

; ---------------------------------------------------------------- the cave

Function MakeCave()
	Local cave=CreateMesh()
	Local s=CreateSurface(cave)
	Local i,k,a#,f#,v
	For i=0 To 64
		For k=0 To CAVE_SEG
			a=k*360.0/CAVE_SEG
			CaveWall i,a,1
			If wallY<CaveFloorY(wallX,wallZ)
				; a vertex below the floor is put on it, and without the wall's bulge: side by side across the floor
				; in the order of their angles, so the floor never folds over itself
				CaveWall i,a,1.0/CaveBulge(i,a)
				wallY=CaveFloorY(wallX,wallZ)
				; outside the hillside the tube's floor sinks under the ground, which is the floor there (else it
				; lies on the ground as a straight strip of rock)
				If i<RING_MOUTH Then wallY=wallY-0.3*(RING_MOUTH-i)
			EndIf
			AddVertex s,wallX,wallY,wallZ,k*8.0/CAVE_SEG,caveRun(i)/4.5
		Next
	Next
	For i=0 To 63
		For k=0 To CAVE_SEG-1
			v=i*(CAVE_SEG+1)+k
			AddTriangle s,v,v+CAVE_SEG+1,v+CAVE_SEG+2
			AddTriangle s,v,v+CAVE_SEG+2,v+1
		Next
	Next
	; the far end, closed
	v=AddVertex(s,caveX(64),CAVE_FLOOR+0.5,caveZ(64),0,0)
	For k=0 To CAVE_SEG-1
		AddTriangle s,64*(CAVE_SEG+1)+k,v,64*(CAVE_SEG+1)+k+1
	Next
	UpdateNormals cave
	Local wet=RoleTex("wet-stone/wet_spec.png",2) : ScaleTexture wet,0.7,0.7
	EntityTexture cave,Tex("rock-textures/rock_dark.jpg"),0,0
	EntityTexture cave,Bumps("rock-textures/rock_dark_n.jpg"),0,1
	EntityTexture cave,wet,0,2
	EntityShininess cave,0.35
	EntityCastShadows cave,0      ; the hill above keeps the sun out; the walls need not shadow each other
End Function

; a torch planted in the cave's floor at (x,z), leaning a little, with its light and flame
Function MakeTorch(n,x#,z#,model)
	Local torch=model
	If n>0 Then torch=CopyEntityInstance(model)
	ScaleEntity torch,2.3,2.3,2.3
	PositionEntity torch,x,CaveFloorY(x,z)-0.05,z
	Local lx#=0.12*Cos(n*130), lz#=0.12*Sin(n*130)
	AlignToVector torch,lx,1,lz,2
	torchX(n)=x+lx*1.5 : torchY(n)=CaveFloorY(x,z)+1.62 : torchZ(n)=z+lz*1.5
	torchLight(n)=CreateLight(2)
	LightRange torchLight(n),TORCH_RANGE
	LightShadowSize torchLight(n),1024
	LightShadowSoftness torchLight(n),1.5
	HideEntity torchLight(n)      ; lit by LightIsland
	Local k
	For k=0 To 1
		torchFlame(n,k)=CreateSprite()
		EntityTexture torchFlame(n,k),glowTexture
		EntityBlend torchFlame(n,k),3
		EntityFX torchFlame(n,k),1+8
	Next
	EntityColor torchFlame(n,0),255,120,30
	EntityColor torchFlame(n,1),255,230,150
End Function

; the Bolt emblem: a great coin, its face (towards +z) showing media/emblem/emblem.png with its normal map
Function MakeEmblem()
	Local coin=CreateMesh()
	Local face=CreateSurface(coin), rest=CreateSurface(coin)
	Local k,a#,r#=0.9,t#=0.07
	AddVertex face,0,0,0,0.5,0.5
	AddVertex rest,0,0,-t,0.5,0.5
	For k=0 To 40
		a=k*9
		AddVertex face,Cos(a)*r,Sin(a)*r,0,0.5-0.5*Cos(a),0.5-0.5*Sin(a)
		AddVertex rest,Cos(a)*r,Sin(a)*r,-t,0.1,0.1
		AddVertex rest,Cos(a)*r,Sin(a)*r,0,0.1,0.12
	Next
	For k=0 To 39
		AddTriangle face,0,k+1,k+2
		AddTriangle rest,0,k*2+3,k*2+1
		AddTriangle rest,k*2+1,k*2+3,k*2+4
		AddTriangle rest,k*2+1,k*2+4,k*2+2
	Next
	UpdateNormals coin
	Local b=CreateBrush()
	BrushTexture b,Tex("emblem/emblem.png"),0,0
	BrushTexture b,Bumps("emblem/emblem_n.png"),0,1
	BrushShininess b,1
	PaintSurface face,b
	FreeBrush b
	b=CreateBrush(215,160,50)
	BrushShininess b,1
	PaintSurface rest,b
	FreeBrush b
	Return coin
End Function

; The bottle's shape, from its foot to its lip: radius and height of each ring of a lathe, in metres
.BottleShape
Data 0.0,0.0, 0.060,0.0, 0.065,0.008, 0.065,0.24, 0.062,0.268, 0.054,0.298, 0.040,0.326, 0.027,0.35
Data 0.021,0.375, 0.020,0.455, 0.026,0.458, 0.026,0.478, 0.0,0.478
Const BOTTLE_RINGS=13, BOTTLE_SIDES=24
Dim bottleR#(BOTTLE_RINGS-1), bottleH#(BOTTLE_RINGS-1)

; the bottle's outline turned round its axis: one mesh of one surface, smooth from foot to lip, so that the glass
; bends what is behind it as one piece (grow: a little larger, for the skin that carries the glints)
Function LatheBottle(parent,grow#)
	Local m=CreateMesh(parent), s=CreateSurface(m)
	Local i,k,a#,nx#,ny#,l#,v
	For i=0 To BOTTLE_RINGS-1
		; the ring's normal: across the outline between the rings before and after
		If i=0
			nx=0 : ny=-1
		ElseIf i=BOTTLE_RINGS-1
			nx=0 : ny=1
		Else
			nx=bottleH(i+1)-bottleH(i-1) : ny=-(bottleR(i+1)-bottleR(i-1))
			l=Sqr(nx*nx+ny*ny) : nx=nx/l : ny=ny/l
		EndIf
		For k=0 To BOTTLE_SIDES
			a=k*360.0/BOTTLE_SIDES
			v=AddVertex(s,Cos(a)*bottleR(i)*grow,bottleH(i)*grow,Sin(a)*bottleR(i)*grow,Float(k)/BOTTLE_SIDES,bottleH(i)/0.478)
			VertexNormal s,v,Cos(a)*nx,ny,Sin(a)*nx
		Next
	Next
	For i=0 To BOTTLE_RINGS-2
		For k=0 To BOTTLE_SIDES-1
			v=i*(BOTTLE_SIDES+1)+k
			AddTriangle s,v,v+BOTTLE_SIDES+1,v+1
			AddTriangle s,v+1,v+BOTTLE_SIDES+1,v+BOTTLE_SIDES+2
		Next
	Next
	Return m
End Function

; the rum bottle, turned in one piece (LatheBottle): glass that shows the cave behind it, bent, and the rum inside.
; bottleGlass(0..3): the glass, its skin of glints, the rum and the cork, which BreakBottle (story.bb) hides; the
; glass's brush is kept in bottleBrush for the jagged foot that stays when it breaks.
Function MakeBottle(x#,y#,z#)
	Local i
	Restore BottleShape
	For i=0 To BOTTLE_RINGS-1 : Read bottleR(i),bottleH(i) : Next
	Local bottle=CreatePivot()
	Local glass=CreateBrush(185,235,195)
	Local bend=RoleTex("noise/noise.png",3)
	ScaleTexture bend,3,3
	TextureDistortion bend,0.02
	BrushTexture glass,behind,0,0
	BrushTexture glass,bend,0,1
	BrushFX glass,1
	bottleBrush=glass

	Local body=LatheBottle(bottle,1)
	PaintEntity body,glass
	; the glass itself is drawn unlit (it only shows what is behind it), so the torches' glints on it are a second
	; skin: black, shiny, added to the picture
	Local shine=LatheBottle(bottle,1.015)
	EntityColor shine,0,0,0 : EntityShininess shine,1 : EntityBlend shine,3
	EntityCastShadows shine,0

	Local rum=CreateCylinder(24,True,bottle)
	ScaleEntity rum,0.058,0.06,0.058 : PositionEntity rum,0,0.065,0
	EntityColor rum,150,62,14 : EntityAlpha rum,0.8 : EntityShininess rum,0.6
	Local cork=CreateCylinder(12,True,bottle)
	ScaleEntity cork,0.017,0.02,0.017 : PositionEntity cork,0,0.485,0
	EntityColor cork,150,110,70
	bottleGlass(0)=body : bottleGlass(1)=shine : bottleGlass(2)=rum : bottleGlass(3)=cork
	PositionEntity bottle,x,y,z
	Return bottle
End Function

Function MakeCaveThings()
	Local i,k,a#,x#,z#,sc#

	; dark water in the bowl of the floor: the floor under it, bent by slow ripples, and the torches glinting on it
	Local pool=CreateMesh()
	poolWater=pool
	Local s=CreateSurface(pool)
	; rings of vertices from the middle out; each is as opaque as the water over it is deep, so the pool thins out
	; to nothing at its shore instead of ending in a line
	Local j,v,x0#,z0#
	For j=0 To 10
		For k=0 To 48
			a=k*7.5
			x0=poolX+Cos(a)*POOL_R*j/10 : z0=poolZ+Sin(a)*POOL_R*j/10
			v=AddVertex(s,x0,POOL_LEVEL,z0,x0,-z0)
			VertexColor s,v,70,105,100,Clamp((POOL_LEVEL-CaveFloorY(x0,z0)-0.05)/0.15,0,1)
			VertexNormal s,v,0,1,0
		Next
	Next
	For j=0 To 9
		For k=0 To 47
			v=j*49+k
			AddTriangle s,v,v+50,v+49
			AddTriangle s,v,v+1,v+50
		Next
	Next
	poolRipples=RoleTex("water/green_calm_n.jpg",3) : ScaleTexture poolRipples,3,3 : TextureDistortion poolRipples,0.01
	poolBumps=RoleTex("water/green_calm_n.jpg",1) : ScaleTexture poolBumps,2.2,2.2
	EntityTexture pool,behind,0,0
	EntityTexture pool,poolRipples,0,1
	EntityTexture pool,poolBumps,0,2
	EntityFX pool,1+2+32
	EntityCastShadows pool,0
	Glints pool,poolBumps,1

	; wet rounded stones round the pool, in groups along the water's edge with gaps between (a normal map, and a
	; specular map that makes them shine where water runs: MakeRoundStone)
	For k=0 To 8
		a=k*40+((k*7) Mod 3)*9
		sc=POOL_SHORE+0.05+((k*5) Mod 3)*0.25
		x=poolX+Cos(a)*sc : z=poolZ+Sin(a)*sc
		StoneGroup STONE_CAVE,3+(k Mod 3),x,z,0.55,0.2+((k*3) Mod 4)*0.05,0,600+k*60
	Next

	; three standing stones on the lit floor beyond the torch by the gold: their shadows lie long across it
	For k=0 To 2
		x=goldX+2.7+k*1.6 : z=goldZ+4.1+(k Mod 2)*1.1
		PlaceStone STONE_CAVE+(k Mod 2),0.85,1.5+k*0.3,x,CaveFloorY(x,z),z,0.1,700+k*20
	Next

	; the gold: a heap of coins with smaller heaps round it, the emblem leaning on it, a warm light above
	Local goldBumps=Bumps("coin-pile/gold_coins_n.png")
	Local gold=Model("coin-pile/gold_pile")
	EntityTexture gold,goldBumps,0,1
	EntityShininess gold,1
	ScaleEntity gold,3.6,6.5,3.6
	PositionEntity gold,goldX,CAVE_FLOOR-0.03,goldZ
	For k=0 To 5
		e=CopyEntityInstance(gold)
		a=k*61+20
		sc=1.0+(k Mod 3)*0.5
		ScaleEntity e,sc,sc*1.3,sc
		x=goldX+Cos(a)*(1.5+(k Mod 2)*0.7) : z=goldZ+Sin(a)*(1.3+(k Mod 3)*0.4)
		PositionEntity e,x,CaveFloorY(x,z)-0.02,z
		RotateEntity e,0,k*77,0
	Next
	Local emblem=MakeEmblem()
	PositionEntity emblem,goldX+0.75,CAVE_FLOOR+0.8,goldZ-0.1
	Local viewer=CreatePivot()
	PositionEntity viewer,goldX+12,CAVE_FLOOR+6.5,goldZ-1
	PointEntity emblem,viewer
	FreeEntity viewer
	goldLight=CreateLight(2)
	PositionEntity goldLight,goldX+2.2,CAVE_FLOOR+2.1,goldZ-0.6
	LightRange goldLight,1.3
	LightColor goldLight,255,205,110
	; At the bend between passage and hall neither the passage torch nor the hall's reach the walls a camera coming
	; out of the hall looks at: a small fill, as if the hall's glow came round the corner. It casts no shadows (the
	; maps are all taken), so it is kept short. It is on from a little before the bend inwards, the hall included,
	; where it is one more faint glow at the hall's far end; never while the camera is in the passage or outside.
	bendLight=CreateLight(2)
	CaveAxis RING_BEND
	PositionEntity bendLight,wallX,CAVE_FLOOR+2.6,wallZ
	LightColor bendLight,150,105,60
	HideEntity bendLight

	; a barrel by the pool, the bottle on it
	Local barrel=Model("barrel/barrel")
	EntityTexture barrel,Bumps("barrel/barrel_n.jpg"),0,1
	ScaleEntity barrel,1.15,1.15,1.15
	PositionEntity barrel,barrelX,CAVE_FLOOR,barrelZ
	bottleY=CAVE_FLOOR+0.9*1.15
	MakeBottle barrelX+0.05,bottleY,barrelZ-0.05
	Local second=Model("barrel/barrel_2")
	EntityTexture second,Bumps("barrel/barrel_n.jpg"),0,1
	PositionEntity second,barrelX+1.3,CAVE_FLOOR+0.42,barrelZ-1.5
	RotateEntity second,0,35,90

	; three torches planted in the floor: at the water's edge straight before the great coin (seen from across the
	; pool the coin's round shadow stands on the wall right behind it, larger than the coin), on the pool's near
	; shore, and in the passage
	Local torch=Model("torch/torch")
	EntityCastShadows torch,0
	MakeTorch 0,goldX+3.0,goldZ-1.5,torch
	MakeTorch 1,poolX+2.6,poolZ-4.7,torch
	CaveWall RING_TORCH,180,0.55
	MakeTorch 2,wallX,wallZ,torch

	; drops falling from the roof into the pool: a bright streak each, and a ring that spreads where it struck
	Local ring=CreateTexture(64,64)
	SetBuffer TextureBuffer(ring)
	Color 200,200,200 : Oval 3,3,58,58,0 : Oval 4,4,56,56,0
	Color 110,110,110 : Oval 6,6,52,52,0
	Color 255,255,255
	SetBuffer BackBuffer()
	For i=0 To DROPS-1
		drop(i)=CreateSprite()
		EntityTexture drop(i),glowTexture
		EntityBlend drop(i),3
		EntityFX drop(i),1+8
		EntityColor drop(i),200,230,255
		a=i*137
		dropX(i)=poolX+Cos(a)*(0.5+(i Mod 4)*0.75)
		dropZ(i)=poolZ+Sin(a)*(0.5+(i Mod 4)*0.75)
		dropY(i)=POOL_LEVEL : dropSize(i)=1 : dropPhase(i)=(i*0.37) Mod 1.0
		If i>=DROPS-2
			dropX(i)=barrelX+0.05+(i-DROPS+1.5)*0.1 : dropZ(i)=barrelZ-0.05+(i-DROPS+1.5)*0.42
			dropY(i)=bottleY : dropSize(i)=0.22
			; so that where the clock stands still for the tests (at 5 s) one is just above the barrel and the
			; other has just struck it
			dropPhase(i)=0.235+(i-DROPS+2)*0.065
		EndIf
		ScaleSprite drop(i),0.03*dropSize(i),0.28*dropSize(i)
		dropRing(i)=CreateSprite()
		SpriteViewMode dropRing(i),2
		RotateEntity dropRing(i),90,0,0
		EntityTexture dropRing(i),ring
		EntityBlend dropRing(i),3
		EntityFX dropRing(i),1+8+16
		PositionEntity dropRing(i),dropX(i),dropY(i)+0.01,dropZ(i)
	Next
End Function

; ---------------------------------------------------------------- the brook

; a stretch of the brook, from point start to point finish: a ribbon of water that shows its bed, bent by ripples
; running downstream. Six vertices across, the outer two on each side fading out; outside the cave those outer ones
; sink into the bank wherever the ground there lies lower than the water (on the beach, where the bed is shallow),
; so the water slopes down into the sand and meets it where it is nearly clear, instead of lying on it with an edge.
; At the sea the ribbon runs on for two more rows (SEA_ROWS) lying on the sea and fades out over them, so that the
; brook's green melts into the sea and covers the line where the sea's own surface meets the sand in its mouth.
Const SEA_ROWS=2
Function BrookStretch(start,finish)
	Local brook=CreateMesh()
	Local s=CreateSurface(brook)
	Local i,k,v,i0,i1,dx#,dz#,l#,run#,half#,side#,x#,y#,z#,g#,alpha#,fade#,bx#,by#,bz#,rows
	Local final=brookCount-1
	rows=finish-start
	If finish=final Then rows=rows+SEA_ROWS
	For i=start To start+rows
		i0=i-1 : If i0<0 Then i0=0
		i1=i+1 : If i1>final Then i1=final
		If i0>final-1 Then i0=final-1
		dx=brookX(i1)-brookX(i0) : dz=brookZ(i1)-brookZ(i0)
		l=Sqr(dx*dx+dz*dz)
		If i<=final
			bx=brookX(i) : by=brookY(i) : bz=brookZ(i)
		Else
			bx=brookX(final)+dx/l*1.5*(i-final) : by=brookY(final)-0.01 : bz=brookZ(final)+dz/l*1.5*(i-final)
		EndIf
		half=0.6
		If i>=brookOutside Then half=1.0+0.25*Clamp(i-(final-2),0,SEA_ROWS+2)     ; it spreads out into the sea
		If i>start
			If i<=final Then run=run+Dist(brookX(i-1),brookZ(i-1),brookX(i),brookZ(i)) Else run=run+1.5
		EndIf
		fade=1
		If i>final-2 Then fade=1-(i-(final-2))/(SEA_ROWS+2.0)
		; from the left bank to the right (looking downstream)
		For k=0 To 5
			Select k
				Case 0 : side=-1.75 : alpha=0
				Case 1 : side=-1.3 : alpha=0.6
				Case 2 : side=-0.8 : alpha=1
				Case 3 : side=0.8 : alpha=1
				Case 4 : side=1.3 : alpha=0.6
				Case 5 : side=1.75 : alpha=0
			End Select
			side=side*half
			x=bx+dz/l*side : y=by : z=bz-dx/l*side
			g=GroundY(x,z)
			If i>=brookOutside And (k<2 Or k>3) And g>0     ; (over the sea it just lies on it, and fades)
				If k=0 Or k=5
					If y>g-0.04 Then y=g-0.04
				Else
					If y>g+0.05 Then y=g+0.05
				EndIf
				If y<by-0.45 Then y=by-0.45
			EndIf
			v=AddVertex(s,x,y,z,side/2.0,run/3.0)
			VertexColor s,v,125,190,175,alpha*fade
		Next
	Next
	For i=0 To rows-1
		For k=0 To 4
			v=i*6+k
			AddTriangle s,v,v+6,v+7
			AddTriangle s,v,v+7,v+1
		Next
	Next
	UpdateNormals brook
	EntityTexture brook,behind,0,0
	EntityTexture brook,brookRipplesA,0,1
	EntityTexture brook,brookRipplesB,0,2
	EntityTexture brook,brookBumps,0,3
	EntityFX brook,1+2+32
	EntityCastShadows brook,0
	; no glints in the cave: the passage torch stands right over the brook and its glint was a white blot
	If start>=brookOutside Then Glints brook,brookBumps,1
	Return brook
End Function

; the brook in two stretches, in the cave and outside it: they mirror different surroundings (MakeMirrors)
Function MakeBrook()
	brookRipplesA=RoleTex("water/green_calm_n.jpg",3) : ScaleTexture brookRipplesA,1,1 : TextureDistortion brookRipplesA,0.025
	brookRipplesB=RoleTex("water/sea_waves_n.jpg",3) : ScaleTexture brookRipplesB,0.6,1.7 : TextureDistortion brookRipplesB,0.012
	brookBumps=RoleTex("water/green_calm_n.jpg",1) : ScaleTexture brookBumps,0.8,0.8
	brookInCave=BrookStretch(0,brookOutside)
	brookWater=BrookStretch(brookOutside,brookCount-1)
End Function

; ---------------------------------------------------------------- the forest

; 0 on the way out of the cave's mouth (a lane 6 m to either side, 35 m long, kept free of plants so that the mouth
; looks out on the sea), else 1
Function OffTheWay(x#,z#)
	Local dx#=caveX(0)-caveX(RING_MOUTH), dz#=caveZ(0)-caveZ(RING_MOUTH)
	Local l#=Sqr(dx*dx+dz*dz)
	Local along#=((x-caveX(RING_MOUTH))*dx+(z-caveZ(RING_MOUTH))*dz)/l
	Local side#=Abs((x-caveX(RING_MOUTH))*dz-(z-caveZ(RING_MOUTH))*dx)/l
	If along>0 And along<35 And side<6 Then Return 0
	Return 1
End Function

; count instances of a plant where plants may stand (layers.png, blue), the first being the model itself
Function Scatter(original,count,small#,large#,nearBrook)
	Local placed=0,tries=0,e,i
	Local x#,z#,sc#
	While placed<count And tries<count*600
		tries=tries+1
		If nearBrook
			i=Rand(brookOutside,brookCount-1)
			x=brookX(i)+Rnd(-15,15) : z=brookZ(i)+Rnd(-15,15)
		Else
			x=Rnd(-115,115) : z=Rnd(-115,115)
		EndIf
		If Rnd(0,1)<LayerAt(2,x,z)*OffTheWay(x,z)
			e=original
			If placed>0 Then e=CopyEntityInstance(original)
			sc=Rnd(small,large)
			ScaleEntity e,sc,sc,sc
			PositionEntity e,x,GroundY(x,z)-0.06,z
			RotateEntity e,0,Rnd(0,360),0
			If placed>0 Then RecordPlant e,x,z
			placed=placed+1
		EndIf
	Wend
	If placed=0 Then HideEntity original
End Function

; a plant's instance, kept so that the deer's clearing can be cleared (MakeLife)
Function RecordPlant(e,x#,z#)
	If plantCount<PLANTS_MAX
		plantE(plantCount)=e : plantX(plantCount)=x : plantZ(plantCount)=z
		plantCount=plantCount+1
	EndIf
End Function

Function MakeForest()
	Local file$,bumps$,count,small#,large#,sway#,nearBrook,casts,plant,speed#,palm
	Local bush1,bush3,leafy,little
	SeedRnd 20261204
	Restore Plants
	Repeat
		Read file
		If file="" Then Exit
		Read bumps,count,small,large,sway,nearBrook,casts
		plant=Model(file)
		EntityTexture plant,Bumps(bumps),0,1
		speed=1.3
		If islandStill Then speed=0
		EntitySway plant,sway,speed
		EntityCastShadows plant,casts
		Scatter plant,count,small,large,nearBrook
		If file="palm-trees-v3/palm_v3_bend" Then palm=plant
		If file="palm-tree-v2/palm_v2" Then little=plant
		If file="tropical-shrubs/shrub_2" Then bush1=plant
		If file="tropical-shrubs/shrub_4" Then bush3=plant
		If file="tropical-shrubs/shrub_5" Then leafy=plant
		If file="tiny-weeds/weed_4" Then tuft=plant
		If file="tropical-shrubs/shrub_4" Then lowBush=plant
	Forever
	SunPalm palm
	islandPalm=palm
	MoreBushes bush1,bush3,leafy
	MakeVolcano little,bush1,bush3,leafy
	; a few logs by the brook
	Local wood=Model("dry-log/log")
	EntityTexture wood,Bumps("dry-log/log_n.jpg"),0,1
	Local k,e,x#,z#
	For k=0 To 5
		e=wood
		If k>0 Then e=CopyEntityInstance(wood)
		x=brookX(brookOutside+6+k*9)+3.5-(k Mod 2)*7 : z=brookZ(brookOutside+6+k*9)+(k Mod 3)-1
		PositionEntity e,x,GroundY(x,z)+0.05,z
		RotateEntity e,0,k*53,0
	Next
	; boulders round the cave's mouth, each with a few smaller stones at its foot, and here and there on the hill
	; beside the brook (never in the deer's clearing)
	For k=0 To 13
		If k<8
			; either side of the mouth
			CaveWall 5-(k/2),0,1.5+(k Mod 3)*0.35
			If k Mod 2 Then CaveWall 5-(k/2),180,1.5+(k Mod 3)*0.35
			x=wallX : z=wallZ
		Else
			i=brookOutside+6+(k-8)*5
			x=brookX(i)+6-(k Mod 2)*12 : z=brookZ(i)+2
		EndIf
		If InClearing(x,z,1.5)=False Then StoneGroup STONE_LAND,3+(k Mod 3),x,z,1.3,0.5+(k Mod 3)*0.18,0,800+k*60
	Next
End Function

; More bushes on the brook's banks outside the cave, 3.5 to 10 m from the water, where the ground is grass and not
; the beach, out of the cave mouth's lane and of the deer's clearing (DeerPlace, life.bb): instances of the three
; shrubs above that cast no shadow (cheaper by far), placed by Jitter (not Rnd: the seaweed after them keeps its
; numbers).
Function MoreBushes(a,b,c)
	Local k,n,i,e,x#,z#,side#,far#,sc#,tries
	DeerPlace
	For k=0 To MORE_BUSHES-1
		For tries=0 To 9
			n=k*10+tries
			i=brookOutside+2+Floor(Jitter(n+9000)*(brookCount-brookOutside-4))
			side=1-2*Floor(Jitter(n+9100)*1.99)
			far=3.5+Jitter(n+9200)*6.5
			x=brookX(i)+side*far*0.8+(Jitter(n+9300)-0.5)*3 : z=brookZ(i)+side*far*0.6+(Jitter(n+9400)-0.5)*3
			If GroundY(x,z)>1.5 And LayerAt(0,x,z)>0.3 And OffTheWay(x,z) And InClearing(x,z,1.5)=False Then Exit
		Next
		If tries<10
			e=a
			If k Mod 3=1 Then e=b
			If k Mod 3=2 Then e=c
			e=CopyEntityInstance(e)
			sc=0.9+Jitter(n+9500)*0.7
			ScaleEntity e,sc,sc,sc
			PositionEntity e,x,GroundY(x,z)-0.06,z
			RotateEntity e,0,Jitter(n+9600)*360,0
			RecordPlant e,x,z
		EndIf
	Next
End Function

; The hill's top is a small extinct volcano (the heights and its rock and scree are the script's): boulders lie on its
; flanks, on the rim and in the crater, and shrubs and little palms grow up to the rim on the green patches the
; script leaves between the scree's tongues. Placed by Jitter, like MoreBushes; shrubs that cast no shadow, the palms
; (one in five) casting.
Function MakeVolcano(palm,a,b,c)
	Local k,n,e,tries,x#,z#,angle#,far#,sc#
	For k=0 To VOLCANO_BOULDERS-1
		angle=Jitter(k+31000)*360 : far=VOLCANO_RIM*(0.2+Jitter(k+31100)*1.7)
		x=VOLCANO_X+Cos(angle)*far : z=VOLCANO_Z+Sin(angle)*far
		StoneGroup STONE_LAND,3+(k Mod 3),x,z,1.4,0.45+Jitter(k+31200)*0.5,0,31300+k*60
	Next
	For k=0 To VOLCANO_GREEN-1
		For tries=0 To 9
			n=k*10+tries
			angle=Jitter(n+32000)*360 : far=VOLCANO_RIM*(1.15+Jitter(n+32100)*1.4)
			x=VOLCANO_X+Cos(angle)*far : z=VOLCANO_Z+Sin(angle)*far
			If LayerAt(0,x,z)>0.5 Then Exit
		Next
		If tries<10
			If k Mod 5=0
				e=CopyEntityInstance(palm) : sc=0.45+Jitter(n+32200)*0.25
			Else
				e=a
				If k Mod 3=1 Then e=b
				If k Mod 3=2 Then e=c
				e=CopyEntityInstance(e) : sc=1.0+Jitter(n+32200)*0.8
			EndIf
			ScaleEntity e,sc,sc,sc
			PositionEntity e,x,GroundY(x,z)-0.06,z
			RotateEntity e,0,Jitter(n+32300)*360,0
		EndIf
	Next
	; a thin wisp of steam from a vent in the crater: soft white puffs (a round picture drawn here, white, its alpha
	; fading out from the middle), each rising, swelling and thinning away in turn (UpdateIsland)
	Local tex=CreateTexture(64,64,1+2), x0,y0,d#
	LockBuffer TextureBuffer(tex)
	For y0=0 To 63
		For x0=0 To 63
			d=Clamp(1-Dist(x0,y0,31.5,31.5)/31.5,0,1)
			WritePixelFast x0,y0,(Int(255*d*Sqr(d)) Shl 24)+$FFFFFF,TextureBuffer(tex)
		Next
	Next
	UnlockBuffer TextureBuffer(tex)
	wispX=VOLCANO_X+2.5 : wispZ=VOLCANO_Z+1.5 : wispY=GroundY(wispX,wispZ)
	For k=0 To WISPS-1
		wisp(k)=CreateSprite()
		EntityTexture wisp(k),tex
		EntityFX wisp(k),1
		EntityColor wisp(k),240,240,236
		RotateSprite wisp(k),k*67
	Next
End Function

; the steam at time t: each puff in turn rises 26 m in WISP_TIME seconds, drifting off to the east-north-east as it
; climbs, swelling from 2 to 11 m across and thinning away
Function UpdateSteam(t#)
	Local k,a#
	For k=0 To WISPS-1
		a=(t/WISP_TIME+k*1.0/WISPS) Mod 1.0
		PositionEntity wisp(k),wispX+a*a*14+0.8*Sin(t*23+k*71),wispY+1+a*26,wispZ+a*a*5+0.8*Sin(t*19+k*53)
		ScaleSprite wisp(k),1.2+a*5,1.2+a*5
		EntityAlpha wisp(k),0.75*SmoothStep(0,0.12,a)*(1-SmoothStep(0.3,1,a))
	Next
End Function

; a bent palm on the brook's bank at the forest stop, leaning over the water so that its crown stands between the
; camera there and the sun: the sun shines through its drooping fronds (the god rays, tour.bb). Its crown's middle is
; 3.66 m out along the model's x and 0.69 m along its z from its foot, 6.3 m up, at scale 1.
Function SunPalm(palm)
	Local i=brookOutside+FOREST_STOP
	Local cx#=brookX(i)+0.8, cy#=brookY(i)+2.2, cz#=brookZ(i)       ; the forest stop's camera
	Local hx#=Sin(SUN_YAW), hz#=-Cos(SUN_YAW)                       ; towards the sun, level
	Local x#=cx+hz*5, z#=cz-hx*5, far#, k
	Local e=CopyEntityInstance(palm)
	ScaleEntity e,SUN_PALM_SIZE,SUN_PALM_SIZE,SUN_PALM_SIZE
	RotateEntity e,0,180+SUN_YAW,0                                  ; leaning towards the line to the sun
	For k=1 To 4        ; the foot moved until the crown is on the line (the ground's height changes as it goes)
		PositionEntity e,x,GroundY(x,z)-0.06,z
		TFormPoint 3.66,0,0.69,e,0
		far=(GroundY(x,z)+SUN_PALM_CROWN-cy)/Tan(SUN_PITCH)
		x=x+cx+hx*far-hz*SUN_PALM_ASIDE-TFormedX()
		z=z+cz+hz*far+hx*SUN_PALM_ASIDE-TFormedZ()
	Next
	PositionEntity e,x,GroundY(x,z)-0.06,z
End Function

; ---------------------------------------------------------------- the shallows and the dive

Function MakeShallows()
	; the wreck lies where the water is waist deep, the dive spot further out, south of where the brook ends
	FindGround 44,-70,0.2,-0.5,-1.6
	boatX=wallX : boatZ=wallZ
	FindGround boatX+6,boatZ,0.2,-0.5,-4.6
	diveX=wallX : diveZ=wallZ
	DiscoPlace

	Local boat=Model("medieval-boat/boat_broken")
	ScaleEntity boat,1.4,1.4,1.4
	EntityTexture boat,causticsOn,0,1
	PositionEntity boat,boatX,GroundY(boatX,boatZ)+0.3,boatZ
	RotateEntity boat,-7,62,24
	Local oar=Model("medieval-boat/oar")
	EntityTexture oar,causticsOn,0,1
	PositionEntity oar,boatX+2.2,GroundY(boatX+2.2,boatZ-1.2)+0.03,boatZ-1.2
	RotateEntity oar,0,-50,0

	Local k,e,a#,d#,x#,z#,sc#
	; rounded stones on the sea bed, greener than those on land, in groups round the dive and by the wreck; none
	; reaches the surface
	For k=0 To 10
		a=k*94+13 : d=2+(k Mod 4)*2.6
		x=diveX+Cos(a)*d : z=diveZ+Sin(a)*d
		If k>7 Then x=boatX+Cos(a)*(d*0.4+2.5) : z=boatZ+Sin(a)*(d*0.4+2.5)
		KeepOffDisco x,z,1.6 : x=wallX : z=wallZ
		StoneGroup STONE_SEA,3+(k Mod 3),x,z,1.1,0.32+(k Mod 3)*0.12,-0.3,900+k*60
	Next

	; seaweed: two crossed panes that sway from the root
	Local weed=CreateMesh()
	Local s=CreateSurface(weed)
	For k=0 To 1
		AddVertex s,-0.45*(1-k),1.5,-0.45*k,0,0 : AddVertex s,0.45*(1-k),1.5,0.45*k,1,0
		AddVertex s,0.45*(1-k),0,0.45*k,1,1 : AddVertex s,-0.45*(1-k),0,-0.45*k,0,1
		AddTriangle s,k*4,k*4+1,k*4+2 : AddTriangle s,k*4,k*4+2,k*4+3
	Next
	UpdateNormals weed
	EntityTexture weed,Tex("seaweed/seaweed.png",1+4+8)
	EntityFX weed,16
	Local speed#=1.1
	If islandStill Then speed=0
	EntitySway weed,0.16,speed
	EntityCastShadows weed,0
	For k=0 To 89
		e=weed
		If k>0 Then e=CopyEntityInstance(weed)
		a=Rnd(0,360) : d=Rnd(1.5,15)
		x=diveX+Cos(a)*d : z=diveZ+Sin(a)*d
		If k Mod 5=0 Then x=boatX+Cos(a)*d*0.35 : z=boatZ+Sin(a)*d*0.35
		KeepOffDisco x,z,0.6 : x=wallX : z=wallZ
		sc=Rnd(0.6,1.5)
		If GroundY(x,z)>-sc*1.5-0.2 Then sc=Clamp((-GroundY(x,z)-0.15)/1.5,0.05,1.5)   ; it stays under water
		ScaleEntity e,sc,sc,sc
		PositionEntity e,x,GroundY(x,z)-0.03,z
		RotateEntity e,0,Rnd(0,360),0
	Next

	; bubbles rising in three strings
	bubbleFrames=LoadAnimTexture("media/bubble/bubble.png",1+2,128,128,0,16)
	If bubbleFrames=0 Then RuntimeError "Missing texture media/bubble/bubble.png"
	For k=0 To BUBBLES-1
		bubble(k)=CreateSprite()
		EntityFX bubble(k),1
		EntityColor bubble(k),215,240,255
	Next
End Function

; (x,z) moved straight out to the nearest side of the disco's floor (disco.bb) and margin beyond, if it is on it;
; leaves it in wallX, wallZ
Function KeepOffDisco(x#,z#,margin#)
	Local dx#=x-discoX, dz#=z-discoZ, edge#=DISCO_HALF+margin
	If OnDiscoFloor(x,z,margin)
		If Abs(dx)>Abs(dz) Then dx=Sgn(dx)*edge Else dz=Sgn(dz)*edge
		If dx=0 And dz=0 Then dz=edge
	EndIf
	wallX=discoX+dx : wallZ=discoZ+dz
End Function

; ---------------------------------------------------------------- the beach and the brook's banks

; a number from 0 to 1 that looks random but is always the same for the same n. The beach and the brook's stones use
; it instead of Rnd, so that the seaweed and the waves, which take their numbers from Rnd, stay where they were.
Function Jitter#(n)
	Local v#=Abs(Sin(n*57.13+11.7))*917.31
	Return v-Floor(v)
End Function

; One parasol: a pole of driftwood, a roof of thatch (the dry fronds of the palm-tree-v2 picture on a low cone) and
; over it green palm fronds (the same picture's frond on quads that spring up a little from the top and droop). The
; pole's foot is at the origin; the roof's rim is about 1.9 m up and 2 m out.
Function MakeParasol()
	Local m=CreateMesh()
	Local b=CreateBrush()
	BrushTexture b,Tex("dry-log/log.jpg")
	Local s=CreateSurface(m,b)
	FreeBrush b
	Local k,j,a#,v
	For k=0 To 8                                            ; the pole: eight sides, 2.6 m, narrowing upwards
		a=k*45
		v=AddVertex(s,Cos(a)*0.07,0,Sin(a)*0.07,k/8.0,3)
		VertexNormal s,v,Cos(a),0,Sin(a)
		v=AddVertex(s,Cos(a)*0.05,2.6,Sin(a)*0.05,k/8.0,0)
		VertexNormal s,v,Cos(a),0,Sin(a)
	Next
	For k=0 To 7
		AddTriangle s,k*2,k*2+1,k*2+3
		AddTriangle s,k*2,k*2+3,k*2+2
	Next

	Local leaves=Tex("palm-tree-v2/palm_v2.png",1+4+8)
	b=CreateBrush()
	BrushTexture b,leaves
	BrushFX b,16
	s=CreateSurface(m,b)
	FreeBrush b
	; the thatch: twelve panels round a cone from the top of the pole down to its rim, each showing the bunch of dry
	; fronds in the picture's corner (0 to 0.47 across and down) with its stems at the top
	Local r0#,r1#
	For k=0 To 11
		For j=0 To 1
			a=(k+j)*30
			v=AddVertex(s,Cos(a)*0.08,2.62,Sin(a)*0.08,0.18+j*0.1,0.44)
			v=AddVertex(s,Cos(a)*1.95,1.95,Sin(a)*1.95,j*0.47,0.02)
		Next
		v=k*4
		AddTriangle s,v,v+2,v+3
		AddTriangle s,v,v+3,v+1
	Next
	; the fronds: in the picture a frond runs from its stalk at (0.388,0.917) to its tip at (0.941,0.375), and is
	; about 0.11 wide either side of that line; two rings, the upper one shorter
	Local ring,fronds,length#,half#,rise#,droop#,y0#,turn#,u#,x#,z#,side
	For ring=0 To 1
		fronds=14-ring*5
		For k=0 To fronds-1
			length=2.15-ring*0.65 : half=0.38-ring*0.06
			rise=0.2 : droop=0.75-ring*0.3 : y0=2.6+ring*0.05
			turn=k*360.0/fronds+ring*20+Jitter(k+ring*20)*12
			For j=0 To 4
				u=j/4.0
				For side=-1 To 1 Step 2
					x=Cos(turn)*length*u-Sin(turn)*half*side
					z=Sin(turn)*length*u+Cos(turn)*half*side
					v=AddVertex(s,x,y0+rise*u-droop*u*u,z,0.388+0.553*u+0.70*0.11*side,0.917-0.542*u+0.71*0.11*side)
				Next
			Next
			v=CountVertices(s)-10
			For j=0 To 3
				AddTriangle s,v+j*2,v+j*2+2,v+j*2+3
				AddTriangle s,v+j*2,v+j*2+3,v+j*2+1
			Next
		Next
	Next
	UpdateNormals m
	Return m
End Function

; The parasols on the sand either side of where the brook meets the sea, half way up the beach (where the ground is
; 1 m above the sea), out of the tour's way. beachX, beachZ: open sand in front of the three to the east.
Function MakeBeach()
	Local i,k,mouth=brookCount-1
	For i=brookOutside To brookCount-1
		If GroundY(brookX(i),brookZ(i))<1.0 Then mouth=i : Exit
	Next
	Local l#=Sqr(brookX(mouth)^2+brookZ(mouth)^2)
	Local rx#=brookX(mouth)/l, rz#=brookZ(mouth)/l     ; out to sea, from the island's middle
	Local tx#=-rz, tz#=rx                               ; along the shore
	Local parasol=MakeParasol(), e, along#, sx#, sz#
	Restore Parasols
	For k=0 To PARASOLS-1
		Read along
		FindGround brookX(mouth)+tx*along-rx*12,brookZ(mouth)+tz*along-rz*12,rx*0.25,rz*0.25,1.0
		e=parasol
		If k>0 Then e=CopyEntityInstance(parasol)
		PositionEntity e,wallX,GroundY(wallX,wallZ)-0.05,wallZ
		RotateEntity e,(Jitter(k+40)-0.5)*6,Jitter(k+50)*360,(Jitter(k+60)-0.5)*6
		If k<3 Then sx=sx+wallX/3 : sz=sz+wallZ/3
	Next
	beachX=sx+rx*3.5 : beachZ=sz+rz*3.5
End Function

; A soft, low grain for the rounded stones, drawn here: grey 128 (which, doubled by TextureBlend 5, leaves the vertex
; colours as they are) give or take a little, in blotches and specks. Soft enough that it may be laid on from above
; (MakeRoundStone) without its stretch down the stones' sides showing.
Function StoneGrain()
	Local t=CreateTexture(128,128,1+8)
	Local buffer=TextureBuffer(t)
	Local x,y,u#,w#,a#,b#,c#,d#,i,j,g
	LockBuffer buffer
	For y=0 To 127
		For x=0 To 127
			u=x/16.0 : w=y/16.0 : i=Floor(u) : j=Floor(w) : u=u-i : w=w-j
			u=u*u*(3-2*u) : w=w*w*(3-2*w)
			a=Jitter((j Mod 8)*8+(i Mod 8)) : b=Jitter((j Mod 8)*8+((i+1) Mod 8))
			c=Jitter(((j+1) Mod 8)*8+(i Mod 8)) : d=Jitter(((j+1) Mod 8)*8+((i+1) Mod 8))
			g=128+(Lerp(Lerp(a,b,u),Lerp(c,d,u),w)-0.5)*36+(Jitter(y*128+x+7000)-0.5)*14
			WritePixelFast x,y,$FF000000+g*$10101,buffer
		Next
	Next
	UnlockBuffer buffer
	TextureBlend t,5
	Return t
End Function

; One rounded stone, rolled smooth by the water: a sphere flattened and squashed (its own way for each shape v), its
; surface swelling and sinking a little in broad waves (worked out from where each vertex points, so the sphere's
; seam stays closed), a flat top for the boulders (v 0 and 1), and darker low down where the water wets it. Its
; colour follows its kind: grey to beige on land (STONE_LAND), a cool wet grey that shines in the torchlight in the
; cave (STONE_CAVE), greyish green with the caustics playing on it under the sea (STONE_SEA). Its middle is at the
; origin, about 1 m across.
Function MakeRoundStone(v,kind,grey,bumps,wet)
	Local m=CreateSphere(9)
	Local s=GetSurface(m,1)
	Local sx#=1, sy#=0.42+Jitter(v*7+1)*0.2, sz#=0.6+Jitter(v*7+2)*0.35
	Local tone#=0.72+Jitter(v*7+3)*0.4, warm#=Jitter(v*7+4)*0.15
	Local cr#=120*(1+warm), cg#=115*(1+warm*0.6), cb#=106
	If kind=STONE_CAVE Then tone=0.55+Jitter(v*7+3)*0.25 : cr=78 : cg=76 : cb=82
	If kind=STONE_SEA Then cr=82*(1+warm*0.5) : cg=104 : cb=78
	If v<2 Then sy=0.5 : sz=0.85
	Local k,x#,y#,z#,n#,px#,py#,pz#,l#,w#,top#=-1
	For k=0 To CountVertices(s)-1
		x=VertexX(s,k) : y=VertexY(s,k) : z=VertexZ(s,k)
		n=1+0.12*Sin(x*140+v*41)*Sin(y*95+v*17)+0.08*Sin(z*170+x*60+v*29)+0.06*Sin(x*250-z*190+v*53)
		px=x*n*sx : py=y*n*sy : pz=z*n*sz
		If v<2 And py>0.55*sy Then py=0.55*sy+(py-0.55*sy)*0.3     ; the boulders' flat tops
		If py>top Then top=py
		VertexCoords s,k,px*0.5,py*0.5,pz*0.5
		VertexTexCoords s,k,px*0.7+v*0.31,pz*0.7+py*0.35+v*0.17   ; the picture laid on from above: no pinch at the poles
		l=Sqr((x/sx)^2+(y/sy)^2+(z/sz)^2)
		VertexNormal s,k,x/sx/l,y/sy/l,z/sz/l
		w=1-0.4*Clamp((0.15-y)/0.6,0,1)                             ; wet, and so darker, low down
		VertexColor s,k,cr*tone*w,cg*tone*w,cb*tone*w
	Next
	roundStoneTop(kind+v)=top*0.5
	EntityTexture m,grey,0,0
	EntityTexture m,bumps,0,1
	EntityTexture m,wet,0,2
	EntityShininess m,0.35
	If kind=STONE_CAVE Then EntityShininess m,0.6
	If kind=STONE_SEA Then EntityTexture m,causticsOn,0,3
	EntityFX m,2
	Return m
End Function

; the eighteen shapes every stone on the island is a copy of (hidden again at the end of MakeIsland)
Function MakeStoneShapes()
	Local v,kind
	stoneGrey=StoneGrain()
	stoneBumps=Bumps("rock-textures/rock_boulder_n.jpg")
	stoneWet=RoleTex("wet-stone/wet_spec.png",2)
	For kind=0 To 2*ROUND_STONES Step ROUND_STONES
		For v=0 To ROUND_STONES-1 : roundStone(kind+v)=MakeRoundStone(v,kind,stoneGrey,stoneBumps,stoneWet) : Next
	Next
End Function

; the mesh that holds the stones of kind (STONE_LAND, _CAVE or _SEA) in the square of 20 m round x, z: made, with the
; textures and the finish MakeRoundStone gives that kind, by the first stone laid there
Function StoneMesh(kind,x#,z#)
	Local cx=Floor(x/STONE_CELL)+STONE_CELLS/2, cz=Floor(z/STONE_CELL)+STONE_CELLS/2
	cx=Clamp(cx,0,STONE_CELLS-1) : cz=Clamp(cz,0,STONE_CELLS-1)
	Local k=kind/ROUND_STONES, c=cz*STONE_CELLS+cx
	If stoneCellMesh(k,c)=0
		Local m=CreateMesh()
		EntityTexture m,stoneGrey,0,0
		EntityTexture m,stoneBumps,0,1
		EntityTexture m,stoneWet,0,2
		EntityShininess m,0.35
		If kind=STONE_CAVE Then EntityShininess m,0.6
		If kind=STONE_SEA Then EntityTexture m,causticsOn,0,3
		EntityFX m,2
		stoneCellMesh(k,c)=m
	EndIf
	Return stoneCellMesh(k,c)
End Function

; one rounded stone of shape v (with its kind: STONE_SEA+2 ...), wide# and high# across and up (metres, about),
; standing on ground at height y under x, z with a share `sink` of its height below it; n varies its size a little
; and turns it its own way. Its shape is copied, scaled, turned and moved into its place and added to the mesh of
; its kind and square (StoneMesh). Returns the height of its top.
Function PlaceStone#(v,wide#,high#,x#,y#,z#,sink#,n)
	Local e=CopyMesh(roundStone(v))
	Local sy#=high*(0.85+Jitter(n+3100)*0.3)
	ScaleMesh e,wide*(0.9+Jitter(n+3300)*0.2),sy,wide*(0.9+Jitter(n+3500)*0.2)
	y=y+roundStoneTop(v)*sy*(1-2*sink)
	RotateMesh e,(Jitter(n+3700)-0.5)*14,Jitter(n+3900)*360,(Jitter(n+4100)-0.5)*14
	PositionMesh e,x,y,z
	AddMesh e,StoneMesh(v-(v Mod ROUND_STONES),x,z)
	FreeEntity e
	Return y+roundStoneTop(v)*sy
End Function

; a land stone of shape v, radius r, on the ground at x, z (PlaceStone)
Function LayStone#(v,r#,x#,z#,sink#,n)
	Return PlaceStone(STONE_LAND+v,r*2,r*2,x,GroundY(x,z),z,sink,n)
End Function

; A group of count rounded stones of kind (STONE_LAND, _CAVE or _SEA) round x, z, within spread metres: the first
; the largest (radius r), the others smaller round it, on the ground (the cave's floor for STONE_CAVE, the island's
; for the others). Under the sea none stands above `ceiling` (a little under the surface). n: their numbers.
Function StoneGroup(kind,count,x#,z#,spread#,r#,ceiling#,n)
	Local k,v,a#,d#,px#,pz#,rr#,y#,sink#
	For k=0 To count-1
		a=Jitter(n+k*13+1)*360 : d=spread*(0.35+0.65*Jitter(n+k*13+2))
		If k=0 Then d=0
		px=x+Cos(a)*d : pz=z+Sin(a)*d
		rr=r : v=Floor(Jitter(n+k*13+3)*1.99)
		If k>0 Then rr=r*(0.25+0.45*Jitter(n+k*13+4)) : v=2+Floor(Jitter(n+k*13+5)*3.99)
		If kind=STONE_CAVE Then y=CaveFloorY(px,pz) Else y=GroundY(px,pz)
		sink=0.25+Jitter(n+k*13+6)*0.15
		If kind=STONE_SEA And y+rr*2*(1-sink)>ceiling Then rr=Clamp((ceiling-y)/(2*(1-sink)),0.03,rr)
		PlaceStone kind+v,rr*2,rr*2,px,y,pz,sink,n+k*13
	Next
End Function

; Natural stones along the brook, from the cave's mouth to the sea: rounded boulders and pebbles of many sizes, as the
; water left them. Every 0.9 m down the brook each bank may get a cluster (a larger stone among a few pebbles, some
; lying in the water), more often on the outside of a bend, where the water throws them; between the clusters there
; are gaps, and now and then a lone pebble or two. Towards the sea (the last 3 m of the water's fall) they are fewer
; and smaller. Up to 64 flat-topped boulders are recorded in stoneX/Y/Z (their tops), from the cave down, for the crabs.
Function MakeBrookStones()
	Local v,n,i,k,side,count
	Local run#=0, at#=0, dx#, dz#, l#, f#, cx#, cz#, wy#, edge#, inland#, outside#, chance#, r#, top#
	Local px#, pz#, mx#, mz#, along#, across#, x#, z#, i0, i1
	stoneCount=0
	i=brookOutside+1
	While i<brookCount-1
		dx=brookX(i+1)-brookX(i) : dz=brookZ(i+1)-brookZ(i)
		l=Sqr(dx*dx+dz*dz)
		If at>run+l
			run=run+l : i=i+1                       ; on to the next stretch between two of the brook's points
		Else
			f=(at-run)/l
			cx=Lerp(brookX(i),brookX(i+1),f) : cz=Lerp(brookZ(i),brookZ(i+1),f)
			wy=Lerp(brookY(i),brookY(i+1),f)
			If wy<=0.05 Then Exit                 ; the sea
			inland=Clamp(wy/3.0,0,1)              ; 1 up the brook .. 0 at the sea
			; the bend here: the middle of the chord from 3 points back to 3 points on lies on its inside
			i0=i-3 : If i0<brookOutside Then i0=brookOutside
			i1=i+4 : If i1>brookCount-1 Then i1=brookCount-1
			mx=(brookX(i0)+brookX(i1))/2-cx : mz=(brookZ(i0)+brookZ(i1))/2-cz
			For side=-1 To 1 Step 2
				px=dz/l*side : pz=-dx/l*side      ; across, towards this bank
				outside=Clamp(-(px*mx+pz*mz)/1.2,0,1)
				; where the bank comes up to the water, but no further out than the water's ribbon
				For edge=1.0 To 1.5 Step 0.05
					If GroundY(cx+px*edge,cz+pz*edge)>=wy Then Exit
				Next
				If edge>1.5 Then edge=1.5         ; (the loop leaves it one step past the end)
				chance=(0.32+0.45*outside)*Lerp(0.5,1,inland)
				If Jitter(n+5000)<chance
					; a cluster: one larger stone, a boulder now and then, and pebbles round it
					count=3+Floor(Jitter(n+5100)*4.99)
					For k=0 To count
						along=(Jitter(n+5200)-0.5)*1.2 : across=(Jitter(n+5300)-0.55)*1.0
						If k=0
							along=0 : across=-0.05
							r=0.18+Jitter(n+5400)*0.18 : v=2+Floor(Jitter(n+5500)*3.99)
							If Jitter(n+5600)<0.3+0.3*outside Then r=0.38+Jitter(n+5400)*0.22 : v=Floor(Jitter(n+5500)*1.99)
						Else
							r=0.06+Jitter(n+5400)^2*0.16 : v=2+Floor(Jitter(n+5500)*3.99)
						EndIf
						r=r*Lerp(0.6,1,inland)
						x=cx+px*(edge+across)+dx/l*along : z=cz+pz*(edge+across)+dz/l*along
						top=LayStone(v,r,x,z,0.25+Jitter(n+5700)*0.2,n)
						If v<2 And r>0.3 And stoneCount<=63
							stoneX(stoneCount)=x : stoneY(stoneCount)=top : stoneZ(stoneCount)=z
							stoneCount=stoneCount+1
						EndIf
						n=n+1
					Next
				ElseIf Jitter(n+5800)<0.5
					; a lone pebble or two
					For k=0 To Floor(Jitter(n+5900)*1.99)
						x=cx+px*(edge+(Jitter(n+5300)-0.4)*0.8)+dx/l*(Jitter(n+5200)-0.5) : z=cz+pz*(edge+(Jitter(n+5300)-0.4)*0.8)+dz/l*(Jitter(n+5200)-0.5)
						LayStone 2+Floor(Jitter(n+5500)*3.99),(0.05+Jitter(n+5400)*0.1)*Lerp(0.6,1,inland),x,z,0.3,n
						n=n+1
					Next
				EndIf
				n=n+1
			Next
			at=at+0.9
		EndIf
	Wend
	MouthStones n
End Function

; The last stretch of the brook, where it runs out over the sand into the sea: more stones on both banks at the
; water's edge, tufts of grass among them and a low bush here and there behind, so that the water's edge there is
; broken up rather than one line along the sand.
Function MouthStones(n)
	Local i,k,side,e,dx#,dz#,l#,px#,pz#,along#,edge#,x#,z#,sc#
	For i=brookOutside To brookCount-2
		If brookY(i)<2.4
			dx=brookX(i+1)-brookX(i) : dz=brookZ(i+1)-brookZ(i) : l=Sqr(dx*dx+dz*dz)
			For side=-1 To 1 Step 2
				px=dz/l*side : pz=-dx/l*side
				For k=0 To 1
					along=k*0.5+Jitter(n+6000)*0.4
					edge=1.45+Jitter(n+6100)*0.7
					x=brookX(i)+dx*along+px*edge : z=brookZ(i)+dz*along+pz*edge
					If GroundY(x,z)>-0.25
						StoneGroup STONE_LAND,2+Floor(Jitter(n+6200)*2.99),x,z,0.7,0.14+Jitter(n+6300)*0.16,0,n*20+20000
					EndIf
					edge=edge+0.5+Jitter(n+6400)*1.2
					x=brookX(i)+dx*(1-along)+px*edge : z=brookZ(i)+dz*(1-along)+pz*edge
					If GroundY(x,z)>0.08
						e=CopyEntityInstance(tuft)
						sc=1.1+Jitter(n+6500)*0.8
						ScaleEntity e,sc,sc,sc
						PositionEntity e,x,GroundY(x,z)-0.03,z
						RotateEntity e,0,Jitter(n+6600)*360,0
					EndIf
					edge=edge+1.2+Jitter(n+6700)*1.5
					x=brookX(i)+dx*along+px*edge : z=brookZ(i)+dz*along+pz*edge
					If k=0 And Jitter(n+6800)<0.45 And GroundY(x,z)>0.3
						e=CopyEntityInstance(lowBush)
						sc=0.55+Jitter(n+6900)*0.35
						ScaleEntity e,sc,sc,sc
						PositionEntity e,x,GroundY(x,z)-0.06,z
						RotateEntity e,0,Jitter(n+7000)*360,0
					EndIf
					n=n+1
				Next
			Next
		EndIf
	Next
End Function

; ---------------------------------------------------------------- light

Function MakeLights()
	sun=CreateLight(1)
	RotateEntity sun,SUN_PITCH,SUN_YAW,0
	LightColor sun,SUN_R,SUN_G,SUN_B
	LightShadowSize sun,2048
	LightShadowDistance sun,140
	LightShadowSoftness sun,1.5
	LightShadows sun,1
End Function

; ---------------------------------------------------------------- all of it

Function MakeIsland(still)
	islandStill=still
	glowTexture=Tex("glow/glow.png",1)
	; the picture behind whatever shows it: one texture for the sea, the brook, the pool and the bottle, always
	; placed by the screen (set here once: every handle of it shares the setting)
	behind=SceneTexture()
	TextureCoords behind,2
	; Splash (main.bb) shows how far the building has come: it takes a few seconds before the first frame
	Splash "Raising the land",0.0
	ReadGround
	ReadPaths
	SmoothBrook
	Splash "Lighting the sky",0.1
	MakeLights
	MakeSky
	MakeGround
	Splash "Filling the sea",0.2
	MakeSea
	Splash "Carving the cave",0.3
	MakeCave
	MakeStoneShapes
	MakeCaveThings
	Splash "Building the hut",0.4
	MakeHome
	MakeBrook
	Splash "Growing the forest",0.5
	MakeForest
	Splash "Shaping the beach",0.6
	MakeShallows
	MakeBeach
	MakeBrookStones
	Splash "Waking the animals",0.7
	MakeLife
	Local k
	For k=0 To 3*ROUND_STONES-1 : HideEntity roundStone(k) : Next
	Splash "Setting up the party",0.8
	MakeDisco
	Splash "Polishing the water",0.85
	MakeMirrors
	MakeStory
End Function

; ---------------------------------------------------------------- every frame

; the cave's own life at time t: torches flicker, the gold gleams, drops fall
Function UpdateCave(t#)
	Local n,k,f#,a#,h#
	; torches flicker: brightness, and a flame that never keeps its place
	For n=0 To TORCHES-1
		f=0.8+0.12*Sin(t*1310+n*97)+0.08*Sin(t*2870+n*41)
		; A torch's level is in its range, not in its colour: a Blitz light's glints are white whatever its colour
		; (only its diffuse light takes the colour), so a torch faded by colour alone still pops in with all its
		; glints; light and glints both fall with range / distance.
		LightColor torchLight(n),255*f,165*f,80*f
		LightRange torchLight(n),TORCH_RANGE*torchLevel(n)+0.001
		PositionEntity torchLight(n),torchX(n)+0.03*Sin(t*900+n*50),torchY(n)+0.03*Sin(t*1400+n*130),torchZ(n)+0.03*Sin(t*1100+n*200)
		For k=0 To 1
			PositionEntity torchFlame(n,k),torchX(n)+0.02*Sin(t*1700+n*60+k*90),torchY(n)+0.05+k*0.03+0.03*Sin(t*2100+n*33),torchZ(n)
			ScaleSprite torchFlame(n,k),(0.4-k*0.2)*f,(0.6-k*0.25)*(0.9+0.2*Sin(t*1900+n*71+k*40))
		Next
	Next
	f=0.9+0.1*Sin(t*400)
	LightColor goldLight,255*f,205*f,110*f
	LightRange goldLight,1.3*goldLevel+0.001

	; drops fall from the roof, one after another; the ring each left spreads and fades until the next one lands
	For n=0 To DROPS-1
		a=(t*0.55+dropPhase(n)) Mod 1.0
		PositionEntity drop(n),dropX(n),dropY(n)+0.25*dropSize(n)+5.2*(1-a*a),dropZ(n)
		ScaleSprite dropRing(n),(0.08+0.75*a)*dropSize(n),(0.08+0.75*a)*dropSize(n)
		f=255*(1-a)*(1-a)
		EntityColor dropRing(n),f*0.8,f*0.95,f
	Next
End Function

; Still and running water mirrors what is around it: two cube maps drawn once, the forest and the sky for the brook,
; the hall with its torches and its gold for the pool. Each is laid over the water where the eye grazes it.
Function MakeMirrors()
	Local helper=CreateCamera()
	HideEntity helper
	CameraRange helper,0.3,1300
	CameraClsColor helper,HAZE_R,HAZE_G,HAZE_B
	HideEntity sea

	Local i=brookOutside+(brookCount-brookOutside)/2
	PositionEntity helper,brookX(i),brookY(i)+2.5,brookZ(i)
	PositionEntity sky,brookX(i),brookY(i)+2.5,brookZ(i)
	Local above=CreateTexture(128,128,1+128)
	TextureBlend above,1
	TextureFresnel above,0,5
	RenderCubeMap helper,above
	EntityTexture brookWater,above,0,4

	; the hall: no daylight, the torches as they burn
	Local n
	HideEntity sun
	AmbientLight DARK_R,DARK_G,DARK_B
	For n=0 To TORCHES-1 : ShowEntity torchLight(n) : torchLevel(n)=1 : Next
	goldLevel=1
	UpdateCave 0
	PositionEntity helper,poolX,CAVE_FLOOR+0.4,poolZ
	Local hall=CreateTexture(128,128,1+128)
	TextureBlend hall,1
	TextureFresnel hall,0.12,2.5
	RenderCubeMap helper,hall
	EntityTexture poolWater,hall,0,3
	EntityTexture brookInCave,hall,0,4
	EntityTexture bottleGlass(0),hall,0,2     ; the glass mirrors the hall too
	For n=0 To TORCHES-1 : HideEntity torchLight(n) : torchLevel(n)=0 : Next
	ShowEntity sun

	ShowEntity sea

	; The sea's mirror picture once now, so that its first drawing (shadow maps, programs) is not a hitch in the tour,
	; and as it is seen from the passage looking out: that is the picture the sliver of sea in the far mouth keeps
	; while the camera is deeper in the cave than MIRROR_UNTIL.
	CaveAxis RING_MOUTH+3
	PositionEntity helper,wallX,CAVE_FLOOR+1.6,wallZ
	RotateEntity helper,0,0,0
	CaveAxis 0
	Local out=CreatePivot()
	PositionEntity out,wallX,CAVE_FLOOR+1.2,wallZ
	PointEntity helper,out
	FreeEntity out
	MirrorEntity reflectionCamera,helper,sea
	RenderCamera reflectionCamera,reflectionTexture
	FreeEntity helper
End Function

; Light for a camera that is `into` rings into the cave (CaveInto#). Only 12 shadow maps can be drawn at once (the
; sun takes 3, a torch 6), and a light without shadows shines through rock, so every light that is on casts, and
; which are on follows from where the camera is:
;   outside the cave              the sun; no torch gives light (their flames still burn)
;   in the passage                the sun and the passage torch
;   in the hall                   the two hall torches and the gold's glow; the sun is off
; Between these each light fades in or out over two or three rings, about 3 m (a torch's range, by torchLevel, see
; UpdateCave; the sun's colour) and is switched on or off only while it is black, so nothing pops as the camera
; moves. Going in: at the bend where the passage opens into the hall and the mouth goes out of sight, the sun fades
; out and then the torch by the pool fades in (with the passage torch: 12 maps); the passage torch stays on through
; the near end of the hall, because a camera there looking back sees the passage it lights, and only near the pool
; does it fade out and then the torch by the gold fade in. No two of these steps overlap, so never more cast than
; can, and it is never all dark.
Function LightIsland(into#)
	Local n,level#
	Local day#=1-SmoothStep(21,22,into)
	Local dark#=SmoothStep(6,24,into)             ; daylight seeps a long way down the passage
	Local mouth#=SmoothStep(0,6,into)             ; the bright day outside thins over the first rings of the passage
	AmbientLight Lerp(Lerp(DAY_R,MOUTH_R,mouth),DARK_R,dark),Lerp(Lerp(DAY_G,MOUTH_G,mouth),DARK_G,dark),Lerp(Lerp(DAY_B,MOUTH_B,mouth),DARK_B,dark)
	LightColor sun,SUN_R*day,SUN_G*day,SUN_B*day
	goldLevel=SmoothStep(31,INTO_HALL,into)
	If goldLevel>0 Then ShowEntity goldLight Else HideEntity goldLight
	level=SmoothStep(15,19,into)
	If level>0 Then ShowEntity bendLight : LightRange bendLight,9*level Else HideEntity bendLight

	; first what goes out (the sun, then in the loop any torch that reached 0), last what comes on (the sun). A torch
	; coming on in the loop can meet another still on only for an instant between two renders, when the camera jumps
	; (the tour beginning again, a test): the fades themselves never overlap.
	If day=0 And sunLit Then LightShadows sun,0 : HideEntity sun : sunLit=False
	For n=0 To TORCHES-1
		level=SmoothStep(31.5,INTO_HALL,into)                                  ; by the gold: once the passage torch is out
		If n=1 Then level=SmoothStep(22,23.5,into)                             ; by the pool: once the sun is out
		If n=2 Then level=SmoothStep(0,3,into)*(1-SmoothStep(29.5,31.5,into))      ; in the passage
		If level=0 And torchLevel(n)>0 Then LightShadows torchLight(n),0 : HideEntity torchLight(n)
		If level>0 And torchLevel(n)=0 Then ShowEntity torchLight(n) : LightShadows torchLight(n),1
		torchLevel(n)=level
	Next
	If day>0 And (Not sunLit) Then ShowEntity sun : LightShadows sun,1 : sunLit=True
End Function

; the camera's zoom: always through here, because the sea's mirror camera must zoom with it (UpdateIsland)
Function SetIslandZoom(cam,zoom#)
	islandZoom=zoom
	CameraZoom cam,zoom
End Function

Function UpdateIsland(cam,t#)
	Local x#=EntityX(cam,True), y#=EntityY(cam,True), z#=EntityZ(cam,True)
	Local n,k,f#,a#,h#

	; ---- where the camera is, and the light that goes with it
	Local into#=CaveInto(x,y,z)
	islandInto=into
	islandCamX=x : islandCamZ=z
	TFormVector 0,0,1,cam,0 : islandCamDX=TFormedX() : islandCamDZ=TFormedZ()
	islandWet=(1-SmoothStep(-0.02,0.06,y))*(1-Clamp(into,0,1))
	LightIsland into

	; ---- fog and sky: haze towards the horizon above the water, thick blue-green below it, one turning into the
	; other just under the surface. The far end changes by its reciprocal, so the change looks even; the near end is
	; a part of the far end, so it is never beyond it (a fog that begins beyond its end turns the picture white).
	Local far#=1/Lerp(1/HAZE_FAR,1/SEA_FAR,islandWet)
	CameraFogMode cam,1
	CameraFogRange cam,far*Lerp(HAZE_NEAR/HAZE_FAR,SEA_NEAR/SEA_FAR,islandWet),far
	CameraFogColor cam,Lerp(HAZE_R,SEA_R,islandWet),Lerp(HAZE_G,SEA_G,islandWet),Lerp(HAZE_B,SEA_B,islandWet)
	CameraClsColor cam,Lerp(HAZE_R,SEA_R,islandWet),Lerp(HAZE_G,SEA_G,islandWet),Lerp(HAZE_B,SEA_B,islandWet)
	PositionEntity sky,x,y,z

	; ---- water on the move
	PositionTexture seaRipplesA,t*0.035,t*0.022
	PositionTexture seaRipplesB,-t*0.04,t*0.047
	PositionTexture seaBumps,t*0.2,-t*0.25
	PositionTexture causticsA,t*0.25,t*0.12
	PositionTexture causticsB,-t*0.16,t*0.21
	PositionTexture causticsOn,t*0.2,-t*0.14
	; downstream: the brook's v grows down its course (BrookStretch), and a picture is drawn at v less its offset, so a
	; growing offset carries it towards larger v
	PositionTexture brookRipplesA,0,t*0.55
	PositionTexture brookRipplesB,0,t*0.9
	PositionTexture brookBumps,0,t*0.7
	PositionTexture poolRipples,t*0.02,t*0.015
	PositionTexture poolBumps,-t*0.015,t*0.02

	UpdateCave t
	UpdateLife t
	UpdateDisco t
	UpdateSteam t
	UpdateStory storyTime

	; ---- bubbles rise from the sea bed and sway
	For n=0 To BUBBLES-1
		k=n Mod 3
		a=(t*0.16+n*0.113) Mod 1.0
		h=GroundY(diveX+2.0-k*1.4,diveZ-3.2+k)
		PositionEntity bubble(n),diveX+2.0-k*1.4+0.12*Sin(t*200+n*77)+a*0.3,h+a*(-h-0.1),diveZ-3.2+k+0.12*Sin(t*170+n*31)
		f=0.09+0.12*a+0.02*(n Mod 4)
		EntityTexture bubble(n),bubbleFrames,Int(t*9+n*5) Mod 16
		ScaleSprite bubble(n),f,f
	Next

	; ---- the sea's mirror: the island seen from the camera's mirror image below the surface, drawn into the
	; texture the surface shows (not under water, nor further into the cave than MIRROR_UNTIL: from there the sea is a
	; sliver in the far mouth at most, and keeps the picture it had)
	If islandWet<1 And into<MIRROR_UNTIL
		MirrorEntity reflectionCamera,cam,sea
		CameraZoom reflectionCamera,islandZoom*MIRROR_MARGIN
		HideEntity seaUnder
		CameraFogMode reflectionCamera,1
		CameraFogRange reflectionCamera,HAZE_NEAR,HAZE_FAR
		CameraFogColor reflectionCamera,HAZE_R,HAZE_G,HAZE_B
		CameraClsColor reflectionCamera,HAZE_R,HAZE_G,HAZE_B
		CameraRange reflectionCamera,1,1300
		PositionEntity sky,EntityX(reflectionCamera,True),EntityY(reflectionCamera,True),EntityZ(reflectionCamera,True)
		RenderCamera reflectionCamera,reflectionTexture
		ShowEntity seaUnder
		PositionEntity sky,x,y,z
	EndIf
End Function
