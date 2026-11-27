Graphics3D 320,240,0,2

Function Tail$(n$)
	For i=Len(n$) To 1 Step -1
		If Mid(n$,i,1)="\" Or Mid(n$,i,1)="/" Then Return Mid(n$,i+1)
	Next
	Return n$
End Function

Function Vert$(s,v)
	Return "v"+v+" "+VertexX(s,v)+" "+VertexY(s,v)+" "+VertexZ(s,v)+" n "+VertexNX(s,v)+" "+VertexNY(s,v)+" "+VertexNZ(s,v)+" uv "+VertexU(s,v)+" "+VertexV(s,v)+" uv1 "+VertexU(s,v,1)+" "+VertexV(s,v,1)+" c "+Int(VertexRed(s,v))+" "+Int(VertexGreen(s,v))+" "+Int(VertexBlue(s,v))+" "+VertexAlpha(s,v)
End Function

Function Surfs(m,detail)
	Print " surfaces "+CountSurfaces(m)
	For i=1 To CountSurfaces(m)
		s=GetSurface(m,i)
		b=GetSurfaceBrush(s)
		t=GetBrushTexture(b,0)
		Print " s"+i+" "+CountVertices(s)+" "+CountTriangles(s)+" tex["+Tail(TextureName(t))+"]"
		If detail And CountVertices(s)>0 Then
			Print "  "+Vert(s,0)
			Print "  "+Vert(s,CountVertices(s)/2)
			Print "  "+Vert(s,CountVertices(s)-1)
		EndIf
		If detail And CountTriangles(s)>0 Then
			Print "  t0 "+TriangleVertex(s,0,0)+" "+TriangleVertex(s,0,1)+" "+TriangleVertex(s,0,2)
			l=CountTriangles(s)-1
			Print "  tl "+TriangleVertex(s,l,0)+" "+TriangleVertex(s,l,1)+" "+TriangleVertex(s,l,2)
		EndIf
		FreeBrush b
	Next
End Function

Function Tree(e,d)
	ind$=LSet("",d)
	Print ind$+"["+EntityName(e)+"] "+EntityClass(e)+" children "+CountChildren(e)+" pos "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" rot "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
	Print ind$+" m "+GetMatElement(e,0,0)+" "+GetMatElement(e,0,1)+" "+GetMatElement(e,0,2)+" / "+GetMatElement(e,1,0)+" "+GetMatElement(e,1,1)+" "+GetMatElement(e,1,2)+" / "+GetMatElement(e,2,0)+" "+GetMatElement(e,2,1)+" "+GetMatElement(e,2,2)
	If EntityClass(e)="Mesh" Then
		If CountSurfaces(e)>0 Then Surfs(e,DETAIL_TREE)
	EndIf
	For c=1 To CountChildren(e)
		Tree(GetChild(e,c),d+1)
	Next
End Function

Function Poses(e,d)
	ind$=LSet("",d)
	Print ind$+"["+EntityName(e)+"] pos "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" rot "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
	Print ind$+" m "+GetMatElement(e,0,0)+" "+GetMatElement(e,0,1)+" "+GetMatElement(e,0,2)+" / "+GetMatElement(e,1,0)+" "+GetMatElement(e,1,1)+" "+GetMatElement(e,1,2)+" / "+GetMatElement(e,2,0)+" "+GetMatElement(e,2,1)+" "+GetMatElement(e,2,2)
	For c=1 To CountChildren(e)
		Poses(GetChild(e,c),d+1)
	Next
End Function

Function Run()
	m=LoadMesh("synth.3ds")
	Print "LoadMesh"
	Surfs(m,1)
	Print " size "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
	Print " children "+CountChildren(m)+" name ["+EntityName(m)+"]"
	FreeEntity m
	a=LoadAnimMesh("synth.3ds")
	Print "LoadAnimMesh animlength "+AnimLength(a)
	Tree(a,0)
	For f=0 To 10
		SetAnimTime a,f
		Print "frame "+f
		Poses(a,0)
	Next
	FreeEntity a
End Function

Const DETAIL_TREE=1
Run()
Print "identity"
LoaderMatrix "3ds",1,0,0,0,1,0,0,0,1
Run()
End
