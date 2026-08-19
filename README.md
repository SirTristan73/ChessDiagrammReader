# Chess Diagram Reader

A WinUI 3 rework of the Python/Tkinter *Chess Diagram Reader*. It reads a printed or
screenshotted chess diagram, turns it into a FEN string, lets you correct the position by
hand and appends the result to a text file for use in ChessBase.

Recognition uses the same [Fenify](https://github.com/) TorchScript model as before, loaded
directly through **TorchSharp** — no Python runtime is involved.

## Running it

Open `ChessReader.sln` in Visual Studio and start the **x64** configuration.

The recognition model is not part of the repository. Put a Fenify `*.pt` file in any of the
folders listed in `Config/recognition.json` — by default:

| Folder | Meaning |
| --- | --- |
| `Models` | next to the executable |
| `fenify-main`, `../fenify-main` | a Fenify checkout beside the app |
| `%LOCALAPPDATA%/ChessReader/Models` | per-user location |

If none of them contains a model, the app still runs as a FEN editor and says so in the
status bar; **Settings → Choose model file** points it at any `.pt` file.

The native runtime for the model (`libtorch`) only ships for x64. The x86 and ARM64
configurations build and run, but recognition reports that no model could be loaded.

## Building a stand-alone Windows app

The result is a plain folder you can copy to any Windows 10 (1809+) or Windows 11
machine and run. .NET and the Windows App SDK are bundled, so the target computer needs
nothing installed — no .NET runtime, no Windows App Runtime, no MSIX, no Python.

**On the build machine you need** the .NET 8 or 9 SDK
(<https://dotnet.microsoft.com/download>). Visual Studio is not required.

**One command**, from the project folder:

```bash
powershell -ExecutionPolicy Bypass -File tools/build-standalone.ps1 -ModelPath "$env:LOCALAPPDATA\ChessReader\Models\models_2023-07-10-chessboard-2D-balanced-fen-cpu.pt"
```

That writes `dist\ChessDiagramReader\`. Add `-ReadyToRun` for a slower build that starts
faster, or `-Output D:\somewhere` to put it elsewhere.

If you would rather run the SDK directly, the script is a wrapper around:

```bash
dotnet publish ChessReader.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -o dist\ChessDiagramReader
```

The three properties that matter: `--self-contained` bundles .NET,
`WindowsAppSDKSelfContained` bundles the Windows App SDK, and `WindowsPackageType=None`
makes it an ordinary executable instead of an MSIX app.

**Then add the model.** The `.pt` file is not in the source tree. Drop it into a `Models`
folder beside the executable (the `-ModelPath` switch does this for you):

```
ChessDiagramReader\
    ChessReader.exe          <- start this
    Models\
        models_2023-07-10-chessboard-2D-balanced-fen-cpu.pt
    Localization\            <- edit these to change any wording
    Config\                  <- board colours, model search paths, image formats
    ... runtime files ...
```

Expect about **475 MB**, most of it the libtorch CPU runtime. Zip the folder to
distribute it; keep the folder together, the way the old `_internal` folder had to stay
next to the old .exe.

Settings, saved results and any model you pick from inside the app live in
`%LOCALAPPDATA%\ChessReader`, never in the program folder, so the app also works from a
read-only location such as a network share or a USB stick.

Notes:

- `-Runtime win-x64` is the default and the only one where recognition works, because
  libtorch ships x64-only. `win-x86` and `win-arm64` build and run as a FEN editor.
- Windows SmartScreen will warn on first launch of an unsigned executable. "More info →
  Run anyway", or sign the exe with a code-signing certificate.
- To build the MSIX version instead, open the solution in Visual Studio and use
  *Publish → Create App Packages*; that path needs a certificate and the Windows App SDK
  installed on the target machine.

## Where things live

```
Chess/            Position model: pieces, FEN, ASCII, 180° rotation, legality checks
Controls/         ChessBoardView – the interactive board
                  PieceGeometry – the vector artwork for the six piece kinds
Services/
  Localization/   LocalizationService + the Loc attached properties used by XAML
  Recognition/    IBoardRecognizer and the TorchSharp implementation
  Imaging/        Decoding, greyscale preprocessing, supported formats
  Appearance/     Board colour schemes read from Config/board-themes.json
  AppSettings, ResultsStore, ClipboardService, AppPaths
ViewModels/       MainViewModel – all application logic, plus the IAppShell abstraction
Localization/     Translation files, one folder per language
Config/           recognition.json, images.json, board-themes.json
tools/            build-standalone.ps1
```

User data (settings, saved results, per-user models) lives in
`%LOCALAPPDATA%/ChessReader`, so the app works when installed read-only.

## Translations

Nothing the user sees is written in code. Each language is a folder under `Localization/`:

```
Localization/
  index.json          default and fallback language
  en/
    _language.json    code, native name, badge
    app.json  commands.json  labels.json  settings.json
    status.json  errors.json  validation.json  pieces.json  dialogs.json
  uk/
    ...
```

A key is `file.name` — `commands.open_image` lives in `commands.json` under `open_image`.
XAML refers to keys through attached properties:

```xml
<TextBlock loc:Loc.Text="labels.fen" />
<Button loc:Loc.Tip="commands.save_tip" loc:Loc.AutomationName="commands.save" />
```

Adding a language means adding a folder with a `_language.json` and the JSON files; it
appears in the language picker on the next start, with the fallback language filling any
key you have not translated yet. **Settings → Reload translations** re-reads the files
without restarting, which is what makes editing them practical. Switching languages
re-translates the running window, including tooltips and screen-reader names.

## Board colours and pieces

**Settings → Board colours** offers the schemes listed in `Config/board-themes.json`.
Each entry sets the two square colours, the coordinate colours and the frame, and may
override the piece colours:

```json
{
  "id": "wood",
  "name": "Wood",
  "lightSquare": "#F0D9B5",
  "darkSquare": "#B58863",
  "coordinateOnLight": "#9A7248",
  "coordinateOnDark": "#F0D9B5",
  "frame": "#7A5636"
}
```

Add an object to the `themes` array to add a scheme; it appears in the picker on the
next start. Give it a translated name by adding the same `id` as a key to
`Localization/<lang>/boards.json` — without one the picker falls back to the `name` field.
Colours are `#RRGGBB` or `#AARRGGBB`.

The board keeps its own palette in light and dark mode on purpose: a board that changes
with the system theme is harder to read, and the diagrams being checked are always dark
pieces on a light board.

Pieces are vector paths in `Controls/PieceGeometry.cs`, drawn in a 100 × 100 box and
scaled into each square. That replaces the Unicode chess glyphs the first version used:
glyphs sat on a font baseline (so they never centred properly in a square), varied with
whichever symbol font Windows picked, and blurred when the board was resized.

## Behaviour that was inconsistent in the previous version

| Before | Now |
| --- | --- |
| Ctrl+V recognised the diagram at once; opening a file did not | Opening, pasting, dropping and stepping through a folder all go through one code path, so all four behave the same. **Recognise automatically** switches it for all of them. |
| The FEN was auto-copied after a paste but not after opening a file | Auto-copy happens after every recognition and every deliberate edit — square edits, side to move, rotate, swap colours — whatever caused it. |
| The arrows loaded the next picture without recognising it; *Save and next* did recognise | Both use the same navigation path. |
| *Save* refused to work without a picture, *Save and next* did not | Both save whenever the board is not empty; a hand-typed position is stored as *Manual entry*. |
| Clearing the board did not touch the clipboard although every other edit did | Clearing asks for confirmation first, and never leaves a stale FEN on the clipboard. |
| The FEN box only reached the board when you pressed *Load FEN*, so the text and the board could disagree, and *Save* wrote whatever text was in the box | The box is parsed as you type: a valid FEN is applied to the board immediately, an invalid one is explained and the board is left alone. Saving always writes the position shown on the board. |
| "Flip board" only turned the view, so a diagram printed from Black's side produced a wrong FEN with no way to fix it | **Flip view** turns the view only, **Rotate position** turns the position itself, and the two are labelled and described separately. |
| Nothing checked the recognised position | A position with no king, with nine pawns, with adjacent kings and so on is reported under the board before it is saved. |
| Paths and the results file were fixed to the install folder | Both the model and the results file are configurable, and the results file defaults to a writable per-user folder. |

The results file keeps the old `source | FEN` line format, so existing files still work.

## Keyboard

| Shortcut | Action |
| --- | --- |
| `Ctrl+V` | Paste a diagram from the clipboard |
| `Ctrl+O` | Open a picture |
| `F5` | Recognise |
| `Ctrl+S` | Save the position |
| `Ctrl+Shift+S` | Save and go to the next picture |

`Ctrl+V` keeps its normal meaning while the FEN box has focus.

## Note on recognition confidence

The exported Fenify model ends in a softmax and is saturated: for every square the winning
class comes back at ≥ 0.9999994. There is no usable confidence signal to show, so the app
does not pretend otherwise and shows recognition time instead.
