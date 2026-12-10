Reads four bytes from a bank as one whole number.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to read, counted from the start of the bank (0 is the first byte). It must be 0 or more and leave room for the 4 bytes.

## Returns

The 32-bit number.

## Things to know

- The result is a signed 32-bit number, from -2147483648 to 2147483647. Four bytes that are all ones read as -1.
- The low byte comes first. The offset does not have to be a multiple of 4.
- The whole range from `offset` to `offset + 3` must be inside the bank, or the program stops with `Offset out of range`.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PokeInt`
- `PeekShort`
- `PeekFloat`
- `BankSize`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(12)
PokeInt bank, 0, 100000
PokeInt bank, 4, -5
PokeInt bank, 8, 2147483647
For i = 0 To 2
	Print "Integer " + i + " at offset " + (i * 4) + " = " + PeekInt(bank, i * 4)
Next
Print "The first byte alone: " + PeekByte(bank, 0)
FreeBank bank
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
