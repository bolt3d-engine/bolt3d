Graphics3D 320,240,0,2
m=LoadAnimMesh("bend.b3d")
Print "class "+EntityClass(m)+" "+EntityName(m)+" len "+AnimLength(m)
EntityPickMode m,2
SetAnimTime m,10
s=GetSurface(m,1)
Print "tip "+VertexX(s,9)+" "+VertexY(s,9)+" "+VertexZ(s,9)
e=LinePick(0.5,3.5,-5,0,0,10)
Print "pick "+(e=m)+" "+PickedX()+" "+PickedY()+" "+PickedZ()
e=LinePick(1.3,1.6,-5,0,0,10)
Print "pick2 "+(e=m)+" "+PickedX()+" "+PickedY()+" "+PickedZ()
c=CopyEntity(m)
Print "copy "+EntityClass(c)+" "+AnimLength(c)+" "+CountChildren(c)
End
