LoaderMatrix "x",-1,0,0,0,1,0,0,0,1
Graphics3D 320,240,0,2
Function V(tag$,f$)
	m=LoadMesh(f$)
	s=GetSurface(m,1)
	Print tag$+" "+VertexX(s,1)+" "+VertexY(s,1)+" "+VertexZ(s,1)+" tri "+TriangleVertex(s,0,0)+" "+TriangleVertex(s,0,1)+" "+TriangleVertex(s,0,2)
	FreeEntity m
End Function
Function T$(tag$,f$)
	m=LoadMesh(f$)
	b=GetSurfaceBrush(GetSurface(m,1))
	t=GetBrushTexture(b,0)
	n$=TextureName(t)
	w=0 : If Instr(n$,"cwd") Then w=TextureWidth(t)
	r$=tag$+" "+Right(n$,9)+" "+(Instr(n$,"cwd")>0)+" "+w
	FreeBrush b : FreeEntity m
	Return r$
End Function
V("start","tri.x")
LoaderMatrix "X",-1,0,0,0,1,0,0,0,1
V("upper","tri.x")
LoaderMatrix ".x",-1,0,0,0,1,0,0,0,1
V("dot","tri.x")
LoaderMatrix "x",-1,0,0,0,1,0,0,0,1
V("lower","tri.x")
V("upperfile","TRI.X")
LoaderMatrix "x",0,1,0,0,0,1,1,0,0
V("rotate","tri.x")
LoaderMatrix "x",1,0,0,0,1,0,0,0,1
Print "missing "+LoadMesh("none.x")+" "+LoadAnimMesh("none.x")+" "+LoadMesh("none.3ds")+" "+LoadAnimMesh("none.b3d")
Print "noext "+LoadMesh("tri")+" "+LoadMesh("tri.obj")+" "+LoadMesh("")+" "+LoadAnimMesh("")
Print T("top","models/m.x")
ChangeDir "cwd"
r$=T("cwd","../models/m.x")
ChangeDir ".." : Print r$
p=CreatePivot()
m=LoadMesh("tri.x",p)
Print "parent "+(GetParent(m)=p)+" "+CountChildren(p)
a=LoadAnimMesh("tri.x")
Print "anim "+AnimLength(a)+" "+CountChildren(a)+" "+EntityClass(a)+" ["+EntityName(a)+"]"
Print "seqmissing "+LoadAnimSeq(a,"none.x")+" "+LoadAnimSeq(p,"tri.x")
Print "seq "+LoadAnimSeq(a,"tri.x")+" "+AnimLength(a)
End
