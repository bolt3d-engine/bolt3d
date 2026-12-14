# Collisions: walking in a room

A blue ball walks in a room with pillars and a slanting wall, seen from behind and above. The walls cannot be walked through. The ball slides along a wall, or stops dead at it; R changes between the two. A red ball marks the place where the ball touches a wall, while it touches, and the text says what was hit and which way the wall faces.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Up and Down: walk. Left and Right: turn.
- R: change between sliding and stopping.
- Esc: quit.

## Commands to read about

- [EntityType](command:EntityType): gives an entity a collision type.
- [EntityRadius](command:EntityRadius): the size of the sphere that stands for it.
- [Collisions](command:Collisions): says what happens when one type meets another.
- [ClearCollisions](command:ClearCollisions): removes the rules, so that new ones can be made.
- [UpdateWorld](command:UpdateWorld): works the collisions out.
- [CountCollisions](command:CountCollisions): how many things an entity touched.
- [CollisionEntity](command:CollisionEntity): what it touched.
- [CollisionX](command:CollisionX): where; [CollisionY](command:CollisionY) and [CollisionZ](command:CollisionZ) complete the point.
- [CollisionNX](command:CollisionNX): which way the surface faces; [CollisionNZ](command:CollisionNZ) is the same for z.
