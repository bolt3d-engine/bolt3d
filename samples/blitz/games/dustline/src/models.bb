; models.bb - the Space Kit models: load once, hide, copy where needed.

Dim KitName$(127), KitMesh(127)
Global KitCount = 0

; The template mesh of media/space-kit/<name>.glb, recentred (the kit exports with a (2, 0, 1.5) offset).
Function LoadKit%(name$)
	Local i
	For i = 0 To KitCount - 1
		If KitName$(i) = name$ Then Return KitMesh(i)
	Next
	Local m = LoadMesh("media/space-kit/" + name$ + ".glb")
	PositionMesh m, 2, 0, -1.5
	; two road pieces have their corner, not their middle, at the origin
	If name = "terrain_roadCorner" Or name = "terrain_roadSplit" Then PositionMesh m, 0.5, 0, 0.5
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

; A copy that shares everything with the template and so draws cheaply in crowds: for models that are never tinted.
Function KitInstance%(name$, parent = 0)
	Local e = CopyEntityInstance(LoadKit(name$), parent)
	ShowEntity e
	; what lies flat on the ground has no shadow worth its cost: the sun draws every caster up to three times
	If Left(name, 6) = "crater" Or Left(name, 12) = "terrain_road" Or Left(name, 11) = "rocks_small" Or name = "bones" Then EntityCastShadows e, 0
	Return e
End Function

; Every model file in media/space-kit (without .glb), in the order the loading screen loads them.
Const KIT_TOTAL = 45
Function KitFile$(i)
	Local n$, k
	Restore KitFiles
	For k = 0 To i : Read n : Next
	Return n
End Function

.KitFiles
Data "terrain_sideCliff", "terrain_sideCorner", "terrain_sideCornerInner", "terrain_roadStraight", "terrain_roadCorner"
Data "terrain_roadEnd", "terrain_roadSplit", "terrain_roadCross", "crater", "craterLarge"
Data "rock", "rock_largeA", "rock_largeB", "rocks_smallA", "rocks_smallB"
Data "rock_crystals", "rock_crystalsLargeA", "rock_crystalsLargeB", "meteor", "meteor_detailed"
Data "meteor_half", "bones", "platform_large", "platform_small", "supports_low"
Data "gate_simple", "hangar_roundGlass", "structure", "machine_barrel", "chimney_detailed"
Data "barrels", "satelliteDish_detailed", "rover", "astronautA", "astronautB"
Data "rocket_baseA", "rocket_sidesA", "rocket_fuelA", "rocket_topB", "monorail_trackStraight"
Data "monorail_trackCornerSmall", "monorail_trackSupport", "monorail_trackSupportCorner", "monorail_trainFront", "monorail_trainFlat"
