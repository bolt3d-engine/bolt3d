Gives an effect you loaded with `LoadEffect` a texture for one of its `sampler2D` parameters.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the `sampler2D` uniform in the file. Names are case-sensitive.
- `texture`: the texture. Its frame 0 is used. 0 sets the parameter to white.

## Things to know

- The effect does not keep the texture. Once you free it, the parameter reads as white.
- A name the effect has no texture parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectTexture: the effect has no texture parameter 'uMask'`.
- A bad texture handle stops the program with `Texture does not exist`. A cube map stops it with `Texture is a cube map`. `SceneTexture` stops it with `The scene texture cannot be used here`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectFloat`
- `EffectVector`

## Example

```bb
mask = LoadTexture("media/mask.png")
EffectTexture effect, "uMask", mask
```
