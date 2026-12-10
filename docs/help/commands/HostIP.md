Gives one of the addresses that the last `CountHostIPs` found, as one number.

## Parameters

- `host_index`: which address, from 1 to the number `CountHostIPs` returned.

## Returns

The address as one whole number, its first byte highest: 127.0.0.1 is 2130706433. `DottedIP` turns it into text.

## Things to know

- Call `CountHostIPs` first. An index below 1 or above its count, or any index before the first `CountHostIPs`, stops the program with `Host index out of range`.
- The addresses come in the order the system lists them.
- In Blitz3D only debug mode checks the index.

## See also

- `CountHostIPs`
- `DottedIP`
- `SendUDPMsg`

## Example

```bb
count = CountHostIPs("localhost")
Print "localhost has " + count + " address(es):"
For i = 1 To count
	ip = HostIP(i)
	Print "  " + DottedIP(ip) + " (as one number: " + ip + ")"
Next

count = CountHostIPs("")
Print "This computer has " + count + " IPv4 address(es):"
For i = 1 To count
	Print "  " + DottedIP(HostIP(i))
Next
```

This example has no Run button because it uses the network commands. It only asks about this computer.
