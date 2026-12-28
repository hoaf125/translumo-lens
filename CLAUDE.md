# CLAUDE.md

Translumo is a Windows-only real-time screen translator (C#, WPF, .NET 8, x64). On a hotkey it captures a selected region (once or continuously), runs OCR, translates the text and shows it in a popup, mainly for games.

## Build

```powershell
# Compile check: skips the ~400 MB Python/model download (CI does the same)
dotnet build Translumo.sln -p:SkipBinariesExtract=true

# Full build: downloads the binaries on first run
dotnet build Translumo.sln
```

- Build the solution, not `Translumo.csproj`: the pre-build step locates `binaries_extract.bat` through `$(SolutionDir)`.
- Use `-p:`, not `/p:`; Git Bash rewrites the latter.
- OCR scoring and EasyOCR need the downloaded `models/` and `python/` folders beside the exe, so a skipped-download build compiles but cannot translate.
- `binaries_extract.bat` writes `components_<version>.installed` to the output folder once everything is extracted. Delete that file to repeat the extraction. The archive is cached as `components.zip` in the repo root.
- `mytranslumo.bat` runs the Debug build, building first if needed; `mytranslumo.bat build` forces a rebuild.
- There are no automated tests. Verify by building and, for behaviour changes, running the app.
- The app refuses to start from a path containing non-ASCII characters.
- Logs go to `Logs/log.txt` (warnings and up) next to the exe (`App` sets the working directory); Debug builds also write `Logs/trace.txt`. Serilog adds the date to file names.

## Projects (`src/`)

- `Translumo`: WPF app. MVVM views, hotkeys/gamepad, screen capturers, settings storage, updates. DI is set up in `App.xaml.cs`.
- `Translumo.Processing`: translation loop, OCR result scoring, duplicate detection.
- `Translumo.OCR`: Windows OCR (plain and preprocessed) and EasyOCR.
- `Translumo.Translation`: Google (no key), DeepL and Yandex (user API keys), local LLM (any OpenAI-compatible server, optional Google backup).
- `Translumo.TTS`: Windows TTS. Silero is commented out.
- `Translumo.Infrastructure`: language descriptors, ML.NET predictor, Python.NET wrapper, encryption.
- `Translumo.Utils`: HTTP, Win32 and string helpers.

## App flow

The app has no main window: `ShutdownMode` is `OnExplicitShutdown` and only one instance runs (`SingleInstance`; a second start opens the settings of the first).

- `AppController` connects the tray icon and hotkeys with actions and opens the settings. `--background` starts without the settings window (used by launch at startup).
- `IdleMemoryTrimmer` returns memory to Windows when the app is idle, because EasyOCR holds about 1 GB and rarely uses most of it. This lowers the memory in Task Manager, not the committed memory.
- `CaptureTranslationService` runs one translation: close own windows, capture, show `TranslationPopupWindow` with "Translating...", then its result or error. The popup must appear only after the capture (`onCaptured`), otherwise it gets captured itself. It covers all monitors with an almost transparent window, so a click outside of the result closes it and cancels the translation.
- If `ChatWindowConfiguration.KeepRegionResult` is on (off by default), a region is shown in `RegionResultWindow` instead: original and translated text, closed only by the user or the next translation. The original can be edited and translated again without a new capture. Both windows implement `ICaptureResultWindow`.
- `CaptureTranslationService.CopyRegion` captures a region, puts it on the clipboard as PNG and DIB (`CopyToClipboardAsync`), then opens it in `ImageEditorWindow`. Don't use `Clipboard.SetImage`: some apps can't read its formats.
- `ImageEditorWindow` works like the editor of Lightshot Pro, but shares no code with it, because its license forbids that. `ImageEditorCanvas` keeps the image unchanged and a list of drawings in image pixels over it, so undo only removes the last one. The clipboard changes only when the user copies the result, which also closes the editor; closing it otherwise asks if there are changes that were not copied or saved.
- `IProcessingService.TranslateOnceAsync` captures with BitBlt first, runs all engines, picks the best score and translates. If `OutlinedTextCleaner` finds outlined letters (visible only by their outline, or on a detailed background like in comics and subtitles), the engines also read a cleaned and straightened copy of the image. Ordinary text is cleaned too if it has only capitals, because handwritten capitals are often taken for small letters; letters lower than 30 px are enlarged first. If all letters are capitals, EasyOCR reads only capitals, up to three times (as is, then without digits and dots in two thinner versions unless there are numbers, see `CapitalReadingMerger`), results with small letters get a lower score, and digits in words are replaced if other results agree on a letter (`CapitalTextCorrector`). Windows OCR skips random words, so it reads the cleaned text in two sizes, and a cleaned result that contains another one plus more text wins. A noticeably longer text wins over a slightly better score, because the score ignores missing lines.
- `RegionResultWindow` and `ContinuousTranslationWindow` size and place themselves until the user moves or resizes them (`ResizeHandles`). In `TranslationPopupWindow` the handles resize only the card (`ResizeHandles.Target`), because the window covers all monitors. Dragging follows the cursor with `CursorTracker`, not `DragMove`, which doesn't move a window that can't be activated until the button is released.
- `CaptureTranslationService.TranslateContinuously` starts or stops the translation loop for a selected region and shows its messages in `ContinuousTranslationWindow`; closing the window stops the loop. The window takes the focus only when its text is clicked (to select and copy it), so `EscapeKeyListener` notices Esc through raw input to stop the loop; a hotkey would take Esc away from the game. `RegionBorderWindow` marks the region with a line drawn just outside of it; the user can move and resize the region by this line while the loop is running, so the loop must not expect screenshots of the same size. While it is open, windows of the app are hidden from capturing (`MonitorHelper.ExcludeFromCapture`), otherwise the loop would translate them.
- Lines of a region are joined before translation. The saved `KeepFormatting` affects only the translation loop.
- Areas passed between these classes are in device pixels; `MonitorHelper` works with them too.

## Translation loop

Continuous translation of `ScreenCaptureConfiguration.CaptureArea`. Its messages come through `IChatTextMediator`; one-time translation also sends engine failures there. A new loop starts only after the previous one has finished.

`TranslationProcessingService.TranslateInternal` runs on a background thread:

1. Capture the screen (DirectX, falling back to BitBlt, also when the area is not on the primary monitor). If the image is unchanged, skip the rest; the text cache is kept alive only while the image contains text, so a line that disappears and returns is translated again.
2. Run only the engine with the highest `PrimaryPriority`. Stop here if the text is invalid or cached.
3. Run the remaining engines in parallel on the same screenshot. A failing engine is reported once and ignored.
4. Pick the highest ML validity score; three or more identical results win outright.
5. Drop near-duplicates by fuzzy matching (`TextResultCacheService`).
6. Translate (at most 4 tasks at once), then send to the mediator and TTS.

The delays and similarity/score thresholds are interdependent tuning values. Don't change them as a side effect of other work.

`_engines` and `_translator` are replaced from configuration change handlers while the loop runs, so keep reading them as snapshots.

## Settings

- Stored encrypted in `%APPDATA%\Translumo\settings` as XML-serialized configuration objects. The password is hardcoded, so treat the file as obfuscated, not secure. It holds users' API keys; never log them.
- Configuration classes are singletons implementing `INotifyPropertyChanged`; changes trigger a debounced save. New classes must be registered in both `App.ConfigureServices` and `ServiceCollectionExtensions.AddConfigurationStorage`.
- Loading copies values with `MapTo`, which only sees properties declared on the class itself, not inherited ones, and skips nulls. Use `[MapInternal]` to merge a nested object instead of replacing it.
- Removing or renaming a serialized type or enum value makes old settings files fail to load. Add a migration in `ConfigurationStorage.DropRemovedEngines`, as was done for Papago and Tesseract.

## Common changes

- **Translator:** derive from `BaseTranslator<TContainer>`, then update the `Translators` enum, `TranslatorFactory` and the engine list in `SettingsView.xaml`. For an API key, follow DeepL in `TranslationConfiguration`, `LanguagesSettingsViewModel` and `SettingsView.xaml`. `HttpReader` drops the port from the Host header, so use `HttpClient` for custom ports as `LocalLlmTranslator` does.
- **OCR engine:** implement `IOCREngine`, add an `OcrConfiguration` subclass with an `[XmlInclude]` on the base class, then update `OcrGeneralConfiguration.Default`, `OcrEnginesFactory`, `OcrSettingsViewModel` and `SettingsView.xaml`.
- **Language:** update the `Languages` enum and `LanguageDescriptorFactory`. Set `TranslationOnly = true` unless there is an OCR scoring model for it.
- **Hotkey:** add a key and a gamepad key to `HotKeysConfiguration`, then update `HotKeysServiceManager`, `HotkeysSettingsViewModel` and `SettingsView.xaml`.
- **Settings row:** use the `Ui.*` styles from `Themes/Ui.xaml`; add colors to both `Themes/Light.xaml` and `Themes/Dark.xaml`.
- **UI text:** add the key to all three files in `src/Translumo/Resources/Localization/` (en-US, ru-RU, zh-CN).
- **Python calls:** go through `PythonEngineWrapper.Execute`, which takes the GIL.
- **Version:** set in `src/Translumo/AssemblyInfo.cs`, not the csproj.
- **README:** mirror user-facing changes in `docs/README-RU.md`.

## Unused code

- `MainWindow.xaml` and its code-behind are excluded from the build.
- Nothing opens `UI/TranslationOverlay` (the Anki export window). The live windows are `TranslationPopupWindow`, `RegionResultWindow` and `ContinuousTranslationWindow`.
- Most of `ChatWindowConfiguration` belonged to the removed chat window; only `FontSize`, `KeepRegionResult` and `TextProcessing` are still used.
