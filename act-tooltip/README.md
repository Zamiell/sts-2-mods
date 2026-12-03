# Act Tooltip

A Slay the Spire 2 mod that prepends the current act number and name to the boss tooltip at the top of the screen:

```text
Waterfall Giant
Act 1: Underdocks

At the end of the act, you will
fight Waterfall Giant.
```

The act label is bold gold and the act name is blue, matching the game's own text colors.

Preserves the original boss text, including double-boss tooltips. The act label and name use the game's current language and update as you progress. Other tooltips are unchanged.

## Build and install

Requires the .NET SDK with `net9.0` support and a local game installation.

```sh
dotnet build -c Release
./install.sh
```

Default Steam paths are supported on Windows, macOS, and WSL (using the Windows installation). Override a non-default location with `-p:GameDir="/path/to/Slay the Spire 2"` or `-p:GameDataDir="/path/to/data_sts2_platform"`.

Build output is in `dist/ActTooltip/`. To install manually, copy `ActTooltip.dll` and `ActTooltip.json` into the game's `mods/ActTooltip/` directory. On macOS, `mods/` is inside `SlayTheSpire2.app/Contents/MacOS/`.

Restart the game after installation. To uninstall, remove `mods/ActTooltip/`.

## Development checks

With the .NET 9 runtime installed (matching the game's Harmony library):

```sh
dotnet run --project tests/Behavior
dotnet run --project tests/Compatibility -- \
  "/path/to/data_sts2_platform" \
  "dist/ActTooltip/ActTooltip.dll"
```

Behavior checks use small game stubs. The compatibility check verifies private bindings and Harmony patch installation against the real game assemblies. Visual layout still needs an in-game check.
