# フィールドの一人称 実装計画

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** フィールド（移動パート）でも、F8 の一人称 ON の間は主人公の目線で歩けるようにする。

**Architecture:** ゲームに入っている `CrcMove.FPSCamera`（フォトモードの一人称で使われている）を、プラグインが `StartFPSMode` / `EndFPSMode` で使う。新しい `FieldFirstPerson` が毎フレーム条件を見て開始・終了を決め、ゲーム側の不具合と足りない所（目の高さ・上下の見回しの制限・見回しの操作・セーブ）は Harmony のパッチで補う。ADV へ入る瞬間は `GameManager.EnterAdvMode` の Prefix で先に解き、ADV のカメラ復元とぶつからないようにする。

**Tech Stack:** C# / netstandard2.1、BepInEx 5、HarmonyLib、xUnit（純粋な判定のみ）

**Spec:** 本計画の「設計」節（独立の設計書は作らない。既存の ADV 一人称は `docs/superpowers/specs/2026-11-29-first-person-design.md`）

## 設計

### 調査で分かったこと（Assembly-CSharp 逆コンパイル `D:\CRC 3D 3\work\Assembly-CSharp\` と実機）

- `CrcMove.FPSCamera.StartFPSMode(Maid maid, bool cursorLock = true)` は、主人公が `PlayerMoveController.Instance.maid` なら現在のカメラモードを private static `m_BackupCameraMode` に控え、`ChangeCameraMode(CameraMode.FPS)` にする。メインカメラに `FPSCamera` を AddComponent し、`cameraType = Free`・`inputEnabled = false`・near clip 0.1・頭の SkinnedMeshRenderer 非表示にする。`EndFPSMode()` はその逆で、`ChangeCameraMode(m_BackupCameraMode)` に戻す。ただし static の `isControl` を false に戻さない
- **不具合**: `m_MaidEyePosY` に目の**絶対**の y を入れ、`Update` で `maid.transform.position.y + m_MaidEyePosY` に置く。そのため地面が y≠0 だと高さが倍になる（実機で地面 y=41 のとき、カメラが y=83.67 に出た）。`isFollowY` のときも `position.y + trsEyeL.position.y` で同じく倍になる。`m_MaidEyePosY` を足元からの相対値に直すと、目の位置に合うことを実機で確認した
- `Update` は x 軸の回転を `Space.Self` で足すだけで、上下の制限が無い（真上を越えるとひっくり返る）
- 見回しの入力は、`!GameMain.MainCamera.manualInputBlocked`、かつ（`!clickRotate` または中ボタン）、かつマウスが画面内のとき
- フィールドの移動方向はカメラの向きを基準にする（`PlayerMoveController.CalculateInputBasedRotation`）ので、一人称でもそのまま歩ける
- フィールドの TPS カメラ（`UltimateOrbitCamera`）は、カーソルがロック中（F1 で切り替え）ならマウスを動かすだけで回り、ロックしていなければ `clickToRotate && ((leftClickToRotate && 左) || (rightClickToRotate && 右))` のドラッグで回る
- `GameManager.EnterAdvMode` は、`tmpFlags["__advmode_on_cameramode"]` に今のカメラモードを控えてから `Free` にし、`ExitAdvMode` でそれを戻す。FPS のまま ADV に入ると FPS が控えられてしまう
- `PlayerMoveCameraStateSaveData.Capture()` は今のカメラモードを保存する。FPS のまま保存すると、ロード時に `FPSCamera` が無いまま FPS モードに戻る
- フォトモード中は `PhotoModeManager.Instance.isActiveAndEnabled` または `IsPhotoModeSetting` が true になり、ゲーム自身が同じ `CrcMove.FPSCamera` を使う。ADV の `startfpsmode` タグとミニゲームは、グローバルの `FPSCamera`（別クラス）を使う。グローバル版も `StartFPSMode` で `PlayerMoveController` を FPS モードにする
- ADV 中か: `GameMain.GameManager.isADVMode`。読み込み中か: `CrcMove.MoveManager.Instance.IsLoading`

### 振る舞い

