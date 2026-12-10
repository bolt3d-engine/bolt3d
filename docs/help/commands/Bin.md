Returns a whole number written in binary (base 2).

## Parameters

- `value`: the number to write out.

## Returns

A string of exactly 32 digits, 0 or 1, with the highest bit first.

## Things to know

- The result always has 32 digits, with zeros in front. Use `Right` to keep only the last digits, for example `Right(Bin(5), 4)` is `0101`.
- A negative number gives the 32-bit pattern of the number, so -1 gives 32 ones.
- Use `Hex` for a shorter way of writing the same bits.

## See also

- `Hex`
- `Right`
- `Replace`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
Print Bin(5)
Print Right(Bin(5), 4)
Print Bin(-1)

; Show which of the lowest 8 bits are set in a number.
flags = 37
Print "flags = " + flags
Print Right(Bin(flags), 8)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
