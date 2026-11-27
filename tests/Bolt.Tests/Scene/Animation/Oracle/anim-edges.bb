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
p=Make()
Dim ts#(10)
ts(0)=-10 : ts(1)=0 : ts(2)=15.5 : ts(3)=30 : ts(4)=59.999 : ts(5)=60 : ts(6)=75 : ts(7)=120 : ts(8)=-60 : ts(9)=-0.5 : ts(10)=29.75
For i=0 To 10
	SetAnimTime p,ts(i)
	Show p,"sat "+ts(i)
Next
UpdateWorld 5
Show p,"sat upd"
Animate p,1 : UpdateWorld 5 : Show p,"play"
Animate p,0 : Show p,"stop0" : UpdateWorld 5 : Show p,"stop0 upd"
Animate p,1 : UpdateWorld 5 : Animate p,0,0 : Show p,"stop00" : UpdateWorld 5 : Show p,"stop00 upd"
Animate p,0,1,0,0 : Show p,"m0 v1" : UpdateWorld 5 : Show p,"m0 v1 upd"
Animate p,1 : UpdateWorld 40
Animate p,0,1,0,10 : Show p,"m0 v1 tr10"
For i=1 To 4 : UpdateWorld 4 : Show p,"m0 v1 tr10 upd" : Next
Animate p,1 : UpdateWorld 40
Animate p,1,0,0,0 : Show p,"m1 v0" : UpdateWorld 5 : Show p,"m1 v0 upd"
Animate p,1 : UpdateWorld 40
Animate p,1,0,0,10 : Show p,"m1 v0 tr10"
For i=1 To 4 : UpdateWorld 4 : Show p,"m1 v0 tr10 upd" : Next
Animate p,1,1 : UpdateWorld 7 : Show p,"loop e7"
UpdateWorld 0 : Show p,"loop e0"
UpdateWorld -5 : Show p,"loop e-5"
UpdateWorld -70 : Show p,"loop e-70"
Animate p,3,1 : UpdateWorld 10 : Show p,"once e10" : UpdateWorld -15 : Show p,"once e-15" : UpdateWorld 5 : Show p,"once after"
Animate p,3,-1 : UpdateWorld 10 : Show p,"once- e10" : UpdateWorld -15 : Show p,"once- e-15"
Animate p,3,1 : UpdateWorld 55 : Show p,"once e55" : UpdateWorld 5 : Show p,"once end" : UpdateWorld 5 : Show p,"once after end"
Animate p,2,1 : UpdateWorld 50 : Show p,"pp e50" : UpdateWorld -80 : Show p,"pp e-80" : UpdateWorld 200 : Show p,"pp e200"
Animate p,2,1 : UpdateWorld 60 : Show p,"pp e60" : UpdateWorld 60 : Show p,"pp e60b" : UpdateWorld 1 : Show p,"pp e1"
Animate p,1,1 : UpdateWorld 60 : Show p,"loop e60"
Animate p,1,1,0,100
For i=1 To 12 : UpdateWorld 10 : Show p,"tr100" : Next
Animate p,1,1 : UpdateWorld 40
Animate p,2,-1,0,10
For i=1 To 12 : UpdateWorld 1 : Show p,"pp- tr10" : Next
Animate p,1,1,0,-5 : Show p,"trneg"
UpdateWorld 3 : Show p,"trneg upd"
Animate p,1,1,0,10 : UpdateWorld 0 : Show p,"tr e0" : UpdateWorld -3 : Show p,"tr e-3" : UpdateWorld 4 : Show p,"tr e4"
Animate p,1,1,5 : Show p,"seq5"
Animate p,2,1,-1 : Show p,"seq-1"
SetAnimTime p,10,-1 : Show p,"sat seq-1"
SetAnimTime p,10,7 : Show p,"sat seq7"
s=ExtractAnimSeq(p,10,40) : Print "extract "+s
Animate p,1,1,s : Show p,"ex start"
For i=1 To 6 : UpdateWorld 7 : Show p,"ex" : Next
s2=ExtractAnimSeq(p,40,10) : Print "extract "+s2
SetAnimTime p,5,s2 : Show p,"ex2 sat"
Animate p,1,1,s2 : Show p,"ex2 start" : UpdateWorld 3 : Show p,"ex2 upd"
Animate p,3,1,s2 : UpdateWorld 3 : Show p,"ex2 once"
s3=ExtractAnimSeq(p,5,15,s) : Print "extract "+s3
Animate p,1,1,s3 : For i=1 To 3 : UpdateWorld 4 : Show p,"ex3" : Next
s4=ExtractAnimSeq(p,-5,70) : Print "extract "+s4
SetAnimTime p,3,s4 : Show p,"ex4 sat 3" : SetAnimTime p,7,s4 : Show p,"ex4 sat 7" : SetAnimTime p,72,s4 : Show p,"ex4 sat 72"
PositionEntity p,0,0,0 : SetAnimKey p,0,1,0,0
PositionEntity p,0,20,0 : SetAnimKey p,20,1,0,0
RotateEntity p,0,33,0 : ScaleEntity p,1,1,7 : PositionEntity p,1,1,1
n=AddAnimSeq(p,20) : Print "add "+n
Show p,"added"
Animate p,1,1,0 : UpdateWorld 10 : Show p,"seq0 e10"
Animate p,1,1,n,10 : For i=1 To 6 : UpdateWorld 3 : Show p,"posonly tr10" : Next
HideEntity p : UpdateWorld 5 : ShowEntity p : Show p,"hidden"
Animate p,1,1,0 : UpdateWorld 10
SetAnimTime p,20,n : Show p,"sat during" : UpdateWorld 5 : Show p,"sat during upd"
Animate p,1,1,0,10 : UpdateWorld 3 : SetAnimTime p,20,n : Show p,"sat in tr" : UpdateWorld 5 : Show p,"sat in tr upd"
q=CreatePivot()
z=AddAnimSeq(q,0) : Print "zero "+z
Show q,"zero"
Animate q : Show q,"zero animate" : UpdateWorld 1 : Show q,"zero upd"
SetAnimTime q,5 : Show q,"zero sat"
Animate q,2 : UpdateWorld 1 : Show q,"zero pp"
Animate q,3 : UpdateWorld 1 : Show q,"zero once"
r=CreatePivot()
SetAnimKey r,5 : PositionEntity r,4,0,0 : SetAnimKey r,15
PositionEntity r,9,9,9 : AddAnimSeq r,20
For i=0 To 20 Step 4 : SetAnimTime r,i : Show r,"r5-15" : Next
SetAnimTime r,10.75 : Show r,"r10.75"
SetAnimTime r,-0.5 : Show r,"r-0.5"
RotateEntity r,0,0,0 : PositionEntity r,0,0,0
SetAnimKey r,0,0,1,0 : TurnEntity r,0,170,0 : SetAnimKey r,10,0,1,0 : TurnEntity r,0,170,0 : SetAnimKey r,20,0,1,0
k=AddAnimSeq(r,20)
For i=0 To 20 Step 5 : SetAnimTime r,i,k : Show r,"rot" : Next
SetAnimTime r,7.5,k : Show r,"rot 7.5"
End
