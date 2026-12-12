; people.bb - the colonists on screen. Every colonist who stands somewhere you can see is a figure: at work by an
; extractor, waiting on a platform, off work outside a dome, or riding a train. When the numbers of the simulation
; change, figures walk (or hop aboard) from the place that has one too many to the place that lacks one; only those
; who come with the rocket appear, and only those who leave vanish.

Const MAX_FOLK = 260
Const FOLK_SCALE# = 0.36
Const WALK_SPEED# = 0.014               ; tiles a tick

; Places by number: 1 .. 256 an extractor, 1000 + st a platform, 2000 + st off work at a station, 3000 + id a train
Const PL_PLATFORM = 1000, PL_HOME = 2000, PL_TRAIN = 3000, PL_LAST = 3064

Dim FkEnt(MAX_FOLK), FkPlace(MAX_FOLK), FkSlot(MAX_FOLK)
Dim FkX#(MAX_FOLK), FkY#(MAX_FOLK), FkZ#(MAX_FOLK)
Dim FkX0#(MAX_FOLK), FkY0#(MAX_FOLK), FkZ0#(MAX_FOLK), FkT#(MAX_FOLK), FkLen#(MAX_FOLK)     ; a walk: from, how far along, how long
Dim FkGone(MAX_FOLK)                    ; on the way out: vanishes when the walk is over
Dim WantAt(PL_LAST), HaveAt(PL_LAST)
Global FolkCount = 0                    ; highest figure in use + 1
Global SlX#, SlY#, SlZ#, SlYaw#         ; set by SlotSpot

; How many figures a place can show.
Function PlaceRoom%(place)
	If place > PL_TRAIN Then Return TRAIN_SEATS
	If place > PL_HOME Then Return 12
	If place = PL_PLATFORM + 1 Then Return 12
	If place > PL_PLATFORM Then Return 8
	Return EXTRACTOR_WORKERS
End Function

; Where the figure in a slot of a place stands, and which way it looks.
Function SlotSpot(place, slot)
	Local st, b, k, a#, e, q, d
	If place > PL_TRAIN
		e = TrCar(place - PL_TRAIN, 1)
		If e = 0 Then Return
		TFormPoint (slot Mod 2 - 0.5) * 0.115, 0.25 * TRAIN_SCALE, (slot / 2 - 1) * 0.135, e, 0
		SlX = TFormedX() : SlY = TFormedY() : SlZ = TFormedZ()
		SlYaw = EntityYaw(e, True) + 180 * (TrDir(place - PL_TRAIN) < 0)
	ElseIf place > PL_HOME
		st = place - PL_HOME
		If st = 1
			; the base camp: along the edges of the pad
			k = slot Mod 4 : a = -0.33 + 0.3 * (slot / 4)
			If k < 2 Then SlX = PadX + 0.5 + a * 0.8 : SlZ = PadZ + 0.5 + 0.88 * (k * 2 - 1) Else SlZ = PadZ + 0.5 + a * 0.8 : SlX = PadX + 0.5 + 0.88 * (k * 2 - 5)
			SlY = TRACK_H : SlYaw = slot * 77
		Else
			; by the station's domes, two to four at each door; with no dome, under the platform
			d = DomeOf(st, slot)
			If d > 0
				k = slot / DomesOf(st) : a = 205 + k * 42
				SlX = BX(d) + Cos(a) * 0.56 : SlZ = BZ(d) + Sin(a) * 0.52 : SlYaw = a + 90 + slot * 40
			Else
				SlX = StX(st) - 0.4 + 0.2 * (slot Mod 5) : SlZ = StZ(st) + 0.58 : SlYaw = slot * 50
			EndIf
			SlY = GroundAt(SlX, SlZ)
		EndIf
	ElseIf place > PL_PLATFORM
		st = place - PL_PLATFORM
		SlY = TRACK_H
		If st = 1
			SlX = PadX + 0.5 - 0.8 + ((slot Mod 4) - 1.5) * 0.11 : SlZ = PadZ + 0.5 + 0.8 + ((slot / 4) - 1) * 0.13
			SlYaw = 200 + slot * 25
		Else
			q = 1 - 2 * (slot / 4)
			SlX = StX(st) - 0.33 * q + ((slot Mod 4) Mod 2 - 0.5) * 0.15 : SlZ = StZ(st) - 0.33 * q + ((slot Mod 4) / 2 - 0.5) * 0.15
			SlYaw = 90 + 180 * (q < 0) + slot * 15
		EndIf
	Else
		b = place
		Select slot
			Case 0 : SlX = -0.43 : SlZ = -0.1 : SlYaw = 270
			Case 1 : SlX = -0.2 : SlZ = 0.27 : SlYaw = 200
			Case 2 : SlX = 0.12 : SlZ = -0.4 : SlYaw = 60
			Default : SlX = 0.32 : SlZ = 0.36 : SlYaw = 120
		End Select
		SlX = SlX + BX(b) : SlZ = SlZ + BZ(b) : SlY = 0.06
	EndIf
