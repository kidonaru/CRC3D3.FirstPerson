# CRC3D3.FirstPerson

CRC 3D 3 の ADV（会話パート）とフィールド（移動パート）を、主人公の目線で見られるようにする BepInEx 5 プラグインです。

## 導入と使い方

導入方法・使い方・設定は、ドキュメントサイトにまとめています。

- [FirstPerson のページ](https://kidonaru.github.io/CRC3D3.Docs/plugins/first-person)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)（はじめて MOD を入れるときはここから）

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

## ビルド

.NET SDK が必要です。`GameDir` に CRC 3D 3 のインストール先を渡します。

```
dotnet build -c Release -p:GameDir="D:\CRC 3D 3"
```

`-p:Deploy=true` を付けると、ビルドした DLL を `BepInEx\plugins\CRC3D3.FirstPerson\` へコピーします。
ゲームの起動中は DLL がロックされていてコピーに失敗するので、ゲームを終了してから実行します。

テストは次で流します（計算部分のユニットテスト）。

```
dotnet test tests/CRC3D3.FirstPerson.Tests
```

## リリース

ゲームフォルダは環境変数 `GAME_DIR` か、リポジトリ直下の `.env` に `GAME_DIR=D:\CRC 3D 3` と書いて渡します。

1. `bump-version.bat <major|minor|patch>` でバージョンを上げます。下の変更履歴に `TODO` の見出しが入るので、内容を書いてコミットし、push します
2. `release.bat` でテスト・Release ビルドを行い、`output\` に配布用 zip を作ります（中身の確認用。公開時は deploy.bat が作り直します）
3. `deploy.bat -DryRun` で公開前チェックと Release Note を確認し、`deploy.bat` で GitHub Releases に公開します

## 変更履歴

### 2026/12/19 v0.1.2
- FieldJumpのキックボードで走っている間、フィールドの一人称で自分の首や襟の内側が映り込む問題を修正

### 2026/12/05 v0.1.1
- ADVの一人称で、目から見えているキャラや背景が数秒後に消えることがある問題を修正
- エレベーターに乗った後、フィールドの一人称で画面がちらつく問題を修正

### v0.1.0
- 初回リリース
