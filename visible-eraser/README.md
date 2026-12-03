# Visible Eraser

A Slay the Spire 2 mod that shows what the map eraser will erase.

## Behavior

- While erasing map drawings with the mouse (holding middle click, or with the eraser button selected), a circle follows the cursor showing the area the eraser covers.
- The eraser is twice its vanilla size.
- The circle is hidden when drawing, when not erasing, and when using a controller or keyboard navigation.

The eraser's edge is slightly soft: the inner ~75% of the circle is erased fully, and the outer rim partially.

### Multiplayer and saves

The larger eraser size is applied to every eraser stroke this client renders, including strokes from other players and strokes loaded from saves. Strokes made before installing the mod are shown at double width too. Players without the mod see eraser strokes at vanilla size, so they will see less erased than you do.

## Build and install

Requires a .NET SDK supporting `net9.0` and a local game installation.

```sh
dotnet build -c Release
./install.sh
```

Default Steam paths are supported on Windows, macOS, and WSL. Override with `-p:GameDir="/path/to/Slay the Spire 2"` or `-p:GameDataDir="/path/to/data_sts2_platform"`.

Alternatively, copy `VisibleEraser.dll` and `VisibleEraser.json` from `dist/VisibleEraser/` into the game's `mods/VisibleEraser/` directory. On macOS, `mods/` is inside `SlayTheSpire2.app/Contents/MacOS/`.

Restart the game after installing. To uninstall, remove `mods/VisibleEraser/`.

## Development checks

After building, check that the mod's private API bindings and Harmony patches work against your installed game (requires the .NET 9 runtime, matching the game's Harmony library):

```sh
dotnet run --project tests/Compatibility -- \
  "/path/to/game/data_sts2_platform" \
  "dist/VisibleEraser/VisibleEraser.dll"
```
