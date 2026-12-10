# Banks: memory of your own

A bank of 256 bytes shown as a grid of 16 by 16 squares, each as bright as the byte in it. You fill it with a ramp or random bytes, write a byte, a short, an int and a float, read them back, copy half of it over the other half, shorten and lengthen it, and save it to a file and load it again.

## What it leaves behind

S writes one file, `bank.bin` (256 bytes), into a folder called `Bolt3D` inside the computer's temporary folder (the one `SystemProperty("tempdir")` gives), making the folder if it is missing. D deletes the file; the folder stays. The empty Bolt3D folder is made when the program starts, even if nothing is saved. Nothing is written next to the program or in the examples folder.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- Arrows: choose a byte.
- 1: fill with a ramp. 2: random bytes. 0: clear.
- 3: write a byte, a short, an int and a float from the chosen byte.
- C: copy the first half over the second. R: shorten the bank to 128 bytes, and lengthen it again.
- S: save. L: load. D: delete the file.
- Esc: quit.

## Commands to read about

- [CreateBank](command:CreateBank): makes a bank.
- [PokeByte](command:PokeByte): writes a byte; [PokeShort](command:PokeShort), [PokeInt](command:PokeInt) and [PokeFloat](command:PokeFloat) write larger numbers.
- [PeekByte](command:PeekByte): reads a byte; [PeekShort](command:PeekShort), [PeekInt](command:PeekInt) and [PeekFloat](command:PeekFloat) read the others.
- [CopyBank](command:CopyBank): copies a run of bytes.
- [ResizeBank](command:ResizeBank): changes the size and keeps what fits.
- [BankSize](command:BankSize): how many bytes the bank has.
- [WriteBytes](command:WriteBytes): writes bank bytes to a file; [ReadBytes](command:ReadBytes) reads them back.
- [SystemProperty](command:SystemProperty): gives the temporary folder.
