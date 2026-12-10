Switches the light maps of a loaded BSP level on or off.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'BSPLighting' is not implemented yet", and the editor marks the call.

## Parameters

- `bsp`: the handle of a BSP level.
- `use_lightmaps`: 1 uses the light maps; 0 does not.
