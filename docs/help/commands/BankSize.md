Gives the number of bytes a bank holds.

## Parameters

- `bank`: the handle that `CreateBank` gave.

## Returns

The size in bytes. The last byte's offset is one less than this.

## Things to know

- A handle that is not a live bank (0, or a bank already freed) stops the program with `bbBank does not exist`.
- `ResizeBank` changes the number this gives.

## See also

- `CreateBank`
- `ResizeBank`
- `PeekByte`
- `FreeBank`

## Example

```bb run
Graphics 640,480,0,2
bank = CreateBank(10)
Print "Size: " + BankSize(bank)

; Fill every byte, using the size to know where to stop.
For i = 0 To BankSize(bank) - 1
	PokeByte bank, i, i * 2
Next
Print "Last byte: " + PeekByte(bank, BankSize(bank) - 1)

ResizeBank bank, 4
Print "After ResizeBank: " + BankSize(bank)
FreeBank bank
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
