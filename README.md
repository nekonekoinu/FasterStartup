# Faster Startup

A code mod for Cities: Skylines II that shortens the start of the game when you use many mods.

**Status: public beta** (game version 1.7). Paradox Mods: (link after publishing)

日本語の説明は[下](#日本語)にあります。

## AI disclosure

This mod was developed with the help of AI (Claude by Anthropic). The English texts, including this README and the English in-game texts, were written with AI.

## Measured

One PC, game version 1.7.0f1, 973 mods (130 of them with code), about 217,000 files, one start each:

| | Main menu after | Every mod ready after |
|---|---|---|
| Without the speed-up | 7:17 | 14:56 |
| Default settings (0.2.1) | 2:41 | 10:17 |
| With "Shorter waits between mods" (0.2.2) | 2:24 | 5:46 |

Two starts before the mod was made took 16:36 and 15:44.

## When it helps

- **Many mods, many files, many code mods.** The game compares every file with every mod, and searches all files again for each library a code mod refers to. This work grows with the number of files *times* the number of mods or libraries, so the saving grows much faster than the number of mods.
- **"Shorter waits between mods"** saves three frames per mod. The lower the frame rate while the mods are being switched on, the more time that is.
- With up to about a hundred mods, expect seconds rather than minutes (an estimate, not measured).
- It does not shorten the start of the game itself, the mods' own preparations or the loading of a city, and it does not change the frame rate.

## Two parts

The game loads mods from Paradox Mods only after the slow part of its start. Local mods are normally loaded before it (see the next section for the exception). So there are two mods:

- **`FasterStartup`** does the work. It has to be in the local `Mods` folder.
- **`FasterStartupInstaller`** is what you get on Paradox Mods. It carries the other one in the folder `.local`, which the game skips, and copies it to `Mods/FasterStartup` only when you press the button. It never installs, updates or removes anything on its own.

There is also an optional third part, **`FasterStartupEarly`**, see "The early part".

## Starts that are not sped up without the early part

After the login to Paradox Mods, `GameManager.RegisterPdxSdk` registers the mods of the playset. If the login and the synchronization are done within the first few seconds, the game waits for this registration before it loads any code mod, local ones included ("Preload Mods at boot" in `SceneFlow.log`). Otherwise it loads the local mods first and the playset later ("Defer Mods load"). Without the early part, only the second kind of start is sped up. On the PC measured above, 4 of 13 starts were of the first kind. The options page says so, and `startup_history.csv` marks these starts as `too late`.

## The early part

`FasterStartup.Early.dll` contains the same lookups as the local mod and is started by [UnityDoorstop](https://github.com/NeighTools/UnityDoorstop) 4.5.0 before the game itself, so they are in place before the first mod is registered. The local mod notices and leaves out its own. It is installed only with its own button on the installer's options page, next to `Cities2.exe`:

- `winhttp.dll` (UnityDoorstop, unmodified, LGPL 2.1), `doorstop_config.ini`, `FasterStartup\FasterStartup.Early.dll` and `FasterStartup\LICENSES.txt`. No file of the game is changed. If another framework (such as BepInEx) uses files of the same name, nothing is installed.
- It patches nothing until Unity has loaded the first scene. It does nothing if the local mod is gone or turned off, if the game's code is not what it expects, or for one start after two in a row that did not reach the main menu (`ModsData/FasterStartup/early_unfinished_starts.txt`).
- To turn it off by hand, delete `winhttp.dll`.
- Its log is `Logs/FasterStartup.Early.log`. How much time it saves at a start of the first kind has not been measured yet.

## How it works

The patches use [Harmony](https://github.com/pardeike/Harmony).

| Game code | What the mod changes |
|---|---|
| `FileSystemDataSource.Exists`, called for each library of each code mod | Looks the file up in an index instead of going through all files. The index is discarded when files are added or removed. |
| Registering the files of each mod | An ordinal comparison instead of a culture-sensitive one, and a buffer for reading package files. |
| `yield` of four frames after each mod | One frame. Off by default. |

Before patching, the mod checks that the game's code is what it expects: for the search, a fingerprint of the whole method; for the others, that the members they need are there and that the calls they replace occur the expected number of times. If a check fails after a game update, that speed-up stays off and the game works the usual way. The mod does not write to saves, cities or the files of other mods.

## Building

Requirements: Cities: Skylines II and the .NET SDK (8 or later; the projects target netstandard2.1). They reference the game's own assemblies; the official modding toolchain is not used.

```
dotnet build -c Release FasterStartupInstaller
```

- This builds both mods and the early part. If the game is not in the default Steam folder, add `-p:ManagedPath="<game folder>\Cities2_Data\Managed"`.
- Output: `%LOCALAPPDATA%\CS2ModsBuild\FasterStartupInstaller\bin\Release\netstandard2.1\`. `Directory.Build.props` keeps it out of the game's user data folder, which the game scans for mods.
- To install without the button, copy `FasterStartup.dll` and `0Harmony.dll` to `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\FasterStartup\` while the game is not running.

## Source layout

| File | What it does |
|---|---|
| `FasterStartup/LookupPatches.cs`, `PathIndex.cs` | The faster search and the faster registering of files |
| `FasterStartup/WaitPatches.cs` | The shorter waits |
| `FasterStartup/Fingerprint.cs` | The fingerprint of the game's search method |
| `FasterStartup/StartupTimer.cs`, `TimingPatches.cs`, `StateRecord.cs` | Start times and, with "Detailed timing", a record of what was loaded |
| `FasterStartup/LocalInstall.cs`, `EarlyInstall.cs` | Installing and removing the local mod and the early part (used by both mods) |
| `FasterStartup/BugReport.cs`, `ModLog.cs` | The report and request buttons (used by both mods), and copies of the log of the last three starts |
| `FasterStartup/tests/` | Checks run outside the game against the game's assemblies and real mod folders (read only): the answers of the patched code must be those of the original code |
| `FasterStartupEarly/` | The early part, UnityDoorstop and the license texts |
| `FasterStartupInstaller/` | The mod on Paradox Mods |

## Bug reports and requests

In [Issues](https://github.com/nekonekoinu/FasterStartup/issues), in English or Japanese. "Report a problem" on the options page of either mod makes a zip of the logs without personal details and opens the form; nothing is sent automatically.

## License

MIT, see [LICENSE](LICENSE). Includes Harmony by Andreas Pardeike, also under the [MIT License](FasterStartup/.lib/LICENSE-Harmony.txt). The early part includes UnityDoorstop 4.5.0 by NeighTools, unmodified, under the [LGPL 2.1](FasterStartupEarly/.doorstop/LICENSES.txt).

---

# 日本語

MODをたくさん使っているときの、Cities: Skylines II の起動時間を短くするコードMODです。

**公開β版です**（ゲーム 1.7 対応）。Paradox Mods: （公開後にリンクを追加）

## AIの利用について

このMODはAI（AnthropicのClaude）の支援を受けて作成しました。英語の文章（このREADMEと、ゲーム内の英語の表示）はAIで作成しています。

## 計測結果

パソコン1台、ゲーム1.7.0f1、MOD 973個（うちコードMOD 130個）、約21万7千ファイル。それぞれ1回の計測です。

| | メインメニューまで | すべてのMODの準備が終わるまで |
|---|---|---|
| 高速化なし | 7分17秒 | 14分56秒 |
| 既定の設定（0.2.1） | 2分41秒 | 10分17秒 |
| 「MODごとの待ち時間を短縮」もオン（0.2.2） | 2分24秒 | 5分46秒 |

このMODを作る前の2回の起動は、16分36秒と15分44秒でした。

## 効果が大きいとき

- **MOD、ファイル、コードMODが多いとき。** ゲームは、すべてのファイルをMODごとに照合し、コードMODが参照するライブラリ1つごとに全ファイルを調べ直します。処理の量は「ファイルの数 × MODやライブラリの数」で増えるので、縮む時間もMODの数が増える以上の勢いで大きくなります。
- **「MODごとの待ち時間を短縮」** は、MOD 1個につき3フレーム分を縮めます。MODを有効にしている間のフレームレートが低いほど、効果が大きくなります。
- MODが100個くらいまでなら、縮むのは数分ではなく数秒から十数秒ほどとみられます（計測ではなく推定です）。
- ゲーム自体の起動、各MOD自身の準備、都市の読み込みは短くなりません。フレームレートも変わりません。

## 2つのMODに分かれている理由

Paradox ModsのMODは、起動の遅い部分が終わってから読み込まれます。ローカルのMODは、通常はその前に読み込まれます（例外は次の節）。そのため、2つに分けています。

- **`FasterStartup`**: 起動を速くする本体です。ローカルの `Mods` フォルダーに置く必要があります。
- **`FasterStartupInstaller`**: Paradox Modsで配布するMODです。本体を、ゲームが読み飛ばす `.local` フォルダーに入れて持っていて、ボタンを押したときだけ `Mods/FasterStartup` へコピーします。自動でインストール・更新・削除をすることはありません。

ほかに、任意で追加できる3つ目の部品 **`FasterStartupEarly`** があります（「先に読み込む部品」の節）。

## 「先に読み込む部品」なしでは速くならない起動

ゲームは、Paradox Modsへのログインの後に、プレイセットのMODを登録します（`GameManager.RegisterPdxSdk`）。ログインと同期が最初の数秒で終わると、ローカルのものを含むコードMODを読み込む前に、この登録が終わるのを待ちます（`SceneFlow.log` の「Preload Mods at boot」）。間に合わなければ、先にローカルのMODを読み込み、プレイセットは後で登録します（「Defer Mods load」）。「先に読み込む部品」がなければ、速くなるのは後者だけです。上の計測をしたパソコンでは、13回中4回が前者でした。その場合はオプションに表示され、`startup_history.csv` に `too late` と記録されます。

## 先に読み込む部品

`FasterStartup.Early.dll` は、本体と同じ検索・登録の高速化を持ち、[UnityDoorstop](https://github.com/NeighTools/UnityDoorstop) 4.5.0 によってゲーム本体より先に動きます。そのため、最初のMODが登録される前に高速化が有効になります。本体はそれに気づくと、自分では置き換えません。Installer のオプションにある専用のボタンを押したときだけ、`Cities2.exe` と同じ場所に追加します。

- 追加するのは `winhttp.dll`（UnityDoorstop。改変なし、LGPL 2.1）、`doorstop_config.ini`、`FasterStartup\FasterStartup.Early.dll`、`FasterStartup\LICENSES.txt` です。ゲームの元のファイルは変更しません。BepInExなどが同じ名前のファイルを使っているときは、何も追加しません。
- Unityが最初の画面を読み込むまで、何も置き換えません。本体がない・オフのとき、ゲームのコードが想定と違うとき、起動が2回続けてメインメニューまで届かなかった後の1回（`ModsData/FasterStartup/early_unfinished_starts.txt`）は、何もしません。
- 手作業で止めるには、`winhttp.dll` を削除します。
- ログは `Logs/FasterStartup.Early.log` です。前者の起動が何分縮むかは、まだ計測していません。

## 仕組み

[Harmony](https://github.com/pardeike/Harmony) を使って、ゲームの次の処理を置き換えます。

| ゲームの処理 | 変更点 |
|---|---|
| `FileSystemDataSource.Exists`（コードMODのライブラリごとに呼ばれる） | 全ファイルを順に見る代わりに、索引で探します。ファイルが増減したら、索引を捨てて作り直します。 |
| MODごとのファイルの登録 | 言語に依存しない単純な文字の比較に変え、パッケージはまとめて読みます。 |
| MODごとの4フレームの待ち | 1フレームにします（既定ではオフ）。 |

置き換える前に、ゲームのコードが想定どおりかを確かめます。検索については処理全体を照合し、ほかについては、必要な部品があることと、置き換える呼び出しが想定どおりの数だけあることを確認します。ゲームの更新の後などに合わなければ、その高速化は行わず、ゲーム本来の方法で動きます。セーブ、都市、ほかのMODのファイルには書き込みません。

## ビルド

必要なものは、ゲーム本体と .NET SDK（8以降）です。公式のMOD用ツールは使いません。

```
dotnet build -c Release FasterStartupInstaller
```

- 2つのMODと、先に読み込む部品がまとめてビルドされます。ゲームがSteamの標準の場所にないときは、`-p:ManagedPath="<ゲームのフォルダー>\Cities2_Data\Managed"` を付けてください。
- 出力先は `%LOCALAPPDATA%\CS2ModsBuild\FasterStartupInstaller\bin\Release\netstandard2.1\` です。
- ボタンを使わずに入れるときは、ゲームを終了した状態で、`FasterStartup.dll` と `0Harmony.dll` を `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\FasterStartup\` へコピーしてください。

## 不具合の報告と要望

[Issues](https://github.com/nekonekoinu/FasterStartup/issues) へどうぞ。日本語で書いて大丈夫です。どちらのMODのオプションにもある「不具合を報告する」を押すと、個人情報を除いたログの zip を作り、報告ページを開きます。自動では何も送りません。

## ライセンス

MITライセンスです（[LICENSE](LICENSE)）。Andreas Pardeikeさんの Harmony（[MITライセンス](FasterStartup/.lib/LICENSE-Harmony.txt)）を同梱しています。先に読み込む部品には、NeighToolsの UnityDoorstop 4.5.0（改変なし、[LGPL 2.1](FasterStartupEarly/.doorstop/LICENSES.txt)）も同梱しています。
