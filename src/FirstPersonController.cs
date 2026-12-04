using System;
using Scourt.Utility;
using UnityEngine;

namespace CRC3D3.FirstPerson
{
    internal sealed class FirstPersonController
    {
        private const float CameraCutDistance = 0.5f;
        private const float CameraCutAngle = 20f;
        private const float MinFocusDistance = 0.3f;

        private readonly Settings _settings;
        private readonly HeadHider _headHider = new HeadHider();
        private Maid _man;
        private LookAngles _look;
        private float _baseYaw;
        private float _basePitch;
        private float _goalYaw;
        private float _goalPitch;
        private float _yawVelocity;
        private float _pitchVelocity;
        private bool _dragging;
        private bool _followHead;
        private float _settleUntil;
        private Maid _speaker;
        private bool _hasEyePosition;
        private Vector3 _eyePosition;
        private Vector3 _eyeVelocity;
        private bool _hasPreviousEye;
        private Vector3 _previousEye;
        private bool _hasPreviousPose;
        private Vector3 _previousPosition;
        private Quaternion _previousRotation;
        private Camera _savedCamera;
        private Vector3 _savedPosition;
        private Quaternion _savedRotation;
        private float _savedFieldOfView;

        public FirstPersonController(Settings settings)
        {
            _settings = settings;
        }

        public ViewMode Mode { get; private set; }
        public bool IsActive => Mode != ViewMode.None;

        /// <summary>直近の描画でメインカメラへ入れた姿勢。一人称で描いていない間は null。</summary>
        public CameraPose? RenderedPose { get; private set; }

