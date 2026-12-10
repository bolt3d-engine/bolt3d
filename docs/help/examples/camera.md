# Cameras: fog, zoom, a second view

An avenue of columns that runs away from the camera. Fog hides the far end, the zoom narrows and widens the view, a second camera looks down from above into a window of its own in the corner of the screen, and a ball runs along the avenue with a label that follows it on the screen.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- F: fog on and off. Left and Right: the distance where the fog ends.
- Up and Down: zoom.
- V: the corner camera on and off.
- Esc: quit.

## Commands to read about

- [CameraFogMode](command:CameraFogMode): switches fog on and off; [CameraFogRange](command:CameraFogRange) and [CameraFogColor](command:CameraFogColor) shape it.
- [CameraZoom](command:CameraZoom): narrows or widens the view.
- [CameraRange](command:CameraRange): the nearest and the farthest distance drawn.
- [CameraViewport](command:CameraViewport): the part of the screen a camera draws into.
- [CameraClsColor](command:CameraClsColor): the colour the camera clears to.
- [CameraProject](command:CameraProject): finds where a world point appears on the screen; [ProjectedX](command:ProjectedX) and [ProjectedY](command:ProjectedY) read it.
