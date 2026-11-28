# 設定ウィンドウ 実装計画

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** FirstPerson の cfg の項目を、Alt+F で開くゲーム内ウィンドウから変えられるようにし、F8 の切り替えをやめる。

**Architecture:** AdvWindowCustom（`D:\CRC 3D 3\work\CRC3D3.AdvWindowCustom`、main `d033e1c`）の `src/Window/`・`src/MTEUtilsCrc/`・MTEUtils サブモジュール・テストを写し、項目の表を FirstPerson のものにする。AdvWindowCustom の `StyleSettings` が持つ「cfg の外部の書き換えの読み直し」は、FirstPerson 用の `ConfigFileWatcher` に写す。一人称の見回し・ズームは自分のコードでウィンドウの遮断の判定を見る。

**Tech Stack:** C# / netstandard2.1、BepInEx 5（HarmonyX）、Unity 2022.3 IMGUI、MTEUtils、xunit（net9.0）

**Spec:** `docs/superpowers/specs/2026-11-30-settings-window-design.md`

## Global Constraints

- 写し元（AdvWindowCustom・FieldTweaks）は変更しない。写したファイルは名前空間を `CRC3D3.FirstPerson` に替える（MTEUtils と `src/MTEUtilsCrc` は `COM3D2.MotionTimelineEditor` のまま）
- 既存の cfg の項目名・セクション名・値の意味を変えない。消すのは `General/ToggleKey` だけ
- 新しい項目はセクション `Window`: `ToggleKey`（既定 `Alt+F`）、`UIScale`（1、範囲 `GUIScale.MinScale`〜`MaxScale`）、`X` / `Y` / `Width` / `Height`（-1。Width/Height が負なら 360×480、X/Y が負なら右寄せ）
- ゲームの逆コンパイル結果をソースに取り込まない（公開前提）
- コメントとログは日本語。関数内のコメントは「<却下した案>は採らない。<採ると起きる問題>」の形だけ
- git worktree を使わない
- ビルド: `dotnet build -p:GameDir="D:\CRC 3D 3"`、配備: `-p:Deploy=true`（ゲーム停止中のみ）
- テスト: `dotnet test tests/CRC3D3.FirstPerson.Tests`（今は 81 件）。合格に加え、件数が Task の想定と合うことを見る

## Review Focus

1. ウィンドウの上でホイールを回す・右ドラッグを始める → 一人称のズーム・見回しが動かない。ウィンドウの上で押し始めて外へ出たドラッグも見回さない（Task 4 の実機確認と、判定の再利用）
2. ウィンドウを開いている間に、FirstPerson 自身が `Enabled` / `Field/Enabled` を false に書く（エラー時の自動停止）→ その値も失われずに保存され、外部の書き換えと取り違えない（Task 2 の `ConfigFileWatcher` の契約）
3. 既存の cfg に `General/ToggleKey = F8` が残っている → 読み込みで例外を出さず、F8 で切り替わらない（Task 2）
4. `ResetLookKey` の入力欄に読めない文字列 → 書かずに理由を出す。空（`None`）は「キーなし」として書ける（Task 3）
5. 「すべて既定に戻す」→ `General/Enabled`・`General/ResetLookKey`・Window セクションは残る（Task 1 のテストと Task 4 の実機確認）

---

### Task 1: 純粋な判定と項目の表

**Files:**
- Create（AdvWindowCustom の `src/Window/` から写す）: `src/Window/HotkeyInputRule.cs`・`FieldCursorRule.cs`・`WindowPressTracker.cs`・`InputBlockRule.cs`・`PendingConfigSave.cs`
- Create: `src/Window/SettingsLayout.cs`（AdvWindowCustom の形のまま、行を差し替える）
- Create（写す）: `tests/CRC3D3.FirstPerson.Tests/HotkeyInputRuleTests.cs`・`FieldCursorRuleTests.cs`・`WindowPressTrackerTests.cs`・`InputBlockRuleTests.cs`・`PendingConfigSaveTests.cs`
- Create: `tests/CRC3D3.FirstPerson.Tests/SettingsLayoutTests.cs`
- Modify: `tests/CRC3D3.FirstPerson.Tests/CRC3D3.FirstPerson.Tests.csproj`（6 ファイルを `Linked/` へリンク）

**Interfaces:**
- Produces: 写した 5 クラスは AdvWindowCustom と同じシグネチャ。`SettingsLayout.Tabs`・`Tab { Title, Section, Rows }`・`Row { Section, Key, Label }` も同じ形。加えて `static bool SettingsLayout.IsKeptOnReset(Row row)` — Section が `Window`、または (General, Enabled)・(General, ResetLookKey) なら true

