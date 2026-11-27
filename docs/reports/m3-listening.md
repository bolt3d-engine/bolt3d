# Milestone 3: listening list

Sound is never compared automatically: tests run muted or on a silent backend, and the side-by-side page
([`m3-side-by-side/index.html`](m3-side-by-side/index.html)) made every program silent on both sides. This list is for
checking Bolt's sound by ear. It takes about ten minutes.

## Setting up

Run from the repository root, in PowerShell. The samples are in the Blitz3D installation, in `Original/Blitz3D/samples`
(one folder per program, sharing the launcher `samples/start.bb`). Never run them inside `Original/`: copy the whole
`samples` folder somewhere else first, as the tests do.

```powershell
dotnet build tools/Bolt.Cli
$copy = Join-Path $env:TEMP "bolt-listening"
Remove-Item -Recurse -Force $copy -ErrorAction SilentlyContinue
Copy-Item -Recurse "Original/Blitz3D/samples" $copy
```

The second line removes the copy of an earlier run (and only that folder), so the setup can be run again: without it,
`Copy-Item` onto an existing folder would put the samples one level deeper, in `$copy/samples`.

Each program starts with the samples' launcher: leave it on "Windowed" and press Return. Escape ends the program. Leave
out `--mute` (see [`docs/bolt-cli.md`](../bolt-cli.md)); the sound device's own volume applies.

## 1. insectoids

```powershell
dotnet run --project tools/Bolt.Cli -- run "$copy/insectoids/insectoids.bb"
```

Space starts a game; left and right arrows move, space fires. The game is 2D drawn onto the faces of a turning cube.

Listen for:
- a "cool" jingle each time a level begins (the first right after Space), played once, not looped;
- a shot sound on every press of space that fires, without cutting the previous shot off when you fire quickly
  (each `PlaySound` gets its own channel);
- an explosion on every alien hit, and the "kazap" when your ship is hit;
- all of it centred and at full volume (`PlaySound` is not 3D), with no clicks at the start or end of each sound.

There is no music in this program (none of the samples plays music; the looping test is part 3).

## 2. castle

```powershell
dotnet run --project tools/Bolt.Cli -- run "$copy/castle/castle.bb"
```

Arrows turn and walk, A and Z too, Alt fires, space jumps. The listener sits on the player (`CreateListener` with
roll-off 0.1, Doppler 1, distance 0.2), and each shot and explosion is emitted from the bullet itself (`EmitSound` of a
`Load3DSound`).

Listen for:
- a shot sound when Alt fires, coming from straight ahead;
- an explosion where the bullet lands: quieter the farther away it hits (the explosion's own volume is half,
  `SoundVolume boom,.5`), and panned to the side it is on; turn so a wall is to your left and fire towards it while
  turning to hear the pan move;
- a slight drop in pitch on sounds moving away from you (Doppler), most noticeable on shots fired at a far wall.

## 3. a three-line 3D-sound test

Save these three lines as `listen3d.bb` in `$copy` (next to `start.bb`) and run it with
`dotnet run --project tools/Bolt.Cli -- run "$copy/listen3d.bb"`:

```blitzbasic
Graphics3D 640,480,0,2 : cam=CreateCamera() : CreateListener cam : snd=Load3DSound("insectoids\sounds\buzz.wav") : LoopSound snd : e=CreateSphere() : PositionEntity e,-20,0,10 : ch=EmitSound(snd,e)
While Not KeyHit(1) : TranslateEntity e,0.1,0,0 : If EntityX(e)>20 Then PositionEntity e,-20,0,10
UpdateWorld : RenderWorld : Text 0,0,"x = "+EntityX(e) : Flip : Wend
```

A sphere carrying a looping buzz crosses in front of the camera from left to right (x from -20 to 20, 10 units ahead),
about seven seconds a pass, then jumps back to the left and crosses again. Escape ends it.

Listen for:
- the loop: the buzz repeats without a gap or a click at the joint, for as long as the program runs;
- pan following the position: the sound starts in the left ear, is centred when the sphere is in the middle of the
  window, ends in the right ear, and jumps back to the left when the sphere does;
- volume falling with distance: loudest when the sphere passes in front of the camera, quieter at both ends;
- pitch: slightly higher while the sphere comes towards the middle and slightly lower as it moves away (Doppler; small at
  this speed), and an instant jump back when it reappears on the left.

The same three lines run unchanged in Blitz3D's own editor, if you want to hear the original next to it.
