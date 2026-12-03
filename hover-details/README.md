# Hover Details

A Slay the Spire 2 mod that shows how much damage Weak would prevent.

## Behavior

While aiming a card or potion that applies Weak (such as Neutralize or Weak Potion) at an enemy, a Weak tooltip appears on that enemy:

```text
Weak
Prevents 4 damage this turn: 16 down to 12.
```

- The numbers are the enemy's total intended attack damage against you, before block, without and with Weak. They are calculated with the game's own damage hooks, so Strength, multi-hit attacks, Paper Krane, Debilitate, and similar effects are included.
- If the enemy is not attacking, is already Weak, or has Artifact, the tooltip says that no damage is prevented and why.
- No tooltip is shown for enemies whose intent is hidden.
- A card counts as applying Weak when it targets a single enemy and its tooltips explain Weak (except Debilitate). Cards that apply Weak only on a condition, such as Nail or Hobbling Shot, show the preview even when the condition isn't met.
- The preview does not account for the card killing the enemy, or for the card's own effects applied before the Weak (for example, removing Artifact).

## Build and install

Requires a .NET SDK supporting `net9.0` and a local game installation.

```sh
dotnet build -c Release
./install.sh
```

Default Steam paths come from the repository-root `Directory.Build.props`. Override with `-p:GameDir="/path/to/Slay the Spire 2"` or `-p:GameDataDir="/path/to/data_sts2_platform"`.

Alternatively, copy `HoverDetails.dll` and `HoverDetails.json` from `dist/HoverDetails/` into the game's `mods/HoverDetails/` directory. On macOS, `mods/` is inside `SlayTheSpire2.app/Contents/MacOS/`.

Restart the game after installing. To uninstall, remove `mods/HoverDetails/`.

## Development checks

After building, check that the mod's private API bindings and Harmony patches work against your installed game (requires the .NET 9 runtime, matching the game's Harmony library):

```sh
dotnet run --project tests/Compatibility -- \
  "/path/to/game/data_sts2_platform" \
  "dist/HoverDetails/HoverDetails.dll"
```