- [ ] **Step 1:** 5 つのテストを写し、`SettingsLayoutTests` を書く:
  - 全行の (Section, Key) の集合が次の 20 組と過不足なく一致し、重複が無い
    - 全体: General/Enabled, General/ResetLookKey, Window/ToggleKey, Window/UIScale
    - カメラ: Camera/FieldOfView, OffsetForward, OffsetUp, FollowHeadRotation, FollowSmoothTime, StabilizeAngle, PositionSmoothTime, FocusStrength, MaxManDistance
    - 見回し: Look/Sensitivity, ZoomSpeed, LookAroundWithoutMan
    - フィールド: Field/Enabled, PitchLimit, KeepCursorVisible
    - 頭: Head/HideHead
  - タブの順と行数: 全体 4・カメラ 9・見回し 3・フィールド 3・頭 1。Window 以外の行の Section はタブの Section と一致（全体タブの Section は General）
  - `General/ToggleKey` が表に無い
  - `IsKeptOnReset`: General/Enabled・General/ResetLookKey・Window/ToggleKey・Window/UIScale が true、Camera/FieldOfView・Field/Enabled が false
- [ ] **Step 2:** `dotnet test tests/CRC3D3.FirstPerson.Tests` → 型が無くてコンパイルエラー
- [ ] **Step 3:** 6 クラスを置く。Label は README の設定の表の「内容」を縮めた日本語（General/Enabled →「一人称の目線」、ResetLookKey →「見回しのリセットキー」、Window/ToggleKey →「開閉キー」、UIScale →「UI の倍率」）
- [ ] **Step 4:** `dotnet test tests/CRC3D3.FirstPerson.Tests` → 81 件＋今回の件数がすべて合格
- [ ] **Step 5:** コミット `feat(window): 入力の遮断・保存の遅延の判定と項目の表を足す`

### Task 2: MTEUtils の取り込み、Window セクション、外部の書き換えの読み直し、F8 の廃止

**Files:**
- Modify: `.gitmodules` / `MTEUtils`（`git submodule add -b master https://github.com/kidonaru/COM3D2.MTEUtils.git MTEUtils`、コミット `0562d144`）
- Modify: `CRC3D3.FirstPerson.csproj`（AdvWindowCustom の csproj の MTEUtils のリンク 26 行と、`MTEUtils\GUIView.cs` が無いときの `<Error>` を写す。`WindowManager` が `EventSystem` を使うので、`UnityEngine.UI` の参照（`$(ManagedDir)\UnityEngine.UI.dll`、`Private=false`）も AdvWindowCustom から写す）
- Create（写す）: `src/MTEUtilsCrc/MTEUtils.cs`・`HostClients.cs`・`README.md`
- Create（写す）: `src/Window/WindowSettings.cs`（`DefaultToggleKey = "Alt+F"`）
- Create: `src/Window/ConfigFileWatcher.cs`
- Modify: `src/Settings.cs`（`ToggleKey` を消す）、`src/Plugin.cs`

**Interfaces:**
- Produces:
  - `WindowSettings`（AdvWindowCustom と同じ。`SetPlacement(RectInt)` は保存しない）
  - `internal sealed class ConfigFileWatcher { ConfigFileWatcher(ConfigFile config); bool ReloadIfFileChanged(); bool HasUnreadFileChange(); void NoteFileWritten(); bool IsReloading { get; } void Dispose(); }` — AdvWindowCustom の `StyleSettings` の同名メソッドと同じ契約（読み直したら true、IOException なら時刻を進めず false、`ArgumentException` は警告して読めた分を反映し true、読み直しの間は `SaveOnConfigSet` を止める）。`SettingChanged` を購読し、`config.SaveOnConfigSet` が true のとき（＝その変更でファイルが書かれたとき）だけ更新時刻を記録し直す。`Changed` のイベントは持たない。`IsReloading` は `ReloadIfFileChanged` の中の `Reload` の間だけ true（Task 3 の `MainWindow` が、読み直しによる変更とプラグイン内部の変更を見分けるのに使う）
  - `Settings.ToggleKey` を消す。`Settings` の他の項目は変えない

- [ ] **Step 1:** サブモジュール・リンク・`MTEUtilsCrc` を足し、ビルド成功（警告 0）
- [ ] **Step 2:** `WindowSettings`・`ConfigFileWatcher` を足す。`Plugin.Awake` で両方を作り（`WindowSettings` を先に作って Bind の書き込みを済ませる）、`Plugin.Update` で 1 秒ごとに `ReloadIfFileChanged()` を呼ぶ（AdvWindowCustom の `Plugin.Update` の間隔と同じ）。`OnDestroy` で `Dispose`
- [ ] **Step 3:** F8 をやめる: `Settings.ToggleKey` の Bind と `Plugin.Update` の F8 の処理を消す。`Enabled` が変わったときのログ（「一人称の目線を有効にしました／無効にしました」）は `Settings.Enabled.SettingChanged` で出す（外部の読み直しでも出る）
- [ ] **Step 4:** ビルド成功・警告 0。`dotnet test tests/CRC3D3.FirstPerson.Tests` → Task 1 と同じ件数
- [ ] **Step 5:** コミット `build: MTEUtils を取り込み、ウィンドウ用の設定と cfg の読み直しを足し、F8 の切り替えをやめる`

