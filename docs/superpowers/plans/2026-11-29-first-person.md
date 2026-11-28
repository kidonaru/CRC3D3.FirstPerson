# ADV 一人称化プラグイン Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（subagent-driven-development は使わない。プロジェクトの CLAUDE.md の指定）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** CRC 3D 3 の ADV を主人公（男性キャラ）の目線で見られる BepInEx プラグイン `CRC3D3.FirstPerson` を作る。主人公の体が無い場面では、カメラの位置はゲーム本来のままにし、操作だけをその場で見回す形にする。

**Architecture:** メインカメラの描画の間だけ、姿勢と FOV を一人称の値に差し替える。URP の `RenderPipelineManager.beginCameraRendering` でゲームの値を覚えて一人称の値を書き、`endCameraRendering` で必ず書き戻す。`Update` / `LateUpdate` の間はカメラが常にゲーム本来の姿勢なので、ゲームのカメラ処理（軌道カメラの状態逆算、`camera` 系タグ、乗り物追従、ゲーム自身の一人称モード）は一人称の姿勢を一切見ない。Harmony パッチは、一人称中に右ドラッグで軌道カメラが裏で回るのを止める 1 か所だけに使う。

**Tech Stack:** C# / netstandard2.1、BepInEx 5.4.21、HarmonyX（BepInEx 同梱）、Unity 2022.3.62（URP）、テストは xunit（net9.0、ソース直リンク）。

**Spec:** `docs/superpowers/specs/2026-11-29-first-person-design.md`（このリポジトリ内。実装者は必ず読む）

## Global Constraints

