Copies a run of bytes from one bank to another, or from one place in a bank to another place in the same bank.

## Parameters

- `src_bank`: the handle of the bank to copy from.
- `src_offset`: the offset in the source bank of the first byte to copy. The first byte is at 0.
- `dest_bank`: the handle of the bank to copy into. It can be the same bank as the source.
- `dest_offset`: the offset in the destination bank where the first copied byte goes.
- `count`: how many bytes to copy. 0 copies nothing.

## Things to know

- Both ranges must lie inside their banks, from the offset to the offset plus `count`. If either does not, the program stops with `Offset out of range` and nothing is copied.
- The destination is not grown. Use `ResizeBank` first when it is too small.
- When the source and destination overlap inside one bank, the result is as if the bytes were first copied aside, so shifting a block up or down by a few bytes works.
- A handle that is not a live bank stops the program with `bbBank does not exist`.

## See also

- `CreateBank`
- `ResizeBank`
- `PeekByte`
- `PokeByte`

## Example

```bb run
Graphics 640,480,0,2
a = CreateBank(6)
b = CreateBank(6)
For i = 0 To 5
	PokeByte a, i, 10 + i
Next

; Copy three bytes from a (starting at 2) to b (starting at 1).
CopyBank a, 2, b, 1, 3
For i = 0 To 5
	Print "b[" + i + "] = " + PeekByte(b, i)
Next

; Shift the first four bytes of a up by one place inside a.
CopyBank a, 0, a, 1, 4
Print "a after the shift: " + PeekByte(a, 0) + " " + PeekByte(a, 1) + " " + PeekByte(a, 2) + " " + PeekByte(a, 3) + " " + PeekByte(a, 4)
FreeBank a
FreeBank b
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
