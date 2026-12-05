Sets a colour parameter of an effect you loaded with `LoadEffect`: a `vec3` uniform in the file, or a `vec4` one with an alpha of 1.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the uniform in the file. Names are case-sensitive.
- `red#`: the red channel, 0 to 255 as in `EntityColor`. 255 is 1.0 in the file.
- `green#`: the green channel.
- `blue#`: the blue channel.

## Things to know

- A name the effect has no colour parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectColor: the effect has no colour parameter 'uTint'`.
- A value that is not a number stops the program with `EffectColor: value must be a number`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectFloat`
- `EffectVector`

## Example

```bb
EffectColor effect, "uTint", 255, 200, 120
```
