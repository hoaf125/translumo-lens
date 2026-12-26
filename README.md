[![License](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](https://opensource.org/licenses/Apache-2.0)
[![Github All Releases](https://img.shields.io/github/downloads/ramjke/Translumo/total.svg)]()

<p align="center">
  <img width="670" src="https://github.com/ramjke/Translumo/assets/29047281/8985049f-ea1c-428e-94be-042ece66cb54">
</p>
  <h2 align="center" style="border: 0">Advanced Real-Time Screen Translator</h2>

<p align="center"><strong>English</strong> | <a href="docs/README-RU.md"><strong>Русский</strong></a></p>

## Sibling Project
This project has a sibling called **[Lookupper](https://lookupper.com/screen-translator/)** — a screen dictionary for language learning. It is similar to Translumo but built for a different purpose. Lookupper is built to help you *learn* a language, not just depend on a translator forever.

Lookupper is commercial project with a free version. If you find it useful and decide to grab the Pro version, you'll also be supporting the development of both Lookupper and Translumo.

## Download Translumo

**Direct download link to the latest version:**  
[Translumo_1.1.0.zip](https://github.com/ramjke/Translumo/releases/download/v.1.1.0/Translumo_1.1.0.zip)   
After downloading, unzip the archive and run `Translumo.exe`.

Version 1.1.0 moves DeepL and Yandex onto their official APIs, so both now need an API key. Google Translate still works with no setup. The full list of changes is on the [Releases page](https://github.com/ramjke/Translumo/releases).

## Main Features

- **High text recognition precision**  
  Translumo allows combining multiple OCR engines simultaneously. It uses a machine learning model to score each OCR result and selects the best one.  

  <p align="center">
    <img width="740" src="https://github.com/ramjke/Translumo/assets/29047281/649e5fab-a5de-4c54-a3d8-f7ea95b8f218">
  </p>

- **Game oriented**  
  Designed for real-time translation in PC games, but works anywhere on the screen with any application.

- **Low latency**  
  Several optimizations reduce system impact and minimize latency between text appearance and translation.

- **Integrated modern OCR engines**: Windows OCR (recommended), EasyOCR

- **Available translators**: Google Translate (works out of the box), DeepL (needs a free API key), Yandex Translate (needs a Yandex Cloud API key), or your own local AI model.

- **Supported recognition languages**: English, Russian, Japanese, Chinese (Simplified), Korean.

- **Supported translation languages**: English, Russian, Japanese, Chinese (Simplified), Korean, French, Spanish, German, Portuguese, Italian, Vietnamese, Thai, Turkish, Arabic, Greek, Brazilian Portuguese, Polish, Belarusian, Persian, Indonesian, Bulgarian, Czech, Danish, Estonian, Finnish, Hungarian, Lithuanian, Latvian, Dutch, Romanian, Slovak, Slovenian, Swedish, Ukrainian.

## System Requirements

### Minimal requirements to use Windows OCR
- Windows 10 version 2004 (build 19041) or later, or Windows 11
- DirectX 11 compatible GPU
- 2 GB RAM

### Minimal requirements to use EasyOCR
- NVIDIA GPU with CUDA SDK 11.8 support (GTX 750, 8xxM, 9xx series or newer)
- 8 GB RAM
- At least 5 GB of free storage space

## How to Use

![Preview](https://github.com/ramjke/Translumo/blob/7f4a73ffba0e5a0090ea0bfc3d72acb99832a0f4/docs/preview-EN.gif)

1. Start Translumo. The settings window opens; after you close it, the app keeps running in the system tray
2. Select languages: the one to translate from and the one to translate to
3. Press **Ctrl+Alt+T** to translate the whole screen, or **Ctrl+Q** to select a region and translate only it
4. Click anywhere (or press **Esc**) to close the translation

To see the original text next to the translation of a region, turn on **Keep region result, show original text** in the settings (off by default). The result then stays open until you close it, can be moved, and both texts can be selected and copied. If some words were recognized wrong, correct the original text and press **Enter** (**Shift+Enter** adds a line) or the button above it to translate it again. Translating something else replaces it.

To copy a region to the clipboard as an image without translating it, press **Ctrl+Alt+C** and select the region. The image is copied at once and opens in an editor, where you can add arrows, lines, shapes and freehand drawings or blur parts of it. Press **Ctrl+C** (or the copy button) to copy the edited image instead and close the editor, or **Ctrl+S** to save it as a file; **Esc** closes it without copying.

**Alt+G** opens the settings again. All shortcuts can be changed there. Text recognition engines, text size, speech and interface language are under **More settings**.

### Which OCR Engine to Use

**WindowsOCR** is fast, and for most text it is all you need.

EasyOCR is worth turning on when the text uses an unusual font or sits on a busy background — it copes with that noticeably better. In exchange it is slower and needs an Nvidia GPU. It also reads outlined comic lettering (for example, black letters with a white outline on a black background) much better: Translumo cleans up such text before recognition.

### Select a Minimal Region
A smaller region decreases the chance of picking up random letters from the background. Larger frames take longer to process.

### Use a Local AI Model
Translumo can translate with any server that has an OpenAI-compatible API, such as Ollama, LM Studio or llama.cpp. Select **Translation engine -> Local AI model** and fill in:

- **Server address**: the base address of the API, for example `http://127.0.0.1:11434/v1` for Ollama
- **Model**: the model name as the server knows it
- **API key**: only if your server requires one

**Test connection** checks these values. With **Use Google as a backup** turned on, the text is sent to Google Translate whenever the local model fails; turn it off to keep all text on your computer.

### Set Up the DeepL API Key
DeepL works through its official API, so it needs a key. Create one for free at [deepl.com/pro-api](https://www.deepl.com/pro-api) — the free plan covers 500,000 characters per month — then paste it into **DeepL API key** in the settings. The field only appears when DeepL is selected as the translator. Both free and paid keys work; Translumo picks the right endpoint automatically.

### Set Up the Yandex API Key
Yandex Translate also works through its official API. Create an API key in the [Yandex Cloud console](https://yandex.cloud/en/docs/iam/operations/api-key/create) for a service account with the `ai.translate.user` role, then paste it into **Yandex API key** in the settings. The field only appears when Yandex is selected as the translator.

### Use Borderless or Windowed Modes in Games (Not Fullscreen)
These modes are required to show the translation over the game. If your game does not support them, use tools like [Borderless Gaming](https://github.com/Codeusa/Borderless-Gaming).

## FAQ

**Q: I get "Failed to capture screen" or nothing happens after translation starts**  
A: Ensure the target window is active. Restart Translumo or reopen the target window if needed.

**Q: EasyOCR package download failed**  
A: Try reinstalling while connected to a VPN.

**Q: DeepL does not translate**  
A: Check **DeepL API key** in the settings. "The API key was rejected" means the key is wrong or expired; "translation quota exceeded" means the monthly character limit for that key is used up.

**Q: Yandex does not translate**  
A: Check **Yandex API key** in the settings. "The API key was rejected" means the key is wrong; "no access to the translate service" means the service account is missing the `ai.translate.user` role.

**Q: Hotkeys don't work**  
A: Another application may already use the same shortcut; the settings show a warning next to it. Choose another one there.

## Build

*Visual Studio 2022 and .NET 8 SDK are required.*

1. Clone the repository (the **master** branch always corresponds to the latest release):

    ```bash
    git clone https://github.com/ramjke/Translumo.git
    ```

> Note: During the build, **binaries_extract.bat** will automatically download and extract models and Python binaries (~400 MB) to the target output directory.

## Credits

- [Material Design In XAML Toolkit](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit)  
- [OpenCvSharp](https://github.com/shimat/opencvsharp)  
- [Python.NET](https://github.com/pythonnet/pythonnet)  
- [EasyOCR](https://github.com/JaidedAI/EasyOCR)  
- [Silero TTS](https://github.com/snakers4/silero-models)  

## Alternative Solutions

- [Lookupper](https://lookupper.com) — on-screen dictionary and translator for language learning.
- [ScreTran](https://github.com/PavlikBender/ScreTran) — simple screen translator.
- [ScreenTranslator](https://github.com/OneMoreGres/ScreenTranslator) - screen capture, OCR and translation tool.

