Graphics3D 320,240,0,2
Function Show(e,tag$)
	Print tag$+" t "+AnimTime(e)+" s "+AnimSeq(e)+" a "+Animating(e)+" l "+AnimLength(e)+" p "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" r "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)+" m "+GetMatElement(e,0,0)+" "+GetMatElement(e,0,1)+" "+GetMatElement(e,0,2)+" "+GetMatElement(e,1,0)+" "+GetMatElement(e,1,1)+" "+GetMatElement(e,1,2)+" "+GetMatElement(e,2,0)+" "+GetMatElement(e,2,1)+" "+GetMatElement(e,2,2)
End Function

Function Make()
	p=CreatePivot()
	SetAnimKey p,0
	PositionEntity p,10,0,0 : RotateEntity p,0,90,0 : ScaleEntity p,2,1,1
	SetAnimKey p,30
	PositionEntity p,10,5,10 : RotateEntity p,45,180,0 : ScaleEntity p,1,3,1
	SetAnimKey p,60
	AddAnimSeq p,60
	Return p
End Function
Dim speeds#(3)
speeds(0)=1 : speeds(1)=0.5 : speeds(2)=-1
p=CreatePivot()
Show p,"none"
FreeEntity p
p=Make()
Show p,"made"
For trans=0 To 10 Step 10
For mode=1 To 3
For si=0 To 2
	p=Make()
	Animate p,mode,speeds(si),0,trans
	Show p,"m"+mode+" v"+speeds(si)+" tr"+trans+" start"
	For i=0 To 29
		e#=(i Mod 4)*3.5+1
		UpdateWorld e
		Show p,"m"+mode+" v"+speeds(si)+" tr"+trans+" e"+e
	Next
	FreeEntity p
Next
Next
Next
End
