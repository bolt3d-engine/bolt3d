Sets a vector parameter of an effect you loaded with `LoadEffect`: a `vec2`, `vec3` or `vec4` uniform in the file.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the uniform in the file. Names are case-sensitive.
- `x#`: the first component.
- `y#`: the second component.
- `z#`: the third component. The default is 0.
- `w#`: the fourth component. The default is 0.

## Things to know

- The file's declaration says how many components are used. A `vec2` uses `x#` and `y#`, and the rest are ignored.
- A name the effect has no vector parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectVector: the effect has no vector parameter 'uShift'`.
- A value that is not a number stops the program with `EffectVector: value must be a number`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectFloat`
- `EffectColor`

## Example

```bb
EffectVector effect, "uShift", 0.1, -0.05
```