- 作業ディレクトリは `D:\CRC 3D 3\work\CRC3D3.FirstPerson\`。git worktree は使わない。
- コードのコメントとログ文言は日本語。関数内コメントは「採らなかった案と理由」だけ（`// <却下した案>は採らない。<採ると起きる問題>`）。宣言の `<summary>` は要約と契約のみ。
- ハードコーディングを避け、調整値は cfg か名前付き定数にする。
- `CRC3D3.AdvWindowCustom\CRC3D3.AdvWindowCustom.csproj` と `src\Plugin.cs` の書き方を踏襲する。
- ゲームの逆コンパイル済みソースは `D:\CRC 3D 3\work\Assembly-CSharp\`。API 名は推測せずここか実機で確かめる。
- ビルド: `dotnet build -c Release -p:GameDir="D:\CRC 3D 3"`。配備は `-p:Deploy=true` を足す（**ゲーム停止中のみ**成功する）。
- GitHub への push・Release 公開はしない。
- カーソルをロックしない。`CameraMain.cameraType` / `inputEnabled` / `isNearClipUpdateEnabled` を書き換えない。
- **カメラの transform と FOV を書くのは `beginCameraRendering` の中だけ**。`Update` / `LateUpdate` / Harmony パッチの中では書かない。
- 入力はゲームと同じ `InputUtility`（`Scourt.Utility` 配下）を使う。右ボタンは `InputUtility.GetMouseButton(InputUtility.MouseButtonType.Right)`、マウス移動は `InputUtility.NInput.GetAxis("Mouse X" / "Mouse Y")`。
- 既定値と範囲:

| セクション | キー | 既定 | 範囲 |
|---|---|---|---|
| General | Enabled | false | |
| General | ToggleKey | F8 | |
| General | ResetLookKey | V | |
| Camera | FieldOfView | 60 | 20〜120 |
| Camera | OffsetForward / OffsetUp | 0 / 0 | -0.5〜0.5（m） |
| Camera | FollowHeadRotation | true | |
| Camera | FollowSmoothTime | 0.2 | 0〜2（秒） |
| Look | Sensitivity | 2.0 | 0.1〜10 |
| Head | HideHead | true | |
| Look | LookAroundWithoutMan | true | |

## 確認済みの事実（計画の前提）

- 頭ボーン `body0.trsHead` は、顔の正面が `trsHead.up`、頭頂方向が `-trsHead.right`（実機）。
- `UltimateOrbitCamera.Update`（private）は冒頭で前フレームの transform と比べ、違えば自分の状態を逆算で上書きする（`UltimateOrbitCamera.cs:361`）。
  `SetPositionDirect` / `SetRotationDirect` / `SetTargetPosFixedCameraPos` / 乗り物追従の `LateUpdate` も、その時点の transform を読んで内部状態を作る。
  だから `Update` / `LateUpdate` の間は一人称の姿勢を置かない。
- `CameraMain.cameraType` を `Free` にすると `orbitCamera.enabled = false` になり、`UltimateOrbitCamera.Update` は呼ばれなくなる（`CameraMain.cs:75`）。
  ゲーム自身の一人称モードがこれを行う。判定や後始末を軌道カメラの `Update` に依存させない。
- 軌道カメラの手動入力は `UltimateOrbitCamera.manualInputBlocked`（public）が true の間止まる。ゲームの UI（`CircleMenu`、`TutorialPanel`）もこれを書く。
- ADV 再生中（選択肢の表示待ちを含む）は `GameMain.ScriptManager.advKag.enabled` と `advKag.kag.IsExecScenario()` がともに true（実機）。ADV 外の値は未確認（Task 1 Step 1 で確かめる）。
- 旧 Input（`UnityEngine.Input.GetKey`）は有効。BepInEx の `KeyboardShortcut` が使える。
- 主人公の頭のレンダラーは `trsHead` 配下に 3 つ（顔 1、髪 2）。
- 通常の ADV カメラは `CameraMain.CameraType.Target` で、右ドラッグが軌道回転（`clickToRotate` / `rightClickToRotate` が true）。

## この方式で割り切ること

- 相手キャラの「カメラを見る」視線は、一人称の目の位置ではなく、ゲーム本来のカメラ位置を向く（視線の計算は `LateUpdate` で行われ、その時点のカメラは本来の位置にあるため）。
- キャラの位置に合わせて置かれる UI（吹き出しなど）は、本来のカメラ位置を基準に計算される。一人称の画面ではずれて見える可能性がある。

どちらも Task 4 で見え方を確かめ、気になる程度ならユーザーに報告して別途対応を決める。

## File Structure

| パス | 責務 |
|---|---|
| `.gitignore` | `bin/` `obj/` `.claude/` `.superpowers/` |
| `CRC3D3.FirstPerson.csproj` | ビルドと配備（フォント関連と TMP / UI 参照は不要） |
| `src/LookAngles.cs` | 見回し量（左右・上下の角度）の加算・制限・合成。Unity 非依存 |
| `src/ActivationRule.cs` | どの目線にするか（なし / 主人公の目 / 見回しだけ）の判定。Unity 非依存 |
| `src/Settings.cs` | cfg 項目 |
| `src/TargetFinder.cs` | 対象の主人公、ADV 実行中、ゲーム自身の一人称モード中の判定 |
| `src/HeadHider.cs` | 頭のレンダラーを影だけにする・元へ戻す |
| `src/FirstPersonController.cs` | 毎フレームの状態更新、描画前の差し替え、描画後の書き戻し |
| `src/Patches.cs` | `UltimateOrbitCamera.Update` の間だけ手動入力を止める |
| `src/Plugin.cs` | 設定のバインド、ホットキー、コールバック登録、後始末 |
| `tests/CRC3D3.FirstPerson.Tests/` | `LookAngles` / `ActivationRule` の xunit テスト |
| `README.md` | 導入・操作・設定・割り切り |

## Review Focus

テストでは守れず、使う人が踏みやすい条件。各行の確認は Task 4 の実機検証に入れてある。

1. **一人称中にゲームがカメラを動かす**（`camera` 系タグ、カメラアニメーション、乗り物追従）: 演出がそのまま進み、OFF にすると演出どおりの構図になる。
2. **一人称中に主人公が消える・シーンが変わる・セーブをロードする・メインカメラが作り直される**: 例外を出さずに通常カメラへ戻り、破棄済みのカメラやレンダラーに書き戻そうとしない。
3. **一人称中にゲーム自身の一人称モードが始まる**（`startfpsmode` タグ、ミニゲーム、フォトモード）: その間は何も差し替えず、頭の影設定も元へ戻っている。
4. **見回しだけの目線で、ゲームがカメラを切り替える・なめらかに動かす**: 切り替えでは見回し量が 0 に戻って演出どおりの構図になる。なめらかな移動の間は見回しが勝手に戻らない。
5. **一人称中に髪型・顔が読み直される**: 新しいレンダラーが映り込まない。OFF にしたとき元の影設定へ戻る。
6. **描画の途中で例外が出る・プラグインが止まる**: カメラ姿勢・FOV・頭の表示が差し替えたまま残らない。

---

### Task 1: ADV 判定の裏取りと、リポジトリの土台・計算部分

**Files:**
- Create: `.gitignore`, `CRC3D3.FirstPerson.csproj`, `src/LookAngles.cs`, `src/ActivationRule.cs`
- Create: `tests/CRC3D3.FirstPerson.Tests/CRC3D3.FirstPerson.Tests.csproj`, `tests/CRC3D3.FirstPerson.Tests/LookAnglesTests.cs`, `tests/CRC3D3.FirstPerson.Tests/ActivationRuleTests.cs`

**Interfaces:**
- Produces（名前空間 `CRC3D3.FirstPerson`）:

```csharp
public struct LookAngles
{
    public const float PitchLimit = 85f;          // 真上・真下の手前で止める角度
    public float Yaw;                             // 右が正、度。(-180, 180] に正規化
    public float Pitch;                           // 下が正、度。±PitchLimit に制限
    public void AddInput(float mouseX, float mouseY, float sensitivity); // Yaw += mouseX*sensitivity, Pitch -= mouseY*sensitivity
    public void Reset();
    /// 基準の向きに見回し量を足した最終的な (yaw, pitch)。yaw は (-180, 180]、pitch は ±PitchLimit
    public static (float yaw, float pitch) Compose(float baseYaw, float basePitch, LookAngles offset);
}

