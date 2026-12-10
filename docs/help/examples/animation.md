# Animation: one model, four sequences

A low-poly man stands in a yard. His file holds one long timeline of 304 frames; the program cuts it into four sequences, Idle, Walk, Run and Jump, and you choose which one plays, in which mode, how fast, and whether the model blends from the old pose into the new one. The text shows the sequence number, the frame, the mode and the speed. A jump played once ends by going back to Idle.

Run it from its own folder (the examples pane does); the model is found by a relative path.

## Keys

- 1 to 4: Idle, Walk, Run, Jump.
- M: change the mode (loop, ping-pong, once).
- Up and Down: the speed, one step for each press. T: blending between sequences on or off.
- Left and Right: turn the model.
- Esc: quit.

## Commands to read about

- [LoadAnimMesh](command:LoadAnimMesh): loads a model together with its animation.
- [ExtractAnimSeq](command:ExtractAnimSeq): cuts a range of frames out of a sequence and makes it a new one.
- [Animate](command:Animate): starts a sequence in a mode, at a speed, with a transition.
- [UpdateWorld](command:UpdateWorld): moves the animation forward.
- [AnimTime](command:AnimTime): the frame the animation is at.
- [AnimLength](command:AnimLength): how many frames the sequence has.
- [AnimSeq](command:AnimSeq): the number of the sequence that plays.
- [Animating](command:Animating): tells whether it is still moving.
- [TurnEntity](command:TurnEntity): turns the model.

## Media

The model is from [OpenGameArt.org](https://opengameart.org/). Its animations were joined into one timeline and the model was converted to the .b3d format for Bolt. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- [Animated Human Low Poly](https://opengameart.org/content/animated-human-low-poly), by quaternius, licence CC0
