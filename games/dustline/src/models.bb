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