public enum ViewMode { None, ManEyes, LookOnly }

public static class ActivationRule
{
    /// いまのフレームの目線。主人公がいれば ManEyes を優先する
    public static ViewMode Decide(bool enabled, bool advRunning, bool gameFpsActive,
                                  bool hasMan, bool lookAroundWithoutMan);
}
```

- [ ] **Step 1: ADV 外で実行中判定が偽になることを実機で確かめる**

ゲームが起動していれば、ユーザーに ADV を抜けて移動パートに入ってもらい、`eval_csharp` で次を読む:
`GameMain.ScriptManager.advKag.enabled + " / " + GameMain.ScriptManager.advKag.kag.IsExecScenario()`
Expected: 少なくとも一方が false。
**両方 true なら、実装に入らずユーザーに報告する**（「ADV 実行中だけ有効」の判定手段を選び直す必要がある）。
ゲームが起動していなければ、ユーザーに起動を頼む。

- [ ] **Step 2: `git init` して `.gitignore` と csproj を作る**

csproj は `CRC3D3.AdvWindowCustom.csproj` を写し、次を変える: `AssemblyName` / `Product` / `RootNamespace` を `CRC3D3.FirstPerson`、`Version` を `0.1.0`。フォント関連（`FontFile` 項目、`Deploy` 内の fonts コピー）と `Unity.TextMeshPro` / `UnityEngine.UI` 参照を削る。`<Compile Include="src/**/*.cs" />` のままにし、`tests/` を拾わないこと。

- [ ] **Step 3: テストプロジェクトを作り、失敗するテストを書く**

テスト csproj は `CRC3D3.DevBridge\plugin\CRC3D3.DevBridge.Tests\CRC3D3.DevBridge.Tests.csproj` と同じ構成（net9.0、xunit 2.9.2、`Microsoft.NET.Test.Sdk` 17.11.1、`xunit.runner.visualstudio` 2.8.2）。`../../src/LookAngles.cs` と `../../src/ActivationRule.cs` を `Compile Include ... Link` で直リンクする。

```csharp
public class LookAnglesTests
{
    [Fact] public void AddInput_右へ動かすとYawが増え上へ動かすとPitchが減る()
    { var a = new LookAngles(); a.AddInput(10f, 5f, 2f); Assert.Equal(20f, a.Yaw, 3); Assert.Equal(-10f, a.Pitch, 3); }

