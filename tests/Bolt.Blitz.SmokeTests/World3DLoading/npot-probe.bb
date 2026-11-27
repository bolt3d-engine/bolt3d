Graphics3D 320,240,0,2
m=LoadMesh("w.x")
b=GetSurfaceBrush(GetSurface(m,1)) : t=GetBrushTexture(b,0)
Print "mesh "+TextureWidth(t)+" "+TextureHeight(t)
a=LoadAnimMesh("w.x")
b2=GetSurfaceBrush(GetSurface(a,1)) : t2=GetBrushTexture(b2,0)
Print "anim "+TextureWidth(t2)+" "+TextureHeight(t2)
t3=LoadTexture("wide.bmp")
Print "tex "+TextureWidth(t3)+" "+TextureHeight(t3)
End
