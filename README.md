<p align="center">
  <img width="96" alt="" src="src/Translumo/Resources/Icons/logo.png">
</p>
<h1 align="center">Translumo Lens</h1>
<p align="center">Translate any text on your Windows screen with a hotkey: video subtitles, comics and images. Also a screen capture tool for everyday use.</p>
<p align="center"><strong>English</strong> | <a href="docs/README-RU.md"><strong>Русский</strong></a></p>

Translumo Lens is a fork of [Translumo](https://github.com/ramjke/Translumo) by Aleksei Vekhov, Danil Iushkov and the Translumo community. The app itself is still called Translumo.

## Features

- **Translate a region once.** Press a shortcut and the translation appears next to the original text. One click outside of it closes it.
- **Translate a region continuously.** Select where subtitles or dialogs appear, and every new text there is translated until you stop it.
- **Fix and translate again.** Keep the original text next to the translation, correct wrongly recognized words and translate again without a new capture.
- **Your choice of translator.** Google Translate works without setup. DeepL, Yandex Translate and local AI models are supported too.
- **Better recognition of comics and subtitles.** Outlined and handwritten-style letters are cleaned up before recognition. If both recognition engines are on, the better result is used.
- **Copy a region as an image.** Add arrows, lines, shapes and freehand drawings or blur parts of it, then copy or save it.
- **Made for games.** Works over borderless and windowed games, with keyboard or gamepad shortcuts.
- **Reads translations aloud** with Windows voices, if you turn it on.

### What is different from Translumo

| | Translumo Lens |
|---|---|
| Translation | Once on request, or continuously, shown next to the captured text |
| Translators | Adds local AI models with an OpenAI-compatible API |
| Text recognition | Adds cleanup of outlined text and handwritten capitals |
| Region result | Can stay open with the editable original text |
| Screenshots | Adds copying a region as an image, with a small editor |

## Requirements

- Windows 11, or Windows 10 version 2004 (build 19041) or later, 64-bit
- An internet connection, unless you use a local AI model

EasyOCR is optional and also needs:

- An NVIDIA graphics card that supports CUDA 11.8
- 8 GB of RAM
- About 5 GB of free disk space

## Install

There is no ready-made download of this version yet, so build it from source. The [releases of the original project](https://github.com/ramjke/Translumo/releases) don't include the changes listed above.

1. Install [Git](https://git-scm.com/downloads) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Download the source code. The path to the folder must contain only English letters:

    ```powershell
    git clone https://github.com/hoaf125/translumo-lens.git
    ```

3. Open the `translumo-lens` folder and run `mytranslumo.bat`.

The first start builds the app and downloads about 400 MB of recognition files. Later starts are immediate. After updating or changing the code, close Translumo and rebuild it:

```powershell
.\mytranslumo.bat build
```

## Use

1. Start Translumo and select the languages to translate from and to.
2. Close the settings. The app keeps running in the system tray.
3. Press a shortcut:

| Shortcut | Action |
|---|---|
| **Ctrl+Q** | Select a region and translate it |
| **Ctrl+Alt+T** | Select a region and translate it continuously; press again to stop |
| **Ctrl+Alt+C** | Select a region, copy it as an image and edit it |
| **Alt+G** | Open the settings |

Press **Esc** while selecting a region to cancel. Click outside of a single translation or press **Esc** to close it. Its text can be selected and copied with **Ctrl+C**, and its edges and corners resize it. All shortcuts can be changed in the settings.

> [!TIP]
> Select as little around the text as possible. Recognition is faster and picks up fewer random letters from the background.

### Translate continuously

Press **Ctrl+Alt+T** and select the region where new texts appear, for example subtitles. A thin light border marks the region while it is translated, and a small window next to it shows the translations, with the last one highlighted. You can drag the window by its top row, even over the region, and resize it by its edges and corners. It doesn't take the focus from the game or video until you click its text.

To copy translations, select the text and press **Ctrl+C**, or press the copy button. If nothing is selected, the button copies all of them.

To translate another place, drag the border by its edge to move the region, or by a corner to resize it.

To stop, press **Esc**, press the shortcut again or close the window. The game or video gets **Esc** too, so opening a game menu with it also stops the translation.

### Keep the original text

Turn on **Keep region result, show original text** in the settings. The result of a region then stays open until you close it or translate something else. You can move it, resize it by its edges and corners, and copy both texts.

If a word was recognized wrong, correct the original text and press **Enter** to translate it again. **Shift+Enter** adds a line.

### Edit a copied region

The region is on the clipboard as soon as you select it, so you can close the editor if you don't need to change anything.

| Shortcut | Action |
|---|---|
| **Ctrl+C** | Copy the edited image and close the editor |
| **Ctrl+S** | Save it as a PNG file |
| **Ctrl+Z** / **Ctrl+Y** | Undo / redo |
| **Esc** | Close without copying; asks first if there are changes |

## Languages

- **Recognized on the screen:** English, Russian, Japanese, Chinese (Simplified), Korean.
- **Translated to:** all of the above, and Arabic, Belarusian, Bulgarian, Czech, Danish, Dutch, Estonian, Finnish, French, German, Greek, Hungarian, Indonesian, Italian, Latvian, Lithuanian, Persian, Polish, Portuguese, Portuguese (BR), Romanian, Slovak, Slovenian, Spanish, Swedish, Thai, Turkish, Ukrainian, Vietnamese.
- **Interface:** English, Russian, Chinese (Simplified).

## Choose a text recognition engine

Both engines are under **More settings** and can be used together.

| | Windows OCR | EasyOCR |
|---|---|---|
| Best for | Most text | Unusual fonts, busy backgrounds, comics |
| Speed | Fast | Slower |
| Needs | Nothing extra; Windows may ask to install a language | An NVIDIA graphics card and a download of about 5 GB |

To install EasyOCR, turn it on in the settings and confirm the download. It can take from a few minutes to an hour.

## Choose a translator

Select it under **Translation engine** in the settings.

| Translator | What it needs |
|---|---|
| Google Translate | Nothing |
| DeepL | An API key |
| Yandex Translate | A Yandex Cloud API key |
| Local AI model | A server on your computer or network |

### Local AI model

Any server with an OpenAI-compatible API works, for example Ollama, LM Studio or llama.cpp.

- **Server address:** for example `http://127.0.0.1:11434/v1` for Ollama
- **Model:** the model name as the server knows it
- **API key:** only if the server requires one

Press **Test connection** to check them.

> [!IMPORTANT]
> **Use Google as a backup** is on by default and sends the text to Google Translate when the local model fails. Turn it off to keep all text on your own server.

### DeepL

Create an API key at [deepl.com/pro-api](https://www.deepl.com/pro-api) and paste it into **DeepL API key**. Both free and paid keys work.

### Yandex Translate

[Create an API key](https://yandex.cloud/en/docs/iam/operations/api-key/create) for a service account with the `ai.translate.user` role and paste it into **Yandex API key**.

## Troubleshooting

**The translation doesn't appear over a game.** Switch the game to borderless or windowed mode. If it has no such mode, try [Borderless Gaming](https://github.com/Codeusa/Borderless-Gaming).

**A shortcut does nothing.** Another app may already use it. The settings show a warning next to such shortcuts; choose another one there.

**The text is recognized wrong.** Select a smaller region and check the language to translate from. For comics and unusual fonts, turn on EasyOCR.

**DeepL or Yandex doesn't translate.** The message tells the reason:

| Message | Meaning |
|---|---|
| The API key was rejected | The key is wrong or has expired |
| Translation quota exceeded | The DeepL key has reached its character limit |
| No access to the translate service | The Yandex service account doesn't have the `ai.translate.user` role |

**EasyOCR can't be installed.** Check the internet connection and free disk space, then turn it on again. In some countries the download works only through a VPN.

**The app doesn't start.** Move it to a folder whose path contains only English letters, for example `C:\translumo-lens`.

If nothing helps, look at the files in the `Logs` folder next to `Translumo.exe` and [open an issue](https://github.com/hoaf125/translumo-lens/issues).

## Development

Check that the code compiles without the 400 MB download:

```powershell
dotnet build Translumo.sln -p:SkipBinariesExtract=true
```

An app built this way starts, but can't translate. [CLAUDE.md](CLAUDE.md) describes the structure of the code.

## Credits

- [Translumo](https://github.com/ramjke/Translumo), the project this one is based on
- [EasyOCR](https://github.com/JaidedAI/EasyOCR)
- [Material Design In XAML Toolkit](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit)
- [OpenCvSharp](https://github.com/shimat/opencvsharp)
- [Python.NET](https://github.com/pythonnet/pythonnet)

## License

[Apache License 2.0](LICENSE), the same as the original project.
