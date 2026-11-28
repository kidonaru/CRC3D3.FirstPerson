using UnityEngine;

namespace CRC3D3.FirstPerson
{
    internal static class TargetFinder
    {
        /// <summary>
        /// 一人称の対象にできる主人公を返します。見つからなければ null を返します。
        /// ゲームのカメラから maxDistance（m）より遠い、または原点に置かれたキャラは場面に出ていないものとして除きます。
        /// メインカメラの姿勢がゲーム本来の値である間（描画の外）に呼ぶ前提です。
        /// </summary>
        public static Maid FindTarget(float maxDistance)
        {
            var mainCamera = GameMain.MainCamera;
            if (mainCamera == null)
                return null;
            var cameraPosition = mainCamera.transform.position;

            var controller = CrcMove.Controller.PlayerMoveController.Instance;
            if (controller != null && IsUsable(controller.maid) &&
                IsInScene(controller.maid, cameraPosition, maxDistance))
                return controller.maid;

            var characterManager = GameMain.CharacterManager;
            if (characterManager == null)
                return null;

            foreach (var maid in characterManager.allCharaList)
            {
                if (IsUsable(maid) && IsInScene(maid, cameraPosition, maxDistance))
                    return maid;
            }

            return null;
        }

        private static bool IsInScene(Maid maid, Vector3 cameraPosition, float maxDistance)
        {
            var body = maid.body0;
            var eyes = (body.trsEyeL.position + body.trsEyeR.position) / 2f;
            // 原点の判定に基準位置（transform）を使う案は採らない。場面に出ているキャラでも transform が原点のまま残ることがある
            return ActivationRule.IsManInScene(Vector3.Distance(eyes, cameraPosition),
                new Vector2(eyes.x, eyes.z).magnitude, maxDistance);
        }

        /// <summary>表示中で頭と両目のボーンを持つ男性キャラか判定します。破棄済みなら false を返します。</summary>
        public static bool IsUsable(Maid maid)
        {
            if (maid == null || !maid.boMAN || !maid.Visible || !maid.gameObject.activeInHierarchy)
                return false;

            var body = maid.body0;
            return body != null && body.trsHead != null && body.trsEyeL != null && body.trsEyeR != null;
        }

        /// <summary>
        /// いまの ADV の台詞の話者を返します。声の付いた台詞は声を出すキャラ、声が無ければ話者名のタグ（[HF] など）が指すキャラです。
        /// 主人公自身・ナレーション・タグの無い話者名のように話者が分からないときは null を返します。
        /// 返したキャラが向きを寄せられるか（表示中か など）は IsSpeakerUsable で確かめます。
        /// </summary>
        public static Maid FindSpeaker(Maid man)
        {
            var scriptManager = GameMain.ScriptManager;
            var kag = scriptManager != null ? scriptManager.advKag : null;
            if (kag == null)
                return null;

            var textData = kag.textData;
            var voiceMaid = textData.voiceData.voiceMaid;
            if (voiceMaid != null)
                return voiceMaid == man ? null : voiceMaid;

            var characterManager = GameMain.CharacterManager;
            if (characterManager == null || characterManager.maidSlot == null ||
                !AdvSystem.Utility.TryGetCharaNameTagSlot(textData.talkName, out _, out var slotNo, out _))
                return null;

            var tagged = characterManager.maidSlot.FindActiveChara(slotNo);
            return tagged == man ? null : tagged;
        }

        /// <summary>話者として向きを寄せられるキャラか判定します。主人公自身・破棄済み・非表示・頭のボーン欠けは false を返します。</summary>
        public static bool IsSpeakerUsable(Maid maid, Maid man)
        {
            if (maid == null || maid == man || !maid.Visible || !maid.gameObject.activeInHierarchy)
                return false;
            var body = maid.body0;
            return body != null && body.trsHead != null;
        }

        /// <summary>キャラの顔の位置（両目の中点。目のボーンが無ければ頭）を返します。IsSpeakerUsable が true のキャラに使います。</summary>
        public static Vector3 GetFacePosition(Maid maid)
        {
            var body = maid.body0;
            if (body.trsEyeL != null && body.trsEyeR != null)
                return (body.trsEyeL.position + body.trsEyeR.position) / 2f;
            return body.trsHead.position;
        }

        public static bool IsAdvRunning()
        {
            return GameMain.GameManager != null && GameMain.GameManager.isADVMode;
        }

        /// <summary>ロマンスモード（ADV のタグから開くロマンスシステムのセッション）の最中か。</summary>
        public static bool IsRomanceModeActive()
        {
            var romance = CRCRomanceSystem.SceneRomanceSystemController.Instance;
            return romance != null && romance.IsSessionOpen;
        }

        /// <summary>ゲームの撮影モード（フォトモードか、ADV の CallDroneUI タグや釣りから開くドローン撮影）の最中か。</summary>
        public static bool IsPhotoModeActive()
        {
            var photoMode = CrcMove.PhotoMode.PhotoModeManager.Instance;
            if (photoMode != null && (photoMode.isActiveAndEnabled || photoMode.IsPhotoModeSetting))
                return true;
            var gameManager = GameMain.GameManager;
            var gameUI = gameManager != null ? gameManager.gameUI : null;
            var drone = gameUI != null ? gameUI.dronePhotographyManager : null;
            return drone != null && drone.isActiveAndEnabled;
        }

        public static bool IsGameFpsActive()
        {
            return global::FPSCamera.Instance != null || CrcMove.FPSCamera.Instance != null;
        }
    }
}
