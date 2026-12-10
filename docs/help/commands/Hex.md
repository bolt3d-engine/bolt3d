Returns a whole number written in hexadecimal (base 16).

## Parameters

- `value`: the number to write out.

## Returns

A string of exactly 8 digits, using 0 to 9 and capital A to F, such as `000000FF` for 255.

## Things to know

- The result always has 8 digits, with zeros in front. Use `Right` to keep only the last digits, for example `Right(Hex(255), 2)` is `FF`.
- A negative number gives the 32-bit pattern of the number, so -1 gives `FFFFFFFF`.
- There is no `$` or `0x` in front of the digits.
- Use `Bin` for binary.

## See also

- `Bin`
- `Right`
- `Asc`
- `Chr`

## Example

```bb run
Graphics 640,480,0,2
Print Hex(255)
Print Hex(4096)
Print Hex(-1)

; The parts of a colour as two-digit hex.
red = 255 : green = 128 : blue = 0
Print "#" + Right(Hex(red), 2) + Right(Hex(green), 2) + Right(Hex(blue), 2)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
