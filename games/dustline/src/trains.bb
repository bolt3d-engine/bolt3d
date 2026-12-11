; trains.bb - trains: where each runs, what it carries, and how it moves, unloads and loads.

Dim TrLine(MAX_TRAINS)                  ; line id of a train; 0 = slot free
Dim TrPos#(MAX_TRAINS)                  ; tiles along the line, 0 (the A end) .. LnLen-1 (the B end)
Dim TrDir(MAX_TRAINS)                   ; +1 towards B, -1 towards A
Dim TrDwell(MAX_TRAINS)                 ; ticks left standing at a station
Dim TrPass(MAX_TRAINS, MAX_STATIONS)    ; colonists aboard by destination (0 = no home yet, heading for the pad)
Dim TrCargo(MAX_TRAINS, 3)              ; cargo aboard by resource
Dim PadCargo(3)                         ; cargo delivered to the pad, by resource (the simulation sells it)
Global TrainCount = 0                   ; highest train id in use

Const TRAIN_DWELL = 60                  ; ticks standing at each stop

Function ResetTrains()
	Local i
	For i = 0 To MAX_TRAINS : TrLine(i) = 0 : ClearTrain(i) : Next
	For i = 0 To 3 : PadCargo(i) = 0 : Next
	TrainCount = 0
End Function

; Back to the A end of its line, nothing aboard.
Function ClearTrain(id)
	Local j
	TrPos(id) = 0 : TrDir(id) = 1 : TrDwell(id) = TRAIN_DWELL
	For j = 0 To MAX_STATIONS : TrPass(id, j) = 0 : Next
	For j = 0 To 3 : TrCargo(id, j) = 0 : Next
End Function

; Records a new train on a line, standing at its A end, and returns its id (0 when MAX_TRAINS is reached).
Function AddTrain%(line)
	Local id
	For id = 1 To MAX_TRAINS
		If TrLine(id) = 0
			TrLine(id) = line
			ClearTrain(id)
			LnTrains(line) = LnTrains(line) + 1
			If id > TrainCount Then TrainCount = id
			Return id
		EndIf
	Next
	Return 0
End Function

; Takes a train off its line: its colonists become homeless at the pad, its cargo is lost (and logged).
Function RemoveTrain(id)
	Local line = TrLine(id), j
	If line = 0 Then Return
	For j = 0 To MAX_STATIONS
		If TrPass(id, j) > 0
			If j > 0 Then StIncoming(j) = StIncoming(j) - TrPass(id, j)
			Waiting(1, 0) = Waiting(1, 0) + TrPass(id, j)
		EndIf
	Next
	For j = 1 To 3
		If TrCargo(id, j) > 0 Then LogEvent(TrCargo(id, j) + " " + ResourceName(j) + " lost")
	Next
	ClearTrain(id)
	TrLine(id) = 0
	LnTrains(line) = LnTrains(line) - 1
	While TrainCount > 0 And TrLine(TrainCount) = 0 : TrainCount = TrainCount - 1 : Wend
End Function

; Colonists who have no home yet, at any station or on a train.
Function HomelessCount%()
	Local i, n = 0
	For i = 1 To MAX_STATIONS : n = n + Waiting(i, 0) : Next
	For i = 1 To TrainCount
		If TrLine(i) <> 0 Then n = n + TrPass(i, 0)
	Next
	Return n
End Function

Function TrainPassengers%(id)
	Local j, n = 0
	For j = 0 To MAX_STATIONS : n = n + TrPass(id, j) : Next
	Return n
End Function

Function TrainCargoCount%(id)
	Return TrCargo(id, 1) + TrCargo(id, 2) + TrCargo(id, 3)
End Function

; Everything aboard gets off at station "here": colonists for it move in (or, with no home, wait for the pad's
; assignment), the others wait for their next line; cargo goes to the pad's stock or the station's.
Function UnloadTrain(id, here)
	Local j, n
	For j = 0 To MAX_STATIONS
		n = TrPass(id, j)
		If n > 0
			TrPass(id, j) = 0
			If j = here And j > 0
				StIncoming(here) = StIncoming(here) - n
				StResidents(here) = StResidents(here) + n
			Else
				Waiting(here, j) = Waiting(here, j) + n
			EndIf
		EndIf
	Next
	For j = 1 To 3
		n = TrCargo(id, j)
		If n > 0
			TrCargo(id, j) = 0
			If here = 1
				PadCargo(j) = PadCargo(j) + n
			Else
				StCargo(here, j) = StCargo(here, j) + n
			EndIf
		EndIf
	Next
End Function

; Takes aboard what is waiting at "here" and whose best next line is this train's: colonists up to TRAIN_SEATS,
; cargo (heading for the pad; crystal first, then ore, then ice) up to TRAIN_CARGO.
Function LoadTrain(id, here)
	Local line = TrLine(id), j, dest, n, free, order
	For j = 0 To MAX_STATIONS
		If here = 1 And j = 0 Then j = 1       ; the pad's homeless wait for AssignHomes, not for a train
		If j <> here
			dest = j
			If j = 0 Then dest = 1
			If NextLine(here, dest) = line
				n = Waiting(here, j)
				free = TRAIN_SEATS - TrainPassengers(id)
				If n > free Then n = free
				If n > 0
					Waiting(here, j) = Waiting(here, j) - n
					TrPass(id, j) = TrPass(id, j) + n
				EndIf
			EndIf
		EndIf
	Next
	If here <> 1 And NextLine(here, 1) = line
		For order = 1 To 3
			j = 4 - order                      ; crystal (3), ore (2), ice (1)
			n = StCargo(here, j)
			free = TRAIN_CARGO - TrainCargoCount(id)
			If n > free Then n = free
			If n > 0
				StCargo(here, j) = StCargo(here, j) - n
				TrCargo(id, j) = TrCargo(id, j) + n
			EndIf
		Next
	EndIf
End Function

; One tick for every train: stand out the dwell (loading what has come in meanwhile), else move
; TRAIN_SPEED/60 tiles; at an end of the line unload, load, turn round and dwell.
Function StepTrains()
	Local id, line, endPos, here, perTick# = TRAIN_SPEED / 60.0
	For id = 1 To TrainCount
		line = TrLine(id)
		If line > 0 And LnLen(line) >= 2
			endPos = LnLen(line) - 1
			If TrDwell(id) > 0
				TrDwell(id) = TrDwell(id) - 1
				If TrDwell(id) = 0
					If TrDir(id) = 1 Then here = LnA(line) Else here = LnB(line)
					LoadTrain(id, here)
				EndIf
			Else
				TrPos(id) = TrPos(id) + TrDir(id) * perTick
				If TrDir(id) = 1 And TrPos(id) >= endPos
					TrPos(id) = endPos
					ArriveTrain(id, LnB(line))
				ElseIf TrDir(id) = -1 And TrPos(id) <= 0
					TrPos(id) = 0
					ArriveTrain(id, LnA(line))
				EndIf
			EndIf
		EndIf
	Next
End Function

Function ArriveTrain(id, here)
	UnloadTrain(id, here)
	LoadTrain(id, here)
	TrDir(id) = -TrDir(id)
	TrDwell(id) = TRAIN_DWELL
End Function
