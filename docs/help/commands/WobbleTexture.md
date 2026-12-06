Gives a wobble effect a picture of your own to say how each part of the screen shifts, in place of its own waves.

## Parameters

- `wobble`: a wobble effect made by `CreateWobble`.
- `texture`: a texture whose red and green say how far each pixel looks across and down. 128 means no shift, 255 means the whole strength to the right or down, and 0 means to the left or up. Use 0 to go back to the wobble's own waves.

## Things to know

- The texture is stretched once over the camera's viewport, and it drifts with time.
- If you free the texture, the wobble goes back to its own waves.
- A bad texture handle stops the program with `Texture does not exist`. A cube map stops it with `Texture is a cube map`. `SceneTexture` stops it with `The scene texture cannot be used here`.
- An effect of another kind stops the program with `Camera effect is not a wobble`.

## See also

- `CreateWobble`
- `WobbleStrength`
- `WobbleSpeed`
