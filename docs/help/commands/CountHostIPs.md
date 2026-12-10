Looks up the IPv4 addresses of a computer by its name and counts them, for `HostIP` to give one by one.

## Parameters

- `host_name$`: the computer's name, such as "localhost", or an address written with dots. An empty string looks up this computer.

## Returns

How many IPv4 addresses the name has, or 0 when it has none or the lookup failed.

## Things to know

- The program waits while the name is looked up, which can take a moment for a name on the network.
- Each call replaces the list that `HostIP` reads, so read the addresses before the next call.
- Only IPv4 addresses count. "localhost" always gives one, 127.0.0.1.
- An address with dots, such as "127.0.0.1", gives 1, so that `HostIP(1)` turns it into the number `SendUDPMsg` needs.

## See also

- `HostIP`
- `DottedIP`
- `OpenTCPStream`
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
