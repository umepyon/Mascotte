# 組み立て方 / Building

[README](../README.md) | [English README](../README.en.md)

## 日本語

1. Unity **6000.3.20f1** を入れます。Windows版を作るときは「Windows Build Support (Mono)」も入れます。
2. 組み立てます。できたものは `Build/` に入ります。

   ```bash
   /Applications/Unity/Hub/Editor/6000.3.20f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath MascotApp -executeMethod Builder.Mac -logFile -
   ```

   Windows版は `Builder.Windows` です。
3. **3Dモデルと声は、このリポジトリに入っていません。** `Characters/その子/` に、自分のVRMを `model.vrm` という名前で置いてください。
4. irodori-cpu の声を使うときは、[irodori-cpu](https://github.com/nyosegawa/irodori-cpu) の実行ファイルを `Voice/irodori-cpu/` に置きます。Windows用は `Tools/windows/irodori-cpu/build.sh` で組み立てます。
5. `MascotApp/Native/` を直したときは、Macで `作る.sh` を動かします。
6. 配るフォルダは `Tools/まとめる.sh` で作ります。使い方は、ファイルの先頭に書いてあります。

アプリは、自分の場所から上へたどって `settings.json` を探します。なければ、アプリの中の `Contents/Resources/Mascotte` を、最初の1回だけ `~/Library/Application Support/nurubo/Mascotte/home` へ写して使います。配るMac版はこの形です。

## English

1. Install Unity **6000.3.20f1**. To build for Windows, add "Windows Build Support (Mono)".
2. Run the command above. Use `Builder.Windows` for Windows. Output goes to `Build/`.
3. **The 3D models and voices are not in this repository.** Put your own VRM at `Characters/<name>/model.vrm`.
4. For irodori-cpu voices, put the [irodori-cpu](https://github.com/nyosegawa/irodori-cpu) executable in `Voice/irodori-cpu/`. `Tools/windows/irodori-cpu/build.sh` builds it for Windows.
5. After changing `MascotApp/Native/`, run `作る.sh` on a Mac.
6. `Tools/まとめる.sh` assembles the folder to distribute. Usage is at the top of the file.

The app looks upwards from its own location for `settings.json`. If there is none, it copies `Contents/Resources/Mascotte` inside the app to `~/Library/Application Support/nurubo/Mascotte/home` once and uses that. The Mac release works this way.
