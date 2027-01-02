# Mascotte

[日本語](README.md) | **English**

A 3D desktop mascot that strolls across your screen and sits on your windows. Connect an AI and it talks back, with a voice and speech bubbles.

![Rinko, Iris and Nero](docs/images/three.png)

> The app's menus and the characters' built-in lines are in **Japanese only** for now. The [English manual](docs/manual.en.md) lists what each menu item means.

The name is the Italian word *mascotte*: a lucky charm, someone who brings good fortune. In Japanese it is read マスコッテ (*masukotte*).

## What it does

- **Lives on your desktop**: walks, skips, sits on windows, lies down, and peeks out from odd places
- **Plays with you**: pick a character up, or watch two of them play rock-paper-scissors
- **Chats**: Claude, ChatGPT, Gemini, or an AI that runs only on your own computer (Ollama, LM Studio)
- **Speaks**: choose irodori-cpu, VOICEVOX or AivisSpeech (Japanese voices)
- **Make new voices** (Mac): the included app 「Irodoriの声」 makes a voice from a written description or your own recording (Japanese UI, macOS 14 or later)
- **Takes your own characters**: add any VRM model from the settings window

It also works as a plain animated mascot, with no AI or voice set up.

## Characters

| Name | About |
|---|---|
| Rinko (凛子) | A girl with long auburn hair. Dependable, a little stubborn, and mad about grilled squid |
| Iris (アイリス) | A mysterious vampire girl who loves her pale blue dress and red drinks |
| Nero (ネロ) | A black-cat boy with ears and a tail. Blunt, but secretly lonely |

## Requirements

| | |
|---|---|
| Mac | Apple silicon (M1 or later), macOS 12 or later. Voice input needs macOS 26 or later |
| Windows | 64-bit Windows. Voice input needs Windows 11 |

## Getting started

1. Download the zip for your computer from [Releases](https://github.com/nuruboai/Mascotte/releases) and unpack it.
2. Open `Mascotte` inside the folder. **On Windows, keep everything in the folder together.**
3. **Right-click** the mascot for the menu. **Double-click** it to start talking.
4. **To hear a voice, you need a voice app or voice data.** Right-click → 「設定…」 (Settings) → 「声のつなぎ方」 (Voice connections). The default is VOICEVOX on Windows (install it separately and keep it running) and irodori-cpu on Mac (download about 1.8 GB once from the same screen).
5. **To chat, you need an AI set up.** See [Connecting an AI](docs/manual.en.md#connecting-an-ai).

If you see a warning the first time, read [Opening it for the first time](docs/manual.en.md#opening-it-for-the-first-time).

The full guide is in the **[manual](docs/manual.en.md)**.

> **About Muse**: chatting with it has been confirmed to work, but it is not included because it is unclear whether the terms allow it to be distributed.

## Conversations and privacy

- What you say is sent to the AI company you choose. With Ollama or LM Studio, it stays on your computer.
- The options 「アプリと同じクロード」 (same Claude as your app) and 「いつものChatGPT」 (your usual ChatGPT) **also read the notes and recent conversations that Claude Code or Codex keeps on your computer, and send them to that company**. Don't pick them if you don't want that.
- Nothing is sent to the author.

## Plans

There are no dates for these, but they are next on the list.

- **Windows**: stop the Windows voice typing panel from appearing when you press 「話す」 (Talk)
- **Windows**: turn speech into text entirely on your own computer, without sending your voice anywhere (the Mac version already works this way)

## License

- **Code**: [MIT License](LICENSE)
- **Characters (3D models, voices, names)**: not MIT. See the [character terms](CHARACTERS.md). **The models may not be redistributed.**
- **Third-party components**: [THIRD_PARTY.md](THIRD_PARTY.md)

Claude, ChatGPT, Gemini and other names belong to their owners. This is a personal project and is not affiliated with or endorsed by those companies.

## Building it yourself

See [Building](docs/build.md). It uses Unity 6000.3.20f1.

## Author

nurubo — <https://nuruboai.com>
