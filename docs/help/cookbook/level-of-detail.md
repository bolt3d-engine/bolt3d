# Levels of detail

A model far away covers a few pixels, so drawing all its triangles is wasted work. The usual answer is to make the model two or three times, each simpler than the last, and show the simple ones farther away. Switched bluntly, the change shows as a pop. This recipe switches gently: a level changes only after the camera has gone a little past its distance, so standing at the boundary does not flicker, and the old level fades out over a quarter of a second over the new one, which is already solid.

```bb run
Graphics3D 640, 480, 0, 2
SetBuffer BackBuffer()

Const LEVELS = 3              ; level 0 is the most detailed
Const MARGIN# = 1.5           ; how far past a distance the camera must go before the level changes
Const FADE_TIME# = 0.25       ; seconds the old level takes to fade out

Type Lod
	Field pivot               ; the game moves this; the levels are its children
	Field mesh[LEVELS]        ; one model per level (0 = none)
	Field dist#[LEVELS]       ; level i is shown from dist[i - 1] out to dist[i]
	Field level               ; the level shown
	Field fading              ; the level fading out, or -1
	Field fade#               ; its alpha, from 1 down to 0
End Type

light = CreateLight()
TurnEntity light, 45, 30, 0
camera = CreateCamera()

; Three versions of one model: smooth, rough, and a cube for far away.
fine = CreateSphere(32) : EntityColor fine, 220, 160, 40 : HideEntity fine
rough = CreateSphere(6) : EntityColor rough, 220, 160, 40 : HideEntity rough
box = CreateCube() : ScaleEntity box, 0.8, 0.8, 0.8 : EntityColor box, 220, 160, 40 : HideEntity box

For z = 0 To 9
	For x = -3 To 3
		l.Lod = NewLod(fine, rough, box, 10, 25, 60)
		PositionEntity l\pivot, x * 4, 0, z * 6
	Next
Next

camZ# = -10
While Not KeyHit(1)
	If KeyDown(200) Then camZ# = camZ# + 0.3
	If KeyDown(208) Then camZ# = camZ# - 0.3
	If KeyHit(57) Then tint = Not tint : TintLods tint
	PositionEntity camera, 0, 3, camZ#
	UpdateLods camera, 1.0, 1.0 / 60
	RenderWorld
	Text 10, 10, "Up and down move the camera. Space colours each level. Esc ends."
	Flip
Wend
End

; Makes a thing from up to three models: each is copied, so the originals stay hidden for the next.
; The last level is shown out to farthest#, and nothing beyond it.
Function NewLod.Lod(mesh0, mesh1, mesh2, dist0#, dist1#, farthest#)
	l.Lod = New Lod
	l\pivot = CreatePivot()
	l\mesh[0] = mesh0 : l\mesh[1] = mesh1 : l\mesh[2] = mesh2
	l\dist[0] = dist0 : l\dist[1] = dist1 : l\dist[2] = farthest
	For i = 0 To LEVELS - 1
		If l\mesh[i] Then l\mesh[i] = CopyEntity(l\mesh[i], l\pivot) : HideEntity l\mesh[i]
	Next
	l\level = LEVELS          ; "nothing shown", so the first update picks a level without a fade
	l\fading = -1
	Return l
End Function

; Call once a frame. zoom# is the camera's CameraZoom, so a zoomed-in view keeps the detail.
Function UpdateLods(camera, zoom#, seconds#)
	For l.Lod = Each Lod
		d# = EntityDistance(camera, l\pivot) / zoom#
		want = l\level
		; Farther: move out a level once past its distance plus the margin.
		While want < LEVELS And d# > LevelEnd(l, want) + MARGIN#
			want = want + 1
		Wend
		; Nearer: move in a level once inside the one before by the margin.
		While want > 0 And d# < LevelEnd(l, want - 1) - MARGIN#
			want = want - 1
		Wend
		If want <> l\level Then SwitchLod l, want
		If l\fading >= 0
			l\fade = l\fade - seconds# / FADE_TIME#
			If l\fade <= 0
				HideEntity l\mesh[l\fading] : EntityAlpha l\mesh[l\fading], 1
				l\fading = -1
			Else
				EntityAlpha l\mesh[l\fading], l\fade
			EndIf
		EndIf
	Next
End Function

; Where level i ends; level LEVELS (nothing) never ends. Blitz's And reads both sides, so the loops
; above also ask for levels -1 and LEVELS.
Function LevelEnd#(l.Lod, i)
	If i < 0 Then Return 0
	If i >= LEVELS Then Return 1000000
	Return l\dist[i]
End Function

; Shows the new level at once and starts fading the old one out over it.
Function SwitchLod(l.Lod, level)
	If l\fading >= 0 Then HideEntity l\mesh[l\fading] : EntityAlpha l\mesh[l\fading], 1   ; a fade still going: end it
	l\fading = -1
	If l\level < LEVELS And l\mesh[l\level] <> 0
		l\fading = l\level
		l\fade = 1
	EndIf
	l\level = level
	If level < LEVELS And l\mesh[level] <> 0 Then ShowEntity l\mesh[level] : EntityAlpha l\mesh[level], 1
End Function

; While testing: level 0 orange, 1 blue, 2 red, to see where each is shown.
Function TintLods(on)
	For l.Lod = Each Lod
		For i = 0 To LEVELS - 1
			If l\mesh[i]
				If Not on
					EntityColor l\mesh[i], 220, 160, 40
				ElseIf i = 1
					EntityColor l\mesh[i], 80, 160, 220
				ElseIf i = 2
					EntityColor l\mesh[i], 220, 70, 60
				EndIf
			EndIf
		Next
	Next
End Function
```

## How it works

- Each thing is a pivot with one child per level, all at the same place. The game moves and turns the pivot; the levels follow. Make the levels with the same size and the same origin, or they jump as they change.
- The margin makes the boundary two boundaries: going out, a level changes at its distance plus 1.5; coming back, at its distance minus 1.5. A camera that stops on a boundary, or bobs across it, leaves the level alone.
- The new level is solid from the first frame; only the old one fades. Two half see-through models would show what is behind both; one solid model under a fading one does not.
- Past the last distance nothing is drawn. That alone often saves more than simpler meshes: small clutter far away is not missed.
- Dividing the distance by the camera's zoom keeps the detail when a scope or binoculars zoom in.

## Things to know

- **Instances share their alpha.** Models made with `CopyEntityInstance` share colour and alpha with the original and every other instance, so fading one fades all. For a forest of instances, switch without fading (hide the old level at once) and rely on the margin, or keep the fade for things made with `CopyEntity`.
- A fading model is blended, and blended models are drawn after the solid ones and do not hide what is behind them. Over a quarter of a second this is hard to see; a much longer fade makes it noticeable.
- `And` works on bits, so `level < LEVELS And l\mesh[level]` is 0 whenever the handle is even. Compare with `<> 0`, as the program does.
- Collisions, picks and physics bodies belong to the entity they are set on. Put them on the pivot (or on an invisible model under it), not on the levels, so they do not change as the levels do.
- To see which level is shown, colour each level differently while testing, as Space does here with `TintLods`.
- With many hundreds of things, update a slice of them each frame rather than all: a level a few frames late is not seen.
- Animated models are harder: every level must play the same animation at the same time. Keep levels for still models (trees, rocks, buildings, props), which is where most of the triangles are.
