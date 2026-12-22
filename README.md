# X3 Engine Rewrite (x3rw) Savegame Converter & Repair Tool

> **Tool Version:** `v1.0.0`
> **Compatible with:** [X3 Engine Rewrite](https://www.moddb.com/mods/x3-engine-rewrite) **`2026-12-14`** (build `1807700000`, commit `66238bcd6`) & `v1.0` (`1806600000`) — automatically adapts to newer x3rw builds and KC mods installed in `tc_mod\` / `addon_mod\` / `addon2_mod\`.

Convert your existing **X3: Farnham's Legacy (1.3 + Community Patch)** or **X3: Albion Prelude (3.3)** savegames so they load directly in **X3 Engine Rewrite** (`X3FL_x3.exe` / `X3AP_x3.exe`) instead of showing *"Incompatible save"*, and clean/repair or patch missing `9500` texts on **X3: Terran Conflict (3.4)**, **X3AP**, and **X3FL** saves.

- Forum thread: https://forum.egosoft.com/viewtopic.php?t=477693
- ModDB: https://www.moddb.com/mods/x3-engine-rewrite
- Reddit: https://www.reddit.com/r/X3TC/s/TYkQdumuc3

The whole project is completely AI generated using gemini 4 neon.
I don't have the time or energy to write it manually.

> **Transparency & Testing Notes**
> - These tools were AI-generated using GitHub Copilot Desktop App (`gemini-4-neon`) and verified against the decompiled savegame serializers of both stock `X3FL.exe` and `X3FL_x3.exe`.
> - Tested end-to-end with modded **X3: Farnham's Legacy** savegames; **X3: Albion Prelude** passed dry-run validation (`--check`) on real saves against x3rw `2026-12-14` (`1807700000`).
> - **X3: Terran Conflict (`tc_mod`)**: Stock X3TC 3.4 (build `1510657421`) is already natively supported by x3rw via `tc_mod`'s built-in `PTCH` table — no conversion is required, and this tool detects TC saves as natively compatible while supporting in-place leak cleanup/repair and `t/9500.xml` text-page fixes.
> - If you run into an issue, please open an issue with your installed mods and affected `.sav` file.


## If your savegame fails, either:

- Create an issue with the savegame attached, deliver error messages.
- Fix the issues with your own agent and submit a pull request.

---

## Quick Start for Players (No .NET Runtime Required)

Everything runs through a single standalone executable — **`X3RW-Savegame-Tool.exe`** — which supports **GUI**, **Drag & Drop**, and **optional CLI** in one file.

### Option A: Graphical Interface (Recommended)

1. Open the [**Releases**](../../releases) page on the right, choose and download a **`X3RW-Savegame-Tool.zip`**.
2. Extract the ZIP file and **double-click `X3RW-Savegame-Tool.exe`**.
   - *(Windows SmartScreen may show "Windows protected your PC" because the `.exe` is unsigned — click **More info → Run anyway**, or build it yourself / run from source below.)*
3. Check the two auto-detected folders:
   - **Game folder:** Your `X3 Terran Conflict` folder (Steam & GOG libraries on all drives are detected automatically; click **Browse...** if needed).
   - **Savegame folder:** Your `Documents\Egosoft\X3FL\save`, `X3AP\save`, or `X3TC\save` folder.
4. Select one or more savegames marked **`Ready to convert`** and click **`Convert Selected Save(s) to x3rw`**.
   - A verified backup of every original savegame is automatically created in `x3rw_converter_backups\` inside your save folder before anything is modified.
   - By default, the tool also cleans accumulated vanilla/Community-Patch memory leaks and fixes the FL blackmarket table.
5. Start **`X3FL_x3.exe`** (or `X3AP_x3.exe`), load your converted save, and **save once inside the game**.

### Option B: Drag & Drop onto `X3RW-Savegame-Tool.exe`

Drag one or more `.sav` files directly onto **`X3RW-Savegame-Tool.exe`** in Windows Explorer:

- **Stock X3AP / X3FL save(s):** Automatically creates a verified backup in `x3rw_converter_backups\` inside the save's folder and converts the save in place to x3rw (including leak cleanup & FL blackmarket repair).
- **Already-converted x3rw & natively PTCH-compatible saves (e.g. X3TC 3.4):** Automatically creates a verified backup in `x3rw_converter_backups\` and runs in-place repair/cleanup + missing text file `9500` fix (`t/9500.xml`, `addon/t/9500.xml`, or `addon2/t/9500.xml`).
- Displays a summary dialog when finished (or prints to stdout/stderr when invoked from a terminal).

### How to Restore a Backup

Click **Open Backup Folder** in the app (or open `Documents\Egosoft\X3FL\save\x3rw_converter_backups\`), copy your `X01.sav.backup_...` file back into the `save` folder, and rename it to `X01.sav`.

---

## Common Questions & Troubleshooting

- **"Method ... changed stack frame/params — savegame has a task suspended inside it"**
  A few UI menu methods changed their internal stack frame between stock X3 and x3rw. Instead of producing a broken save, the converter safely refuses it.
  **Fix:** Load that save in the original game (`X3FL.exe` / `X3AP.exe`), close all menus (or undock into space), save again, and convert the new save.
- **"X3 Engine Rewrite not detected in this folder"**
  Make sure you selected the main **`X3 Terran Conflict`** folder (the one containing `tc_mod\` for TC, `addon_mod\` for AP, or `addon2_mod\` for FL), not a subfolder.
- **Do my mods keep working?**
  Pure script/MSCI mods generally keep working as long as the same scripts are installed. Overhaul mods that replace `L\x3story.obj` with a custom KC object are not supported out of the box (advanced users can test `convert --base-obj`).
- **Already converted earlier and seeing `ReadText9500-*` in menus?**
  Drag the save onto `X3RW-Savegame-Tool.exe`, select it in the GUI and click **`Repair / Clean Selected x3rw Save(s)`**, or run `X3RW-Savegame-Tool.exe convert --fix-texts X01.sav X01_fixed.sav`.

---

## Optional CLI (`X3RW-Savegame-Tool.exe` or Source)

The standalone **`X3RW-Savegame-Tool.exe`** also works from PowerShell / Command Prompt:

```powershell
# Launch GUI
.\X3RW-Savegame-Tool.exe

# Direct in-place backup & update (same behavior as Drag & Drop)
.\X3RW-Savegame-Tool.exe X01.sav X02.sav

# Converter subcommand
.\X3RW-Savegame-Tool.exe convert --check X01.sav
.\X3RW-Savegame-Tool.exe convert X01.sav X01_x3rw.sav
.\X3RW-Savegame-Tool.exe convert --output-dir converted X01.sav X02.sav X03.sav
.\X3RW-Savegame-Tool.exe convert --fix-texts X01.sav X01_fixed.sav

# Cleaner & repair subcommand
.\X3RW-Savegame-Tool.exe repair --check X01.sav
.\X3RW-Savegame-Tool.exe repair X01.sav X01_repaired.sav
.\X3RW-Savegame-Tool.exe repair --in-place --backup-dir backups X01.sav
```

### `convert` Options

| Flag | Description |
|---|---|
| `--game-dir <path>` | Override path to your `X3 Terran Conflict` folder (auto-detected from Steam/GOG by default) |
| `--edition tc\|ap\|fl` | Force edition (`tc`, `ap`, or `fl`; auto-detected from savegame build ID by default) |
| `--output-dir <dir>` | Batch-convert multiple saves into `<dir>` keeping original filenames |
| `--check` | Dry-run compatibility check without writing any files |
| `--fix-texts` | Patch already-converted x3rw save(s) to register missing text file `9500` in `g[2]` |
| `--base-obj <file>` | Override base `L\x3story.obj` (for custom KC mods) |
| `--target-obj <file>` | Override target x3rw `L\x3story.obj` |

### `repair` Capabilities

Works on both stock and x3rw savegames:

- **Conservative Mark-and-Sweep GC:** Removes unreachable leaked instances of `ConversationNode (313)` (`+2,204` leaked per load due to a bug in FL Community Patch / x3rw FL `Conversations(312)::Load`), `ScriptInputMenu (2273)`, and `CommScript (317)`, plus dead `ARRA` / `TABL` / `STRG` entries kept alive only by them.
- **FL Blackmarket Wares Repair:** Populates an empty `MerchantManager(306)::m2` table (on migrated saves) with the 29 default entries from `306::Init()`.
- **Safe Backups:** `--in-place` creates a verified timestamped backup first, writes to a temporary file, runs a full zero-dangling-reference check, and only then replaces the save atomically.

---

## Running from Source & Project Structure (C# / .NET 10 / Avalonia 12)

Requires the **.NET 10 SDK**.

```powershell
# Build solution
dotnet build src\PeraSource.X3RWSavegameConverter.slnx

# Launch GUI
dotnet run --project src\PeraSource.X3RWSavegameConverter.Desktop\PeraSource.X3RWSavegameConverter.Desktop.csproj

# Run CLI
dotnet run --project src\PeraSource.X3RWSavegameConverter.Desktop\PeraSource.X3RWSavegameConverter.Desktop.csproj -- convert --check X01.sav
dotnet run --project src\PeraSource.X3RWSavegameConverter.Desktop\PeraSource.X3RWSavegameConverter.Desktop.csproj -- repair --check X01.sav
```

### Repository Layout (`src\PeraSource.X3RWSavegameConverter.slnx`)

- `src\PeraSource.X3RW.SavegameConverter.Common` — Shared models, constants, build tables, and logging abstractions
- `src\PeraSource.X3RWSavegameConverter.Logic` — UI-independent domain logic:
  - `Binary\` — Big-endian binary & GZip helpers
  - `Catalog\` — X3 `.cat`/`.dat` archive reader
  - `Kc\` — `STOR` KC object parser, bytecode decoder, variable-length serialized cell helpers
  - `Remapping\` — `SequenceMatcher`, `PTCH` lookup, and suspended task PC remapping + opcode invariant verification
  - `Conversion\` — Stock-to-x3rw savegame conversion, text page `9500` patcher, structural self-verification
  - `Repair\` — Conservative Mark-and-Sweep GC (`313`/`2273`/`317`), FL blackmarket wares repair (`306::m2`), verified backups
  - `Discovery\` — Steam/GOG/Registry installation auto-detection and savegame classification (X3TC / X3AP / X3FL)
  - `Workflows\` — Shared in-place/copy conversion, repair, and Drag & Drop orchestration
  - `Cli\` — CLI parser and subcommand dispatcher (`convert`, `repair`, `--help`, `--version`)
- `src\PeraSource.X3RWSavegameConverter` — Avalonia 12 MVVM UI (`CommunityToolkit.Mvvm`, compiled bindings, no AXAML code-behind logic)
- `src\PeraSource.X3RWSavegameConverter.Desktop` — Unified Windows/Desktop entry point (GUI, Explorer Drag & Drop, CLI with `AttachConsole(-1)`)
- `src\PeraSource.X3RWSavegameConverter.Tests` — MSTest (`Microsoft.Testing.Platform`) unit test suite
- `docs\` — Technical notes and reverse-engineering references

---

## Building the Standalone `.exe` Yourself

### Native AOT (`win-x64`, Default)

```powershell
dotnet publish src\PeraSource.X3RWSavegameConverter.Desktop\PeraSource.X3RWSavegameConverter.Desktop.csproj -c Release -r win-x64 -o release\win-x64-aot
```

Produces a native AOT `X3RW-Savegame-Tool.exe` alongside Avalonia's 3 native graphics DLLs (`libSkiaSharp.dll`, `libHarfBuzzSharp.dll`, `av_libglesv2.dll`).

### Standard Self-Contained Publish (`win-x64`)

```powershell
dotnet publish src\PeraSource.X3RWSavegameConverter.Desktop\PeraSource.X3RWSavegameConverter.Desktop.csproj -c Release -r win-x64 -p:PublishAot=false -p:SelfContained=true -o release\win-x64
```

### Automatically via GitHub Actions

Pushing a version tag (e.g. `git tag v1.0.0 && git push origin v1.0.0`) or triggering the **Release Windows Executables** workflow in GitHub Actions automatically runs all tests, publishes both Native AOT and standard self-contained builds on `windows-latest`, generates `SHA256SUMS.txt`, and publishes a GitHub Release.

### Running the Test Suite

```powershell
cd src
dotnet test --solution PeraSource.X3RWSavegameConverter.slnx
```

---

<details>
<summary><strong>Technical Details &amp; Verification Against Both Engines (Click to expand)</strong></summary>

### Why Stock Saves Show "Incompatible save" in x3rw

X3 Engine Rewrite uses a new `L\x3story.obj` build chain starting at build `1800000000` (e.g. `1806600000`) with no `PTCH` migration record for stock builds, plus newly added KC classes and fields (such as the 3D ship inspection preview class `2399`, FL per-ship laser upgrade slots on `Ship`, race dock caches, and multi-controller input fields).

However, the **on-disk binary savegame format** (`XSA3` → `SYSB` → `TIME` → `STOR` → `B3D ` → `/XSA`) and string pool remain compatible. This tool migrates the `STOR` VM state directly:

1. Updates header & `STOR` build ID to match your installed x3rw `x3story.obj`.
2. Upgrades `OBJE` (static class fields) and `INST` (all object instances) root-to-leaf with newly added x3rw classes and fields (allocating collision-free empty arrays/tables where required).
3. Verifies and remaps every suspended `TASK` program counter and call-stack return address from the stock build (chaining through stock `PTCH` if needed) to the exact matching instruction in x3rw's `x3story.obj`.
4. Registers x3rw's text file `9500` (`addon2/t/9500.xml` for FL or `addon/t/9500.xml` for AP) in `gLoadedTextPages` (`g[2]`) so x3rw menu/option texts load on reload instead of showing `ReadText9500-*`.
5. Runs a byte-exact structural self-verification (`[VERIFY]`) on the generated `.sav` file.

### Serialization Verification (Stock `X3FL.exe` 32-bit vs. `X3FL_x3.exe` 64-bit)

The serialization logic of both engines was decompiled and compared stream by stream:

- **Non-`STOR` sections (`XSA3`, `SYSB`, `TIME`, `B3D `, Sub3, Galaxy 24×20 grid, Universe/Ship/Dock records, Cockpit/Sub6, 32-voice Audio/Sub7, `/XSA`):** 100% byte-for-byte identical on disk between stock and x3rw (all pointers are serialized as 32-bit IDs and resolved via hash tables on load).
- **`STOR` VM state (`FUN_1401ebe10` / `FUN_1401ec5b0` / `FUN_1401ec890` / `FUN_1401ecb10` / `FUN_1401ed680`):**
  - Exact variable-length cell decoding (`1 byte` for tags `0, 4`; `5 bytes` for tags `1, 2, 3, 8, 9, 10, 11, 13, 14, 15`) across `OBJE`, `INST`, and `TASK` stacks.
  - Engine opcode invariant verification on every remapped task PC (`0x82` native call) and every stack return address (`0x84..0x88` call).
  - Bytecode audit of all newly added KC globals/fields confirmed null-safety / lazy initialization on load.

</details>

## License & Credits

MIT License. KC object (`STOR`) format and bytecode ISA details are based on [DIMOSUS/x3kc](https://github.com/DIMOSUS/x3kc) (MIT License).
