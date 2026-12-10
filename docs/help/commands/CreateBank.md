Makes a new block of memory, a bank, of a given number of bytes, all set to 0, and gives back a handle for it.

## Parameters

- `size`: how many bytes the bank holds. Leave it out to make an empty bank of 0 bytes. It cannot be negative.

## Returns

The bank's handle, a whole number that the other bank commands take as their first parameter.

## Things to know

- A negative `size` stops the program with `Illegal bank size`. A size too large for the computer's memory stops it with `Out of memory`.
- Every byte starts as 0, so `PeekInt` on a new bank gives 0.
- A bank has no type: you decide whether a place holds a byte, a short, an integer or a float by choosing `PeekByte`, `PeekInt` and so on. The first byte is at offset 0.
- Free a bank you no longer need with `FreeBank`. `ResizeBank` changes the size later.

## See also

- `FreeBank`
- `BankSize`
- `ResizeBank`
- `PokeInt`
- `PeekInt`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(8)
Print "Size: " + BankSize(bank)
Print "First four bytes as a number: " + PeekInt(bank, 0)

PokeInt bank, 0, 1000
PokeInt bank, 4, 2000
Print "Stored: " + PeekInt(bank, 0) + " and " + PeekInt(bank, 4)

empty = CreateBank()
Print "A bank made without a size holds " + BankSize(empty) + " bytes"
FreeBank bank
FreeBank empty
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
