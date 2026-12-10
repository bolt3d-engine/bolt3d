# Sound: effects, a loop and music

Six short sound effects play on the keys 1 to 6; each press starts a new channel, so a sound can overlap itself. A fire loops until you stop it, and a piece of music plays under your control: you can pause it and change its volume, its pan between the left and right speaker, and its pitch while it plays. The rows on the screen light up while their channel is playing, and three bars show the music's settings. Run it with `--mute` to see it work without hearing anything.

Run it from its own folder (the examples pane does); the sounds are found by relative paths.

## Keys

- 1 to 6: play the click, pickup, whoosh, hit, footstep and coins.
- L: start or stop the looping fire.
- M: start or stop the music. P: pause or resume it.
- Left and Right: pan the music. Up and Down: its volume. W and S: its pitch.
- Esc: quit.

## Commands to read about

- [LoadSound](command:LoadSound): loads a sound file and gives its handle.
- [PlaySound](command:PlaySound): starts a sound and gives a channel.
- [LoopSound](command:LoopSound): makes a sound repeat.
- [SoundVolume](command:SoundVolume): the volume new channels of a sound start at.
- [PlayMusic](command:PlayMusic): streams a long piece from a file.
- [ChannelPlaying](command:ChannelPlaying): tells whether a channel is still playing.
- [ChannelVolume](command:ChannelVolume): changes the volume of a channel that plays.
- [ChannelPan](command:ChannelPan): moves a channel between the left and the right speaker.
- [ChannelPitch](command:ChannelPitch): changes how fast, and so how high, a channel plays.
- [PauseChannel](command:PauseChannel): holds a channel; [ResumeChannel](command:ResumeChannel) lets it go on.
- [StopChannel](command:StopChannel): ends a channel.

## Media

The sounds are from [OpenGameArt.org](https://opengameart.org/); each was shortened or converted for Bolt. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- [Interface Sounds (click, pickup and whoosh)](https://opengameart.org/content/interface-sounds), by Kenney, licence CC0
- [50 RPG sound effects (hit, footstep and coins)](https://opengameart.org/content/50-rpg-sound-effects), by Kenney, licence CC0
- [Crystal Cave (song18)](https://opengameart.org/content/crystal-cave-song18), by cynicmusic, licence CC0
- [Fireplace Sound loop](https://opengameart.org/content/fireplace-sound-loop), by PagDev, licence CC0
