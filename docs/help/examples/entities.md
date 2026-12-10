# Parents and children: a solar system

A small solar system made of pivots. The Earth turns round the sun on a pivot, the moon turns round the Earth on a pivot that is under the Earth's, and Mars has a ring that is its child. Turning one pivot carries everything under it. The moon can be given a different parent without moving. Labels follow the bodies on the screen.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Space: stop or start the turning.
- Up and Down: change the speed.
- M: change the moon's parent between the Earth's pivot and the sun's pivot for the Earth's orbit.
- Esc: quit.

## Commands to read about

- [CreatePivot](command:CreatePivot): an entity with no shape, for grouping.
- [EntityParent](command:EntityParent): puts an entity under a parent, with or without keeping its place in the world.
- [PositionEntity](command:PositionEntity): places an entity in its parent's space.
- [TurnEntity](command:TurnEntity): turns an entity a little.
- [EntityX](command:EntityX): with its global option, the place in the world.
- [NameEntity](command:NameEntity): gives an entity a name; [EntityName](command:EntityName) reads it.
- [CameraProject](command:CameraProject): finds where a world point appears on the screen, for the labels.
- [CreateLight](command:CreateLight): a point light made as the sun's child.
- [EntityDistance](command:EntityDistance): the distance between two entities.
