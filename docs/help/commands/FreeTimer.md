Frees a timer that `CreateTimer` made.

## Parameters

- `timer`: the handle `CreateTimer` returned.

## Things to know

- Freeing a handle that is not a timer, or one that is already freed, does nothing and gives no error.
- After `FreeTimer`, `WaitTimer` on that handle stops the program with the error `Memory access violation`.

## See also

- `CreateTimer`
- `WaitTimer`

## Example

```bb run
timer = CreateTimer(20)
For i = 1 To 5
	WaitTimer(timer)
	Print "tick " + i
Next
FreeTimer timer
FreeTimer timer
Print "Freed twice without an error."
```
