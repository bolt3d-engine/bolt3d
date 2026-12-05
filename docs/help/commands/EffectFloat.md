Sets a number parameter of an effect you loaded with `LoadEffect`.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the `float` uniform in the file. Names are case-sensitive.
- `value#`: the new value.

## Things to know

- A name the effect has no number parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectFloat: the effect has no number parameter 'uAmount'`.
- A value that is not a number stops the program with `EffectFloat: value must be a number`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectVector`
- `EffectColor`
- `EffectTexture`

## Example

```bb
EffectFloat grey, "uAmount", 0.5
```
