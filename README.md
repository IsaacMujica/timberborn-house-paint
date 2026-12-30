# Beaver House Paint

Beaver House Paint is a Timberborn mod that lets beavers make paint and paint their homes with it, for Folktails and Iron Teeth.

[Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3865901997) · [mod.io page](https://mod.io/g/timberborn/m/beaver-house-paint) · [All my Timberborn mods](https://github.com/IsaacMujica/timberborn-mods)

![A Folktails street in six colours](pictures/01-folktails-street.jpg)

## What it does for players

- Beavers paint their homes in the favourite colour of the one who has lived there longest, or in the one you pick.
- Make paint from berries, corn, scrap metal and more, six colours for each faction.
- Let beavers paint for fun in a studio. Some walk home covered in it.
- Hang their pictures in a gallery, or fill a museum for the whole town.

![An Iron Teeth street in six colours](pictures/02-iron-teeth-street.jpg)

## Requirements

- Timberborn 1.1.2.9 or newer
- [Package Beaver](https://steamcommunity.com/sharedfiles/filedetails/?id=3865357342) 0.7.0.0 or newer
- Optional: [Mod Settings](https://steamcommunity.com/sharedfiles/filedetails/?id=3283831040) 1.1.1 or newer, to change the settings
- Optional: [Moddable Tool Groups](https://steamcommunity.com/sharedfiles/filedetails/?id=3612110827), for a brush that sets the paint of many houses at once

## The buildings

| Building | Faction | Size | Workers | Power | Cost | Science |
|---|---|---|---|---|---|---|
| Dye House | Folktails | 2 × 2 × 2 | 1 |  | 15 logs, 10 planks, 10 gears | 300 |
| Paint Mill | Iron Teeth | 2 × 3 × 3 | 1 | 100 hp | 30 planks, 15 gears, 10 metal parts | 300 |
| Painted Hall | Folktails | 6 × 5 × 4 |  |  | 120 planks, 60 treated planks, 20 metal blocks | 4,000 |
| Painter's Hut | Both | 2 × 2 × 2 | 2 |  | 15 logs, 10 planks | 100 |
| Panel Vault | Iron Teeth | 6 × 4 × 4 |  | 150 hp | 80 planks, 60 gears, 40 metal blocks | 4,000 |
| Picture Walk | Folktails | 5 × 3 × 2 |  |  | 40 logs, 30 planks, 10 treated planks | 800 |
| Rolling Gallery | Iron Teeth | 4 × 3 × 2 |  | 50 hp | 50 planks, 20 gears, 20 metal parts | 800 |
| Splatter Wheel | Iron Teeth | 3 × 3 × 3 |  | 100 hp | 30 planks, 15 gears, 10 metal parts | 350 |
| Tail Studio | Folktails | 3 × 3 × 2 |  |  | 20 logs, 15 planks, 5 gears | 350 |
| Workshop Floor | Both | 1 × 1 × 1 |  |  | 1 plank | 60 |

![A Tail Studio with its parts, and a Picture Walk](pictures/04-tail-studio.jpg)

### The museums
The Painted Hall and the Panel Vault show twelve pictures each, for 20 visitors, and keep six spare ones. One picture is enough to open. While all three kinds hang, a visit also fills a second need. The drum of the Panel Vault turns the panels past the benches; without power it closes. See [src/WholeCollection.cs](src/WholeCollection.cs).

![A Painted Hall with visitors](pictures/07-painted-hall.jpg)

![A Panel Vault with visitors](pictures/08-panel-vault.jpg)

### Parts to attach
They stand beside a studio or gallery, two of a kind at most. They hold nothing themselves: the main building fills them.

| Part | Goes on | What it adds | Cost | Science |
|---|---|---|---|---|
| Bucket Shower | Tail Studio | One more visitor at a time can wash | 10 logs, 5 planks | 60 |
| Paint Drums | Splatter Wheel | 10 more barrels of each colour | 10 planks, 5 metal parts | 120 |
| Paint Shelf | Tail Studio | 10 more barrels of each colour | 10 logs, 20 planks | 120 |
| Panel Rack | Splatter Wheel or Rolling Gallery | 6 more panels | 15 planks, 2 gears | 120 |
| Picture Rack | Tail Studio or Picture Walk | 6 more pictures | 10 logs, 15 planks | 120 |
| Side Panel | Rolling Gallery | One more frame | 15 planks, 3 gears, 3 metal parts | 250 |
| Garden Picture | Picture Walk | One more frame | 10 logs, 10 planks, 5 treated planks | 250 |
| Spray Shower | Splatter Wheel | One more visitor at a time can wash | 10 planks, 2 metal parts | 60 |

![A Splatter Wheel with its parts, and a Rolling Gallery](pictures/05-splatter-wheel.jpg)

## The paints

Each recipe makes 4 barrels. A house takes 1 barrel for every 2 beds. Paint is stored in tanks and doesn't wear off.

### Folktails: Dye House
Three hours, with logs as fuel.

| Paint | Made from |
|---|---|
| Berry blue paint | 4 berries, 1 catalyst, 1 pine resin, 2 water |
| Carrot orange paint | 4 carrots, 1 extract, 1 pine resin, 2 water |
| Chestnut brown paint | 3 chestnuts, 1 pine resin, 2 water |
| Dandelion yellow paint | 4 dandelions, 1 extract, 1 pine resin, 2 water |
| Earth ochre paint | 2 dirt, 1 pine resin, 2 water |
| Rust red paint | 2 scrap metal, 1 pine resin, 2 water |

### Iron Teeth: Paint Mill
Two hours, with power.

| Paint | Made from |
|---|---|
| Algae green paint | 4 algae, 2 extract, 1 canola oil |
| Coffee brown paint | 3 coffee beans, 1 canola oil |
| Corn yellow paint | 4 corn, 1 extract, 1 canola oil |
| Earth ochre paint | 2 dirt, 1 canola oil |
| Eggplant purple paint | 4 eggplants, 1 extract, 1 canola oil |
| Rust red paint | 2 scrap metal, 1 canola oil |

Both workshops also make pictures for the galleries, two at a time, from two paints and two sheets of paper (Folktails) or two planks (Iron Teeth). A studio makes one from every eight visits.

## How it works

### Who picks the colour
Every beaver has a favourite colour for life. The one who has lived longest in a house decides. When that beaver moves out, the next one may have it repainted. If you pick a colour in the house's window, the beavers can't change it. A Painter's Hut sets one choice for its whole district.

![Choosing a colour in the window of a house](pictures/06-choose-a-colour.jpg)

### Painting
A painter fetches up to 4 barrels, walks to a waiting house and paints at its door, about an hour for each barrel.

![A painter at a finished house](pictures/03-painter.jpg)

### Only the walls change
A finished house is one mesh, and its materials are melted into one shared picture. The mod finds the corners of that mesh that belong to a wall material and gives them the new colour. Each house model and colour needs one copy of the mesh, which all such houses share. See [src/WallFinder.cs](src/WallFinder.cs).

### Wellbeing

| Need | Wellbeing | Fades per day |
|---|---|---|
| Tail Studio or Splatter Wheel | 1 | 15% |
| Picture Walk or Rolling Gallery | 2 | 10% |
| Painted Hall or Panel Vault | 2 | 10% |
| The same, while all three kinds of pictures hang | 2 | 10% |
| Painted home | 1 | 40% |

A picture hangs for 5 days, in a museum for 20. Each faction has 15 different ones.

### What it changes in the game
There are no patches. Paint on beavers, their favourite colours and their hats go through Package Beaver.

### What it saves
The paint of each house and who chose it, the district's choice, the jobs of painters, and the paint and pictures in studios and galleries.

## Settings

With Mod Settings installed:

| Setting | At first |
|---|---|
| Show paint and let painters work (when off, your choices are kept) | On |
| Residents choose the paint of their house | On |
| Painting leaves paint on hands and tails | On |
| A painted home gives wellbeing | On |
| Realistic mode: painted things need paint of their colour to be built | Off |

## Works with other mods

- **[Better Toolbar](https://steamcommunity.com/sharedfiles/filedetails/?id=3860876701)** 0.6.8 or newer: supported. The buildings keep their own toolbar group.
- **[More Leisure & Decor](https://steamcommunity.com/sharedfiles/filedetails/?id=3860155030)** and **[More Houses & Decor](https://steamcommunity.com/sharedfiles/filedetails/?id=3864797175)**: realistic mode covers their painted buildings too.

### For modders
A new house can be painted without any code when a wall uses one of these materials: `PlasteredWood_White`, `Plaster_White`, `BaseWood_White` or `IrregularPlanks_White` for Folktails, and `PlasteredWood_Orange`, `Plaster_Orange` or `Plaster_White` for Iron Teeth. The first one that the house has counts as its wall.

## Removing the mod

Save once with the mod installed, then remove it. In that save, houses have their own colour again, and a stock building is written in the place of each paint building. If you put the mod back before you save again, everything returns. The list is in [removal/standins.txt](removal/standins.txt). Keep a copy of your save.

## Build it yourself

You need the .NET SDK and your own copy of Timberborn, and Package Beaver from the Workshop. Their files are not included here. The projects target .NET Standard 2.1. Point them at the Steam library that holds the game:

```
dotnet build HousePaint.csproj -c Release -o out -p:SteamLibrary="C:/Program Files (x86)/Steam" -p:BeaverKit="<full path of BeaverKit.dll>"
dotnet build stubs/ModSettings.Core.csproj -c Release -o out/stub -p:SteamLibrary="C:/Program Files (x86)/Steam"
dotnet build optional/HousePaint.ModSettings.csproj -c Release -o out/settings -p:SteamLibrary="C:/Program Files (x86)/Steam" -p:ModSettingsDirectory="<full path>/out/stub" -p:HousePaintAssembly="<full path>/out/HousePaint.dll"
dotnet build removal/SafeRemoval.csproj -c Release -o out/removal -p:SteamLibrary="C:/Program Files (x86)/Steam" -p:AssemblyName=HousePaint.SafeRemoval -p:StandInMap=standins.txt
```

Copy the `HousePaint` folder to `Documents/Timberborn/Mods` and put these into it: `HousePaint.dll`, `HousePaint.SafeRemoval.dll`, and `HousePaint.ModSettings.dll` renamed to `HousePaint.ModSettings.bin`. Without that last file the mod works, but it has no settings page. `stubs` holds only the signatures that the settings page calls, so that you can build without Mod Settings.

The game's `Timberborn.CharacterModelSystem.dll` is read from the game too. `stubs` has a stand-in for it, for places where it is missing.

## Report a problem

Post in the Discussions tab of the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3865901997) and attach your full log:

1. Close the game right after the problem happens, because the log is replaced each time the game starts.
2. Press Win+R, paste `%USERPROFILE%\AppData\LocalLow\Mechanistry\Timberborn` and press Enter.
3. Take `Player.log`, or `Player-prev.log` if you already restarted the game.
4. If the game showed an error window, also take the newest zip from `Documents\Timberborn\Error reports`.
5. Upload the files to a file host and paste the link in your post, with what you were doing and your mod list.

## About

- Version described: 0.8.0.1. The version history is in the Workshop page's Change Notes.
- Made with the help of AI: AI tools were used to write, test and document this mod.
- Licence: [MIT](LICENSE). You may reuse and change this code if you keep the copyright notice. It covers this repository only, not the game or other mods.
- This is a fan-made mod. It is not made or endorsed by Mechanistry.
