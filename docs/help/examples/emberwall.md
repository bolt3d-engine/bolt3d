# Emberwall: Siege of the Witch King

A tower-defence game in ten battles. You are the fire mage on the tower above the castle gate, and the Witch King's army comes across the field: goblins, battering rams, trolls, ladder crews and bomb carriers, and at the end the Witch King himself. You aim every spell yourself, while archers, pikemen and catapults hired for the wall fight beside you. Between battles you spend gold on the wall, the gate and your defenders, and skill points on your spells. Every enemy is a physics body: boulders roll on and bowl goblins over, gusts throw them about, ladders fall when struck, and battlements break off as the wall is hurt.

Run it from its own folder (the examples pane does). Progress is saved in `save.dat` beside the program, and the settings in `settings.cfg`; delete `save.dat` to start again. `samples/blitz/games/emberwall/README.md` lists the spells, the defenders and the enemies.

## Keys

- Left click: cast the chosen spell where you point. Right click: hurl a boulder.
- 1 to 4, the mouse wheel, Q, E or Tab: choose a spell.
- Enter: start the battle from the shop.
- Esc or P: pause.
- The menus use the mouse.

## Commands to read about

- [EntityBody](command:EntityBody): every enemy, boulder, stone, ladder and battlement is a body.
- [PushEntity](command:PushEntity): explosions and gusts throw enemies about.
- [CollisionForce](command:CollisionForce): how hard a body was hit.
- [UpdateWorld](command:UpdateWorld): one step of physics each frame.

## Media

The music, sounds, textures and title font come from [OpenGameArt.org](https://opengameart.org/), under CC0, CC-BY 3.0, CC-BY 4.0 and CC-BY-SA 3.0. The title, author, licence and page of every work are in the game's own credits, `samples/blitz/games/emberwall/CREDITS.md`, and on its credits screen. The models and particle effects are drawn by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
