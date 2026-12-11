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

; Gives every colonist waiting at the pad without a home a reachable station with free housing. Order: stations with
; open jobs first, then other outposts, the pad's base camp last (it seldom has work); within each, the fewest hops
; first, then the lowest id. The base camp's colonists are residents at once.
Function AssignHomes()
	Local pass, h, s, n, ok
	For pass = 1 To 3
		For h = 0 To MAX_STATIONS
			For s = 1 To StationCount
				If Waiting(1, 0) = 0 Then Return
				If StationExists(s) And (s = 1 Or NextLine(1, s) > 0) And Hops(1, s) = h
					ok = (pass = 1 And OpenJobs(s) > 0) Or (pass = 2 And s > 1) Or (pass = 3 And s = 1)
					If ok
						n = FreeHousing(s)
						If pass = 1 And n > OpenJobs(s) Then n = OpenJobs(s)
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
				EndIf
			Next
		Next
	Next
End Function

; Colonists waiting for a route that is gone (a station or line was demolished) give up their destination: they head
; back to the pad by train when it can be reached from where they stand, else they join the pad's homeless at once.
Function RerouteStranded()
	Local i, j, n
	For i = 1 To MAX_STATIONS
		For j = 0 To MAX_STATIONS
			n = Waiting(i, j)
			If n > 0 And i <> j
				If j = 0
					If i <> 1 And NextLine(i, 1) = 0 Then Waiting(i, 0) = 0 : Waiting(1, 0) = Waiting(1, 0) + n
				ElseIf StSize(j) = 0 Or NextLine(i, j) = 0
					Waiting(i, j) = 0
					If StSize(j) > 0 Then StIncoming(j) = StIncoming(j) - n
					If i = 1 Or NextLine(i, 1) > 0 Then Waiting(i, 0) = Waiting(i, 0) + n Else Waiting(1, 0) = Waiting(1, 0) + n
				EndIf
			EndIf
		Next
	Next
End Function

; Re-routes the stranded and gives the pad's homeless any free beds. Runs after a demolish and once a game second.
Function RehomeStep()
	RerouteStranded()
	If Waiting(1, 0) > 0 Then AssignHomes()
End Function
