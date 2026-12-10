Reads four bytes from a bank as a decimal number.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `offset`: the offset in bytes of the first byte to read, counted from the start of the bank (0 is the first byte). It must be 0 or more and leave room for the 4 bytes.

## Returns

The decimal number.

## Things to know

- Bank floats take four bytes and have about seven significant digits, so a value stored and read back can differ in the last digit.
- The bytes are the same ones `PeekInt` would read; reading a place as the wrong kind gives a meaningless number but no error.
- The whole range from `offset` to `offset + 3` must be inside the bank, or the program stops with `Offset out of range`.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `PokeFloat`
- `PeekInt`
- `PeekShort`
- `BankSize`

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
