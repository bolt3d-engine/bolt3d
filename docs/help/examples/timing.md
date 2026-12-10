# Timing and movement

Three balls cross the window. The first moves a fixed step in every frame, so it slows down when frames come slowly; the second moves by the time that has passed; the third by fixed small steps that the clock asks for. Both of the last two keep the same speed. Keys let you make the frames fast, slow, very slow or steady at 30 a second, and the lap counters show who falls behind. A dot circling in a corner uses the clock and the maths commands.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- 1, 2, 3, 4: the speed of the frames (fast, slow, very slow, steady 30 with a timer).
- R: put the balls back at the start.
- Esc: quit.

## Commands to read about

- [MilliSecs](command:MilliSecs): the clock in thousandths of a second.
- [Delay](command:Delay): waits; used here to make frames slow.
- [CreateTimer](command:CreateTimer): a clock that ticks a number of times each second.
- [WaitTimer](command:WaitTimer): waits for the next tick.
- [Sin](command:Sin): with [Cos](command:Cos), the place on a circle for an angle in degrees.
- [ATan2](command:ATan2): the angle of a point.
- [Sqr](command:Sqr): the square root, for distances.
- [Floor](command:Floor): rounds down; [Ceil](command:Ceil) rounds up.
- [Rnd](command:Rnd): a random number.
