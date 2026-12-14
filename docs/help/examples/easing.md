# Easing, chasing and noise

Bolt's own maths commands at work. Three graphs show one easing shape as `in-`, `out-` and `in-out-`, each with a dot running along the curve and a ball moving by it; Left and Right go through the ten shapes. Below them, two markers chase the mouse: one with `Approach`, at a steady speed, and one with `Damp`, fast at first and gently at the end. A turret turns towards the mouse the short way round, and hills made of two layers of noise scroll by.

The program measures each frame's time, as the cookbook page [Frame time](../cookbook/frame-time.md) shows, so everything moves at the same speed at any frame rate. These commands are Bolt's own, so the program does not run on real Blitz3D. It needs no files of its own.

## Keys

- Left, Right: the easing shape.
- Mouse: the target that the markers chase and the turret aims at.
- Esc: quit.

## Commands to read about

- [Ease](command:Ease): the easing curves.
- [Lerp](command:Lerp): a value part of the way from one to another; [InvLerp](command:InvLerp) and [Remap](command:Remap) go the other way and between ranges.
- [Approach](command:Approach): a steady step towards a target.
- [Damp](command:Damp): a smooth catch-up, the same at any frame rate.
- [AngleDiff](command:AngleDiff): the shortest turn between two angles.
- [Wrap](command:Wrap) and [Clamp](command:Clamp): keeping values in a range.
- [Noise](command:Noise): smooth noise for the hills.
