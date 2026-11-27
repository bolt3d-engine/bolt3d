Graphics3D 320,240,0,2
Function ShowA(e,tag$)
	Print tag$+" t "+AnimTime(e)+" s "+AnimSeq(e)+" a "+Animating(e)+" l "+AnimLength(e)
End Function
Function ShowN(m,tag$)
	Restore nodes
	Read n$
	While n$<>""
		e=FindChild(m,n$)
		Print tag$+" "+n$+" p "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" r "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)+" g "+EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
		Read n$
	Wend
End Function
.nodes
Data "bone","bone_Pelvi","bone_L_Thi","bone_R_Cal","bone_Head","bone_L_Han","eye","Box05","bod",""
m=LoadAnimMesh("mak_robotic.x")
ShowA m,"loaded"
ShowN m,"loaded"
For f=0 To 25 Step 5
	If f=0 Or f=10 Or f=25 Then
		SetAnimTime m,f : ShowA m,"sat"+f : ShowN m,"sat"+f
	EndIf
Next
SetAnimTime m,0
Animate m,1,1,0
UpdateWorld 10 : ShowA m,"play10" : ShowN m,"play10"
UpdateWorld 15 : ShowA m,"play25" : ShowN m,"play25"
UpdateWorld 400 : ShowA m,"play425" : ShowN m,"play425"
n=LoadAnimSeq(m,"mak_running.x") : Print "seq "+n
ShowA m,"afterload"
SetAnimTime m,0,n : ShowA m,"run sat0" : ShowN m,"run sat0"
SetAnimTime m,10,n : ShowA m,"run sat10" : ShowN m,"run sat10"
SetAnimTime m,25,n : ShowA m,"run sat25" : ShowN m,"run sat25"
Animate m,1,1,2 : ShowA m,"seq2"
Animate m,1,1,n : UpdateWorld 10 : ShowA m,"run10" : ShowN m,"run10" : UpdateWorld 15 : ShowA m,"run25" : ShowN m,"run25"
Animate m,2,0.5,0,10 : UpdateWorld 4 : ShowA m,"tr4" : ShowN m,"tr4"
c=CopyEntity(m)
ShowA c,"copy" : ShowN c,"copy"
UpdateWorld 4 : ShowA m,"orig8" : ShowN m,"orig8" : ShowA c,"copy8" : ShowN c,"copy8"
Animate c,1,1,n,5 : UpdateWorld 3 : ShowA m,"orig11" : ShowN m,"orig11" : ShowA c,"copy11" : ShowN c,"copy11"
UpdateWorld 3 : ShowA m,"orig14" : ShowN m,"orig14" : ShowA c,"copy14" : ShowN c,"copy14"
n2=LoadAnimSeq(m,"missing.x") : Print "missing "+n2
n3=LoadAnimSeq(m,"mak_running.3DS") : Print "3ds "+n3
p=CreatePivot()
Print "pivot "+LoadAnimSeq(p,"mak_running.x")
AddAnimSeq p,5
Print "pivot2 "+LoadAnimSeq(p,"mak_running.x")+" "+AnimLength(p)
SetAnimTime p,10,1 : ShowA p,"pivot sat"
End
