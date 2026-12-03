# No Confirm

A Slay the Spire 2 mod that removes the confirm button click when picking cards from your hand. Once you pick the required number of cards, the choice goes through immediately.

Affects fixed-count hand choices, for example:

- Survivor and other "discard N" cards
- Armaments and other in-combat "upgrade a card" choices
- Any other effect that has you choose exactly N cards from your hand

Selections where you can choose "any number" of cards (Gambling Chip, Gambler's Brew, etc.) still use the confirm button, since the game can't know when you're done. Grid screens (e.g. Headbutt) already skip confirmation in the base game.

## Build and install

Requires the .NET SDK with `net9.0` support and a local game installation.

```sh
dotnet build -c Release
./install.sh
```

Default Steam paths are supported on Windows, macOS, and WSL (using the Windows installation). Override a non-default location with `-p:GameDir="/path/to/Slay the Spire 2"` or `-p:GameDataDir="/path/to/data_sts2_platform"`.

Build output is in `dist/NoConfirm/`. To install manually, copy `NoConfirm.dll` and `NoConfirm.json` into the game's `mods/NoConfirm/` directory. On macOS, `mods/` is inside `SlayTheSpire2.app/Contents/MacOS/`.

Restart the game after installation. To uninstall, remove `mods/NoConfirm/`.

## Development checks

With the .NET 9 runtime installed (matching the game's Harmony library):

```sh
dotnet run --project tests/Behavior
dotnet run --project tests/Compatibility -- \
  "/path/to/data_sts2_platform" \
  "dist/NoConfirm/NoConfirm.dll"
```

Behavior checks use small game stubs. The compatibility check verifies private bindings and Harmony patch installation against the real game assemblies.
