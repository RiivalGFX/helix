# Helix

A small Windows tray app for breeders on ARK: Survival Ascended servers that run the TBS mod.
Press a key while a cryopod's stats are on your screen, and Helix tells you what that dino is worth
to your breeding line: your new male, one for the females, or one for the fridge.

![The card Helix shows after a scan](docs/card.png)

## What it does to the game

Nothing. Helix takes a picture of your screen when you press the scan key, the way a screenshot
does, and reads the cryopod panel out of that picture.

- It never opens the game's process and never reads its memory.
- It never injects anything and never draws inside the game.
- It never presses a key or clicks for you. Every in-game action is yours.
- It never uses the network. Your lines stay on your PC, in `%LOCALAPPDATA%\Helix`.

You don't have to take that on trust. The whole program is the C# in `src/`, about twenty files.

- Search it for `DllImport` to see every Windows call it makes. There are five. The app uses
  three: `RegisterHotKey` and `UnregisterHotKey` (the two keys) and `SetProcessDPIAware` (so the
  picture is in real pixels). The self-test uses two more: `EnumDisplaySettings` (the screen's
  real size) and `GetWindowLong` (the style of Helix's own card window).
- Search it for `Process.` to see the one program it starts: Explorer, when you ask Settings to
  open your data folder.
- Search it for `System.Net` and you will find nothing.

## Where it works

- Windows 10 or 11, with a text-reading (OCR) language installed. English Windows has one.
  So far it has been built and tested on one Windows 10 PC at 1920 x 1080.
- Servers with the TBS mod. Its pod screen shows W, T and M boxes beside every stat, and those
  boxes are what Helix reads. A server without the mod does not show them, so the scan cannot
  read its pods.

## Build it

Nothing to install. Helix compiles with the C# compiler that is part of Windows.

1. Download this repository (Code, then Download ZIP) and unpack it.
2. In that folder, run:

       powershell -ExecutionPolicy Bypass -File build.ps1

That writes `bin\Helix.exe` and runs the self-test: about 960 checks, many of them against the
seven real pod pictures in `samples/` (player and tribe names painted out). If a check fails the
build says which one; the exe is still written, so read the report before you use it.

## Use it

1. Start `bin\Helix.exe`. It sits by the clock.
2. In the game, bring up a cryopod's stat panel and press the scan key (Ctrl+Alt+B until you
   change it in Settings). A card shows at the top of the screen for 8 seconds.
3. Press the save key (Ctrl+Alt+S) while the card is up to save the dino to its line.
4. Right-click the tray icon for Lines, Chambers, Guide, Getting started and Settings.

A first start opens a short welcome. The Guide's first topic has the same steps in full, and the
rest of the Guide covers breeding, mutations and the TBS breeding tools. Every line in it says
where it comes from: a base ARK rule, a TBS post, something not confirmed, or advice.

## Who made it

Helix is a fan-made tool by a TBS player. It is not made, endorsed or supported by TBS staff,
Studio Wildcard or Snail Games. Your server's rules decide what is allowed there, so ask its
staff if you are not sure.

## License

MIT. See `LICENSE`.
