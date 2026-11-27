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
q=CreatePivot() : k=CreatePivot(q) : NameEntity k,"kid"
SetAnimKey k,0
PositionEntity k,0,4,0 : TurnEntity k,0,0,40 : SetAnimKey k,10
PositionEntity q,1,2,3 : SetAnimKey q,0 : PositionEntity q,3,2,1 : SetAnimKey q,10
n=AddAnimSeq(q,10) : Print "tree seq "+n
Show q,"q" : Show k,"k"
Animate q,1,1 : UpdateWorld 2.5 : Show q,"q" : Show k,"k"
c=CopyEntity(q) : ck=GetChild(c,1)
Show c,"c" : Show ck,"ck"
UpdateWorld 2 : Show q,"q" : Show k,"k" : Show c,"c" : Show ck,"ck"
Animate c,1,0.5 : UpdateWorld 2 : Show q,"q" : Show k,"k" : Show c,"c" : Show ck,"ck"
p=Make() : Animate p,1,1 : UpdateWorld 20 : Animate p,2,-1,0,10 : UpdateWorld 3
d=CopyEntity(p)
Show p,"p" : Show d,"d"
UpdateWorld 2 : Show p,"p" : Show d,"d"
Animate d,1,1,0,4 : For i=1 To 3 : UpdateWorld 2 : Show p,"p" : Show d,"d" : Next
u=CreatePivot() : SetAnimKey u,0 : PositionEntity u,5,0,0 : SetAnimKey u,10
v=CopyEntity(u) : PositionEntity v,0,0,0 : AddAnimSeq v,10 : Animate v : UpdateWorld 5 : Show v,"pending copy"
AddAnimSeq u,10 : Animate u : UpdateWorld 5 : Show u,"pending orig"
w=CreatePivot() : SetAnimKey w,0 : PositionEntity w,5,0,0 : SetAnimKey w,10 : AddAnimSeq w,10
SetAnimKey w,0 : PositionEntity w,0,5,0 : SetAnimKey w,10
Animate w : UpdateWorld 5 : Show w,"pending later"
x=CopyEntity(w) : AddAnimSeq x,10 : Animate x,1,1,1 : UpdateWorld 5 : Show x,"pending later copy"
AddAnimSeq w,10 : Animate w,1,1,1 : UpdateWorld 5 : Show w,"pending later orig"
g=CreatePivot() : h=CreatePivot()
SetAnimKey h,0 : PositionEntity h,0,0,8 : SetAnimKey h,10
AddAnimSeq g,10 : EntityParent h,g
Animate g : UpdateWorld 5 : Show h,"late child"
AddAnimSeq h,10 : Animate h : UpdateWorld 5 : Show h,"late child own"
End
