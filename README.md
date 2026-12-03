# Slay the Spire 2 mods

Each directory is a separate mod with its own README, build, and `install.sh`. Run `./install.sh` at the root to install all of them.

| Mod | Directory |
| --- | --- |
| Act Tooltip | [`act-tooltip`](act-tooltip) |
| Board Game | [`board-game`](board-game) |
| Byrd Swoop Counter | [`byrd-swoop-counter`](byrd-swoop-counter) |
| Hover Details | [`hover-details`](hover-details) |
| Ctrl+C | [`ctrl-c`](ctrl-c) |
| No Confirm | [`no-confirm`](no-confirm) |
| Run Checkpoints | [`run-checkpoints`](run-checkpoints) |
| Simple Drag | [`simple-drag`](simple-drag) |
| Tainted Numbers | [`tainted-numbers`](tainted-numbers) |
| Undo | [`undo`](undo) |
| Visible Eraser | [`visible-eraser`](visible-eraser) |

Game paths for every mod come from the root `Directory.Build.props`. Override them with `-p:GameDir=...` or `-p:GameDataDir=...`.
