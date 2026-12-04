using UnityEngine;

namespace CRC3D3.FirstPerson
{
    /// <summary>カメラの位置・回転・視野角の組。</summary>
    internal readonly struct CameraPose
    {
        public CameraPose(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            Position = position;
            Rotation = rotation;
            FieldOfView = fieldOfView;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float FieldOfView { get; }

        public static CameraPose Capture(Camera camera)
        {
            var transform = camera.transform;
            return new CameraPose(transform.position, transform.rotation, camera.fieldOfView);
        }

        public void ApplyTo(Camera camera)
        {
            camera.transform.SetPositionAndRotation(Position, Rotation);
            camera.fieldOfView = FieldOfView;
        }
    }
}