End Function

Function DomesOf%(st)
	Local b, n = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_DOME And BStation(b) = st Then n = n + 1
	Next
	Return n
End Function

; The dome where a figure off work stands: the station's domes in turn. 0 if it has none.
Function DomeOf%(st, slot)
	Local b, n = DomesOf(st), k
	If n = 0 Then Return 0
	k = slot Mod n
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_DOME And BStation(b) = st
			If k = 0 Then Return b
			k = k - 1
		EndIf
	Next
	Return 0
End Function

Function CountWanted()
	Local st, b, j, n, work[MAX_STATIONS], t
	For j = 0 To PL_LAST : WantAt(j) = 0 : HaveAt(j) = 0 : Next
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR Then WantAt(b) = BWorkers(b) : work[BStation(b)] = work[BStation(b)] + BWorkers(b)
	Next
	For st = 1 To StationCount
		If StSize(st) > 0
			n = 0
			For j = 0 To MAX_STATIONS : n = n + Waiting(st, j) : Next
			WantAt(PL_PLATFORM + st) = n
			n = StResidents(st) - work[st]
			If n > 0 Then WantAt(PL_HOME + st) = n
		EndIf
	Next
	For t = 1 To TrainCount
		If TrLine(t) <> 0 Then WantAt(PL_TRAIN + t) = TrainPassengers(t)
	Next
	For j = 1 To PL_LAST
		If WantAt(j) > 0 Then If WantAt(j) > PlaceRoom(j) Then WantAt(j) = PlaceRoom(j)
	Next
End Function

; The lowest slot of a place that no figure has.
Function FreeSlot%(place)
	Local i, s, used
	For s = 0 To 11
		used = 0
		For i = 0 To FolkCount - 1
			If FkEnt(i) <> 0 And FkGone(i) = 0 And FkPlace(i) = place And FkSlot(i) = s Then used = 1
		Next
		If used = 0 Then Return s
	Next
	Return 0
End Function

Function NewFigure%()
	Local i
	For i = 0 To MAX_FOLK - 1
		If FkEnt(i) = 0
			If i Mod 3 = 0 Then FkEnt(i) = KitInstance("astronautB", ViewRoot) Else FkEnt(i) = KitInstance("astronautA", ViewRoot)
			ScaleEntity FkEnt(i), FOLK_SCALE, FOLK_SCALE, FOLK_SCALE
			FkGone(i) = 0
			If i >= FolkCount Then FolkCount = i + 1
			Return i
		EndIf
	Next
	Return -1
End Function

Function DropFigure(i)
	FreeEntity FkEnt(i) : FkEnt(i) = 0 : FkGone(i) = 0
End Function

; Sends figure i to a place (its next free slot); at once with snap.
Function SendFigure(i, place, snap)
	Local s = FreeSlot(place)
	FkPlace(i) = place : FkSlot(i) = s
	SlotSpot place, s
	If snap
		FkT(i) = 1 : FkLen(i) = 1
	Else
		StartWalk i, SlX, SlY, SlZ
	EndIf
End Function

