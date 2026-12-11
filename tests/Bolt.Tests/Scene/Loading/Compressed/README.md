# Compressed .x fixtures

`synth-tzip.x` is `../Oracle/synth.x` in the compressed text form (`tzip`, MSZIP): blocks of 256 bytes, each packed
with zlib (raw deflate, level 9) using all the data before it (up to 32 KB) as its preset dictionary, as DirectX's
writer does. Four of its five blocks therefore cannot be unpacked on their own. It was made with:

```python
import struct, zlib
d = open('Oracle/synth.x', 'rb').read()
out = bytearray(d[:8] + b'tzip' + d[12:16]) + struct.pack('<I', len(d))
body, hist = d[16:], b''
for i in range(0, len(body), 256):
    chunk = body[i:i + 256]
    c = zlib.compressobj(9, zlib.DEFLATED, -15, 9, zlib.Z_DEFAULT_STRATEGY, *([hist[-32768:]] if hist else []))
    z = c.compress(chunk) + c.flush()
    out += struct.pack('<HH', len(chunk), len(z) + 2) + b'CK' + z
    hist += chunk
open('Compressed/synth-tzip.x', 'wb').write(out)
```
