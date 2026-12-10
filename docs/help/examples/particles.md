# Particles: a fountain of sprites

A fountain throws up to 400 sparks. Each is a sprite, a flat picture that always faces the camera, with a place, a speed and an age kept in a list. Gravity pulls it down, it bounces a little on the ground, and as it ages it shrinks and fades until it is freed. Add blending makes crowded sparks glow; alpha blending shows the picture as it is. You can change the picture, the rate, the gravity, and turn the camera round the fountain.

Run it from its own folder (the examples pane does); the pictures are found by relative paths.

## Keys

- 1, 2, 3: the picture (spark, glow, smoke).
- Up and Down: how many are born each second.
- G: gravity on or off. Space: a burst. B: add or alpha blending.
- Left and Right: turn the camera.
- Esc: quit.

## Commands to read about

- [CreateSprite](command:CreateSprite): makes a sprite that faces the camera.
- [ScaleSprite](command:ScaleSprite): sets its size, here smaller with age.
- [EntityAlpha](command:EntityAlpha): sets how see-through it is, here more with age.
- [EntityBlend](command:EntityBlend): how it mixes with what is behind it; 3 adds.
- [EntityFX](command:EntityFX): full bright, so lights do not shade the sprite.
- [EntityColor](command:EntityColor): tints the picture.
- [LoadTexture](command:LoadTexture): loads the picture, with its alpha channel.
- [EntityTexture](command:EntityTexture): puts it on the sprite.
- [FreeEntity](command:FreeEntity): removes a particle that has died.
- [PositionEntity](command:PositionEntity): places each one every frame.

## Media

The pictures are from [OpenGameArt.org](https://opengameart.org/); they were made smaller and given a transparent background for Bolt. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- [Particle Pack (80+ sprites) (star_01, circle_05 and smoke_04)](https://opengameart.org/content/particle-pack-80-sprites), by Kenney, licence CC0
