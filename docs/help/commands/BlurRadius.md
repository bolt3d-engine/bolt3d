Sets how strongly a blur effect blurs the picture.

## Parameters

- `blur`: a blur effect made by `CreateBlur`.
- `pixels#`: the radius, in pixels of a picture 480 pixels high. The default is 4.

## Things to know

- The radius is scaled to the height of the picture drawn into, so the blur looks the same at any resolution.
- A radius must be 0 or more. A negative one, or one that is not a number, stops the program with `BlurRadius: value must be 0 or more`.
- A radius above 64 acts as 64, without an error.
- An effect of another kind stops the program with `Camera effect is not a blur`.

## See also

- `CreateBlur`

## Example

```bb
BlurRadius blur, 3
```

The sample [effects.bb](example:effects.bb) uses it.
