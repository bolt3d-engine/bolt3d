Stores a number in two bytes of a bank.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to write, counted from the start of the bank (0 is the first byte). It must be 0 or more and leave room for the 2 bytes.
- `value`: the number to store. Only its lowest sixteen bits are kept, so 65536 stores 0 and 70000 stores 4464.

## Things to know

- The low byte goes first, then the high byte.
- The offset does not have to be even. The whole range from `offset` to `offset + 1` must be inside the bank, or the program stops with `Offset out of range` and nothing is written.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PeekShort`
- `PokeByte`
- `PokeInt`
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