### Task 3: 入力の遮断とウィンドウ本体

**Files:**
- Create（写す）: `src/Window/GameInputGuard.cs`・`src/Window/WindowManager.cs`
- Create: `src/Window/MainWindow.cs`（AdvWindowCustom の `MainWindow` を写し、フォントの部分を落としてキーの行を足す）
- Modify: `src/Plugin.cs`・`README.md`

**Interfaces:**
- Consumes: Task 1 の全クラス、Task 2 の `WindowSettings`・`ConfigFileWatcher`
- Produces:
  - `MainWindow(WindowSettings windowSettings, ConfigFile config, ConfigFileWatcher watcher)`、`public void ApplyValue(ConfigEntryBase entry, object value)`、`public void ResetAll()`
  - `WindowManager.ShouldBlockMouse(bool isWindowShown)`（AdvWindowCustom と同じ。Task 4 が使う）
  - `internal static Func<bool> Plugin.ShouldBlockMouse`（Task 4 の一人称のコードが読む。ウィンドウが無い・閉じているときは false を返す）

- [ ] **Step 1:** `GameInputGuard`・`WindowManager` を写す（DialogPopupWindow の登録まで AdvWindowCustom と同じ）。`Plugin` に開閉キー（`ParseToggleKey`・`IsUsableToggleKeyCode`、Enter とマウスのボタンを拒む）、`IsWindowShown`、`Start` でのウィンドウの作成、`Update` / `OnGUI`、タイトル画面で閉じる、例外で閉じる、`MTEUtils.logOutput`（Debug 対応）を AdvWindowCustom の `Plugin` から写す。WindowId は `815380`、`windowTitle` は `"FirstPerson " + MyPluginInfo.PLUGIN_VERSION`
- [ ] **Step 2:** `MainWindow` の行: float → `DrawSliderValue`、bool → `DrawToggle`、`Window/ToggleKey` → 入力欄＋「適用」（AdvWindowCustom と同じ）、`KeyboardShortcut` 型（`General/ResetLookKey`）→ 入力欄＋「適用」。`KeyboardShortcut.Deserialize(text)` の結果が `KeyboardShortcut.Empty` で、かつ text が空でも `"None"` でもなければ書かずに「キー名を読めません」を出す。全体タブの末尾に「すべて既定に戻す」（確認ダイアログ、`SettingsLayout.IsKeptOnReset` の行を除いて既定値へ）。表示名の下に説明文をツールチップで出す
- [ ] **Step 3:** 保存の調停は AdvWindowCustom の `MainWindow` と同じ（`StyleSettings` を `ConfigFileWatcher` に読み替える。`BeginBatch` / `EndBatch` は無いので `ResetAll` はループで `ApplyValue` を呼ぶだけ）。加えて:
  - **プラグイン内部の変更も保存する:** ウィンドウを開いている間（`SaveOnConfigSet` を止めている間）に FirstPerson 自身が `ConfigEntry.Value` を書く（`FirstPersonController` のエラー時の `Enabled = false`、`FieldFirstPerson` の `Field/Enabled = false`）。`MainWindow` は `config.SettingChanged` を購読し、`watcher.IsReloading` でない変更を `PendingConfigSave.MarkDirty()` にする（`ApplyValue` の変更も通るが、二重の MarkDirty は害が無い）。Window セクションの変更も同じ
  - **保存の再試行の範囲:** 1 秒おきの再試行はウィンドウを開いている間だけ。閉じるときの保存が失敗したら警告を出し、保存待ちを残して次に開いたときに再試行する（AdvWindowCustom と同じ。閉じている間は `SaveOnConfigSet` が元に戻っているので、次の BepInEx の保存でも書かれる）