Function StartWalk(i, x#, y#, z#)
	Local d# = Sqr((x - FkX(i)) * (x - FkX(i)) + (z - FkZ(i)) * (z - FkZ(i)))
	FkX0(i) = FkX(i) : FkY0(i) = FkY(i) : FkZ0(i) = FkZ(i) : FkT(i) = 0
	FkLen(i) = d / WALK_SPEED
	; onto or off a train: a few quick hops, for the train is about to go
	If FkPlace(i) > PL_TRAIN Or FkLen(i) < 14 Then FkLen(i) = 14
End Function

; A figure's height on its way: on the land, with a step up or down at the platforms.
Function SyncPeople(snap, steps#)
	Local i, j, p, best, d#, bd#, t#, x#, z#, y#, yaw#, walking, bob#
	If snap
		For i = 0 To FolkCount - 1 : If FkEnt(i) <> 0 Then DropFigure i
		Next
		FolkCount = 0
	EndIf
	CountWanted()
	For i = 0 To FolkCount - 1
		If FkEnt(i) <> 0 And FkGone(i) = 0
			p = FkPlace(i)
			HaveAt(p) = HaveAt(p) + 1
			If HaveAt(p) > WantAt(p) Then FkGone(i) = 2 : HaveAt(p) = HaveAt(p) - 1       ; one too many: free to go elsewhere
		EndIf
	Next
	For p = 1 To PL_LAST
		While HaveAt(p) < WantAt(p)
			HaveAt(p) = HaveAt(p) + 1
			SlotSpot p, 0
			; the nearest figure that is free, if it is near enough to have come from there
			best = -1 : bd = 4.2
			For i = 0 To FolkCount - 1
				If FkEnt(i) <> 0 And FkGone(i) = 2
					d = Sqr((FkX(i) - SlX) * (FkX(i) - SlX) + (FkZ(i) - SlZ) * (FkZ(i) - SlZ))
					If d < bd Then bd = d : best = i
				EndIf
			Next
			If best >= 0
				FkGone(best) = 0
				SendFigure best, p, 0
			Else
				i = NewFigure()
				If i < 0 Then Exit
				If snap = 0 And RocketDown() And (p = PL_PLATFORM + 1 Or p = PL_HOME + 1 Or Abs(SlX - PadX - 0.5) + Abs(SlZ - PadZ - 0.5) < 5)
					; down from the rocket's door
					FkX(i) = PadX + 0.5 : FkY(i) = TRACK_H + 0.55 : FkZ(i) = PadZ + 0.5
					SendFigure i, p, 0
				Else
					SendFigure i, p, 1
					FkX(i) = SlX : FkY(i) = SlY : FkZ(i) = SlZ
				EndIf
			EndIf
		Wend
	Next
	For i = 0 To FolkCount - 1
		If FkEnt(i) <> 0
			If FkGone(i) = 2
				; nobody needs this one: gone with the train, inside, or away
				DropFigure i
			Else
				SlotSpot FkPlace(i), FkSlot(i)
				walking = 0 : yaw = SlYaw
				If FkT(i) < 1
					FkT(i) = FkT(i) + steps / FkLen(i)
					If FkT(i) < 1
						t = FkT(i) : walking = 1
						x = Mix(FkX0(i), SlX, t) : z = Mix(FkZ0(i), SlZ, t)
						y = GroundAt(x, z)
						If FkPlace(i) > PL_TRAIN Or (FkY0(i) > 0.4 And SlY > 0.4)
							y = Mix(FkY0(i), SlY, t) + 0.14 * Sin(180 * t)
						Else
							If Mix(FkY0(i), y, Smooth(0, 0.25, t)) > y Then y = Mix(FkY0(i), y, Smooth(0, 0.25, t))
							If Mix(y, SlY, Smooth(0.75, 1, t)) > y Then y = Mix(y, SlY, Smooth(0.75, 1, t))
						EndIf
						If Abs(SlX - FkX0(i)) + Abs(SlZ - FkZ0(i)) > 0.02 Then yaw = ATan2(-(SlX - FkX0(i)), SlZ - FkZ0(i))
					EndIf
				EndIf
				If walking = 0 Then x = SlX : y = SlY : z = SlZ
				FkX(i) = x : FkY(i) = y : FkZ(i) = z
				bob = 0
				If walking
					bob = Abs(Sin(FkT(i) * FkLen(i) * 16)) * 0.035
				ElseIf FkPlace(i) < PL_PLATFORM
					If ExtractorState(FkPlace(i)) = EX_WORKING Then bob = Abs(Sin(BWork(FkPlace(i)) * 8 + i * 60)) * 0.04 : yaw = yaw + 14 * Sin(BWork(FkPlace(i)) * 4 + i * 90)
				EndIf
				PositionEntity FkEnt(i), x, y + bob, z
				; the kit's figures face -z
				If walking Then RotateEntity FkEnt(i), 0, yaw + 180, 5 * Sin(FkT(i) * FkLen(i) * 16) Else RotateEntity FkEnt(i), 0, yaw + 180, 0
			EndIf
		EndIf
	Next
	While FolkCount > 0
		If FkEnt(FolkCount - 1) <> 0 Then Exit
		FolkCount = FolkCount - 1
	Wend
End Function

; Figures standing (or walking) to a place, for the checks.
Function FiguresAt%(place)
	Local i, n = 0
	For i = 0 To FolkCount - 1
		If FkEnt(i) <> 0 And FkPlace(i) = place Then n = n + 1
	Next
	Return n
End Function
