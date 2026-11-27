Graphics3D 320,240,0,2
Function Vert$(s,v)
	Return "v"+v+" "+VertexX(s,v)+" "+VertexY(s,v)+" "+VertexZ(s,v)+" n "+VertexNX(s,v)+" "+VertexNY(s,v)+" "+VertexNZ(s,v)+" uv "+VertexU(s,v)+" "+VertexV(s,v)+" "+VertexU(s,v,1)+" "+VertexV(s,v,1)+" c "+Int(VertexRed(s,v))+" "+Int(VertexGreen(s,v))+" "+Int(VertexBlue(s,v))+" "+VertexAlpha(s,v)
End Function
Function Dump(m)
	Print " surfaces "+CountSurfaces(m)
	For i=1 To CountSurfaces(m)
		s=GetSurface(m,i)
		Print " s"+i+" "+CountVertices(s)+" "+CountTriangles(s)
		For v=0 To CountVertices(s)-1 : Print "  "+Vert(s,v) : Next
		For t=0 To CountTriangles(s)-1 : Print "  t"+t+" "+TriangleVertex(s,t,0)+" "+TriangleVertex(s,t,1)+" "+TriangleVertex(s,t,2) : Next
	Next
End Function
Function Node(e)
	Print " ["+EntityName(e)+"] pos "+EntityX(e)+" "+EntityY(e)+" "+EntityZ(e)+" rot "+EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
	Print "  m "+GetMatElement(e,0,0)+" "+GetMatElement(e,0,1)+" "+GetMatElement(e,0,2)+" / "+GetMatElement(e,1,0)+" "+GetMatElement(e,1,1)+" "+GetMatElement(e,1,2)+" / "+GetMatElement(e,2,0)+" "+GetMatElement(e,2,1)+" "+GetMatElement(e,2,2)
End Function
Function Run(f$)
	m=LoadMesh(f$)
	Print f$+" LoadMesh"
	Dump(m)
	FreeEntity m
	a=LoadAnimMesh(f$)
	Print f$+" LoadAnimMesh len "+AnimLength(a)+" children "+CountChildren(a)
	c=GetChild(a,1)
	Node(c)
	Dump(c)
	FreeEntity a
End Function
Run("synth.x")
Run("normals.x")
LoaderMatrix "x",1,0,0,0,1,0,0,0,-1
Print "mirrored"
Run("synth.x")
Run("normals.x")
LoaderMatrix "x",0,1,0,2,0,0,0,0,1
Print "swapped"
Run("synth.x")
End
