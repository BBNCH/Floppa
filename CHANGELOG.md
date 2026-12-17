# Changelog

## 1.1.1

### Changed
- Each profile now raises its own floppa
  - The old shared save goes to the first profile you load

### Fixed
- Blessings now really speed up out of raid regen (before only the shown rate changed)
- Sounds no longer go silent after the game resets its audio
- Sounds skip other mods' audio effects

## 1.1.0

### Added
- Feeding from the F menu
  - Lists the food and drinks in your stash, grouped and sorted by XP
  - Moonshine is his favourite and gives the most XP
  - Pricier food gives more XP and he refuses vodka and whiskey
  - The food appears in front of him and he eats it with a nom nom sound
  - 10 minute cooldown between meals
- Speech bubbles
  - He says a random line every 30 seconds to 2 minutes when you are near him
  - Reaction lines when you pet or feed him, with special ones for tushonka, cheap food and moonshine
  - Extra lines once he is an Elder Floppa
  - All lines live in `assets/lines.txt` and can be edited
- F12 settings for feeding, speech and sound volume

### Changed
- Floppa and Elder Floppa are smaller (about 72 cm and 1 m)
- He now spawns almost instantly when you enter the hideout
- He sits flush on the floor instead of floating slightly
- Random lines never talk over a pet or feeding reaction

### Fixed
- Sounds now play (they were silent before)

## 1.0.0

- First release
- Floppa wanders the hideout and has collision
- Pet him for a meow and a bit of XP
- Pick a blessing: slow health, thirst or hunger regen, or none
- Blessings work in raid and boost out of raid regen
- Grows from Baby Floppa to Floppa to Elder Floppa
