# Floppa

A client mod for SPT 4.x that puts a floppa in your hideout. He wanders around, bumps into you, and grants one passive blessing of your choice.

## Features

- Floppa wanders the hideout and has collision
- Look at him and press F to pick a blessing
  - Slow health regen
  - Slow thirst regen
  - Slow hunger regen
  - No blessing
- The blessing works in raid and also boosts the normal out of raid regen in the menu and hideout
- He grows over real time: Baby Floppa, Floppa, Elder Floppa
- Each profile raises its own floppa
- Each stage makes him bigger and the blessing stronger (1x, 1.5x, 2x)
- Pet him for a meow and a bit of XP every few minutes
- Feed him food or drinks from your stash right from the F menu
  - Pricier food gives more XP and moonshine is his favourite
  - He refuses vodka and whiskey
  - The food shows up in front of him while he eats it
- He says things in speech bubbles now and then
  - Edit `assets/lines.txt` to change what he says
- He makes a random noise now and then
- Settings and debug buttons in the F12 menu

## Install

Extract the release zip into your SPT folder so you end up with `BepInEx/plugins/Floppa/Floppa.dll` and the `assets` folder next to it.

## Building

Needs the .NET SDK. The project references the game from `C:\Games\SPT` by default.

```
dotnet build src -c Release -p:SptDir="D:\path\to\SPT"
```

Copy `src/bin/Release/netstandard2.1/Floppa.dll` and the `assets` folder into `BepInEx/plugins/Floppa/`.

## Blessing numbers

| | In raid at 1x | Out of raid |
|---|---|---|
| Slow health regen | 0.05 HP per second on each damaged limb | +25% of normal regen |
| Slow thirst regen | 0.03 hydration per second | +25% of normal regen |
| Slow hunger regen | 0.025 energy per second | +25% of normal regen |

All values scale with the stage and the "Blessing strength" setting.

## Changelog

See [CHANGELOG.md](CHANGELOG.md).

## License

Code is MIT, see [LICENSE](LICENSE). The model, textures and sounds belong to their creators.
