; network.bb - the station network: which line to take from a station towards another, and where colonists go to live.

; NextLine(from, to): the line to board at "from" to get to "to" by the fewest hops (0 = unreachable or the same station).
Dim NextLine(MAX_STATIONS, MAX_STATIONS)
Dim Hops(MAX_STATIONS, MAX_STATIONS)      ; lines to ride from one station to another (0 = unreachable or the same)
Dim NetQueue(MAX_STATIONS)

; Breadth-first search from every station over the lines.
Function RebuildNetwork()
	Local s, t, u, v, l, head, tail
	For s = 0 To MAX_STATIONS
		For t = 0 To MAX_STATIONS : NextLine(s, t) = 0 : Hops(s, t) = 0 : Next
	Next
	For s = 1 To StationCount
		If StSize(s) > 0
			head = 0 : tail = 1 : NetQueue(0) = s
			While head < tail
				u = NetQueue(head) : head = head + 1
				For l = 1 To MAX_LINES
					v = 0
					If LnLen(l) > 0
						If LnA(l) = u Then v = LnB(l)
						If LnB(l) = u Then v = LnA(l)
					EndIf
					If v > 0 And v <> s And Hops(s, v) = 0
						Hops(s, v) = Hops(s, u) + 1
						If u = s Then NextLine(s, v) = l Else NextLine(s, v) = NextLine(s, u)
						NetQueue(tail) = v : tail = tail + 1
					EndIf
				Next
			Wend
		EndIf
	Next
End Function

Function FreeHousing%(id)
	Return StationHousing(id) - StResidents(id) - StIncoming(id)
End Function

; Gives every colonist waiting at the pad without a home a reachable station with free housing:
; the fewest hops first, then the lowest id. The pad's base camp counts (0 hops) and its colonists are residents at once.
Function AssignHomes()
	Local h, s, n, maxHops = MAX_STATIONS
	For h = 0 To maxHops
		For s = 1 To StationCount
			If Waiting(1, 0) = 0 Then Return
			If StationExists(s) And (s = 1 Or NextLine(1, s) > 0) And Hops(1, s) = h
				n = FreeHousing(s)
				If n > Waiting(1, 0) Then n = Waiting(1, 0)
				If n > 0
					Waiting(1, 0) = Waiting(1, 0) - n
					If s = 1
						StResidents(1) = StResidents(1) + n
					Else
						Waiting(1, s) = Waiting(1, s) + n
						StIncoming(s) = StIncoming(s) + n
					EndIf
				EndIf
			EndIf
		Next
	Next
End Function
