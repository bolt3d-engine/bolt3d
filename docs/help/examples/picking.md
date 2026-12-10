# Picking: choosing with the mouse

Six shapes, a wall and a small turret on a lawn. The shape under the pointer turns yellow, and the text says where it was hit, which way the surface faces, how far away it is and which triangle. A click chooses a shape. The turret asks with a line whether it can see the spot you point at, or whether the wall is in the way.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Mouse: point.
- Left mouse button or Space: choose the shape under the pointer.
- C: clear the choice.
- Esc: quit.

## Commands to read about

- [EntityPickMode](command:EntityPickMode): makes an entity pickable; without it nothing is found.
- [CameraPick](command:CameraPick): finds the entity under a point of the screen.
- [PickedX](command:PickedX): where it was hit; [PickedY](command:PickedY) and [PickedZ](command:PickedZ) complete the point.
- [PickedNX](command:PickedNX): which way the surface faces.
- [PickedTime](command:PickedTime): how far along the line the hit was.
- [PickedTriangle](command:PickedTriangle): which triangle was hit.
- [LinePick](command:LinePick): finds the first entity along a line, here from the turret.
- [MouseX](command:MouseX): the pointer's place; [MouseY](command:MouseY) is the same for y.
