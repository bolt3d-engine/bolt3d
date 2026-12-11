; trains.bb - trains: which line each runs on (movement comes with the simulation).

Dim TrLine(MAX_TRAINS)                  ; line id of a train; 0 = slot free
Global TrainCount = 0                   ; highest train id in use

Function ResetTrains()
	Local i
	For i = 0 To MAX_TRAINS : TrLine(i) = 0 : Next
	TrainCount = 0
End Function

; Records a new train on a line and returns its id (0 when MAX_TRAINS is reached).
Function AddTrain%(line)
	Local id
	For id = 1 To MAX_TRAINS
		If TrLine(id) = 0
			TrLine(id) = line
			LnTrains(line) = LnTrains(line) + 1
			If id > TrainCount Then TrainCount = id
			Return id
		EndIf
	Next
	Return 0
End Function

Function RemoveTrain(id)
	Local line = TrLine(id)
	If line = 0 Then Return
	TrLine(id) = 0
	LnTrains(line) = LnTrains(line) - 1
	While TrainCount > 0 And TrLine(TrainCount) = 0 : TrainCount = TrainCount - 1 : Wend
End Function