- 一人称になる条件: `Settings.Enabled`（F8）かつ `Settings.FieldEnabled`、かつプレイヤーの `PlayerMoveController` がいる、かつ ADV 中でない、かつ読み込み中でない、かつフォトモード中でない、かつグローバル `FPSCamera.Instance` が無い、かつ（プラグインが開いた一人称の最中である、または `CrcMove.FPSCamera.Instance` が無くてカメラモードが TPS 系 = `IsFieldCameraMode`）
- 条件を外れたら終了する。最中にカメラモードが FPS 以外へ外から変えられたときも終了し、そのとき戻すモードは「変えられた後のモード」にする（`EndFPSMode` で上書きしない）
- 開始時に控えたモードが TPS 系でなければ（FPS や Free が控えられた場合）、`NormalizeFieldCameraMode(ConfiguredCameraMode)` に置き換える
- 終了時は、開始前の `FPSCamera.isControl` と `FPSCamera.clickRotate` に戻す
- カーソルのロックはゲームの F1 に任せる。`StartFPSMode` / `EndFPSMode` はどちらも `Cursor.lockState` を書き換える（`cursorLock: false` でも None にする）ので、呼ぶ直前の `Cursor.lockState` を控え、呼んだ直後にその値へ戻す
- 見回しはフィールドの TPS と同じ操作にする。ロック中ならマウスを動かすだけで見回し、ロックしていなければ TPS と同じボタンのドラッグで見回す。`PlayerMoveController.inputEnabled` が false の間（メニューを開いている間など）は見回さない。見回さない間は、たまっている回転の慣性（`m_XVelocity` / `m_YVelocity`）も 0 にする（入力を止めるだけだと、見回し中にメニューを開いたとき回り続ける）
- 上下の見回しは ±`Settings.FieldPitchLimit`（既定 80 度）で止める。1 フレームで真上・真下を越えても裏返らないよう、オイラー x ではなく回転後の forward と up から yaw・pitch を求め直して制限し、ロールは 0 にする
- 目の高さの補正（足元からの相対値にする。`isFollowY` のときは目の y をそのまま使う）は、プラグインが開いたときに限らず、`CrcMove.FPSCamera` のすべての使い方に入れる（フォトモードも同じ不具合を持つため）。見回しの操作・上下の制限・慣性の停止は、プラグインが開いたときだけにする
- 所有の判定は「プラグインが開いた Instance が今も `CrcMove.FPSCamera.Instance` で、その `m_Maid` が開いたときの主人公」とする。フォトモードが同じ Instance を再利用する前に、フォトモードを開いた時点（ボタンより前のフレーム）で解いている
- 開始は、主人公の `body0`・`trsEyeL`・`trsHead` が揃うまで待つ（読み込み直後に欠けていることがある）。`StartFPSMode` の途中で例外が出たら、`CrcMove.FPSCamera.Instance` ができていれば `EndFPSMode` で片付け、控えた static とカーソルを戻す
- `EnterAdvMode` の Prefix で、プラグインが開いた一人称なら先に終了する
- `PlayerMoveCameraStateSaveData.Capture` の Postfix で、プラグインが開いた一人称の最中なら `cameraMode` を控えておいたモードに書き換える
- ON / OFF は既存の F8（`General.Enabled`）を共用する。フィールドでだけ切りたい人向けに `Field.Enabled`（既定 true）を足す

### 割り切り

- 頭はゲームの処理どおり SkinnedMeshRenderer ごと消すので、頭の影も消える
- 視野角はフィールドのゲーム設定のまま（ホイールでの拡大・縮小は無い）
- カーソルをロックしないままドラッグすると、カーソルが画面の外に出たところで見回しが止まる（ゲームの `FPSCamera` の判定）

## Global Constraints

- コード内コメントは「却下した案と、採ると起きる問題」だけを日本語で書く。ログは日本語
- ゲーム型への参照は既存どおり publicize 済み `Assembly-CSharp` を使う（private メンバーへ直接アクセスしてよい）
- 純粋な判定は `UnityEngine` を参照しないファイルに置き、テストプロジェクトへソースをリンクする（既存の `ActivationRule.cs` と同じ形）
- 既存の ADV 一人称（`FirstPersonController`）の振る舞いを変えない

## Review Focus

1. フィールドの一人称中に会話イベントへ入る（E キー・接近イベント） → ADV のカメラは普段どおりで、ADV が終わると TPS → 一人称へ戻る
2. 一人称中にセーブ → そのセーブをロード → カメラが壊れず、F8 が ON なら一人称に戻る
3. 一人称中にフォトモードを開いて閉じる → フォトモードの一人称の切り替えも閉じた後も、カメラが壊れない
4. 一人称中に ESC メニューを開いてマウスを動かす → 視点が回らない
5. 一人称中にファストトラベル・建物の出入り（読み込み） → 読み込み後に一人称に戻り、高さが目の位置に合っている

