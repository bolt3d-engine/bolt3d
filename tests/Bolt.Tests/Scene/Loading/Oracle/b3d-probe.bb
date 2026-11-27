Graphics3D 320,240,0,2
Function Tail$(n$)
	For i=Len(n$) To 1 Step -1
		If Mid$(n$,i,1)="\" Or Mid$(n$,i,1)="/" Then Return Lower$(Mid$(n$,i+1))
	Next
	Return Lower$(n$)
End Function
Function TexName$(b,i)
	t=GetBrushTexture(b,i)
	n$=Tail$(TextureName(t))
	If n$<>"" Then n$=n$+" "+TextureWidth(t)
	FreeTexture t
	Return n$
End Function
Function Vert$(s,v)
	Return "v"+v+" "+VertexX(s,v)+" "+VertexY(s,v)+" "+VertexZ(s,v)+" n "+VertexNX(s,v)+" "+VertexNY(s,v)+" "+VertexNZ(s,v)+" uv "+VertexU(s,v)+" "+VertexV(s,v)+" "+VertexU(s,v,1)+" "+VertexV(s,v,1)+" c "+Int(VertexRed(s,v))+" "+Int(VertexGreen(s,v))+" "+Int(VertexBlue(s,v))+" "+VertexAlpha(s,v)
End Function
Function Surfs(m,ind$)
	b=GetEntityBrush(m)
	Print ind$+" brush ["+TexName(b,0)+"] ["+TexName(b,1)+"]"
	FreeBrush b
	Print ind$+" surfaces "+CountSurfaces(m)
	For i=1 To CountSurfaces(m)
		s=GetSurface(m,i)
		b=GetSurfaceBrush(s)
		Print ind$+" s"+i+" "+CountVertices(s)+" "+CountTriangles(s)+" ["+TexName(b,0)+"] ["+TexName(b,1)+"]"
		FreeBrush b
		For v=0 To CountVertices(s)-1 : Print ind$+"  "+Vert(s,v) : Next
		For t=0 To CountTriangles(s)-1 : Print ind$+"  t"+t+" "+TriangleVertex(s,t,0)+" "+TriangleVertex(s,t,1)+" "+TriangleVertex(s,t,2) : Next
	Next
End Function
Function Pose$(e)
	Return "pos "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" rot "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)+" global "+EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
End Function
Function Tree(e,ind$)
	Print ind$+"["+EntityName(e)+"] "+EntityClass(e)+" children "+CountChildren(e)+" anim "+AnimLength(e)
	Print ind$+" "+Pose(e)
	Print ind$+" m "+GetMatElement(e,0,0)+" "+GetMatElement(e,0,1)+" "+GetMatElement(e,0,2)+" / "+GetMatElement(e,1,0)+" "+GetMatElement(e,1,1)+" "+GetMatElement(e,1,2)+" / "+GetMatElement(e,2,0)+" "+GetMatElement(e,2,1)+" "+GetMatElement(e,2,2)
	If EntityClass(e)="Mesh" Then Surfs(e,ind$)
	For i=1 To CountChildren(e) : Tree(GetChild(e,i),ind$+" ") : Next
End Function
Function Run(f$)
	m=LoadMesh(f$)
	Print f$+" LoadMesh"
	Surfs(m,"")
	Print " size "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
	Print " children "+CountChildren(m)+" name ["+EntityName(m)+"] anim "+AnimLength(m)
	FreeEntity m
	a=LoadAnimMesh(f$)
	Print f$+" LoadAnimMesh"
	Tree(a,"")
	FreeEntity a
End Function
Run("static.b3d")
Run("tree.b3d")
Run("bend.b3d")
a=LoadAnimMesh("bend.b3d")
Print "bend animation"
b0=FindChild(a,"bone0")
b1=FindChild(a,"bone1")
For t=0 To 20 Step 5
	SetAnimTime a,t
	Print "t "+t+" len "+AnimLength(a)
	Print " bone0 "+Pose(b0)
	Print " bone1 "+Pose(b1)
Next
FreeEntity a
d=LoadAnimMesh("deep1024.b3d")
Print "deep1024 "+(d<>0)
If d Then e=FindChild(d,"last") : Print " last "+(e<>0)+" "+EntityY(e,1)+" "+CountSurfaces(e)
m=LoadMesh("bigsize.b3d")
Print "bigsize "+(m<>0)
If m Then Print " surfaces "+CountSurfaces(m)
End
