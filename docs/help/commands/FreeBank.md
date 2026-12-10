Frees a bank and its memory. The handle stops being valid.

## Parameters

- `bank`: the handle that `CreateBank` gave.

## Things to know

- Free a bank when the program is done with it. A bank that is not freed stays in memory until the program ends.
- Using the handle after freeing it stops the program with `bbBank does not exist`.
- Freeing a handle that is not a live bank does nothing and is not an error, so freeing the same bank twice is safe.

## See also

- `CreateBank`
- `BankSize`
- `ResizeBank`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(16)
PokeByte bank, 0, 99
Print "Before: " + PeekByte(bank, 0)

FreeBank bank
FreeBank bank
Print "Freed twice without an error."
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