1〜5 はゲームの状態遷移で、ユニットテストでは押さえられない。判定と角度の部分は Task 1 のテストで押さえ、遷移そのものは Task 4 の実機確認の項目にする。

---

### Task 1: フィールドの判定（純粋な関数）

**Files:**
- Create: `src/FieldRule.cs`
- Test: `tests/CRC3D3.FirstPerson.Tests/FieldRuleTests.cs`
- Modify: `tests/CRC3D3.FirstPerson.Tests/CRC3D3.FirstPerson.Tests.csproj`（`../../src/FieldRule.cs` をリンクに追加）

**Interfaces:**
- Produces（`namespace CRC3D3.FirstPerson`, `public static class FieldRule`）:
  - `bool ShouldBeActive(bool enabled, bool fieldEnabled, bool hasPlayer, bool advRunning, bool loading, bool photoMode, bool otherFpsActive, bool ownsFps, bool isFieldCameraMode)`
    - `otherFpsActive`: グローバル `FPSCamera.Instance` がある、またはプラグインが開いていない `CrcMove.FPSCamera.Instance` がある
    - `ownsFps` のときは `isFieldCameraMode` を見ない（開いた後はカメラモードが FPS のため）
  - `bool CanLook(bool inputEnabled, bool manualInputBlocked, bool cursorLocked, bool clickToRotate, bool leftClickToRotate, bool rightClickToRotate, bool leftHeld, bool rightHeld)`
  - `void ClampLook(float forwardX, float forwardY, float forwardZ, float upY, float limit, out float yaw, out float pitch)`: 回転後の forward と up の y から、裏返りを戻した yaw（度、`atan2(x, z)`）と pitch（度、下向きが正 = Unity のオイラー x と同じ向き、-limit〜limit）を返す。`upY < 0`（真上・真下を越えた）なら yaw を 180 度反転し、pitch は forward の y の向きの側の limit にする

- [ ] **Step 1: テストを書く**（`FieldRuleTests`）
  - `ShouldBeActive` の `[Theory]`: 全条件を満たすと true。`enabled` / `fieldEnabled` / `hasPlayer` が false、`advRunning` / `loading` / `photoMode` / `otherFpsActive` が true のいずれか 1 つで false。`ownsFps=false, isFieldCameraMode=false` で false。`ownsFps=true, isFieldCameraMode=false` で true
  - `CanLook`: `inputEnabled=false` なら常に false。`manualInputBlocked=true` なら false。ロック中は押していなくても true。ロック無しで `clickToRotate=true, leftClickToRotate=true, rightClickToRotate=false` なら左押しで true・右押しで false・何も押していないと false。ロック無しで `clickToRotate=false` なら false
  - `ClampLook`（誤差 0.01 度で比較）: 正面 `(0,0,1), upY=1` → yaw 0・pitch 0。右向き `(1,0,0)` → yaw 90。10 度下向き `(0,-sin10°,cos10°), upY=cos10°` → pitch 10。85 度上向き `(0,sin85°,cos85°), upY=cos85°, limit 80` → pitch -80・yaw 0。真上を越えて裏返った姿勢 `(0,sin80°,-cos80°), upY=-cos80°, limit 80`（正面を向いたまま 100 度上を見た） → yaw 0・pitch -80。真下を越えた `(0,-sin80°,-cos80°), upY=-cos80°` → yaw 0・pitch 80
- [ ] **Step 2: 失敗を確認** — `dotnet test tests/CRC3D3.FirstPerson.Tests` がコンパイルエラーで失敗する
- [ ] **Step 3: `src/FieldRule.cs` を実装する**（`UnityEngine` を参照しない）
- [ ] **Step 4: 通ることを確認** — `dotnet test tests/CRC3D3.FirstPerson.Tests` が全件 PASS
- [ ] **Step 5: コミット** — `feat: フィールドの一人称の開始条件と見回しの判定を追加`

### Task 2: 設定と開始・終了の本体

**Files:**
- Modify: `src/Settings.cs`（`FieldEnabled`・`FieldPitchLimit` を追加）
- Create: `src/FieldFirstPerson.cs`
- Modify: `src/Plugin.cs`（生成・毎フレームの Tick・終了処理）

**Interfaces:**
- Consumes: `FieldRule.ShouldBeActive`
- Produces（`internal sealed class FieldFirstPerson`）:
  - `FieldFirstPerson(Settings settings)`
  - `bool OwnsFps { get; }`: プラグインが開いた `CrcMove.FPSCamera` が今も `CrcMove.FPSCamera.Instance` で、その `m_Maid` が開いたときの主人公であるとき true
  - `PlayerMoveController.CameraMode BackupCameraMode { get; }`: 開始時に控えたモード（TPS 系に正規化済み）
  - `void Tick()`: 条件を評価して開始・終了する
  - `void Stop()`: プラグインが開いた一人称なら終了する（開いていなければ何もしない）。ADV 直前・OFF・プラグイン終了から呼ぶ
