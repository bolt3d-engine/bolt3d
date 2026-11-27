Graphics3D 320,240,0,2
Function ShowA(e,tag$)
	Print tag$+" t "+AnimTime(e)+" s "+AnimSeq(e)+" a "+Animating(e)+" l "+AnimLength(e)
End Function
Function ShowN(m,tag$,names$)
	While names$<>""
		i=Instr(names$,",")
		n$=Left(names$,i-1) : names$=Mid(names$,i+1)
		e=FindChild(m,n$)
		If e=0 Then
			Print tag$+" "+n$+" missing"
		Else
			Print tag$+" "+n$+" p "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" r "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)+" g "+EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
		EndIf
	Wend
End Function
xn$="bone,bone_Pelvi,bone_L_Thi,bone_R_Cal,bone_Head,eye,Box05,bod,"
tn$="bone,bone Pelvi,bone L Thi,bone R Cal,bone Head,eye,Box05,bod,"
m=LoadAnimMesh("mak_robotic.x")
n=LoadAnimSeq(m,"mak_running.3DS") : Print "x+3ds seq "+n
ShowA m,"x+3ds"
SetAnimTime m,0,n : ShowA m,"x3 sat0" : ShowN m,"x3 sat0",xn$
SetAnimTime m,10,n : ShowA m,"x3 sat10" : ShowN m,"x3 sat10",xn$
FreeEntity m
m=LoadAnimMesh("mak_robotic.3DS")
ShowA m,"3ds loaded" : ShowN m,"3ds loaded",tn$
SetAnimTime m,0 : ShowA m,"3ds sat0" : ShowN m,"3ds sat0",tn$
SetAnimTime m,10 : ShowA m,"3ds sat10" : ShowN m,"3ds sat10",tn$
SetAnimTime m,25 : ShowA m,"3ds sat25" : ShowN m,"3ds sat25",tn$
Animate m,2,1,0 : UpdateWorld 7.5 : ShowA m,"3ds play" : ShowN m,"3ds play",tn$
n=LoadAnimSeq(m,"mak_running.3DS") : Print "3ds seq "+n
SetAnimTime m,0,n : ShowA m,"run sat0" : ShowN m,"run sat0",tn$
SetAnimTime m,10,n : ShowA m,"run sat10" : ShowN m,"run sat10",tn$
Animate m,1,0.5,n,10 : UpdateWorld 5 : ShowA m,"run tr5" : ShowN m,"run tr5",tn$
UpdateWorld 10 : ShowA m,"run tr15" : ShowN m,"run tr15",tn$
n=LoadAnimSeq(m,"mak_running.x") : Print "3ds+x seq "+n
SetAnimTime m,10,n : ShowA m,"3x sat10" : ShowN m,"3x sat10",tn$
End
