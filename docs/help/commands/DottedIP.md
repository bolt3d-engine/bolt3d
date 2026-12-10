Turns a network address held as one number into text with dots, such as 127.0.0.1.

## Parameters

- `IP`: the address as one number, its first byte highest, as `HostIP`, `TCPStreamIP` and `UDPMsgIP` give it.

## Returns

The four bytes of the number, highest first, as decimal numbers with dots between them.

## Things to know

- Every number gives an address: 0 gives "0.0.0.0" and -1 gives "255.255.255.255".
- Addresses from 128.0.0.0 upwards are negative numbers: -939524096 gives "200.0.0.0".
- To go the other way, from text to a number, use `CountHostIPs` and then `HostIP(1)`.

## See also

- `HostIP`
- `CountHostIPs`
- `TCPStreamIP`
- `UDPMsgIP`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

loopback = (127 Shl 24) Or 1       ; the bytes 127, 0, 0 and 1, first byte highest

While Not KeyHit(1)
	Cls
	Text 10,10,"(127 Shl 24) Or 1 is " + loopback + ", or " + DottedIP(loopback)
	Text 10,30,"0 is " + DottedIP(0)
	Text 10,50,"-1 is " + DottedIP(-1)
	Text 10,70,"-939524096 is " + DottedIP(-939524096)
	Text 10,110,"Esc: quit"
	Flip
Wend
End
```
