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
q=CreatePivot()
PositionEntity q,2,0,0 : SetAnimKey q,-5 : PositionEntity q,4,0,0 : SetAnimKey q,0 : PositionEntity q,6,0,0 : SetAnimKey q,10
AddAnimSeq q,0
SetAnimTime q,5 : Show q,"nan sat"
PositionEntity q,0,0,0 : Animate q : UpdateWorld 1 : Show q,"nan loop"
PositionEntity q,0,0,0 : AddAnimSeq q,20 : SetAnimTime q,5,0 : Show q,"nan seq0"
p=Make()
SetAnimTime p,3000000000.0 : Show p,"huge"
SetAnimTime p,-2500000.25 : Show p,"neg big"
Animate p,1,1 : UpdateWorld 1000000.5 : Show p,"big e"
q=CreatePivot()
PositionEntity q,1,0,0 : SetAnimKey q,-2147483648 : PositionEntity q,2,0,0 : SetAnimKey q,0 : PositionEntity q,3,0,0 : SetAnimKey q,2147483647
AddAnimSeq q,0
SetAnimTime q,5 : Show q,"nan ext"
r=CreatePivot()
PositionEntity r,1,0,0 : SetAnimKey r,-20 : PositionEntity r,2,0,0 : SetAnimKey r,-10
AddAnimSeq r,0
SetAnimTime r,5 : Show r,"nan neg"
p=Make()
Animate p,5 : UpdateWorld 10000000000.0 : Show p,"mode5 big"
Animate p,5 : UpdateWorld -10000000000.0 : Show p,"mode5 negbig"
Animate p,5 : UpdateWorld 45 : Show p,"mode5 45" : UpdateWorld 30 : Show p,"mode5 75"
Animate p,-1 : UpdateWorld 45 : Show p,"mode-1"
q=CreatePivot()
PositionEntity q,0,0,0 : SetAnimKey q,-10 : PositionEntity q,10,0,0 : SetAnimKey q,0 : PositionEntity q,10,0,0 : SetAnimKey q,10
AddAnimSeq q,10
Animate q,5 : UpdateWorld -0.5 : Show q,"trunc"
Animate q,5 : UpdateWorld -2147483648.0 : Show q,"intmin"
Animate q,5 : UpdateWorld -2147483904.0 : Show q,"below intmin"
End
