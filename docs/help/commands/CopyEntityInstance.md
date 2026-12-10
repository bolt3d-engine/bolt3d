Makes a copy of an entity that shares the original's mesh, so that hundreds of copies draw as cheaply as one. Use it for trees, stones, fence posts and the like.

## Parameters

- `entity`: the entity to copy. The copy includes its whole hierarchy of children.
- `parent`: the entity the copy goes under. 0, the default, means no parent.

## Returns

The handle of the new entity, as `CopyEntity` returns one.

## Things to know

- The instances of one original that a camera sees cost one draw call for each surface, not one each.
- Each instance has its own position, rotation, scale, parent, name, shown or hidden state, `EntityOrder`, `EntityAutoFade`, and everything that is not drawing (`EntityType`, `EntityRadius`, `EntityBox`, `EntityPickMode` and the rest). They start as the original's.
- These are shared by the original and all its instances: the mesh and its surfaces, colour, alpha, shininess, blend, `EntityFX`, textures (and so what the textures do), sway, and whether they cast and receive shadows. Setting one of them on any of them changes all. `CopyEntity` makes an independent copy instead.
- Children become instances too.
- Freeing the original leaves the instances as they are.
- `CopyEntity` of an instance gives an ordinary copy. `CopyEntityInstance` of an instance gives another instance of the same original.
- Instances that fade or have an `EntityOrder` are drawn by themselves, and so are blended ones, which must be sorted. Anything that is not a mesh gives what `CopyEntity` gives. So does an animated model (with bones, or MD2); in debug mode a warning says so once.
- Where two opaque surfaces of different entities are at exactly the same depth, which one shows may differ from a scene built with `CopyEntity`.
- A bad handle stops the program with `Entity does not exist` or `Parent entity does not exist`.

## See also

- `EntityCastShadows`
- `EntityReceiveShadows`
- `MirrorEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -6
RotateEntity cam, 18, 0, 0
CameraClsColor cam, 110, 150, 200
light = CreateLight()
RotateEntity light, 45, 30, 0
ground = CreatePlane()
EntityColor ground, 90, 130, 80
post = CreateCube()
ScaleEntity post, 0.1, 0.6, 0.1
PositionEntity post, -4, 0.6, 3.5
EntityColor post, 150, 100, 60
For i = 1 To 16
	p = CopyEntityInstance(post)   ; shares the mesh and the colour of post
	PositionEntity p, -4 + i * 0.5, 0.6, 3.5
Next
While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "A fence of 17 posts drawn together.  Esc: quit"
	Flip
Wend
End
```
