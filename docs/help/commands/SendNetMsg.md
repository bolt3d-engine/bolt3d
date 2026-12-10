Sends a message from one network player to another, or to all players.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'SendNetMsg' is not implemented yet", and the editor marks the call.

## Parameters

- `type`: a number that tells the receiver what kind of message it is.
- `msg$`: the text of the message.
- `from_player`: the handle of the sending player.
- `to_player`: the handle of the receiving player; 0 sends to everyone.
- `reliable`: 1 makes sure the message arrives; 0 may lose it.
