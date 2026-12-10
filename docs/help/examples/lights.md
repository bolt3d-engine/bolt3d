# The three kinds of light

A dark scene lit by a dim blue sun (a directional light), an orange bulb that circles above the floor (a point light with a range) and a white spot with a cone that wanders over the floor. Each has its own colour. Small bright balls mark the bulb and the spot. The lighting is worked out for every pixel, so the pools of light have round edges.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- 1, 2, 3: switch the sun, the bulb and the spot on and off.
- Up and Down: the range of the bulb.
- Left and Right: the width of the spot's cone.
- Esc: quit.

## Commands to read about

- [CreateLight](command:CreateLight): makes a light of type 1 (directional), 2 (point) or 3 (spot).
- [LightColor](command:LightColor): the colour of a light.
- [LightRange](command:LightRange): how far a point or spot light reaches.
- [LightConeAngles](command:LightConeAngles): the bright middle and the edge of a spot.
- [LightingMode](command:LightingMode): lighting for every pixel.
- [PointEntity](command:PointEntity): turns the spot towards a target.
