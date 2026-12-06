Reads two bytes from a bank as one whole number from 0 to 65535.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to read, counted from the start of the bank (0 is the first byte). It must be 0 or more and leave room for the 2 bytes.

## Returns

The 16-bit number, from 0 to 65535.

## Things to know

- The two bytes are read with the low byte first. If the bank holds 1 at the offset and 2 at the next place, the result is 513.
- The result is never negative; to get a signed number from 16 bits you subtract 65536 from anything over 32767.
- The offset does not have to be even. The whole range from `offset` to `offset + 1` must be inside the bank, or the program stops with `Offset out of range`.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PokeShort`
- `PeekByte`
- `PeekInt`
- `BankSize`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(6)
PokeShort bank, 0, 1000
PokeShort bank, 2, 40000
PokeShort bank, 4, 70000
For i = 0 To 2
	Print "Short " + i + " at offset " + (i * 2) + " = " + PeekShort(bank, i * 2)
Next
Print "The first byte alone: " + PeekByte(bank, 0)
FreeBank bank
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
