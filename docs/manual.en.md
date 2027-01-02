# Mascotte Manual

[日本語](manual.ja.md) | **English** | [Back to README](../README.en.md)

The app itself is in Japanese. Menu names appear here as 「日本語」 with their meaning.

- [Opening it for the first time](#opening-it-for-the-first-time)
- [Mouse controls](#mouse-controls)
- [Menu](#menu)
- [Connecting an AI](#connecting-an-ai)
- [Giving it a voice](#giving-it-a-voice)
- [Talking by microphone](#talking-by-microphone)
- [What suits your computer](#what-suits-your-computer)
- [Settings window](#settings-window)
- [Adding your own character](#adding-your-own-character)
- [Adding another AI](#adding-another-ai)
- [Where data is kept, and how to remove it](#where-data-is-kept-and-how-to-remove-it)
- [Troubleshooting](#troubleshooting)

## Opening it for the first time

This app is not registered with Apple's or Microsoft's paid developer programs, so you may see a warning the first time. Go on only if **you downloaded it from the [Releases page on GitHub](https://github.com/nuruboai/Mascotte/releases) (`github.com/nuruboai/Mascotte/releases`)**.

**Mac**

1. Open `Mascotte` from the unpacked zip. If a warning appears, click **Done**. **Do not click "Move to Trash".**
2. Open **System Settings** → **Privacy & Security**, scroll down, and click **Open Anyway**.
3. Confirm with Touch ID or your password, then click **Open Anyway** again.

After that it opens normally. The first start may take a little longer while the app gets ready.

**Windows**
1. If a blue window appears, click **More info**.
2. Click **Run anyway**.

## Mouse controls

| Do this | What happens |
|---|---|
| Right-click | Opens the menu |
| Double-click | Opens the chat box |
| Drag | Picks the character up |
| Scroll over the body | Changes its size (remembered next time) |

## Menu

| Item | Meaning |
|---|---|
| 「話しかける」 | Talk. Type and press Enter |
| 「歩く」 | Walk, skip or stroll |
| 「窓に座る」 | Sit on a window |
| 「座る」 | Sit on the floor |
| 「寝転がる」 | Lie down |
| 「しぐさ」 | Gestures: yawn, wave, heart and more |
| 「遊ぶ」 | Play: peek out, hang from a window and more |
| 「大きさ」 | Size |
| 「声」 | Choose a speaker, or mute |
| 「みんな」 | Call the other characters, or choose who appears at start |
| 「〇〇と遊ぶ」 | Play with another character standing next to this one |
| 「設定…」 | Settings |
| 「終わる」 | Quit (this character only) |

![Some poses](images/poses.png)

## Connecting an AI

To chat, set up any one of these. Without one, the mascot still moves around.

### Claude, ChatGPT or Gemini

You need the **command-line (CLI) version**. The ordinary app or website is not enough. Install it from the official page and **sign in once with your own account**.

| AI | Official install page | Sign in |
|---|---|---|
| Claude (Claude Code) | <https://code.claude.com/docs/en/setup> | run `claude` in a terminal |
| ChatGPT (Codex CLI) | <https://learn.chatgpt.com/docs/codex/cli> | run `codex` in a terminal |
| Gemini (Antigravity CLI) | <https://antigravity.google/docs/install/?tab=cli> | run `agy` in a terminal |

- Check each official page for supported plans and prices. Chats use your own plan's allowance.
- To check the setup, right-click → 「設定…」 (Settings) → 「AIのつなぎ方」 (AI connections). 「CLI版が入っているよ」 means the CLI was found.
- There are two Claude options. 「クロード」 is for ordinary chat. 「アプリと同じクロード」 and 「いつものChatGPT」 also read and send the notes and recent conversations kept on your computer.

### An AI that runs only on your computer

Your conversations stay on your computer. Install [Ollama](https://ollama.com) (recommended) or [LM Studio](https://lmstudio.ai), add one model, and **start it before you chat**.

### About Muse

The author has confirmed, on their own computer, that the mascot can also chat with Meta's Muse. However, it is not clear whether the terms allow the connection to be distributed, so **it is not included in this app**.

## Giving it a voice

Right-click → 「設定…」 → 「声のつなぎ方」 (Voice connections). All of these voices speak Japanese. Until one is set up, the mascot talks in speech bubbles only. The default is VOICEVOX on Windows and irodori-cpu on Mac.

| Voice engine | What you need |
|---|---|
| irodori-cpu | Download the voice data once from the same screen (about 1.8 GB) |
| VOICEVOX | Install the app from the [official site](https://voicevox.hiroshiba.jp/) |
| AivisSpeech | Install the app from the [official site](https://aivis-project.com/) |

If you use VOICEVOX or AivisSpeech voices in videos and the like, check the **terms for each speaker**.

### Make a new voice (Mac)

The Mac folder includes 「Irodoriの声」 (macOS 14 or later, Japanese UI), which makes voices for irodori-cpu. Download the irodori-cpu voice data first. The first time, it needs the same "Open Anyway" steps as Mascotte.

1. Press 「新しい声を作る」, describe the voice in words and pick a personality.
2. Press 「6つ作ってみる」, listen, and choose one.
3. Name it and register it. It then appears under 「話す人」 on each character's settings page.

You can also use a recording. **Use only your own voice, or a voice whose owner has agreed.**

## Talking by microphone

Press 「話す」 (Speak) in the chat box and talk. It sends when you stop. Japanese is expected.

- **Mac** (macOS 26 or later): speech is recognised on your Mac only
- **Windows** (Windows 11): it uses Windows voice typing, so **your voice is sent to Microsoft**. Pressing 「話す」 (Talk) opens the Windows voice typing panel

## What suits your computer

| Computer | AI | Voice |
|---|---|---|
| Ordinary laptop | An online AI such as Claude | irodori-cpu or VOICEVOX |
| With a graphics card, or a Mac with plenty of memory | Ollama works too | Any |

Without a graphics card, or with around 16 GB of memory, an AI running on your own computer can be very slow. If movement is choppy, turn on 「軽い動きにする」 (Lighter motion) in the settings.

## Settings window

Right-click → 「設定…」. Changes save by themselves.

- **Each character's page**: name, size, 3D model, personality, set lines, AI, voice, ways of sitting
- **General page**: what to call you, the default AI, who appears at start, AI and voice connections

## Adding your own character

1. In the settings, press 「＋ 新しい子」 (New character).
2. Choose a VRM file (.vrm).
3. Write a name and a personality.

**Always check the terms of the model you use.** 「この子をしまう」 (Put away) moves a character to the 「しまった子」 folder. It is not deleted.

## Adding another AI

If a service speaks the same format as OpenAI, add one JSON file to the `AI` folder and it appears in the menu. On Mac the folder is `~/Library/Application Support/nurubo/Mascotte/AI` (create it if missing). On Windows it is the `AI` folder next to `Mascotte.exe`.

```json
{
  "name": "Name shown in the menu",
  "order": 10,
  "kind": "openai",
  "url": "https://api.example.com/v1",
  "model": "model-name",
  "seconds": 120,
  "keyEnv": "EXAMPLE_API_KEY",
  "keyPage": "https://example.com/api-keys"
}
```

**Never write an API key in the JSON.** Reopen the app and paste the key in 「設定…」 → 「AIのつなぎ方」. Check the service's prices and terms yourself.

## Where data is kept, and how to remove it

Chat history and downloaded voice data are kept outside the app folder, so deleting the app folder does not remove them. On Mac, settings and characters are also kept there, in the `home` folder.

| | Location |
|---|---|
| Mac | `~/Library/Application Support/nurubo/Mascotte` |
| Windows | `%USERPROFILE%\AppData\LocalLow\nurubo\Mascotte` |

To remove everything, delete the app folder and the folder above. On Mac, voices made with 「Irodoriの声」 are in its `voices` folder, so copy any you want to keep first. Audio files (wav) saved from 「Irodoriの声」 stay in `~/Music/Irodoriの声`.

## Troubleshooting

| Problem | What to do |
|---|---|
| 「CLI版が必要だよ」 (the CLI is needed) | Install the CLI and sign in. See [Connecting an AI](#connecting-an-ai) |
| 「ログインが切れているみたい」 (signed out) | Sign in again in a terminal |
| 「利用枠を使い切ったみたい」 (allowance used up) | Wait a while, or choose another AI |
| Text appears but there is no voice | Check that the voice app is running, or that the voice data is downloaded |
| The microphone does not work | On a Mac, allow it in System Settings → Privacy & Security → Microphone |
| It will not sit on a window | Pick the character up and let go near the top edge of a window. This works in the middle of the screen too. On its own, it only sits on windows near the left or right edge of the screen. Leave space above the window |

Still stuck? Tell us in [Issues](https://github.com/nuruboai/Mascotte/issues). **Please don't post API keys or your conversations.**
