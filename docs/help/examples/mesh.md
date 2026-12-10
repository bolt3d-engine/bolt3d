# Meshes built by hand

A pyramid and a flag made vertex by vertex. The pyramid has a colour at each corner and a normal at each vertex that points out of its face. The flag is a grid of 225 vertices whose heights change every frame, with colours that follow the height; its normals are worked out again each frame so that the light follows the ripples.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Space: stop or start the ripples.
- W: wireframe.
- C: vertex colours on and off.
- F: flat shading on and off.
- Esc: quit.

## Commands to read about

- [CreateMesh](command:CreateMesh): an empty mesh.
- [CreateSurface](command:CreateSurface): a surface to put triangles on.
- [AddVertex](command:AddVertex): adds a corner.
- [AddTriangle](command:AddTriangle): joins three corners.
- [VertexColor](command:VertexColor): a colour for one vertex.
- [VertexNormal](command:VertexNormal): the direction a vertex faces.
- [VertexCoords](command:VertexCoords): moves a vertex.
- [UpdateNormals](command:UpdateNormals): works out the normals again.
- [EntityFX](command:EntityFX): switches on vertex colours, flat shading and two-sided faces.
- [WireFrame](command:WireFrame): draws only the edges.
