# 設定ウィンドウ 設計

## 目的と理由

FirstPerson の設定（今は `BepInEx\config\CRC3D3.FirstPerson.cfg` を手で書き換える）を、ゲームの中のウィンドウから変えられるようにする。AdvWindowCustom・FieldTweaks・PostEffects と同じ作り・見た目にそろえる。

あわせて、一人称の ON/OFF を F8 で切り替えるのをやめ、ウィンドウのチェックボックスからだけ切り替える（ユーザーの判断。「一旦」無効にする）。

## ゴール

- Alt+F（cfg で変えられる）でウィンドウを開閉する。どの場面でも開ける
- cfg の設定項目をウィンドウから変えられ、すぐ反映され、cfg に保存される
- ウィンドウを操作している間、ADV が進まない・裏のゲーム UI が押されない（AdvWindowCustom と同じ）
- カーソルがウィンドウの上にある間、またはウィンドウの上で押し始めたドラッグの間は、一人称の見回し（右ドラッグ）とホイールの拡大・縮小が動かない
- 「すべて既定に戻す」ボタン（確認あり）
- ウィンドウの位置・大きさ・倍率を覚える

## ゴールではないもの

- 設定項目を増やすこと（F8 をやめる以外）
- FieldTweaks・PostEffects のウィンドウへの同じ遮断の展開

## 失敗とみなすこと

- ウィンドウを触ると ADV が進む、カメラが回る・ズームする
- スライダーのドラッグ中に cfg を毎フレーム書く
- 手で cfg を書き換えたのに、ウィンドウの古い値で上書きして消す
- 既存利用者の cfg が読めなくなる（項目名・意味を変えない。F8 の行は残っていても無視されるだけ）

## 作り方の候補

| 案 | 内容 | 判断 |
|---|---|---|
| **A（採用）** | AdvWindowCustom の `src/Window/` と MTEUtils の取り込みを写し、FirstPerson の項目に差し替える | 3 プラグインで見た目・操作・遮断がそろう。入力の遮断と保存の調停は AdvWindowCustom で実機確認済み |
| B | ConfigurationManager に任せる | 利用者に別プラグインが要る。ADV の文送りの遮断が別に要る |
| C | MTEUtils を使わず一から | 部品を作り直す。見た目がそろわない |

ユーザーは A を選んだ（「同じ設定ウィンドウを」「ok」）。

## 決まっていること

### 写すもの

`D:\CRC 3D 3\work\CRC3D3.AdvWindowCustom`（main、d033e1c）から、名前空間を `CRC3D3.FirstPerson` に替えて写す。写し元は変えない。

- サブモジュール `MTEUtils`（同じコミット 0562d144）、csproj のリンク 26 行と存在確認のエラー、`src/MTEUtilsCrc/`
- 純粋なクラス（テストごと）: `HotkeyInputRule`・`FieldCursorRule`・`WindowPressTracker`・`InputBlockRule`・`PendingConfigSave`。`FontFileList` は写さない（フォントの項目が無い）。`SettingsLayout` は FirstPerson の項目で作り直す
- `WindowSettings`（既定の開閉キーを `Alt+F` にする）・`GameInputGuard`・`WindowManager`・`MainWindow` の枠組み（保存の調停・確認ダイアログ・リセット・タブ）
- `StyleSettings` に当たるものは FirstPerson に無い。AdvWindowCustom の `ReloadIfFileChanged` / `NoteFileWritten` / `HasUnreadFileChange` / `BeginBatch` / `EndBatch` が担う「cfg の外部の書き換えを約 1 秒で読み直す」仕組みも今は無いので、同じ役目の小さなクラスを足す（下）

### cfg の外部の書き換え

FirstPerson は今、ゲーム中に cfg を手で書き換えても読み直さない（BepInEx の既定）。ウィンドウを足すと「ウィンドウの値で手の編集を上書きする」危険が生まれるので、AdvWindowCustom の `StyleSettings` の読み直しの部分（約 1 秒ごとの更新時刻の確認と `Reload`、自分の保存の時刻の記録、未読の判定）を、FirstPerson 用の `ConfigFileWatcher`（仮の名前）に写す。見た目の更新の通知（`Changed`）は FirstPerson では要らない（各処理が毎フレーム `ConfigEntry.Value` を読む）。

### 新しい cfg の項目（セクション `Window`）

