# Emberwall: Siege of the Witch King

A tower-defence game in ten battles. You are the fire mage on the tower above the castle gate, and the Witch King's army comes across the field: goblins, battering rams, trolls, ladder crews and bomb carriers, and at the end the Witch King himself. You aim every spell yourself, while archers, pikemen and catapults hired for the wall fight beside you. Between battles you spend gold on the wall, the gate and your defenders, and skill points on your spells. Every enemy is a physics body: boulders roll on and bowl goblins over, gusts throw them about, ladders fall when struck, and battlements break off as the wall is hurt.

Run it from its own folder (the examples pane does). Progress is saved in `save.dat` beside the program, and the settings are Bolt's preferences (the file `.prefs`); delete `save.dat` to start again. `samples/blitz/games/emberwall/README.md` lists the spells, the defenders and the enemies.

## Keys

- Left click: cast the chosen spell where you point. Right click: hurl a boulder.
- 1 to 4, the mouse wheel, Q, E or Tab: choose a spell.
- Enter: start the battle from the shop.
- Esc or P: pause. Esc also goes back from a menu.
- The menus work with the mouse or the keys: the arrows or Tab move between the buttons, Enter or Space presses.

## Commands to read about

- [EntityBody](command:EntityBody): every enemy, boulder, stone, ladder and battlement is a body.
- [PushEntity](command:PushEntity): explosions and gusts throw enemies about.
- [CollisionForce](command:CollisionForce): how hard a body was hit.
- [UpdateWorld](command:UpdateWorld): one step of physics each frame.
- [GuiButton](command:GuiButton) and [GuiTheme](command:GuiTheme): the menus, the shop's buttons and their look, from `theme.txt` beside the program.
- [SetPref](command:SetPref): the settings, kept for the next start.
- [Tweak](command:Tweak): the mana, the spells' costs and the enemies' speed and growth, tunable without editing the code. Press F1 in the game to change them in a panel while it runs.

## Media

The music, sounds, textures and title font come from [OpenGameArt.org](https://opengameart.org/), under CC0, CC-BY 3.0, CC-BY 4.0 and CC-BY-SA 3.0. The title, author, licence and page of every work are in the game's own credits, `samples/blitz/games/emberwall/CREDITS.md`, and on its credits screen. The models and particle effects are drawn by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
