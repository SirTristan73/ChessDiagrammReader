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

## Where things live

```
Chess/            Position model: pieces, FEN, ASCII, 180° rotation, legality checks
Controls/         ChessBoardView – the interactive board, drawn from chess glyphs
Services/
  Localization/   LocalizationService + the Loc attached properties used by XAML
  Recognition/    IBoardRecognizer and the TorchSharp implementation
  Imaging/        Decoding, greyscale preprocessing, supported formats
  AppSettings, ResultsStore, ClipboardService, AppPaths
ViewModels/       MainViewModel – all application logic, plus the IAppShell abstraction
Localization/     Translation files, one folder per language
Config/           recognition.json, images.json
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