    [Fact] public void AddInput_Pitchは上下の限界で止まる()
    { var a = new LookAngles(); a.AddInput(0f, -1000f, 1f); Assert.Equal(LookAngles.PitchLimit, a.Pitch, 3);
      a.AddInput(0f, 5000f, 1f); Assert.Equal(-LookAngles.PitchLimit, a.Pitch, 3); }

    [Theory]
    [InlineData(190f, -170f)]     // 右へ半周を超える
    [InlineData(-190f, 170f)]     // 左へ半周を超える
    [InlineData(180f, 180f)]      // 境界は 180 側に寄せる
    [InlineData(-180f, 180f)]
    [InlineData(750f, 30f)]       // 複数周
    public void AddInput_Yawは範囲内に正規化される(float input, float expected)
    { var a = new LookAngles(); a.AddInput(input, 0f, 1f); Assert.Equal(expected, a.Yaw, 3); }

    [Fact] public void Reset_見回し量が0に戻る()
    { var a = new LookAngles(); a.AddInput(30f, 30f, 1f); a.Reset(); Assert.Equal(0f, a.Yaw); Assert.Equal(0f, a.Pitch); }

    [Fact] public void Compose_基準と見回し量を足しYawを正規化する()
    { var a = new LookAngles { Yaw = 20f, Pitch = 10f }; var r = LookAngles.Compose(170f, 5f, a);
      Assert.Equal(-170f, r.yaw, 3); Assert.Equal(15f, r.pitch, 3); }

    [Theory]
    [InlineData(60f, 60f, 85f)]
    [InlineData(-60f, -60f, -85f)]
    public void Compose_合計のPitchも限界で止まる(float basePitch, float offsetPitch, float expected)
    { var a = new LookAngles { Pitch = offsetPitch }; var r = LookAngles.Compose(0f, basePitch, a); Assert.Equal(expected, r.pitch, 3); }
}

public class ActivationRuleTests
{
    [Theory]
    //          enabled adv    gameFps hasMan lookOnly
    [InlineData(true,   true,  false,  true,  true,  ViewMode.ManEyes)]   // 主人公がいれば主人公を優先
    [InlineData(true,   true,  false,  true,  false, ViewMode.ManEyes)]
    [InlineData(true,   true,  false,  false, true,  ViewMode.LookOnly)]  // 体が無い場面
    [InlineData(true,   true,  false,  false, false, ViewMode.None)]      // 見回しだけを設定で切っている
    [InlineData(false,  true,  false,  true,  true,  ViewMode.None)]      // OFF
    [InlineData(true,   false, false,  true,  true,  ViewMode.None)]      // ADV 外
    [InlineData(true,   true,  true,   true,  true,  ViewMode.None)]      // ゲーム自身の一人称モード中
    public void Decide(bool enabled, bool adv, bool gameFps, bool hasMan, bool lookOnly, ViewMode expected)
        => Assert.Equal(expected, ActivationRule.Decide(enabled, adv, gameFps, hasMan, lookOnly));
}
```

- [ ] **Step 4: 失敗を確認する**

Run: `dotnet test tests/CRC3D3.FirstPerson.Tests`
Expected: コンパイルエラー（`LookAngles` / `ActivationRule` が未定義）

- [ ] **Step 5: `src/LookAngles.cs` と `src/ActivationRule.cs` を実装する**

`UnityEngine` を参照しない（`System.Math` だけで書く）。テストが .NET 上で直リンクして動くため。

- [ ] **Step 6: 通ることを確認する**

Run: `dotnet test tests/CRC3D3.FirstPerson.Tests`
Expected: 18 件すべて PASS

- [ ] **Step 7: コミット**（commit スキル。設計書・計画書も含める）

---

### Task 2: ゲームに触れる部品（設定・対象判定・頭の非表示）

**Files:**
- Create: `src/Settings.cs`, `src/TargetFinder.cs`, `src/HeadHider.cs`

**Interfaces:**
- Produces:

```csharp
internal sealed class Settings
{
    public Settings(BepInEx.Configuration.ConfigFile config);
    public ConfigEntry<bool> Enabled;
    public ConfigEntry<KeyboardShortcut> ToggleKey;
    public ConfigEntry<KeyboardShortcut> ResetLookKey;
    public ConfigEntry<float> FieldOfView;
    public ConfigEntry<float> OffsetForward;
    public ConfigEntry<float> OffsetUp;
    public ConfigEntry<bool> FollowHeadRotation;
    public ConfigEntry<float> FollowSmoothTime;
    public ConfigEntry<float> Sensitivity;
    public ConfigEntry<bool> HideHead;
    public ConfigEntry<bool> LookAroundWithoutMan;   // Look / LookAroundWithoutMan
}

