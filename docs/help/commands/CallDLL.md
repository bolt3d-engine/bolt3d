Calls a function in a Windows DLL library, with banks for the data going in and coming out.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'CallDLL' is not implemented yet", and the editor marks the call.

## Parameters

- `dll_name$`: the name of the library file.
- `func_name$`: the name of the function in it.
- `in_bank`: a bank holding the data to pass; 0 for none.
- `out_bank`: a bank to receive data; 0 for none.

## See also

- `CreateBank`
- `PeekInt`
- `PokeInt`