- Settings（既存の `config.Bind` の書き方に合わせる）:
  - `Field` / `Enabled`（bool, 既定 true）「F8 で一人称を ON にしている間、フィールドでも主人公の目線にします。」
  - `Field` / `PitchLimit`（float, 既定 80, 範囲 30〜89）「フィールドの一人称で、上下に見回せる角度（度）。」

- [ ] **Step 1: `Settings` に 2 項目を足す**
- [ ] **Step 2: `FieldFirstPerson` を実装する**
  - 開始: `pm.maid.body0`・`trsEyeL`・`trsHead` のどれかが null なら開始しない（次のフレームで再評価）。`isControl`・`clickRotate`・`Cursor.lockState` を控え、`CrcMove.FPSCamera.clickRotate = false` にしてから `StartFPSMode(pm.maid, cursorLock: false)` を呼び、直後に `Cursor.lockState` を控えた値へ戻す。返った Instance と主人公を覚える。控えられた `CrcMove.FPSCamera.m_BackupCameraMode` が TPS 系（`TPS_Head` / `TPS_Shoulder` / `TPS_HoldingHand`）でなければ `pm.NormalizeFieldCameraMode(pm.ConfiguredCameraMode)` に置き換え、`BackupCameraMode` にも同じ値を持つ。`StartFPSMode` が例外を出したら、`CrcMove.FPSCamera.Instance` があれば `EndFPSMode()` を呼び、控えた 3 つを戻す
  - 終了: `pm.GetCurrentCameraMode()` が FPS でなければ（外から変えられた）、`m_BackupCameraMode` をその現在のモードにしてから `EndFPSMode()` を呼ぶ。直前の `Cursor.lockState` を控えて呼んだ直後に戻し、`isControl` と `clickRotate` を開始前の値に戻す
  - Instance が外から消えた・別の主人公に再利用された（`OwnsFps` が false になった）ら、`EndFPSMode` は呼ばずに状態だけ捨て、static の 2 つを戻す
  - 開始・終了・例外は `Plugin.Log` に日本語で出す。Tick の例外で毎フレームログが流れないよう、既存の `FirstPersonController` と同じ扱いにする（例外で止めて 1 回だけ出す）
- [ ] **Step 3: `Plugin` に組み込む**
  - `Awake` で生成して static `Plugin.Field` に置く
  - `Update` では F8 の処理の後、`Controller.Tick()` より**前**に `Field.Tick()` を呼ぶ（同じフレームで ADV 側が `IsGameFpsActive` を見る前に片付けるため）
  - `OnDisable` / `OnDestroy` で `Field.Stop()` を呼ぶ
- [ ] **Step 4: ビルドが通ることを確認** — `dotnet build -c Release -p:GameDir="D:\CRC 3D 3"` が警告以外なしで成功
- [ ] **Step 5: コミット** — `feat: フィールドでゲームの FPSCamera を使って一人称にする`

### Task 3: ゲームの FPSCamera の補正とパッチ

**Files:**
- Create: `src/FieldPatches.cs`
- Modify: `src/Plugin.cs`（下の 4 クラスをそれぞれ `_harmony.PatchAll(typeof(...))` で当てる）

**Interfaces:**
- Consumes: `Plugin.Field`（`OwnsFps`・`BackupCameraMode`・`Stop()`）、`FieldRule.CanLook`・`FieldRule.ClampLook`、`Settings.FieldPitchLimit`

パッチ。`Harmony.PatchAll(Type)` / `CreateAndPatchAll(Type)` は渡した型に宣言されたメソッドしか見ず、入れ子クラスを探さない（同梱の 0Harmony.dll で確認済み）。そのため、`src/FieldPatches.cs` に**トップレベルの internal static クラス**を 4 つ並べ、`Plugin.Awake` で 1 つずつ登録する:

