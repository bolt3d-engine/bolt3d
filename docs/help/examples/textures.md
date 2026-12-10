# Textures, layers and brushes

Three turning shapes. The brick cube has a second texture layer of noise over the brick, and keys 1 to 5 change how the layer combines with the one below. The wooden cube's picture slides over its surface and can be made bigger or smaller. The sphere is dressed with a brush, a set of looks (a texture, a colour and a shininess) that is made once and painted on in one go; keys change its colour and shine.

Run it from its own folder (the examples pane does); the pictures are found by relative paths.

## Keys

- 1 to 5: the blend of the second layer (0 nothing, 1 alpha, 2 multiply, 3 add, 5 multiply and double).
- Space: stop or start the sliding. Up and Down: the size of the wood.
- C: the brush's colour. S: shininess on or off.
- Esc: quit.

## Commands to read about

- [LoadTexture](command:LoadTexture): loads a picture as a texture.
- [EntityTexture](command:EntityTexture): puts a texture on an entity in a layer, 0 to 7.
- [TextureBlend](command:TextureBlend): how a layer combines with the colours below it.
- [PositionTexture](command:PositionTexture): slides a texture over the surface.
- [ScaleTexture](command:ScaleTexture): makes its picture bigger or smaller.
- [CreateBrush](command:CreateBrush): makes a brush of a colour.
- [BrushTexture](command:BrushTexture): puts a texture in a brush.
- [BrushShininess](command:BrushShininess): how glossy it is.
- [BrushColor](command:BrushColor): the colour that the brush multiplies with its texture.
- [PaintEntity](command:PaintEntity): lays a brush over an entity.

## Media

The pictures are from [OpenGameArt.org](https://opengameart.org/); each was made smaller for Bolt. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- Seamless Brick Textures (Bricks_001), by GGBotNet, licence CC0: https://opengameart.org/content/seamless-brick-textures-0
- Wall, grass, rock, stone, wood and dirt (480) (planks), by West (submitted by qubodup), licence CC0: https://opengameart.org/content/wall-grass-rock-stone-wood-and-dirt-480
- PieTextureset (rustytiles01_diff), by Spiney, licence CC0: https://opengameart.org/content/pietextureset
- 700+ Noise Textures (Perlin 7), by Screaming Brain Studios, licence CC0: https://opengameart.org/content/700-noise-textures
