Reads one byte from a bank and gives it as a number from 0 to 255.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to read, counted from the start of the bank (0 is the first byte). It must be 0 or more and be inside the bank.

## Returns

The byte, from 0 to 255.

## Things to know

- The result is never negative: a byte holding all ones reads as 255.
- An `offset` that is below 0 or at or past the bank's size stops the program with `Offset out of range`.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PokeByte`
- `PeekShort`
- `PeekInt`
- `CreateBank`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(4)
For i = 0 To 3
	PokeByte bank, i, i * 70
Next
For i = 0 To 3
	Print "Byte " + i + " = " + PeekByte(bank, i)
Next

PokeByte bank, 0, 300
Print "300 stored in a byte reads back as " + PeekByte(bank, 0)
FreeBank bank
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
