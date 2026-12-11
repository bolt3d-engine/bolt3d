; models.bb - the Space Kit models: load once, hide, copy where needed.

Dim KitName$(63), KitMesh(63)
Global KitCount = 0

; The template mesh of media/models/<name>.glb, recentred (the kit exports with a (2, 0, 1.5) offset).
Function LoadKit%(name$)
	Local i
	For i = 0 To KitCount - 1
		If KitName$(i) = name$ Then Return KitMesh(i)
	Next
	Local m = LoadMesh("media/models/" + name$ + ".glb")
	PositionMesh m, 2, 0, -1.5
	HideEntity m
	KitName$(KitCount) = name$
	KitMesh(KitCount) = m
	KitCount = KitCount + 1
	Return m
End Function

; A visible copy of the template, under parent (0 = none).
Function KitCopy%(name$, parent = 0)
	Local e = CopyEntity(LoadKit(name$), parent)
	ShowEntity e
	Return e
End Function

; Every model file in media/models (without .glb), in the order the loading screen loads them.
Const KIT_TOTAL = 29
Function KitFile$(i)
	Local n$, k
	Restore KitFiles
	For k = 0 To i : Read n : Next
	Return n
End Function

.KitFiles
Data "terrain", "terrain_side", "terrain_sideCorner", "crater", "craterLarge", "rock_largeA", "rock_largeB"
Data "rocks_smallA", "rocks_smallB", "rock_crystals", "rock_crystalsLargeA", "meteor_half", "platform_large"
Data "platform_small", "gate_simple", "hangar_roundGlass", "machine_generator", "machine_barrel", "structure"
Data "rocket_baseA", "rocket_fuelA", "rocket_topA", "monorail_trackStraight", "monorail_trackCornerSmall"
Data "monorail_trackSupport", "monorail_trainFront", "monorail_trainPassenger", "monorail_trainCargo"
Data "monorail_trainEnd"
