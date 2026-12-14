# Sound in 3D

You are the blue square in the middle of the window, seen from above, and the camera is your ears. A fire stands in the scene and burns with a looping sound that comes from it; a ball circles round it. Walk away and the fire grows quieter; walk to the left of it and you hear it from the right, because it is then on your right. Key 1 plays a sound of coins from the ball, and key 2 makes the fire spit, each from the place of its own entity. Run it with `--mute` to see it work without hearing anything.

Run it from its own folder (the examples pane does); the sounds are found by relative paths.

## Keys

- Arrows: walk about.
- 1: a sound of coins from the ball. 2: a hit from the fire.
- Esc: quit.

## Commands to read about

- [CreateListener](command:CreateListener): makes the listener, the place sound is heard from; here a child of the camera.
- [Load3DSound](command:Load3DSound): loads a sound to be used in the world.
- [EmitSound](command:EmitSound): plays a sound from an entity, which it then follows.
- [LoopSound](command:LoopSound): makes the fire repeat.
- [ChannelPlaying](command:ChannelPlaying): tells whether a channel is still playing.
- [TranslateEntity](command:TranslateEntity): moves you along the world's axes.
- [CameraProject](command:CameraProject): finds the place on the screen for the labels.
- [EntityDistance](command:EntityDistance): the distance that sets how loud a sound is.
- [CreatePivot](command:CreatePivot): the pivot that carries the ball round.

## Media

The sounds are from [OpenGameArt.org](https://opengameart.org/); each was shortened or converted for Bolt. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- [50 RPG sound effects (hit and coins)](https://opengameart.org/content/50-rpg-sound-effects), by Kenney, licence CC0
- [Fireplace Sound loop](https://opengameart.org/content/fireplace-sound-loop), by PagDev, licence CC0
