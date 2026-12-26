# Terrarium Fisher

<img src="src/icon.png" width="96" alt="">

A companion for Terraria. It fishes for you, puts your hotbar on any key you like, and has a wiki and a boss guide that work with the game closed.

![Fishing: a Reaver Shark is biting](docs/screenshot.png)

## Start

1. [Download Terrarium-Fisher.zip](https://github.com/luizeco1/Terrarium-Fisher/releases/latest/download/Terrarium-Fisher.zip), unzip it and open **Terrarium Fisher.exe**.
2. Start Terraria and enter your world. The app connects by itself in about ten seconds.

Updating from version 1? Put the new `Terrarium Fisher.exe` in your old folder and your totals carry over.

## Fishing

1. Choose **Everything**, or **Chosen items** and tick as many as you want.
2. In the game, close your inventory, hold your fishing pole and aim at the water.
3. Press **F6** to start. Press it again to stop.

Terraria has to stay the active window while fishing. If you switch away or open your inventory, the app waits and carries on when you're back.

- Letting an item go uses no bait, so **Chosen items** is the cheap way to hunt something rare. It can stop by itself once you have one of each.
- **Reset** clears this session's numbers, or the all-time totals too.
- Enemies are let go unless you turn on **Reel in enemies too**.
- It never reels in with a Truffle Worm, because that summons Duke Fishron.
- Without a High Test Fishing Line, one catch in seven snaps the line.
- It doesn't check for a full inventory.

## Hotkeys

![Hotkeys for a Rod of Discord, a second weapon and a potion](docs/hotkeys.png)

Give any of the ten hotbar slots its own key. A key can switch to the item, or use it once where your cursor points and switch back, which suits a Rod of Discord in a boss fight. Mouse side buttons work too.

The keys only exist while Terraria is in front and you're playing. In chat, menus, your inventory and other programs they do what they always did.

## Wiki

![The crafting tree of the Night's Edge](docs/wiki.png)

Like showing an item to the Guide, for all 6,156 items: how to get it, whether it needs Hardmode, and what it makes. Recipes grow as a tree: open a branch with **+**, drag to move around, and hold Ctrl with the wheel to zoom. Under it is a list of everything to gather. In a world, the **Carrying** filter shows just what you have on you.

## Bosses

![Moon Lord and everything he drops](docs/bosses.png)

Every boss in order, how to summon it, how to win, what to bring for your class, and everything it drops. What comes out of its Treasure Bag has a box of its own. Select any item to see how to get it.

## What it needs

- Windows 10 or 11
- The regular PC version of Terraria. It was built and tested with 1.4.6.2; older versions may not work, and tModLoader isn't supported.

Totals and choices are kept in `AutoFisher.save`, next to the app. On someone else's multiplayer server, check that automation is allowed.

## If something goes wrong

- **"Windows protected your PC"**: the app isn't signed by a registered publisher, so Windows warns about it. If you trust where you got it, choose **More info**, then **Run anyway**.
- **"F6 is already in use"**: another copy, or another program using F6, is open.
- **"Windows refused access"**: Terraria is running as administrator, so run this as administrator too, or start Terraria normally.
- For anything else, the **Activity** list on the Fishing tab shows what happened.

## How it works

The app reads the bobber and your hotbar from the running game's memory and sends ordinary clicks and number keys. It has read-only access, so it can't change the game or your save. Pictures and item descriptions come from the installed game. Nothing is sent over the internet; the wiki's link to terraria.wiki.gg opens in your browser.

Recipes, drops, shops and fishing conditions were taken from the game's own data. Whether an item needs Hardmode is worked out from those, and was checked against the community wiki. The boss tips and gear suggestions are written by hand, with the community wiki's class setups as a reference.

## Build it

`build.bat` makes the app and `dist\Terrarium-Fisher.zip` using the C# compiler that comes with Windows. `test.bat` runs the tests; its first lines list the longer checks.

| File | What's in it |
| --- | --- |
| `src/AutoFisher.cs` | Fishing decisions, reading the game, statistics |
| `src/Hotkeys.cs` | Hotkeys and switching slots |
| `src/Wiki.cs` | Items, recipes, sources and the boss guide's data |
| `src/Window.cs`, `src/*Tab.cs`, `src/Hub.cs`, `src/Window.xaml` | The window and its tabs |
| `src/CraftTree.cs` | The crafting tree |
| `src/Scenes.cs` | The pond |
| `src/Stages.cs`, `src/BossStage.cs`, `src/Art.cs` | The other animated scenes, put together from the game's pictures |
| `src/data.txt` | Facts from the game, made by `tools\extract.bat` |
| `src/bosses.txt`, `src/places.txt`, `src/hardmode.txt` | The hand-written guides |
| `src/icon.py` | Draws the icon (needs Python with Pillow) |
| `tests/` | A simulated fishing game, data checks and window checks |
