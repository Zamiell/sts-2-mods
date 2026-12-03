# Byrd Swoop Counter

A Slay the Spire 2 mod that shows your progress toward evolving Byrdpip on the Byrd Swoop card:

```text
Deal 14 damage.
(1/6 played)
```

The count is the Byrdpip relic's own counter, so it is shared by every Swoop you own and matches the number on the relic. Once you have played 6 Swoops (and can evolve Byrdpip at a rest site), the line disappears. Without Byrdpip, and on unowned cards such as those in the card library, the text is unchanged. The added line is in English.

## Build and install

Requires the .NET SDK with `net9.0` support and a local game installation.

```sh
dotnet build -c Release
./install.sh
```

Default Steam paths are supported on Windows, macOS, and WSL (using the Windows installation). Override a non-default location with `-p:GameDir="/path/to/Slay the Spire 2"` or `-p:GameDataDir="/path/to/data_sts2_platform"`.

Build output is in `dist/ByrdSwoopCounter/`. To install manually, copy `ByrdSwoopCounter.dll` and `ByrdSwoopCounter.json` into the game's `mods/ByrdSwoopCounter/` directory. On macOS, `mods/` is inside `SlayTheSpire2.app/Contents/MacOS/`.

Restart the game after installation. To uninstall, remove `mods/ByrdSwoopCounter/`.

## Development checks

With the .NET 9 runtime installed:

```sh
dotnet run --project tests/Compatibility -- \
  "/path/to/data_sts2_platform" \
  "dist/ByrdSwoopCounter/ByrdSwoopCounter.dll"
```

Compatibility checks verify patch installation against the installed game assemblies.
