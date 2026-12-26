# Floe-Fling
Puffin slides down ramp and polar bear flings it with an oar

![Floe Fling title screen](docs/title.png)

Floe Fling is a small distance game for Windows 10 and 11 (64-bit). A puffin
belly-slides down a snow chute, a polar bear in a striped scarf swings a
driftwood oar, and the puffin flies, bounces and skips across the ice floes.
The score is how far it gets, in metres.

The art, characters, music and sounds were made for this game. The pictures are
drawn and the sounds are generated in code, so there are no asset files apart
from the program icon.

## How to play

One button does it all: **Space**, **Up**, **Z**, **X** or **left click**.

1. Press to send the puffin down the chute.
2. Press again to swing the oar. Right in front of the bear is a perfect swing.
   Early sends the puffin high, late sends it low and flat.
3. In the air, press to flap. You get 3 flaps, plus one for each sand eel you catch.

Ice bounces the puffin. Fast, low landings skip across open water, and steep or
slow ones end in a splash. Sleeping seals are very bouncy. Snow drifts stop the
puffin dead.

![The puffin in flight, near a sand eel](docs/flight.png)

| Medal | Distance |
| --- | --- |
| Bronze | 100 m |
| Silver | 200 m |
| Gold | 300 m |
| Aurora | 400 m |

| Key | What it does |
| --- | --- |
| P | Pause |
| R | Start a new throw |
| H or F1 | How to play |
| S / M | Sound effects / music on or off |
| F11 or Alt+Enter | Full screen on or off |
| Esc | Leave full screen, or go back to the title. On the title screen, quit |

The five longest throws and the sound settings are kept in
`%LOCALAPPDATA%\FloeFling\records.txt`.

## Build, test and publish

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
Run these from the top folder of the repo.

Run the game (Windows only):

```
dotnet run --project src/FloeFling
```

Run the tests (any system):

```
dotnet test tests/FloeFling.Core.Tests
```

Make one `FloeFling.exe` that needs nothing installed:

```
dotnet publish src/FloeFling -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

The exe comes out at about 10 MB in `publish/`. It isn't signed, so Windows may
show "Windows protected your PC" the first time. Click **More info**, then
**Run anyway**.

Save pictures of the game's screens without Windows (any system):

```
dotnet run --project tools/Snapshot -- snap 2
```

## What's where

| Folder | What it holds |
| --- | --- |
| `src/FloeFling` | The Windows program: window, drawing to screen, keys, mouse and sound output, using plain Win32 calls |
| `src/FloeFling.Core` | The game itself: physics, course, records, drawing and sound. Has no Windows code |
| `tests/FloeFling.Core.Tests` | 38 tests (MSTest and Moq) |
| `tools/Snapshot` | Plays one throw and saves pictures of it |
| `docs` | Screenshots and the player guide that ships with the exe |

The course is built from a fixed seed (`Course.DefaultSeed`), so it is the same
every time. The chute's slipperiness changes a little on each throw, so the
timing does too. Most of the numbers to tune are at the top of
`src/FloeFling.Core/Throw.cs`.

## Not checked yet

- The game has been built and tested on Linux only. There is no record of the
  exe being run on a real Windows PC, so the window, full screen, keys and sound
  output still need a try.
- The tests cover the game core, not the Windows program in `src/FloeFling`.

## Known issue

The in-game help and `docs/player-guide.txt` say Enter works as the main button.
Enter starts the game, resumes it and begins the next throw, but it doesn't send
the puffin, swing or flap. Use one of the keys above for those.
