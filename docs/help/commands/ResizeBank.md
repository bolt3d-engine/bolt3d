Changes the number of bytes in a bank, keeping the bytes that still fit.

## Parameters

- `bank`: the handle that `CreateBank` gave.
- `size`: the new size in bytes. It cannot be negative.

## Things to know

- Growing the bank keeps every old byte, and the new bytes at the end are 0. Shrinking it keeps the first `size` bytes and drops the rest.
- The handle stays the same, so other variables holding it still work. Offsets at or past the new size are now out of range.
- A negative `size` stops the program with `Illegal bank size`.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `CreateBank`
- `BankSize`
- `CopyBank`
- `FreeBank`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(4)
PokeInt bank, 0, 12345
Print "Size " + BankSize(bank) + ", first number " + PeekInt(bank, 0)

ResizeBank bank, 12
Print "Size " + BankSize(bank) + ", first number " + PeekInt(bank, 0)
Print "New bytes start at 0: " + PeekInt(bank, 8)

ResizeBank bank, 2
Print "Size " + BankSize(bank) + ", first byte " + PeekByte(bank, 0)
FreeBank bank
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
