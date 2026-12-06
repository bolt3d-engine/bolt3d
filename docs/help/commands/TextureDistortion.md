Sets how far a distortion texture moves the layers that are placed by screen position. It only has an effect while the texture's role is 3 (see `TextureRole`); you may set it at any time, whatever the role.

## Parameters

- `texture`: the texture, which has the distortion role.
- `amount#`: the strength. Full red moves a layer by `amount` times the picture's width, and full green by `amount` times its height. It starts at 0.02. A negative amount moves the other way, and 0 moves nothing.

## Things to know

- Where a shifted look-up leaves the shifted texture, its clamp flags (16 and 32) repeat the edge. Without them it wraps round.
- In the default compatibility mode, a texture that `RenderCamera` drew into is rounded up to a power of two, so a distortion can pull in the black band outside the drawn picture. Shift one way only, or draw the picture a little larger than the view.
- A bad texture handle stops the program with `Texture does not exist`.
- An amount that is not a finite number (NaN, or infinite) stops the program with `TextureDistortion: amount must be a number`.

## See also

- `TextureRole`
- `TextureFresnel`
- `SceneTexture`

## Example

```bb
TextureRole ripples, 3
TextureDistortion ripples, 0.01
```

The sample [lake.bb](example:lake.bb) uses it.
