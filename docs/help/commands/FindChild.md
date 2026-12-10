Looks for an entity with a given name among an entity and everything below it, and gives its handle.

## Parameters

- `entity`: the entity whose family is searched. It is looked at first, then its children, and their children in turn.
- `name$`: the name to look for, as `NameEntity` set it. Capital letters count: "Wheel" does not match "wheel".

## Returns

The handle of the first entity with exactly that name, or 0 when there is none. The search goes down one branch to its end before it tries the next, so with two entities of the same name the one met first wins. If `entity` itself has the name, it is the answer.

## Things to know

- Only `entity` and its descendants are searched. A parent or a sibling is never found, so a search from a child cannot reach the parent's name.
- Two entities may share a name. Only the one met first is returned, so give each entity you want to find its own name.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `NameEntity`
- `EntityName`
- `GetChild`
- `CountChildren`
- `GetParent`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -9
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

robot = CreatePivot()
NameEntity robot, "robot"
body = CreateCube(robot)
NameEntity body, "body"
head = CreateSphere(12, body)
NameEntity head, "head"
PositionEntity head, 0, 1.6, 0
EntityColor head, 240, 200, 60

While Not KeyHit(1)
	found = FindChild(robot, "head")
	TurnEntity found, 0, 3, 0
	TurnEntity robot, 0, 1, 0
	RenderWorld
	Text 10, 10, "The head is found by name: " + EntityName(found)
	Text 10, 30, "Searching up from the head finds: " + FindChild(head, "robot")
	Flip
Wend
End
```