AdvWindowCustom と同じ名前・意味。`ToggleKey` の既定は `Alt+F`、`UIScale` 1、`X` / `Y` / `Width` / `Height` は -1（負なら 360×480 で右寄せ）。F はゲームのキー割り当て（E・Esc・M・Q・R・P・T）に無く、Alt+N・Alt+M・Alt+P とも重ならない。

### F8 をやめる

- `General/ToggleKey` の Bind と `Plugin.Update` の F8 の処理を消す。既存の cfg に残った行は BepInEx が孤立した行として保つだけで、害は無い
- 一人称の ON/OFF は「全体」タブの `General/Enabled` のチェックボックスだけで切り替える。切り替えたときのログ（今の F8 の処理にある「一人称の目線を有効にしました」）は残す
- README の操作の表・設定の表・説明から F8 を消し、ウィンドウの節を足す

### ウィンドウの中身

タブは cfg のセクションに合わせる: 全体（General + Window）・カメラ（Camera）・見回し（Look）・フィールド（Field）・頭（Head）。

| タブ | 行 |
|---|---|
| 全体 | General/Enabled（一人称の目線）、General/ResetLookKey、Window/ToggleKey、Window/UIScale、「すべて既定に戻す」 |
| カメラ | FieldOfView・OffsetForward・OffsetUp・FollowHeadRotation・FollowSmoothTime・StabilizeAngle・PositionSmoothTime・FocusStrength・MaxManDistance |
| 見回し | Sensitivity・ZoomSpeed・LookAroundWithoutMan |
| フィールド | Field/Enabled・PitchLimit・KeepCursorVisible |
| 頭 | HideHead |

- 部品: float → スライダー＋数値（範囲は `AcceptableValueRange`、リセット付き）、bool → チェックボックス、キー（`ResetLookKey` は `KeyboardShortcut`、`Window/ToggleKey` は文字列）→ 文字の入力欄と「適用」
- `ResetLookKey`（`KeyboardShortcut`）の入力欄は `KeyboardShortcut.Deserialize` で読めるかを確かめてから書く。読めない値は書かずに理由を出す
- 表示名は README の「内容」の列を縮めた日本語。説明文はツールチップに出す
- 「すべて既定に戻す」は Window セクションと `General/Enabled`・`General/ResetLookKey` 以外を既定値に戻す（一人称の ON/OFF とキーの割り当ては残す）

### 一人称の見回し・ズームの遮断

FirstPerson の見回しとズームは自分のコード（`FirstPersonController`・`FieldFirstPerson`・`FieldPatches`）で `InputUtility.GetMouseButton*`・`InputUtility.NInput.GetAxis` を読んでいる。ここは Harmony ではなく、自分のコードで「ウィンドウがマウスを止めている」判定（AdvWindowCustom の `ShouldBlockMouse` と同じ判定）を見て、止めている間は右ドラッグの開始とホイールを読まない。

フィールドのゲーム側のカメラ（`FPSCamera` などのドラッグの回転）は、FieldTweaks と同じく `CameraMain.inputEnabled` を止める。これでゲームの FPSCamera も止まるかは実機で確かめ、止まらなければ FirstPerson の `FieldPatches` 側でも同じ判定を見る。

### 反映と保存・ADV の遮断

AdvWindowCustom と同じ（ドラッグ中は書かず離したときに 1 回保存、外部の書き換えを優先、保存失敗は 1 秒おきに再試行し警告は 1 回、`CRC.InputManager` と `InputUtility.GetKeyDown(Return)` の Harmony の遮断、入力欄にフォーカスがある間はゲームのキー操作を止める、開閉キーは Enter とマウスのボタンを拒む）。

## 作り手に任せること

- 行の高さ・ラベルの幅・初期の大きさ
- `ConfigFileWatcher` の名前と置き場所、`Plugin.Update` での呼び方
- 写したクラスのうち、FirstPerson で使わない部分を落とすこと
- テストの切り分け（純粋な判定はテストを写す・足す。GUI と Harmony は実機）

## 実機での確かめ方

AdvWindowCustom と同じ（合成したクリックはゲームの Input に届かない）。eval で: パッチが当たる、窓の上で止める判定が true・閉じると false、値を書くと保存される、外部の書き換えが残る、リセット。一人称の見回し・ズームが窓の上で止まること、Alt+F の開閉、F8 で切り替わらないことはユーザーに確かめてもらう。
