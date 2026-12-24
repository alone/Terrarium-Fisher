# Terrarium Fisher

<img src="src/icon.png" width="96" alt="">

Fishes for you in Terraria. It notices when something bites, reels it in and casts again, and it can hold out for one item while letting everything else go.

![The app while a Reaver Shark is biting](docs/screenshot.png)

## Use it

1. Unzip `Terrarium-Fisher.zip` and open **Terrarium Fisher.exe**.
2. Start Terraria and enter your world. The app connects by itself in about ten seconds.
3. Choose **Everything**, or **One item** and pick it from the list.
4. In the game, close your inventory, hold your fishing pole and aim at the water.
5. Press **F6** to start. Press it again to stop.

Terraria has to stay the active window while fishing. If you switch away or open your inventory, the app waits and carries on when you're back.

## What it needs

- Windows 10 or 11
- The regular PC version of Terraria. It was built and tested with 1.4.6.2; older versions may not work, and tModLoader isn't supported.

## Good to know

- Letting an item go uses no bait, so **One item** is the cheap way to hunt something rare.
- Enemies are let go unless you turn on **Reel in enemies too**.
- It never reels in with a Truffle Worm, because that summons Duke Fishron.
- Without a High Test Fishing Line, one catch in seven snaps the line.
- It doesn't check for a full inventory.
- Totals and choices are kept in `AutoFisher.save`, next to the app.
- On someone else's multiplayer server, check that automation is allowed.

## If something goes wrong

- **"Windows protected your PC"**: the app isn't signed by a registered publisher, so Windows warns about it. If you trust where you got it, choose **More info**, then **Run anyway**.
- **"F6 is already in use"**: another copy, or another program using F6, is open.
- **"Windows refused access"**: Terraria is running as administrator, so run this as administrator too, or start Terraria normally.
- For anything else, the **Activity** tab shows what happened.

## How it works

The app reads the bobber's state from the running game's memory and sends ordinary left clicks. It has read-only access, so it can't change the game or your save. The item list and pictures come from the installed game, and nothing is sent over the internet.

## Build it

`build.bat` makes the app and `dist\Terrarium-Fisher.zip` using the C# compiler that comes with Windows. `test.bat` runs the tests. `test.bat live` also checks the window against a running Terraria, without clicking anything.

| File | What's in it |
| --- | --- |
| `src/AutoFisher.cs` | Fishing decisions, reading the game, statistics |
| `src/Window.cs`, `src/Window.xaml` | The window and the animated pond |
| `src/icon.py` | Draws the icon (needs Python with Pillow) |
| `tests/Tests.cs` | A simulated fishing game and the window checks |
