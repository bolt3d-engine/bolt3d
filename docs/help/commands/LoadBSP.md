Loads a BSP level file, a map made in a level editor, as an entity.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'LoadBSP' is not implemented yet", and the editor marks the call. To load a model, use `LoadMesh`.

## Parameters

- `file$`: the name of the level file.
- `gamma_adj#`: a brightness adjustment for the level's light maps.
- `parent`: an entity to place the level under; 0 for none.

## See also

- `LoadMesh`
