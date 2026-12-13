# Sound effects: muffling and rooms

Music plays and a beep sounds now and then, and you change how they are heard: muffle or thin the music, and put everything in a bathroom, a concert hall, a cave, a corridor, under water or in a sewer pipe. The settings are drawn on the screen. These commands are Bolt's own: the program does not run on real Blitz3D. Run it with `--mute` to see it work without hearing anything.

Run it from its own folder (the examples pane does); the sounds are found by relative paths.

## Keys

- 1 to 7: choose the room (1 is none).
- Left and Right: muffle the music less or more. Down and Up: how loud the reverb is.
- T: thin the music, in four steps. D: keep the beep dry, or let it into the room.
- Esc: quit.

## Commands to read about

- [ChannelLowPass](command:ChannelLowPass): muffles a channel.
- [ChannelHighPass](command:ChannelHighPass): thins a channel.
- [WorldReverb](command:WorldReverb): puts everything in a room.
- [ChannelReverb](command:ChannelReverb): keeps a channel out of the room.
- [PlayMusic](command:PlayMusic): streams a long piece from a file.

## Media

The sounds are from [OpenGameArt.org](https://opengameart.org/); each was converted for Bolt. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- [Crystal Cave (song18)](https://opengameart.org/content/crystal-cave-song18), by cynicmusic, licence CC0
- [Interface Sounds (pickup)](https://opengameart.org/content/interface-sounds), by Kenney, licence CC0