| クラス | 対象 | 種類 | 内容 |
|---|---|---|---|
| `FpsCameraInitPatch` | `CrcMove.FPSCamera.Init` | Prefix | `m_MaidEyePosY = m_Maid.body0.trsEyeL.position.y - m_Maid.transform.position.y`（すべての使い方に適用） |
| `FpsCameraUpdatePatch` | `CrcMove.FPSCamera.Update` | Prefix + Postfix + Finalizer | Prefix: `OwnsFps` のときだけ、`FieldRule.CanLook(...)` が false なら `m_XVelocity` / `m_YVelocity` を 0 にし、`GameMain.MainCamera.manualInputBlocked` を一時的に true にする。Finalizer で `manualInputBlocked` を戻す（既存の `Patches` と同じ `bool?` の `__state` の形）。Postfix: `m_IsSetAngle` が false で `isFollowY` なら、位置の y を `trsEyeL.position.y` に直す（すべての使い方）。`OwnsFps` のときだけ、`FieldRule.ClampLook` で求めた yaw・pitch から `transform.eulerAngles = (pitch, yaw, 0)` にする |
| `EnterAdvModePatch` | `CRC.GameManager.EnterAdvMode` | Prefix | `Plugin.Field?.Stop()` |
| `CameraStateCapturePatch` | `CrcMove.PlayerMoveCameraStateSaveData.Capture` | Postfix | 戻り値が null でなく `OwnsFps` なら、`cameraMode = BackupCameraMode` |

`CanLook` に渡す値: `inputEnabled` は `PlayerMoveController.Instance.inputEnabled`、`manualInputBlocked` は元の値、`cursorLocked` は `Cursor.lockState == CursorLockMode.Locked`、ドラッグの設定は `GameMain.MainCamera.orbitCamera`（`UltimateOrbitCamera`）の `clickToRotate` / `leftClickToRotate` / `rightClickToRotate`、押下は `InputUtility.GetMouseButton(InputUtility.MouseButtonType.Left / Right)`。

- [ ] **Step 1: `FieldPatches` を実装し、`Plugin.Awake` で当てる**
- [ ] **Step 2: ビルドが通ることを確認** — `dotnet build -c Release -p:GameDir="D:\CRC 3D 3"` が成功
- [ ] **Step 3: 登録を確かめる手順を Task 4 に渡す** — 実機で `HarmonyLib.Harmony.GetPatchInfo(<対象メソッド>)` を引き、5 つの対象（Init・Update・EnterAdvMode・Capture、既存の `UltimateOrbitCamera.Update`）すべてに、このプラグインの GUID の Prefix / Postfix があることを確認する
- [ ] **Step 4: コミット** — `feat: ゲームの FPSCamera の目の高さを直し、見回しと ADV・セーブとの境目を補う`

### Task 4: 実機での確認と README

**Files:**
- Modify: `README.md`（概要・操作・有効になる条件・設定表・割り切りにフィールドの節を足す）

- [ ] **Step 1: 配備** — ゲームを終了してから `dotnet build -c Release -p:GameDir="D:\CRC 3D 3" -p:Deploy=true`。crc3d3-devbridge:restart-verify スキルの手順で起動し、フィールドにいるセーブをロードする
- [ ] **Step 2: 実機で確認**（`eval_csharp` と `screenshot`。キー入力が要る項目はユーザーに操作を頼む）
  - Task 3 Step 3 のパッチの登録
  - F8 ON でカメラの y が目の y と 0.05 m 以内、`GetCurrentCameraMode() == FPS`
  - F8 OFF で、元の TPS モードに戻り、`FPSCamera.Instance == null`、`isControl` が開始前の値
  - F1 でカーソルをロックした状態で F8 ON / OFF してもロックのまま。ロックしていない状態でも同様。一人称中に F1 で切り替えても、見回しの操作（動かすだけ / ドラッグ）が追従する
  - Review Focus 1〜5（会話イベント・セーブとロード・フォトモード・ESC メニュー・読み込み）。ESC は「見回している最中に開く」も確認する。セーブとロードは、ロード時に F8 OFF にしておく場合も確認する（TPS のカメラが壊れない）
  - フォトモードの一人称の切り替えで、`isFollowY` を ON / OFF どちらにしても目の高さに出る（全用途の高さ補正）
  - `Field.Enabled = false` でフィールドでは一人称にならず、ADV の一人称は今までどおり。ADV の `startfpsmode` タグがある場面も今までどおり
  - 一人称中にゲームのコンフィグでカメラモードを変える → 一人称が解けて選んだモードになり、次のフレームから一人称に戻る
  - WASD で見ている方向へ歩ける・マウスを大きく速く動かしても真上 / 真下で止まって裏返らない・止まった後に逆へ動かせる（ユーザーの操作）
- [ ] **Step 3: README を更新する**
- [ ] **Step 4: コミット** — `docs: README にフィールドの一人称を追記`
