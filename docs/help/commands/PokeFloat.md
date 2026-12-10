Stores a decimal number in four bytes of a bank.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to write, counted from the start of the bank (0 is the first byte). It must be 0 or more and leave room for the 4 bytes.
- `value#`: the number to store. It is kept as a four-byte float, so only about seven digits survive.

## Things to know

- The whole range from `offset` to `offset + 3` must be inside the bank, or the program stops with `Offset out of range` and nothing is written.
- `PeekFloat` reads it back; `PeekInt` on the same place gives the float's raw bits, not the number.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PeekFloat`
- `PokeInt`
- `PokeShort`
- `CreateBank`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(8)
PokeFloat bank, 0, 3.14159
PokeFloat bank, 4, -0.5
Print "Float at 0: " + PeekFloat(bank, 0)
Print "Float at 4: " + PeekFloat(bank, 4)
Print "The same four bytes as an integer: " + PeekInt(bank, 4)
FreeBank bank
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
