Makes a camera draw nothing below a plane. You need it for a mirror or for water, so that what is behind the mirror's surface is not drawn into its picture.

## Parameters

- `camera`: the camera to clip.
- `surface`: an entity that gives the plane: its local XZ plane through its position. The +Y side is drawn and the other side is not. Any entity will do, hidden or not. 0 switches clipping off.

## Things to know

- It takes effect from the next render on, in `RenderCamera` and in mirror passes too.
- Moving or turning the surface entity moves the plane.
- Freeing the surface entity switches clipping off.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `MirrorEntity`
- `RenderCamera`

## Example

```bb
CameraClipPlane eye, water   ; the helper camera draws only what is above the water
```

The samples [mirror.bb](example:mirror.bb) and [lake.bb](example:lake.bb) use it.
