# WotR Service Bar

[简体中文](README.md) | English

[Changelog](CHANGELOG.md) · [Developer guide (Chinese)](docs/development.md) · [Report an issue](https://github.com/cccccjjjjoker/wotr-service-bar/issues)

**WotR Service Bar** gives mod tabs their own row in *Pathfinder: Wrath of the Righteous*. The original menu and close button stay on top. Each supported mod gets a single tab below, with its own subpages inside.

> [!IMPORTANT]
> **v0.3.2 refines the native two-row menu for the PC mouse and keyboard UI (draw order, tapered wings, and label vertical centering).** Settings are available in English and Chinese.

## Installation

1. Install [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) 0.27.14 or later. Close the game.
2. Download [WotRServiceBar-0.3.2.zip](https://github.com/cccccjjjjoker/wotr-service-bar/releases/download/v0.3.2/WotRServiceBar-0.3.2.zip) from [Releases](https://github.com/cccccjjjjoker/wotr-service-bar/releases/latest) and drag it to UMM's Mods tab. For manual installs, place `Info.json` and `WotRServiceBar.dll` directly under `Mods/WotRServiceBar/`.
3. Enable a supported mod. Restart the game, check UMM with `Ctrl + F10`, then open your inventory. VA2 can be the only provider.

## Supported tabs

| Provider | Checked build | Notes |
| --- | --- | --- |
| [Mechanical Augmentation Ascension](https://github.com/cccccjjjjoker/wotr-mechanical-augmentation-ascension) | DCE 0.6.2 | Enable both the augmentation module and its service tab. |
| [CotW Spheres](https://github.com/sxl1216/CotW-Wrath) | 0.14.106 d557e23 **fix4-ui** | Keeps the P hotkey, spellbook entry and character eligibility rules. |
| [Visual Adjustments 2](https://github.com/BarleyFlour/VisualAdjustments2) | 1.2.11.3 | Optional. The Visual tab appears in the second row. VA2 uses the space for its own submenu while editing. The lower × returns to the previous vanilla tab. The upper × closes the window. |

DCE 0.6.2 uses this framework only when available. Both standalone and hosted modes avoid the window IDs used by CotW fix3-ui and fix4-ui. If using DCE 0.6.1 with an older CotW build, upgrade DCE first. The framework cannot split two existing mods that both own ID 51.

## Using the bar

Open the service window once, then use **Ctrl + F10 → WotR Service Bar** to choose a layout, alignment and height (85–100% of the visible top rail, default 92%). Rename, reorder or hide individual tabs and choose **Apply and save**. Hidden entries remain accessible through provider shortcuts. Existing order preferences carry over.

Auto mode centers one to three tabs and distributes four or more across the full width. Arrows appear when tabs need more space.

For [bug reports](https://github.com/cccccjjjjoker/wotr-service-bar/issues), include the mod versions, map type, resolution, UI scale, a full screenshot and relevant log excerpts. Remove any personal information first. Search the UMM log for `WotRServiceBar`.

## For mod authors

Reference `WotRServiceBar.dll` with `Private=false` and add `WotRServiceBar` to your UMM requirements. Call `ServiceBar.Register` once on the main thread before opening the menu. Existing service windows can use `RegisterExisting`. The [workshop example](examples/Workshop.cs) covers columns, tabs, search, scrolling, a stepper and confirmation dialogs.

Build with .NET 9 SDK and .NET Framework 4.8.1 reference assemblies. Set `WOTR_GAME_PATH` to the game directory with UMM installed. Run `dotnet build examples/Workshop.csproj -c Release`, then `python pack.py dist`. The output stays in `dist/`.
