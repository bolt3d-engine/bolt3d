# Milestone 2: which 3D commands are in scope

Every command declared in `bbruntime/bbblitz3d.cpp` (Blitz3D commit `6beb288cb5962393684a59a4a44ac11524894939`), by name
as Blitz3D's command table writes it, in one of two lists. The plan (Track B) puts these out of scope: anything that
loads models or BSP/MD2 files, animation, collisions and picking, terrain, sprites, planes, mirrors, listeners and 3D
sound. Every other command is in scope; the cube-map commands (`SetCubeFace`, `SetCubeMode`) are kept with no effect
(cube-map textures are made as plain textures for now, Task B4). Out-of-scope commands keep their "not implemented"
stop: a program that calls one compiles, `bolt check` lists it as missing, and the call is a runtime error.

`Graphics3D` is declared in `bbgraphics.cpp`, not here; it is in scope too (Task B1). `CommandScopeTests` in
`tests/Bolt.Blitz.Tests` checks that the two lists hold every command of `bbblitz3d.cpp` exactly once, spelled as the
command table spells it, and that no out-of-scope command is implemented.

## In scope (159)

In the order `bbblitz3d.cpp` declares them.

- `HWMultiTex`
- `HWTexUnits`
- `GfxDriverCaps3D`
- `WBuffer`
- `Dither`
- `AntiAlias`
- `WireFrame`
- `AmbientLight`
- `UpdateWorld`
- `CaptureWorld`
- `RenderWorld`
- `ClearWorld`
- `ActiveTextures`
- `TrisRendered`
- `Stats3D`
- `CreateTexture`
- `LoadTexture`
- `LoadAnimTexture`
- `FreeTexture`
- `TextureBlend`
- `TextureCoords`
- `ScaleTexture`
- `RotateTexture`
- `PositionTexture`
- `TextureWidth`
- `TextureHeight`
- `TextureName`
- `SetCubeFace`
- `SetCubeMode`
- `TextureBuffer`
- `ClearTextureFilters`
- `TextureFilter`
- `CreateBrush`
- `LoadBrush`
- `FreeBrush`
- `BrushColor`
- `BrushAlpha`
- `BrushShininess`
- `BrushTexture`
- `GetBrushTexture`
- `BrushBlend`
- `BrushFX`
- `CreateMesh`
- `CreateCube`
- `CreateSphere`
- `CreateCylinder`
- `CreateCone`
- `CopyMesh`
- `ScaleMesh`
- `RotateMesh`
- `PositionMesh`
- `FitMesh`
- `FlipMesh`
- `PaintMesh`
- `AddMesh`
- `UpdateNormals`
- `LightMesh`
- `MeshWidth`
- `MeshHeight`
- `MeshDepth`
- `MeshesIntersect`
- `CountSurfaces`
- `GetSurface`
- `MeshCullBox`
- `CreateSurface`
- `GetSurfaceBrush`
- `GetEntityBrush`
- `FindSurface`
- `ClearSurface`
- `PaintSurface`
- `AddVertex`
- `AddTriangle`
- `VertexCoords`
- `VertexNormal`
- `VertexColor`
- `VertexTexCoords`
- `CountVertices`
- `CountTriangles`
- `VertexX`
- `VertexY`
- `VertexZ`
- `VertexNX`
- `VertexNY`
- `VertexNZ`
- `VertexRed`
- `VertexGreen`
- `VertexBlue`
- `VertexAlpha`
- `VertexU`
- `VertexV`
- `VertexW`
- `TriangleVertex`
- `CreateCamera`
- `CameraZoom`
- `CameraRange`
- `CameraClsColor`
- `CameraClsMode`
- `CameraProjMode`
- `CameraViewport`
- `CameraFogColor`
- `CameraFogRange`
- `CameraFogMode`
- `CameraProject`
- `ProjectedX`
- `ProjectedY`
- `ProjectedZ`
- `EntityInView`
- `CreateLight`
- `LightColor`
- `LightRange`
- `LightConeAngles`
- `CreatePivot`
- `CopyEntity`
- `EntityX`
- `EntityY`
- `EntityZ`
- `EntityPitch`
- `EntityYaw`
- `EntityRoll`
- `GetMatElement`
- `TFormPoint`
- `TFormVector`
- `TFormNormal`
- `TFormedX`
- `TFormedY`
- `TFormedZ`
- `VectorYaw`
- `VectorPitch`
- `DeltaPitch`
- `DeltaYaw`
- `GetParent`
- `EntityDistance`
- `MoveEntity`
- `TurnEntity`
- `TranslateEntity`
- `PositionEntity`
- `ScaleEntity`
- `RotateEntity`
- `PointEntity`
- `AlignToVector`
- `EntityParent`
- `CountChildren`
- `GetChild`
- `FindChild`
- `PaintEntity`
- `EntityColor`
- `EntityAlpha`
- `EntityShininess`
- `EntityTexture`
- `EntityBlend`
- `EntityFX`
- `EntityAutoFade`
- `EntityOrder`
- `HideEntity`
- `ShowEntity`
- `FreeEntity`
- `NameEntity`
- `EntityName`
- `EntityClass`

## Out of scope (75)

### Loading models

- `LoadMesh`
- `LoadAnimMesh`
- `LoadAnimSeq`
- `LoaderMatrix`

### BSP and MD2 models

- `LoadBSP`
- `BSPLighting`
- `BSPAmbientLight`
- `LoadMD2`
- `AnimateMD2`
- `MD2AnimTime`
- `MD2AnimLength`
- `MD2Animating`

### Animation

- `SetAnimTime`
- `Animate`
- `SetAnimKey`
- `AddAnimSeq`
- `ExtractAnimSeq`
- `AnimSeq`
- `AnimTime`
- `AnimLength`
- `Animating`

### Collisions

- `ClearCollisions`
- `Collisions`
- `EntityType`
- `GetEntityType`
- `EntityRadius`
- `EntityBox`
- `ResetEntity`
- `EntityCollided`
- `CountCollisions`
- `CollisionX`
- `CollisionY`
- `CollisionZ`
- `CollisionNX`
- `CollisionNY`
- `CollisionNZ`
- `CollisionTime`
- `CollisionEntity`
- `CollisionSurface`
- `CollisionTriangle`

### Picking

- `EntityPickMode`
- `EntityPick`
- `LinePick`
- `CameraPick`
- `EntityVisible`
- `PickedX`
- `PickedY`
- `PickedZ`
- `PickedNX`
- `PickedNY`
- `PickedNZ`
- `PickedTime`
- `PickedEntity`
- `PickedSurface`
- `PickedTriangle`

### Terrain

- `CreateTerrain`
- `LoadTerrain`
- `TerrainDetail`
- `TerrainShading`
- `TerrainX`
- `TerrainY`
- `TerrainZ`
- `TerrainSize`
- `TerrainHeight`
- `ModifyTerrain`

### Sprites

- `CreateSprite`
- `LoadSprite`
- `RotateSprite`
- `ScaleSprite`
- `HandleSprite`
- `SpriteViewMode`

### Planes and mirrors

- `CreatePlane`
- `CreateMirror`

### Listeners and 3D sound

- `CreateListener`
- `EmitSound`
