# CLAUDE.md

Translumo is a Windows-only real-time screen translator (C#, WPF, .NET 8, x64). It captures a screen area, runs OCR, translates the text and shows it in an overlay, mainly for games.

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
- Logs go to `Logs/log.txt` (warnings and up) under the working directory; Debug builds also write `Logs/trace.txt`. Serilog adds the date to file names.

## Projects (`src/`)

- `Translumo`: WPF app. MVVM views, hotkeys/gamepad, screen capturers, settings storage, updates. DI is set up in `App.xaml.cs`.
- `Translumo.Processing`: translation loop, OCR result scoring, duplicate detection.
- `Translumo.OCR`: Windows OCR (plain and preprocessed) and EasyOCR.
- `Translumo.Translation`: Google (no key), DeepL and Yandex (user API keys).
- `Translumo.TTS`: Windows TTS. Silero is commented out.
- `Translumo.Infrastructure`: language descriptors, ML.NET predictor, Python.NET wrapper, encryption.
- `Translumo.Utils`: HTTP, Win32 and string helpers.

## Translation loop

`TranslationProcessingService.TranslateInternal` runs on a background thread:

1. Capture the screen (DirectX, falling back to BitBlt; one-off translation prefers BitBlt). If the image is unchanged, skip the rest; the text cache is kept alive only while the image contains text, so a line that disappears and returns is translated again.
2. Run only the engine with the highest `PrimaryPriority`. Stop here if the text is invalid or cached.
3. Run the remaining engines in parallel on the same screenshot. A failing engine is reported once and ignored.
4. Pick the highest ML validity score; three or more identical results win outright.
5. Drop near-duplicates by fuzzy matching (`TextResultCacheService`).
6. Translate (at most 4 tasks at once), then send to the overlay and TTS.

The delays and similarity/score thresholds are interdependent tuning values. Don't change them as a side effect of other work.

`_engines` and `_translator` are replaced from configuration change handlers while the loop runs, so keep reading them as snapshots. Send UI output through `IChatTextMediator`, which marshals to the UI thread.

## Settings

- Stored encrypted in `%APPDATA%\Translumo\settings` as XML-serialized configuration objects. The password is hardcoded, so treat the file as obfuscated, not secure. It holds users' API keys; never log them.
- Configuration classes are singletons implementing `INotifyPropertyChanged`; changes trigger a debounced save. New classes must be registered in both `App.ConfigureServices` and `ServiceCollectionExtensions.AddConfigurationStorage`.
- Loading copies values with `MapTo`, which only sees properties declared on the class itself, not inherited ones, and skips nulls. Use `[MapInternal]` to merge a nested object instead of replacing it.
- Removing or renaming a serialized type or enum value makes old settings files fail to load. Add a migration in `ConfigurationStorage.DropRemovedEngines`, as was done for Papago and Tesseract.

## Common changes

- **Translator:** derive from `BaseTranslator<TContainer>`, then update the `Translators` enum and `TranslatorFactory`. For an API key, follow DeepL in `TranslationConfiguration`, `LanguagesSettingsViewModel` and its view.
- **OCR engine:** implement `IOCREngine`, add an `OcrConfiguration` subclass with an `[XmlInclude]` on the base class, then update `OcrGeneralConfiguration.Default`, `OcrEnginesFactory` and the OCR settings view and view model.
- **Language:** update the `Languages` enum and `LanguageDescriptorFactory`. Set `TranslationOnly = true` unless there is an OCR scoring model for it.
- **UI text:** add the key to all three files in `src/Translumo/Resources/Localization/` (en-US, ru-RU, zh-CN).
- **Python calls:** go through `PythonEngineWrapper.Execute`, which takes the GIL.
- **Version:** set in `src/Translumo/AssemblyInfo.cs`, not the csproj.
- **README:** mirror user-facing changes in `docs/README-RU.md`.

## Unused code

- `MainWindow.xaml` and its code-behind are excluded from the build.
- Nothing opens `UI/TranslationOverlay` (the Anki export window). The live overlay is `MVVM/Views/ChatWindowView`.
