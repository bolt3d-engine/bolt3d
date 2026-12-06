Stores one byte in a bank.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to write, counted from the start of the bank (0 is the first byte). It must be 0 or more and be inside the bank.
- `value`: the number to store. Only its lowest eight bits are kept, so 256 stores 0 and -1 stores 255.

## Things to know

- An `offset` that is below 0 or at or past the bank's size stops the program with `Offset out of range`, and nothing is written.
- `PeekByte` reads it back.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PeekByte`
- `PokeShort`
- `PokeInt`
- `CopyBank`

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
