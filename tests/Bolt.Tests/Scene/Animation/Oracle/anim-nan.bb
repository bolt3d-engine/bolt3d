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
nan#=Sqr(-1)
Print "nan "+nan
p=Make()
Animate p,1,nan : Show p,"speed nan" : UpdateWorld 5 : Show p,"speed nan upd"
Animate p,3,nan : Show p,"once speed nan" : UpdateWorld 5 : Show p,"once speed nan upd"
Animate p,0,nan : Show p,"m0 speed nan" : UpdateWorld 5 : Show p,"m0 speed nan upd"
Animate p,1,1 : UpdateWorld 10
Animate p,1,1,0,nan : Show p,"trans nan" : UpdateWorld 5 : Show p,"trans nan upd" : UpdateWorld 5 : Show p,"trans nan upd2"
Animate p,1,0,0,nan : Show p,"trans nan v0" : UpdateWorld 5 : Show p,"trans nan v0 upd"
Animate p,1,1 : UpdateWorld 10 : UpdateWorld nan : Show p,"loop e nan" : UpdateWorld 5 : Show p,"loop e nan then 5"
Animate p,2,1 : UpdateWorld 10 : UpdateWorld nan : Show p,"pp e nan" : UpdateWorld 5 : Show p,"pp e nan then 5"
Animate p,3,1 : UpdateWorld 10 : UpdateWorld nan : Show p,"once e nan" : UpdateWorld 5 : Show p,"once e nan then 5"
Animate p,1,1,0,10 : UpdateWorld 2 : UpdateWorld nan : Show p,"tr e nan" : UpdateWorld 5 : Show p,"tr e nan then 5"
SetAnimTime p,nan : Show p,"sat nan"
Animate p,1,1 : UpdateWorld 10
Animate p,1,nan,0,10 : Show p,"tr10 speed nan" : UpdateWorld 5 : Show p,"tr10 speed nan upd" : UpdateWorld 10 : Show p,"tr10 speed nan end" : UpdateWorld 5 : Show p,"tr10 speed nan after"
End
