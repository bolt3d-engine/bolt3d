# Fuse Alley

A bomb maze for 2 to 4 players, and the demo of Bolt's network game. Walk a maze of walls and crates, drop bombs that go off in a cross, break crates for power-ups, and be the last one standing: against three bots on one machine, or with friends on the same network, where one machine hosts and the others join by its address or by searching. The host runs the match and sends what happened every frame; the others send only their keys. The four mazes are `Data` lines in `src/mazes.bb`. No physics.

Run it from its own folder (the examples pane does). `samples/blitz/games/fuse-alley/README.md` tells the rules, how the network game works and the test modes.

## Keys

- Arrow keys or WASD: walk. Space: drop a bomb.
- Esc: pause in practice; in a network game, ask to leave.
- Menus: Up and Down choose, Enter selects, Esc goes back. The mouse works too.

## Commands to read about

- [HostNetGame](command:HostNetGame) and [JoinNetGame](command:JoinNetGame): hosting and joining. [CreateNetPlayer](command:CreateNetPlayer): this machine's player.
- [SendNetMsg](command:SendNetMsg), [RecvNetMsg](command:RecvNetMsg), [NetMsgType](command:NetMsgType), [NetMsgData](command:NetMsgData) and [NetMsgFrom](command:NetMsgFrom): the keys, the snapshots and the results.
- [CountHostIPs](command:CountHostIPs), [HostIP](command:HostIP) and [DottedIP](command:DottedIP): the addresses the lobby shows.
- `Data`, `Read` and `Restore` (the language page "Data"): the mazes.
- [LoadAnimImage](command:LoadAnimImage) and [DrawImage](command:DrawImage): every tile, bomb, flame and player is a frame of one sheet.
- [GuiPanel](command:GuiPanel), [GuiButton](command:GuiButton), [GuiTextField](command:GuiTextField) and [GuiTheme](command:GuiTheme): the menus and the lobby. [SetPref](command:SetPref): the name and volumes.

## Media

The characters, maze tiles, bombs and flames are Bomb Party (the complete set) by devurandom, Matt Hackett (Lost Decade Games) and Cem Kalyoncu, from [OpenGameArt.org](https://opengameart.org/content/bomb-party-the-complete-set), under CC-BY 3.0: "Original Bomb Party sprite sheet by Matt Hackett of Lost Decade Games, expanded by Cem Kalyoncu and /usr/share." The music (Pixel Sprinter by Zane Little Music, Happy Adventure by TinyWorlds) and the sounds (512 Sound Effects by Juhani Junkala) are CC0. The title, author and page of every work are in the game's own credits, `samples/blitz/games/fuse-alley/CREDITS.md`, and on its credits screen.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
