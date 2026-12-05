Sets how soft the edges of a light's shadows are.

## Parameters

- `light`: the light.
- `amount#`: the softness, in texels of the light's shadow maps. The default is 1. 0 gives hard edges.

## Things to know

- Above about 2 the edge shows steps. Values above 16 act as 16, although the value is kept as you gave it.
- A softer shadow starts a little further from the thing that casts it, on surfaces the light only grazes.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`. A negative amount, or one that is not a number, stops it with `LightShadowSoftness: amount must be 0 or more`.

## See also

- `LightShadows`
- `LightShadowSize`
- `LightShadowDistance`

## Example

```bb
LightShadowSoftness sun, 2
```

The island ([world.bb](example:island/world.bb)) uses it.
