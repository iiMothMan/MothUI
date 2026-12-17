# MothUI

Source code of MothUI.dll, from my 7 Days to Die mod [MothUI - Definitive Customizable UI](https://www.nexusmods.com/7daystodie/mods/13689) (version 0.15.2, for V3.5). Download the mod itself from Nexus; this is only its code.

## Build

You need Windows, the .NET SDK and 7 Days to Die V3.5 (with its own `Mods\0_TFP_Harmony`).

1. Get the Gears mod by Laydor from Nexus Mods and copy its `GearsAPI.dll` into the `deps` folder.
2. In the `src` folder, run (with your own game folder):

```
dotnet build -c Release "-p:GamePath=C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die"
```

`MothUI.dll` is written to the `build` folder. Every other reference comes from the game.

## What it does that a scanner may notice

- Patches the game's UI code at runtime with Harmony, the game's own modding library.
- `mothshots`, a console command, saves screenshots of the game's screens in the game's user data folder.
- Reads and writes its own settings and HUD layout files; shared layouts are Base64 text.
- Uses UnityWebRequest only to load sound files.

## Rights

Copyright iiMothMan. The code is public to be read and reviewed; no licence to reuse it is given.
