# Tutorial 7: your game as an app

This tutorial makes a small game, Star Catch, and turns it into an app that a friend can play without Bolt. The game takes three short steps; the rest is the export. You can export on a Mac, on Windows or on Linux: the app is for the system you export on.

## Step 1: a basket and a star

```bb
basketX = 400
starX = Rand(20,780)
starY# = 0
speed# = 2
score = 0
missed = 0
```

These are all the game knows: where the basket is across the screen, where the star is, how fast it falls, how many stars were caught and how many were missed. `starY#` and `speed#` are floats, because the star falls by fractions of a pixel as it speeds up. `Rand(20,780)` picks the star's place across the window.

## Step 2: moving and catching

```bb
	If KeyDown(203) Then basketX = basketX - 6
	If KeyDown(205) Then basketX = basketX + 6
	If MouseXSpeed() <> 0 Then basketX = MouseX()

	If missed < 3
		starY = starY + speed
		If starY > 560 And Abs(starX - basketX) < 45
			score = score + 1
			speed = speed + 0.2
			starX = Rand(20,780)
			starY = 0
		ElseIf starY > 600
			missed = missed + 1
			starX = Rand(20,780)
			starY = 0
		EndIf
	EndIf
```

The arrow keys (203 and 205) move the basket, and so does the mouse when it moves. Each frame the star falls by `speed`. When it reaches the basket's height and is less than 45 pixels from its middle, it is caught: one more point, a little faster, and a new star at the top. When it falls out of the window, it is missed.

## Step 3: the end and the picture

```bb
	ElseIf KeyHit(57)
		score = 0
		missed = 0
		speed = 2
	EndIf
```

After three missed stars the game stops, and Space (key 57) plays again. Drawing is as in [Tutorial 2](02-drawing.md): clear, an oval for the star, a rectangle for the basket, a line of text, then `Flip`. The whole program is at the end of this page. Run it and catch a few stars.

## Step 4: your own copy

The game in the examples pane is one of Bolt's own, and those cannot be changed or exported. Open it, press **Save a copy to edit** above the editor and choose a place, such as a folder `Games` in your Documents. The copy is a folder `07-your-game-as-an-app` with `main.bb` and `icon.png`, and it is yours.

## Step 5: the export window

With the copy open, choose **File > Export…**. The window shows the program and the files to pack: one file, `icon.png`.

- Type **Star Catch** as the name. The first name comes from the folder, which is not a good name for a game.
- Leave the version at 1.0.
- Type `icon.png` as the icon, or press **Choose…** and pick it. It is the picture the app has in Finder and the Dock, or in Explorer and the taskbar.
- Leave **Native app** chosen. If the window says that the tools for it are not found (Xcode's command line tools on a Mac, Visual Studio's C++ tools on Windows, a C compiler and zlib's development files on Linux), either install them as the [export guide](../guides/export.md) says and open the window again, or choose **App with .NET inside**.

If the button reads **Download**, Bolt needs its export tools first. The window says what it will fetch, a few hundred megabytes, once. Press it and wait; when the download ends, the window opens again with **Export**.

## Step 6: export and play

Press **Export**. The output pane shows the steps, and after about ten seconds the editor says where the app is: `export/macos-arm64/Star Catch.app` beside your program, on Windows the folder `export\windows-x64\Star Catch`, or on Linux the folder `export/linux-x64/Star Catch`. Press **Show in Finder** (**Show in Explorer**) and open it: on Windows, open `Star Catch.exe` in that folder. It is your game in a window of its own, with your icon, and Bolt is not needed to play it.

Look in the program's folder too: there is now an `export.json`, with the name and icon you chose. Exporting again uses it. Its `id` names the folder where the game would keep its saves on a player's computer, so leave it as it is once you have given the game away.

## Step 7: give it to a friend

Right-click the app in Finder and choose **Compress** to get a zip file to send. Your friend's Mac stops the app the first time it is opened, because it is not signed by Apple: they open **System Settings > Privacy & Security** and choose **Open Anyway**. On Windows, right-click the `Star Catch` folder and choose **Compress to ZIP file**; your friend unzips it and opens `Star Catch.exe`, and if Windows says "Windows protected your PC", they choose **More info** and **Run anyway**. The [export guide](../guides/export.md) explains signing, saves and what goes into an app.

## The whole program

```bb run
; Tutorial 7: your game as an app. Written for this project (Apache 2.0 licence, like the rest of the repository).
; Catch the falling stars with the basket: arrow keys or the mouse. Three missed stars end the game. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Star Catch"
SeedRnd MilliSecs()

basketX = 400
starX = Rand(20,780)
starY# = 0
speed# = 2
score = 0
missed = 0

While Not KeyHit(1)
	; the basket follows the arrow keys, or the mouse when it moves
	If KeyDown(203) Then basketX = basketX - 6
	If KeyDown(205) Then basketX = basketX + 6
	If MouseXSpeed() <> 0 Then basketX = MouseX()
	If basketX < 40 Then basketX = 40
	If basketX > 760 Then basketX = 760

	If missed < 3
		starY = starY + speed
		If starY > 560 And Abs(starX - basketX) < 45
			score = score + 1
			speed = speed + 0.2
			starX = Rand(20,780)
			starY = 0
		ElseIf starY > 600
			missed = missed + 1
			starX = Rand(20,780)
			starY = 0
		EndIf
	ElseIf KeyHit(57)
		score = 0
		missed = 0
		speed = 2
	EndIf

	Cls
	Color 250,220,60
	If missed < 3 Then Oval starX - 10,starY - 10,20,20
	Color 160,100,50
	Rect basketX - 40,570,80,20
	Color 255,255,255
	Text 10,10,"Stars: " + score + "   Missed: " + missed + " of 3"
	If missed = 3 Then Text 400,280,"Game over. Space plays again, Esc quits.",True,True
	Flip
Wend
End
```

The finished program is also in the examples pane: [07-your-game-as-an-app.bb](example:tutorials/07-your-game-as-an-app/main.bb).

## Try next

- Change the icon: draw your own 512 by 512 PNG, save it over `icon.png` and export again.
- Give the game a version 1.1 after a change, so players can tell the two apart.
- Make the app with .NET inside, and compare the two apps' sizes in Finder or Explorer.