        public void Tick()
        {
            try
            {
                RestoreCamera();
                var man = TargetFinder.FindTarget(_settings.MaxManDistance.Value);
                var romance = TargetFinder.IsRomanceModeActive();
                var mode = ActivationRule.Decide(
                    ActivationRule.IsEnabled(_settings.AdvEnabled.Value, _settings.RomanceEnabled.Value, romance),
                    TargetFinder.IsAdvRunning(), TargetFinder.IsGameFpsActive(), TargetFinder.IsPhotoModeActive(),
                    man != null, _settings.LookAroundWithoutMan.Value);
                var reenter = mode != Mode || (mode == ViewMode.ManEyes && man != _man);
                Mode = mode;
                _man = man;
                if (reenter)
                {
                    RenderedPose = null;
                    ResetLook();
                    _hasPreviousPose = false;
                    _yawVelocity = 0f;
                    _pitchVelocity = 0f;
                    _hasEyePosition = false;
                    _hasPreviousEye = false;
                    _dragging = false;
                    _speaker = null;
                    if (Mode == ViewMode.ManEyes)
                        StartSettle();
                }

                if (Mode == ViewMode.None)
                {
                    _headHider.Restore();
                    return;
                }

                if (Mode == ViewMode.ManEyes)
                {
                    if (_settings.HideHead.Value)
                        _headHider.Apply(_man);
                    else
                        _headHider.Restore();

                    _followHead = (romance ? _settings.RomanceFollowHeadRotation : _settings.FollowHeadRotation).Value;
                    if (_followHead)
                    {
                        GetFollowAngles(out var yaw, out var pitch);
                        var deadZone = _settings.StabilizeAngle.Value;
                        _goalYaw = LookAngles.FollowWithDeadZone(_goalYaw, yaw, deadZone);
                        _goalPitch = LookAngles.FollowWithDeadZone(_goalPitch, pitch, deadZone);
                        var smoothTime = _settings.FollowSmoothTime.Value;
                        if (smoothTime <= 0f)
                        {
                            _baseYaw = _goalYaw;
                            _basePitch = _goalPitch;
                            _yawVelocity = 0f;
                            _pitchVelocity = 0f;
                        }
                        else
                        {
                            _baseYaw = Mathf.SmoothDampAngle(_baseYaw, _goalYaw, ref _yawVelocity,
                                smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
                            _basePitch = Mathf.SmoothDampAngle(_basePitch, _goalPitch, ref _pitchVelocity,
                                smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
                        }
                    }
                    else if (Time.unscaledTime < _settleUntil)
                    {
                        SnapToFollowAngles();
                    }
                }
                else
                {
                    _headHider.Restore();
                }

                // ドラッグの入力でだけ収める案は採らない。限界を下げたあと最初のドラッグで、見回し量が一度に縮んで視点が跳ぶ
                _look.LimitPitch(_settings.PitchLimit.Value);

                var mainCamera = GameMain.MainCamera;
                if (mainCamera == null || mainCamera.camera == null || mainCamera.manualInputBlocked)
                {
                    _dragging = false;
                    return;
                }

                var mouse = Input.mousePosition;
                var inScreen = mouse.x >= 0f && mouse.x < Screen.width &&
                               mouse.y >= 0f && mouse.y < Screen.height;
                // 押している間ずっと画面内を条件にする案は採らない。ドラッグ中にカーソルが画面の外へ出ると見回しが止まる
                if (!InputUtility.GetMouseButton(InputUtility.MouseButtonType.Right))
                    _dragging = false;
                else if (!_dragging)
                    _dragging = inScreen && !Plugin.ShouldBlockMouse() &&
                                InputUtility.GetMouseButtonDown(InputUtility.MouseButtonType.Right);
                if (_dragging)
                {
                    _look.AddInput(InputUtility.NInput.GetAxis("Mouse X"),
                        InputUtility.NInput.GetAxis("Mouse Y"), _settings.Sensitivity.Value, _settings.PitchLimit.Value);
                }

                if (!inScreen || Plugin.ShouldBlockMouse())
                    return;

                var wheel = InputUtility.NInput.GetAxis("Mouse ScrollWheel");
                if (wheel != 0f)
                {
                    var baseFov = Mode == ViewMode.ManEyes
                        ? _settings.FieldOfView.Value
                        : mainCamera.camera.fieldOfView;
                    _look.AddZoom(wheel, _settings.ZoomSpeed.Value, baseFov);
                }
            }
            catch (Exception exception)
            {
                HandleException(exception);
            }
        }

        public void OnBeginCameraRendering(Camera camera)
        {
            try
            {
                var mainCamera = GameMain.MainCamera;
                if (camera == null || mainCamera == null || mainCamera.camera == null ||
                    camera != mainCamera.camera)
                    return;

                RestoreCamera();
                if (!IsActive)
                    return;
                if (TargetFinder.IsGameFpsActive() ||
                    (Mode == ViewMode.ManEyes && !TargetFinder.IsUsable(_man)))
                {
                    // 差し替えだけやめて頭はそのままにする案は採らない。次の Tick までの描画に頭の影設定が残る
                    _headHider.Restore();
                    RenderedPose = null;
                    return;
                }

                _savedPosition = camera.transform.position;
                _savedRotation = camera.transform.rotation;
                _savedFieldOfView = camera.fieldOfView;
                _savedCamera = camera;

                if (Mode == ViewMode.ManEyes)
                {
                    var body = _man.body0;
                    var eyes = (body.trsEyeL.position + body.trsEyeR.position) / 2f;
                    // なめらかに追った位置と比べる案は採らない。追従の遅れの分だけ、目の飛びを見逃したり、小さな動きを飛びと取り違えたりする
                    var eyeJumped = _hasPreviousEye && Vector3.Distance(_previousEye, eyes) > CameraCutDistance;
                    _previousEye = eyes;
                    _hasPreviousEye = true;
                    // 判定をカメラのカットだけにする案は採らない。暗転の間に主人公だけを置き換える場面転換では、カメラが動かないことがある
                    var cut = DetectCameraCut(_savedPosition, _savedRotation) || eyeJumped;
                    if (cut && !_followHead)
                        StartSettle();

                    var angles = LookAngles.Compose(_baseYaw, _basePitch, _look, _settings.PitchLimit.Value);
                    var rotation = Quaternion.Euler(angles.pitch, angles.yaw, 0f);
                    camera.transform.position = SmoothEyePosition(eyes) +
                        rotation * new Vector3(0f, _settings.OffsetUp.Value, _settings.OffsetForward.Value);
                    camera.transform.rotation = rotation;
                    camera.fieldOfView = LookAngles.ComposeFov(_settings.FieldOfView.Value, _look);
                }
                else
                {
                    // カットの判定を Tick で行う案は採らない。Tick の後のゲームの処理でカットが起きると、カット直後の 1 枚が前の見回し量のまま描かれる
                    if (DetectCameraCut(_savedPosition, _savedRotation))
                        ResetLook();
                    if (_look.Yaw != 0f || _look.Pitch != 0f)
                    {
                        GetAngles(_savedRotation * Vector3.forward, out var yaw, out var pitch);
                        var angles = LookAngles.Compose(yaw, pitch, _look, _settings.PitchLimit.Value);
                        camera.transform.rotation = Quaternion.Euler(angles.pitch, angles.yaw, 0f);
                    }
                    if (_look.FovOffset != 0f)
                        camera.fieldOfView = LookAngles.ComposeFov(_savedFieldOfView, _look);
                }

                RenderedPose = CameraPose.Capture(camera);
            }
            catch (Exception exception)
            {
                HandleException(exception);
            }
        }

        public void OnEndCameraRendering(Camera camera)
        {
            try
            {
                if (_savedCamera == null || camera == _savedCamera)
                    RestoreCamera();
            }
            catch (Exception exception)
            {
                HandleException(exception);
            }
        }

        public void ResetLook()
        {
            _look.Reset();
        }

        /// <summary>
        /// 描画で差し替えたまま書き戻されていないカメラの値を、ゲーム本来の値へ戻す。
        /// ゲームのカメラ処理の前に呼ぶ（描画の途中の例外で endCameraRendering が来なかった場合の保険）。
        /// </summary>
        public void RestorePendingCamera()
        {
            try
            {
                RestoreCamera();
            }
            catch (Exception exception)
            {
                HandleException(exception);
            }
        }

        public void Shutdown()
        {
            try
            {
                RestoreCamera();
            }
            finally
            {
                Mode = ViewMode.None;
                RenderedPose = null;
                _man = null;
                _hasPreviousPose = false;
                _headHider.Restore();
            }
        }

        /// <summary>ゲーム本来のカメラ姿勢を前回と比べ、大きく動いた（カットが切り替わった）かを返す。描画ごとに 1 回呼ぶ前提で、呼ぶたびに前回の姿勢を更新する。</summary>
        private bool DetectCameraCut(Vector3 position, Quaternion rotation)
        {
            var cut = _hasPreviousPose &&
                      (Vector3.Distance(position, _previousPosition) > CameraCutDistance ||
                       Quaternion.Angle(rotation, _previousRotation) > CameraCutAngle);
            _previousPosition = position;
            _previousRotation = rotation;
            _hasPreviousPose = true;
            return cut;
        }

        /// <summary>
        /// 追従角度をいまの頭の向きに合わせる。頭の向きに追従しない間は、FollowOffSettleTime のあいだ Tick のたびに取り直す。
        /// </summary>
        private void StartSettle()
        {
            // 一度だけ取る案は採らない。主人公が作り直された直後やカットの直後は姿勢がまだ付いておらず、真横などの仮の向きを取ってしまう
            SnapToFollowAngles();
            _settleUntil = Time.unscaledTime + _settings.FollowOffSettleTime.Value;
        }

        /// <summary>追従角度をいまの頭の向き（と話者への寄せ）に合わせ、なめらかに追う途中の動きを捨てる。</summary>
        private void SnapToFollowAngles()
        {
            GetFollowAngles(out _baseYaw, out _basePitch);
            _goalYaw = _baseYaw;
            _goalPitch = _basePitch;
            _yawVelocity = 0f;
            _pitchVelocity = 0f;
        }

        /// <summary>目の位置をなめらかに追った値を返す。描画ごとに 1 回呼ぶ前提で、呼ぶたびに内部の追従状態を進める。</summary>
        private Vector3 SmoothEyePosition(Vector3 eye)
        {
            var smoothTime = _settings.PositionSmoothTime.Value;
            // 大きく離れたときにも平滑化する案は採らない。場面の切り替えで主人公が移動すると、カメラが空中を滑って追いかける
            if (!_hasEyePosition || smoothTime <= 0f ||
                Vector3.Distance(_eyePosition, eye) > CameraCutDistance)
            {
                _eyePosition = eye;
                _eyeVelocity = Vector3.zero;
            }
            else
            {
                _eyePosition = Vector3.SmoothDamp(_eyePosition, eye, ref _eyeVelocity,
                    smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            }
            _hasEyePosition = true;
            return _eyePosition;
        }

        /// <summary>
        /// 主人公の頭の向きを話者の顔へ FocusStrength の割合だけ寄せた追従角度（度）を返す。
        /// 話者の顔への向きが頭の向きから FocusMaxAngle より離れていれば寄せない。
        /// 呼び出すたびに話者の追跡状態を更新する。
        /// </summary>
        private void GetFollowAngles(out float yaw, out float pitch)
        {
            var body = _man.body0;
            // 頭の正面に forward 軸を使う案は採らない。この頭ボーンでは up 軸が顔の正面を向く
            GetAngles(body.trsHead.up, out yaw, out pitch);

            var eyes = (body.trsEyeL.position + body.trsEyeR.position) / 2f;
            UpdateSpeaker(eyes);
            var strength = _settings.FocusStrength.Value;
            if (strength <= 0f || _speaker == null)
                return;

            // 寄せる先にゲームのカメラの注視点を使う案は採らない。主人公を映すカットでは注視点が主人公自身の顔になる
            var toFocus = TargetFinder.GetFacePosition(_speaker) - eyes;
            // 注視点が目のすぐそばのときも寄せる案は採らない。向きが定まらず、わずかな揺れで大きく振れる
            if (toFocus.magnitude < MinFocusDistance)
                return;

            // 差が大きいときも割合で寄せる案は採らない。横に並んだ相手では、頭の向きと話者の中間の何も無い方向を映す
            if (Vector3.Angle(body.trsHead.up, toFocus) > _settings.FocusMaxAngle.Value)
                return;

            GetAngles(toFocus, out var focusYaw, out var focusPitch);
            yaw = LookAngles.Blend(yaw, focusYaw, strength);
            pitch = LookAngles.Blend(pitch, focusPitch, strength);
        }

        /// <summary>
        /// いまの台詞の話者が分かればそれに替え、分からなければ直前の話者を保つ。どちらも寄せられないキャラなら話者なしにする。
        /// </summary>
        private void UpdateSpeaker(Vector3 eyes)
        {
            var speaker = TargetFinder.FindSpeaker(_man);
            // 話者が分からない台詞で寄せるのをやめる案は採らない。主人公の台詞やナレーションのたびに視線が頭の向きへ戻って揺れる
            if (speaker == null)
                speaker = _speaker;
            if (speaker != null && (!TargetFinder.IsSpeakerUsable(speaker, _man) ||
                Vector3.Distance(TargetFinder.GetFacePosition(speaker), eyes) > _settings.MaxManDistance.Value))
                speaker = null;
            _speaker = speaker;
        }

        private static void GetAngles(Vector3 forward, out float yaw, out float pitch)
        {
            yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            pitch = Mathf.Atan2(-forward.y,
                Mathf.Sqrt(forward.x * forward.x + forward.z * forward.z)) * Mathf.Rad2Deg;
        }

        private void RestoreCamera()
        {
            var camera = _savedCamera;
            try
            {
                if (camera != null)
                {
                    camera.transform.position = _savedPosition;
                    camera.transform.rotation = _savedRotation;
                    camera.fieldOfView = _savedFieldOfView;
                }
            }
            finally
            {
                _savedCamera = null;
            }
        }

        private void HandleException(Exception exception)
        {
            try
            {
                Shutdown();
            }
            catch (Exception restoreException)
            {
                Plugin.Log.LogError($"一人称の目線を復元できませんでした: {restoreException}");
            }
            finally
            {
                _settings.AdvEnabled.Value = false;
                Plugin.Log.LogError($"一人称の目線でエラーが発生したため無効にしました: {exception}");
            }
        }
    }
}