internal static class TargetFinder
{
    /// 一人称の対象にできる主人公。いなければ null
    public static Maid FindTarget();
    /// maid がいまも対象の条件を満たすか（破棄済み・非表示・ボーン欠けは false）
    public static bool IsUsable(Maid maid);
    public static bool IsAdvRunning();
    public static bool IsGameFpsActive();
}

internal sealed class HeadHider
{
    /// 対象の頭を影だけにする。毎フレーム呼ぶ（対象やレンダラーが変わったら追従する）
    public void Apply(Maid target);
    /// 変えたレンダラーをすべて元へ戻す。破棄済みのものは飛ばす。何度呼んでもよい
    public void Restore();
}
```

- [ ] **Step 1: `Settings` を実装する**

セクション・キー・既定・範囲は Global Constraints の表のとおり。範囲は `AcceptableValueRange<float>` で付ける。説明文は日本語。

- [ ] **Step 2: `TargetFinder` を実装する**

- `IsUsable`: `maid != null && maid.boMAN && maid.Visible && maid.gameObject.activeInHierarchy && maid.body0 != null && body0.trsHead != null && body0.trsEyeL != null && body0.trsEyeR != null`（すべて Unity の `==` で比べる）。
- `FindTarget`: `CrcMove.Controller.PlayerMoveController.Instance?.maid` が `IsUsable` ならそれを返す。そうでなければ `GameMain.CharacterManager.allCharaList` の先頭から最初の `IsUsable` を返す。`GameMain.CharacterManager` が null なら null。
- `IsAdvRunning`: `GameMain.ScriptManager?.advKag` が null でなく、`advKag.enabled && advKag.kag.IsExecScenario()`。
- `IsGameFpsActive`: `global::FPSCamera.Instance != null || CrcMove.FPSCamera.Instance != null`。

- [ ] **Step 3: `HeadHider` を実装する**

- `Apply`: 対象が前回と違えば先に `Restore`。`body0.trsHead.GetComponentsInChildren(true, 使い回す List<Renderer>)` を毎回走査し、まだ覚えていないレンダラーの `shadowCastingMode` を `Dictionary<Renderer, ShadowCastingMode>` に覚えて `ShadowCastingMode.ShadowsOnly` にする。
  走査を間引く最適化は入れない（レンダラーは 3 つ程度で、間引くと読み直しの検知漏れが起きる）。
- 辞書に残った破棄済みレンダラーは、`Apply` のたびに取り除く。
- `Restore`: 破棄されていないレンダラーを覚えた値へ戻し、辞書を空にして対象を忘れる。

- [ ] **Step 4: ビルドが通ることを確認する**

Run: `dotnet build -c Release -p:GameDir="D:\CRC 3D 3"`
Expected: `Build succeeded`、警告 0

- [ ] **Step 5: コミット**

---

### Task 3: 一人称の本体（状態更新・差し替え・書き戻し・組み込み）

**Files:**
- Create: `src/FirstPersonController.cs`, `src/Patches.cs`, `src/Plugin.cs`

**Interfaces:**
- Consumes: Task 1 の `LookAngles` / `ViewMode` / `ActivationRule`、Task 2 の `Settings` / `TargetFinder` / `HeadHider`
- Produces:

```csharp
internal sealed class FirstPersonController
{
    public FirstPersonController(Settings settings);
    /// いまの目線（Tick が更新する）
    public ViewMode Mode { get; }
    /// Mode が None 以外か
    public bool IsActive { get; }
    /// 直近の描画で書いた一人称の位置（実機検証用。描画していなければ null）
    public Vector3? LastAppliedPosition { get; }
    public void Tick();                                   // Plugin.Update から毎フレーム 1 回
    public void OnBeginCameraRendering(Camera camera);    // beginCameraRendering から
    public void OnEndCameraRendering(Camera camera);      // endCameraRendering から
    public void ResetLook();
    public void Shutdown();                               // すべて元へ戻す。何度呼んでもよい
}
```

- [ ] **Step 1: `FirstPersonController` を実装する**

**`Tick`（状態だけを更新する。カメラには触れない）**

1. 前の描画の書き戻しが済んでいなければ（`endCameraRendering` が来なかった場合の保険）、ここで書き戻す。
2. `man = TargetFinder.FindTarget()`。
3. `Mode = ActivationRule.Decide(Enabled, TargetFinder.IsAdvRunning(), TargetFinder.IsGameFpsActive(), man != null, LookAroundWithoutMan)`。
4. `Mode` が前フレームと違う、または `ManEyes` で `man` が前フレームと違う場合は「入り直し」として、見回し量を 0 にし、頭追従の平滑化状態をいまの頭の向きで初期化する。
5. モード別:
   - `None`: `HeadHider.Restore()` して終わり。
   - `ManEyes`: `HideHead` が true なら `HeadHider.Apply(man)`、false なら `Restore()`。
     基準の向き = 頭の yaw / pitch。`FollowHeadRotation` が true なら `Mathf.SmoothDampAngle`（時間 `FollowSmoothTime`、`Time.unscaledDeltaTime`）で追う。0 なら即時。false なら入り直し時の値のまま。
   - `LookOnly`: `HeadHider.Restore()`。
     いまのカメラの位置・回転（この時点ではゲーム本来の値）を前フレームの値と比べ、位置の差が `CameraCutDistance`（名前付き定数、0.5m）を超えるか、回転の差が `CameraCutAngle`（名前付き定数、20 度）を超えたら、見回し量を 0 にする。比べた後、いまの値を次フレーム用に覚える。
     入り直しのフレームは比べずに覚えるだけにする。
6. 入力（`None` 以外）: 右ボタンを押していて、`GameMain.MainCamera.manualInputBlocked` が false で、マウスが画面内にあるときだけ `look.AddInput(mouseX, mouseY, settings.Sensitivity.Value)`。

**`OnBeginCameraRendering`**

1. `camera` が `GameMain.MainCamera?.camera` でなければ何もしない。
2. `Mode` が `None`、または `TargetFinder.IsGameFpsActive()` が true なら何もしない。
   `ManEyes` で `TargetFinder.IsUsable(man)` が false のときも何もしない（`Tick` の後に状況が変わった場合の再確認）。
3. カメラの `transform.position` / `transform.rotation` / `fieldOfView` を、カメラの参照と一緒に覚える。
4. モードの値を書く。`LastAppliedPosition` を更新する。

**`OnEndCameraRendering`**

- 3 で覚えた値があり、`camera` がそのカメラなら、位置・回転・FOV を書き戻して覚えた値を捨てる。カメラが破棄済みなら捨てるだけ。

**主人公の目の姿勢（`ManEyes`）**

- 頭の向き: 前 = `trsHead.up`。yaw = `Atan2(x, z)`、pitch = 下が正、どちらも度。ロールは捨てる。
- 向き: `LookAngles.Compose(baseYaw, basePitch, look)` → `Quaternion.Euler(pitch, yaw, 0)`。
- 位置: `(trsEyeL.position + trsEyeR.position) / 2 + rotation * new Vector3(0, OffsetUp, OffsetForward)`。描画直前のボーン位置を使う。
- FOV: `settings.FieldOfView.Value`。

**見回しだけの姿勢（`LookOnly`）**

- 位置と FOV: 書かない（3 で覚えたゲームの値のまま）。
- 向き: 3 で覚えたゲームの回転から yaw / pitch を求め（前方ベクトルから。ロールは捨てる）、`LookAngles.Compose(gameYaw, gamePitch, look)` → `Quaternion.Euler(pitch, yaw, 0)`。
  見回し量が 0（yaw も pitch も 0）のときは回転も書かない。ゲームの回転がロールを持つ演出を、見回していない間は崩さないため。

**例外**

- `Tick` / `OnBeginCameraRendering` / `OnEndCameraRendering` の本体は try / catch で囲む。例外が出たら、覚えた値があれば書き戻し、`HeadHider.Restore()` し、`Plugin.Log.LogError` に出して、`settings.Enabled.Value = false` にする（毎フレームの例外ログを防ぐ。ユーザーが F8 で入れ直せる）。

**`Shutdown`**

- 覚えた値があれば書き戻す。`HeadHider.Restore()`。`Mode = ViewMode.None`。

- [ ] **Step 2: `Patches` を実装する**

`[HarmonyPatch(typeof(UltimateOrbitCamera), "Update")]` に Prefix と Finalizer を付ける。

- Prefix（`__state` は `bool?`）: `Plugin.Controller.IsActive` が true で、`__instance.gameObject == GameMain.MainCamera?.gameObject` なら、`__state = __instance.manualInputBlocked` として `manualInputBlocked = true` にする。それ以外は `__state = null`。常に元のメソッドを実行させる。
- Finalizer: `__state` に値があれば `manualInputBlocked` をその値へ戻す。Postfix は使わない（元の `Update` が例外で抜けると戻せない）。例外は握りつぶさずそのまま返す。

- [ ] **Step 3: `Plugin` を実装する**

- `Awake`: `Log` / `Settings` / `Controller`（`internal static`）を作り、`Harmony.CreateAndPatchAll(typeof(Patches), MyPluginInfo.PLUGIN_GUID)`、`RenderPipelineManager.beginCameraRendering` と `endCameraRendering` に登録する（引数の `ScriptableRenderContext` は使わない）。読み込みログを 1 行出す。
- `Update`: `ToggleKey.Value.IsDown()` で `Enabled.Value` を反転（cfg に保存される）し、新しい状態をログに出す。`ResetLookKey.Value.IsDown()` で `Controller.ResetLook()`。最後に `Controller.Tick()`。
- `OnDisable` と `OnDestroy`: コールバックを外し、`Controller.Shutdown()`。`OnDestroy` ではさらに `UnpatchSelf()`。`OnEnable` でコールバックを登録し直せるよう、登録は `OnEnable` に置く。

- [ ] **Step 4: ビルドとテストが通ることを確認する**

Run: `dotnet build -c Release -p:GameDir="D:\CRC 3D 3"` と `dotnet test tests/CRC3D3.FirstPerson.Tests`
Expected: `Build succeeded`（警告 0）、テスト 18 件 PASS

- [ ] **Step 5: コミット**

---

### Task 4: 実機検証・調整・README

**Files:**
- Create: `README.md`
- Modify: 検証で見つかった不具合に応じて `src/*.cs`

- [ ] **Step 1: 配備して起動する**

`crc3d3-devbridge:restart-verify` スキルに従う（ゲーム終了 → `dotnet build -c Release -p:GameDir="D:\CRC 3D 3" -p:Deploy=true` → 本体を直接起動 → セーブをロード）。
Expected: `tail_log` に `CRC3D3.FirstPerson 0.1.0 を読み込みました` が出て、例外が無い。

ゲームの終了・再起動はユーザーのプレイを中断する。実行前にユーザーへ一言確認する。

- [ ] **Step 2: ADV 中の基本動作を確かめる**

主人公の体が出ている ADV 場面で、`eval_csharp` から `Enabled` を true にして確認する（プラグインの型へは `BepInEx.Bootstrap.Chainloader.PluginInfos` 経由で届く）。画面は `screenshot` で見る。
`eval_csharp` は `Update` の間に走るので、**そこで読むカメラの値は常にゲーム本来の値**になる。一人称の位置は `Controller.LastAppliedPosition` で読む。

| 確認 | 期待 |
|---|---|
| ON 直後の画面 | 主人公の目の高さからの絵。頭・髪が映らず、相手キャラが見える |
| `LastAppliedPosition` | 両目の中点 ± `Offset*` と一致 |
| ON 中に `eval_csharp` で読むカメラの位置・回転・FOV | ON 前と同じ（ゲームの値のまま） |
| ON 中の `GetTargetPos()` / `GetDistance()` / `GetAroundAngle()` | ON 前と同じ |
| 頭の影 | 頭のレンダラーの `shadowCastingMode` が `ShadowsOnly` |
| メッセージ送り・選択肢 | 左クリックで今までどおり進む。カーソルがロックされない |
| OFF | 画面が本来の構図に戻る。頭の `shadowCastingMode` が元の値 |

- [ ] **Step 3: Review Focus の条件を確かめる**

| 条件 | やり方 | 期待 |
|---|---|---|
| ゲームがカメラを動かす（1） | ON のまま `camera` 系タグを含む場面を進める。進める前後で `GetTargetPos()` などを読み、OFF にして `screenshot` | `tail_log` にアサート・例外なし。軌道カメラの値がタグの指定どおりに変わる。OFF の画面がその演出の構図 |
| 主人公が消える（2） | ON のまま、主人公が非表示になる場面まで進める | `Mode` が `LookOnly` になる。画面はゲーム本来の構図と FOV。例外なし。体が出る場面に戻ると `ManEyes` に戻る |
| 見回しだけの位置 | 上の場面で `LastAppliedPosition` と `eval_csharp` で読むカメラ位置を比べる | 一致する（位置を差し替えていない） |
| カメラの切り替え（4） | `LookOnly` の間に `eval_csharp` で見回し量を付けた状態を作り、`camera` 系タグを含む場面を進める | カットの切り替えで見回し量が 0 に戻り、演出どおりの構図になる |
| `LookAroundWithoutMan = false` | 体の無い場面で切る | `Mode` が `None` になり、右ドラッグがゲーム本来の軌道回転に戻る |
| ADV 終了（2） | ADV を終えて移動パートへ入る | 自動で通常カメラ。`Enabled` は true のまま。例外なし |
| セーブをロードする（2） | ON のままロードする | 例外なし。ロード後の ADV で一人称が働く |
| ゲーム自身の一人称モード（3） | ON 中に `eval_csharp` で `FPSCamera.StartFPSMode(<主人公>, false)`、確認後に `FPSCamera.EndFPSMode()` | 開始後は `LastAppliedPosition` が更新されず、頭の `shadowCastingMode` が元の値。終了後は一人称に戻り、カメラ種別が `Target` |
| 相手キャラの視線・位置合わせ UI | ON の `screenshot` で、相手の目線と吹き出し類の位置を見る | 不自然さが目立たない。目立つならユーザーに報告する |
| ゲーム終了（6） | ON のままゲームを終了する | `tail_log` に終了時の例外が無い |

体の無い場面がすぐに出てこないときは、ユーザーに該当する場面まで進めてもらう。

右ドラッグの見回し（主人公の目・見回しだけの両方）、見回し中に軌道カメラが裏で回っていないこと（OFF 後の構図が ON 前と同じ）、髪型の読み直し（5）は自動操作が難しい。ユーザーに操作してもらい、結果を聞く。

- [ ] **Step 4: 見つかった不具合を直し、既定値を調整する**

直すたびに Step 1 の手順で配備し直し、該当行を再確認する。FOV・オフセット・追従のなめらかさは、スクリーンショットを見て不自然なら既定値を変え、設計書の表も同じ値に直す。

- [ ] **Step 5: `README.md` を書く**

`CRC3D3.AdvWindowCustom\README.md` の構成に合わせる。内容: 何をするプラグインか、導入方法（BepInEx 5 と `HideManagerGameObject = true` が前提）、操作（F8 / V / 右ドラッグ）、有効になる条件、cfg の一覧、割り切っている点、ビルド方法。

- [ ] **Step 6: code-review スキルでレビューし、指摘を取り込む**

- [ ] **Step 7: コミット**

## レビュー却下メモ

- 設定値の非有限値（NaN / 無限大）の扱いを定義する — `AcceptableValueRange` の範囲指定で足りる。cfg を手で壊した場合まで守るのは過剰
- 乗り物追従中の ADV を対象に含めるか明記する — 描画の間だけ差し替える方式に変えたので、乗り物追従の計算は一人称の姿勢を見ない。除外条件は不要
- 主人公の「カメラを見る」状態での位置の振動を数フレーム記録して検証する — 同じく方式変更で、視線計算が見るカメラは本来の位置になった。目の位置のカメラを頭が追う状況が起きない