- [ ] **Step 3b:** `Plugin` の終了経路: `OnDisable` でも `IsWindowShown = false`（try/catch でログ）を行い、遮断・カメラ・カーソル・`SaveOnConfigSet` を戻して保存を試みる。`OnDestroy` と二重に呼ばれても、`IsWindowShown` の setter が同じ値を無視するので 1 回だけになる
- [ ] **Step 3c:** `Plugin.Update` の `ResetLookKey` は、ウィンドウを開いていて `GUIUtility.keyboardControl != 0`（入力欄にフォーカス）の間は評価しない（入力欄に V を打つと見回しがリセットされるのを防ぐ）。キーの入力欄の「適用」は `internal string ApplyKeyText(ConfigEntryBase entry, string text)`（成功で null、失敗で理由）を通し、Task 4 の実機確認で eval から呼ぶ
- [ ] **Step 4:** README: 「操作」の表から F8 を消し、「ウィンドウ」の節（Alt+F、一人称の ON/OFF はウィンドウの「一人称の目線」、ウィンドウの上の操作では ADV が進まず一人称の見回し・ズームも動かない、すべて既定に戻す）を足す。設定の表から General/ToggleKey を消し、Window セクションの 6 行を足す。General/Enabled の内容を「ウィンドウで切り替える」に直す。`Field/Enabled` の説明の「F8 で」も直す（`Settings.cs` の説明文も）
- [ ] **Step 5:** ビルド成功・警告 0。テストは Task 1 と同じ件数
- [ ] **Step 6:** コミット `feat(window): 設定をゲーム内で変えるウィンドウを追加する`

### Task 4: 一人称の見回し・ズームの遮断と実機確認

**Files:**
- Modify: `src/FirstPersonController.cs`（ADV の右ドラッグの開始・ホイール）、`src/FieldFirstPerson.cs`（フィールドのホイール）、`src/FieldPatches.cs`（フィールドのドラッグの開始）

**Interfaces:**
- Consumes: `Plugin.ShouldBlockMouse`（Task 3）

- [ ] **Step 1:** 3 か所で、`Plugin.ShouldBlockMouse()` が true の間は、右ドラッグ（フィールドは左右）の **開始** とホイールを読まない。開始済みのドラッグは止めない（ウィンドウの外で始めたドラッグがウィンドウの上を通っても続く。`WindowPressTracker` の判定はウィンドウで始めた押下だけを true にする）
- [ ] **Step 2:** ビルド成功・テストは Task 1 と同じ件数
- [ ] **Step 3:** 実機で確かめる（`crc3d3-devbridge:restart-verify`。セーブはロードだけ。cfg は控えて戻す）
  - 7 メソッドに `CRC3D3.FirstPerson.inputguard` の prefix が当たる
  - eval でウィンドウを開閉し、カーソルが窓の上で `ShouldBlockMouse` が true・閉じると false
  - `ApplyValue(Camera/FieldOfView, 50f)` → `Update` の後に cfg に 1 回だけ書かれ、`ReloadIfFileChanged()` が false
  - 外部で `Look/Sensitivity` をファイルに書いた直後に `ApplyValue(Camera/FieldOfView, …)` → Sensitivity は外部の値のまま
  - `ResetAll()` → `IsKeptOnReset` の行以外が既定値、Enabled・ResetLookKey・Window は残る
  - 既存の cfg に `General/ToggleKey = F8` の行が残っていても例外が無い
  - ウィンドウを開いたまま（GUI では何も変えずに）eval で `Settings.Enabled.Value = false` → ウィンドウを閉じる → cfg の `General/Enabled` が false
  - `ApplyKeyText(ResetLookKey, "xyz!!")` → 理由が返り、値は V のまま。`ApplyKeyText(ResetLookKey, "")` → null が返り、`None` が保存される。最後に V へ戻す
  - プラグイン由来の例外がログに無い
  - ユーザーに確かめてもらう: Alt+F の開閉、F8 で切り替わらない、ウィンドウの上のホイール・右ドラッグで一人称が動かない、窓の上で押して外へ出たドラッグで見回さない、窓の外で始めたドラッグは窓を通っても続く（ADV・フィールドの両方）、ADV が進まない、確認ダイアログの上のクリックで ADV が進まない、フィールドでウィンドウの上のドラッグでカメラが回らない、入力欄に V を打っても見回しがリセットされない、AdvWindowCustom のウィンドウ（Alt+N）と両方開いて片方だけ閉じても、残った窓の上の操作で ADV が進まない・カメラが回らない（干渉したら記録して報告する。直すかはユーザーに相談）
- [ ] **Step 4:** コミット `feat(window): ウィンドウの上では一人称の見回しとズームを止める`

## レビュー却下メモ

- 2026-11-30 の plan-review の R1〜R8 はすべて取り込んだ。R6（閉じた後も保存を再試行するか）は新しい仕組みを足さず、「開いている間だけ再試行し、閉じるときの失敗は次に開いたときに再試行」と定義した — AdvWindowCustom と同じ動きで、閉じた後は SaveOnConfigSet が戻り BepInEx の次の保存でも書かれるため
