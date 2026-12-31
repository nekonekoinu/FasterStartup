# Faster Startup

A code mod for Cities: Skylines II that shortens the start of the game when you use many mods.

**Status: public beta** (game version 1.7). Paradox Mods: [Faster Startup](https://mods.paradoxplaza.com/mods/173432/Windows)

日本語の説明は[下](#日本語)にあります。

## AI disclosure

This mod was developed with the help of AI (Claude by Anthropic). The English texts, including this README and the English in-game texts, were written with AI.

## Measured

One start each, from starting the game:

| | Main menu after | Every mod ready after |
|---|---|---|
| Mod not installed (*) | 7:17 | 14:56 |
| Installed, default settings | 2:41 | 10:17 |
| Installed, with "Shorter waits between mods" | 2:24 | 5:46 (later starts: up to 6:44) |

(*) Measured with the speed-up turned off in the options, which is the same as not having it. The last start before the mod was installed took 16:36.

973 mods (130 of them with code), 217,418 assets, 842 packages (.cok), 86 GB. AMD Ryzen 9 9950X3D, 128 GB of memory, NVMe SSD, Windows 11. Game version 1.7.0f1, versions 0.2.1 and 0.2.2 of this mod (later starts: 0.2.5 to 0.4.0).

## When it helps

- **Many mods, many files, many code mods.** The game compares every file with every mod, and searches all files again for each library a code mod refers to. This work grows with the number of files *times* the number of mods or libraries, so the saving grows much faster than the number of mods.
- **"Shorter waits between mods"** saves three of the four frames of each wait: one per mod, and one per 128 prefabs. The lower the frame rate while the mods are being switched on, the more time that is.
- With up to about a hundred mods, expect seconds rather than minutes (an estimate, not measured).
- It does not shorten the start of the game itself, the mods' own preparations or the loading of a city, and it does not change the frame rate.

## Two parts

When the game starts, it first checks the files of all your mods. With many mods, this check alone takes minutes. A normal mod only starts running when most of this check is over, which is too late to speed it up. Local mods are not reliably early enough either. So the speed-up is started before the check begins, from the game's own folder:

- **`FasterStartup`** is the mod on Paradox Mods: the options and the install button. It carries the other part in the folder `.early`, which the game skips. On its own it speeds up nothing.
- **`FasterStartupEarly`** (`FasterStartup.Early.dll`) does the work. It is started by [UnityDoorstop](https://github.com/NeighTools/UnityDoorstop) 4.5.0 from the folder of `Cities2.exe`.

The mod adds these files next to `Cities2.exe` only when the player presses "Install or update" and agrees. It never installs, updates or removes anything on its own.

- `winhttp.dll` (UnityDoorstop, unmodified, LGPL 2.1), `doorstop_config.ini`, `FasterStartup\FasterStartup.Early.dll` and `FasterStartup\LICENSES.txt`. No file of the game is changed. If another framework (such as BepInEx) uses files of the same name, nothing is installed. Not available on Linux and Steam Deck.
- To turn it off by hand, delete `winhttp.dll`.
- It patches nothing until Unity has loaded the first scene. It does nothing for one start after two in a row that did not reach the main menu (`ModsData/FasterStartup/early_unfinished_starts.txt`), and nothing at all once the mod was missing at three starts in a row (`starts_without_mod.txt`), for example after unsubscribing.
- Its log is `Logs/FasterStartup.Early.log`; the last three are kept in `ModsData/FasterStartup/Logs`.

## How it works

The patches below use [Harmony](https://github.com/pardeike/Harmony) 2.2.2 to replace these parts of the game. The included copy is renamed to `FasterStartup.Harmony` (by `FasterStartupEarly/.lib/rename.ps1`), because it is loaded before any mod: under its usual name, all mods would use this version instead of the one the game picks from the copies included with the mods.

| Game code | What the mod changes |
|---|---|
| `FileSystemDataSource.Exists`, called for each library of each code mod | Looks the file up in an index instead of going through all files. The index is discarded when files are added or removed. |
| Registering the files of each mod | An ordinal comparison instead of a culture-sensitive one, and a buffer for reading package files. |
| `yield` of four frames after each mod | One frame. Off by default. |

Before patching, the mod checks that the game's code is what it expects: for the search, a fingerprint of the whole method; for the others, that the members they need are there and that the calls they replace occur the expected number of times. If a check fails after a game update, that speed-up stays off and the game works the usual way. The mod does not write to saves, cities or the files of other mods.

## Building

Requirements: Cities: Skylines II and the .NET SDK (8 or later; the projects target netstandard2.1). They reference the game's own assemblies; the official modding toolchain is not used.

```
dotnet build -c Release FasterStartup
```

- This builds both parts. If the game is not in the default Steam folder, add `-p:ManagedPath="<game folder>\Cities2_Data\Managed"`.
- Output: `%LOCALAPPDATA%\CS2ModsBuild\FasterStartup\bin\Release\netstandard2.1\`. `Directory.Build.props` keeps it out of the game's user data folder, which the game scans for mods.
- To try it, copy the output folder (with `.early`) to `Mods\FasterStartup` in the game's user data folder while the game is not running, and press the button in the options.

## Source layout

| File | What it does |
|---|---|
| `FasterStartup/Mod.cs`, `FasterStartupSetting.cs` | The options page, the buttons and the notification |
| `FasterStartup/EarlyInstall.cs` | Installing and removing the files in the game's folder |
| `FasterStartup/BugReport.cs` | The report and request buttons |
| `FasterStartup/Shared.cs` | What the two parts agree on |
| `FasterStartupEarly/Entrypoint.cs`, `Early.cs` | The start before the game, the settings and the safeguards |
| `FasterStartupEarly/LookupPatches.cs`, `PathIndex.cs` | The faster search and the faster registering of files |
| `FasterStartupEarly/WaitPatches.cs` | The shorter waits |
| `FasterStartupEarly/Fingerprint.cs` | The fingerprint of the game's search method |
| `FasterStartupEarly/StartupTimer.cs`, `TimingPatches.cs`, `StateRecord.cs` | Start times and, with "Detailed timing", a record of what was loaded |
| `*/tests/` | Checks run outside the game against the game's assemblies and real mod folders (read only): the answers of the patched code must be those of the original code |

## Bug reports and requests

In [Issues](https://github.com/nekonekoinu/FasterStartup/issues), in English or Japanese. "Report a problem" on the options page makes a zip of the logs, a list of your code mods and basic details of your PC, without your Windows user name, Steam ID, e-mail addresses and computer name, and opens the form; nothing is sent automatically.

## License

MIT, see [LICENSE](LICENSE). Includes Harmony by Andreas Pardeike, also under the [MIT License](FasterStartupEarly/.lib/LICENSE-Harmony.txt). Also includes UnityDoorstop 4.5.0 by NeighTools, unmodified, under the [LGPL 2.1](FasterStartupEarly/.doorstop/LICENSES.txt).

---

# 日本語

MODをたくさん使っているときの、Cities: Skylines II の起動時間を短くするコードMODです。

**公開β版です**（ゲーム 1.7 対応）。Paradox Mods: [Faster Startup](https://mods.paradoxplaza.com/mods/173432/Windows)

## AIの利用について

このMODはAI（AnthropicのClaude）の支援を受けて作成しました。英語の文章（このREADMEと、ゲーム内の英語の表示）はAIで作成しています。

## 計測結果

ゲームを起動してからの時間です。それぞれ1回の計測です。

| | メインメニューまで | すべてのMODの準備が終わるまで |
|---|---|---|
| このMODが未インストール（※） | 7分17秒 | 14分56秒 |
| インストール後、既定の設定 | 2分41秒 | 10分17秒 |
| インストール後、「MODごとの待ち時間を短縮」もオン | 2分24秒 | 5分46秒（その後の起動では最長6分44秒） |

※ オプションで高速化をオフにして計測しました。入れていないときと同じ動きです。実際に入れる前の起動は16分36秒でした。

MOD 973個（うちコードMOD 130個）、アセット 217,418個、パッケージ（.cok）842個、合計86GB。AMD Ryzen 9 9950X3D、メモリ128GB、NVMe SSD、Windows 11。ゲーム 1.7.0f1、このMODの版 0.2.1 と 0.2.2（その後の起動は 0.2.5〜0.4.0）。

## 効果が大きいとき

- **MOD、ファイル、コードMODが多いとき。** ゲームは、すべてのファイルをMODごとに照合し、コードMODが参照するライブラリ1つごとに全ファイルを調べ直します。処理の量は「ファイルの数 × MODやライブラリの数」で増えるので、縮む時間もMODの数が増える以上の勢いで大きくなります。
- **「MODごとの待ち時間を短縮」** は、4フレームの待ちを、1回につき3フレーム縮めます。待ちはMOD 1個ごとと、プレハブ128個ごとにあります。MODを有効にしている間のフレームレートが低いほど、効果が大きくなります。
- MODが100個くらいまでなら、縮むのは数分ではなく、長くても数十秒ほどとみられます（計測ではなく推定です）。
- ゲーム自体の起動、各MOD自身の準備、都市の読み込みは短くなりません。フレームレートも変わりません。

## 2つの部分

ゲームは起動するとき、まず全MODのファイルを確認します。MODが多いと、この確認だけで何分もかかります。しかし、普通のMODが動き始めるのは、この確認がほとんど終わった後なので、MODのままでは確認を速くできません。ローカルのMODも、確実に間に合うとは限りません。そこで、起動を速くする部品をゲームのフォルダーに追加し、確認が始まる前に動くようにします。

- **`FasterStartup`**: Paradox Modsで配布するMODです。設定画面とインストールボタンの担当で、部品を、ゲームが読み飛ばす `.early` フォルダーに入れて持っています。これだけでは起動は速くなりません。
- **`FasterStartupEarly`**（`FasterStartup.Early.dll`）: 起動を速くする部品です。`Cities2.exe` のあるフォルダーから、[UnityDoorstop](https://github.com/NeighTools/UnityDoorstop) 4.5.0 によって起動されます。

「インストール・更新」を押して同意したときだけ、次のファイルを `Cities2.exe` と同じ場所に追加します。自動でインストール・更新・削除をすることはありません。

- `winhttp.dll`（UnityDoorstop。改変なし、LGPL 2.1）、`doorstop_config.ini`、`FasterStartup\FasterStartup.Early.dll`、`FasterStartup\LICENSES.txt`。ゲームの元のファイルは変更しません。BepInExなどが同じ名前のファイルを使っているときは、何も追加しません。LinuxとSteam Deckでは使えません。
- 手作業で止めるには、`winhttp.dll` を削除します。
- Unityが最初の画面を読み込むまで、何も置き換えません。起動が2回続けてメインメニューまで届かなかった後の1回は、何もしません（`ModsData/FasterStartup/early_unfinished_starts.txt`）。サブスクライブを解除したときなど、MODのない起動が3回続いた後も、何もしなくなります（`starts_without_mod.txt`）。
- ログは `Logs/FasterStartup.Early.log` です。3回分の控えが `ModsData/FasterStartup/Logs` に残ります。

## 仕組み

[Harmony](https://github.com/pardeike/Harmony) 2.2.2 を使って、ゲームの次の処理を置き換えます。同梱しているコピーは、`FasterStartupEarly/.lib/rename.ps1` で名前を `FasterStartup.Harmony` に変えています。どのMODよりも先に読み込まれるので、元の名前のままだと、ゲームがMODの持つ Harmony の中から選んだものではなく、この 2.2.2 がすべてのMODで使われてしまいます。

| ゲームの処理 | 変更点 |
|---|---|
| `FileSystemDataSource.Exists`（コードMODのライブラリごとに呼ばれる） | 全ファイルを順に見る代わりに、索引で探します。ファイルが増減したら、索引を捨てて作り直します。 |
| MODごとのファイルの登録 | 言語に依存しない単純な文字の比較に変え、パッケージはまとめて読みます。 |
| MODごとの4フレームの待ち | 1フレームにします（既定ではオフ）。 |

置き換える前に、ゲームのコードが想定どおりかを確かめます。検索については処理全体を照合し、ほかについては、必要な部品があることと、置き換える呼び出しが想定どおりの数だけあることを確認します。ゲームの更新の後などに合わなければ、その高速化は行わず、ゲーム本来の方法で動きます。セーブ、都市、ほかのMODのファイルには書き込みません。

## ビルド

必要なものは、ゲーム本体と .NET SDK（8以降）です。公式のMOD用ツールは使いません。

```
dotnet build -c Release FasterStartup
```

- 2つの部分がまとめてビルドされます。ゲームがSteamの標準の場所にないときは、`-p:ManagedPath="<ゲームのフォルダー>\Cities2_Data\Managed"` を付けてください。
- 出力先は `%LOCALAPPDATA%\CS2ModsBuild\FasterStartup\bin\Release\netstandard2.1\` です。
- 試すときは、ゲームを終了した状態で、出力先のフォルダーの中身（`.early` を含む）をゲームのユーザーデータのフォルダーの `Mods\FasterStartup` へコピーし、オプションのボタンを押してください。

## 不具合の報告と要望

[Issues](https://github.com/nekonekoinu/FasterStartup/issues) へどうぞ。日本語で書いて大丈夫です。オプションの「不具合を報告する」を押すと、ログ、コードMODの一覧、パソコンの基本情報をまとめた zip を作り（Windowsのユーザー名、Steam ID、メールアドレス、パソコンの名前は取り除きます）、報告ページを開きます。自動では何も送りません。

## ライセンス

MITライセンスです（[LICENSE](LICENSE)）。Andreas Pardeikeさんの Harmony（[MITライセンス](FasterStartupEarly/.lib/LICENSE-Harmony.txt)）を同梱しています。NeighToolsの UnityDoorstop 4.5.0（改変なし、[LGPL 2.1](FasterStartupEarly/.doorstop/LICENSES.txt)）も同梱しています。
