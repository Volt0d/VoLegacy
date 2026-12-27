using UnityEngine;
using Object = UnityEngine.Object;

namespace VoLegacy.Mods.VoModMenu
{
    internal sealed class SessionTools
    {
        internal static readonly float[] Speeds = { 1f, 0.5f, 0.75f, 1.25f, 1.5f };
        internal static readonly float[] FieldsOfView = { 0, 60, 75, 90, 105 };

        private Camera _camera;
        private Light _light;
        private float _oldFov;
        private float _oldSpeed;
        private float? _appliedFov;
        private float? _appliedSpeed;

        internal int SpeedIndex { get; set; }
        internal int FovIndex { get; set; }
        internal bool FillLight { get; set; }
        internal bool Enabled => SpeedIndex != 0 || FovIndex != 0 || FillLight;

        internal void Apply(Camera camera, bool menuOpen)
        {
            if (camera != _camera)
            {
                RestoreCamera();
                _camera = camera;
            }
            if (_camera == null)
            {
                RestoreSpeed(menuOpen);
                return;
            }
            if (FovIndex == 0) RestoreFov();
            else
            {
                var fov = FieldsOfView[FovIndex];
                if (!_appliedFov.HasValue) _oldFov = _camera.fieldOfView;
                _camera.fieldOfView = fov;
                _appliedFov = fov;
            }
            if (FillLight && _light == null)
            {
                var host = new GameObject("VoMod Menu Fill Light");
                host.transform.SetParent(_camera.transform, false);
                _light = host.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.range = 22;
                _light.intensity = 2;
                _light.cullingMask = _camera.cullingMask;
                _light.shadows = LightShadows.None;
            }
            else if (!FillLight) RemoveLight();

            if (menuOpen) return;
            if (SpeedIndex == 0) RestoreSpeed(false);
            else if (Time.timeScale > 0)
            {
                if (!_appliedSpeed.HasValue) _oldSpeed = Time.timeScale;
                Time.timeScale = Speeds[SpeedIndex];
                _appliedSpeed = Time.timeScale;
            }
        }

        internal string Reset(bool menuOpen)
        {
            SpeedIndex = 0;
            FovIndex = 0;
            FillLight = false;
            RestoreCamera();
            RestoreSpeed(menuOpen);
            return "World settings restored.";
        }

        internal void SceneChanged()
        {
            RestoreCamera();
            RestoreSpeed(false);
        }

        private void RestoreSpeed(bool menuOpen)
        {
            if (menuOpen) return;
            if (_appliedSpeed.HasValue && Mathf.Approximately(Time.timeScale, _appliedSpeed.Value))
                Time.timeScale = _oldSpeed;
            _appliedSpeed = null;
        }

        private void RestoreFov()
        {
            if (_appliedFov.HasValue && _camera != null && Mathf.Approximately(_camera.fieldOfView, _appliedFov.Value))
                _camera.fieldOfView = _oldFov;
            _appliedFov = null;
        }

        private void RestoreCamera()
        {
            RestoreFov();
            RemoveLight();
            _camera = null;
        }

        private void RemoveLight()
        {
            if (_light != null) Object.Destroy(_light.gameObject);
            _light = null;
        }
    }
}
