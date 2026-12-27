using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;

namespace VoLegacy.Mods.VoModMenu
{
    internal sealed class InputCapture
    {
        private readonly List<Behaviour> _disabled = new();
        private CursorLockMode _oldLock;
        private bool _oldVisible;
        private float _oldTimeScale;
        private bool _active;
        private bool _inGame;

        internal void Open(bool inGame)
        {
            if (_active) return;
            _active = true;
            _oldLock = Cursor.lockState;
            _oldVisible = Cursor.visible;
            _oldTimeScale = Time.timeScale;
            _inGame = inGame;
            Disable(EventSystem.current);
            foreach (var manager in WorldTools.SceneComponents<GameInputManager>()) Disable(manager);
            if (inGame)
            {
                var input = WorldTools.SceneComponents<MobileFPS>().Cast<Behaviour>()
                    .Concat(WorldTools.SceneComponents<PickRay>())
                    .Concat(WorldTools.SceneComponents<Paused>())
                    .Concat(WorldTools.SceneComponents<PlayerStatus>());
                foreach (var component in input) Disable(component);
            }
            Maintain();
        }

        private void Disable(Behaviour component)
        {
            if (component == null || !component.enabled) return;
            _disabled.Add(component);
            component.enabled = false;
        }

        internal void Maintain()
        {
            if (!_active) return;
            foreach (var component in _disabled)
                if (component != null && component.enabled) component.enabled = false;
            if (_inGame && Time.timeScale != 0) Time.timeScale = 0;
            if (!Application.isFocused) return;
            if (Cursor.lockState != CursorLockMode.Confined) Cursor.lockState = CursorLockMode.Confined;
            if (!Cursor.visible) Cursor.visible = true;
        }

        internal void Close()
        {
            if (!_active) return;
            _active = false;
            foreach (var component in _disabled)
                if (component != null) component.enabled = true;
            _disabled.Clear();
            if (_inGame && Time.timeScale == 0) Time.timeScale = _oldTimeScale;
            Cursor.lockState = _oldLock;
            Cursor.visible = _oldVisible;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { internal int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Area { internal int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(System.IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern bool GetClientRect(System.IntPtr window, out Area area);
        [DllImport("user32.dll")] private static extern System.IntPtr GetForegroundWindow();

        internal static bool TryGetPointer(out Vector2 pointer)
        {
            pointer = default;
            var window = GetForegroundWindow();
            if (window == System.IntPtr.Zero || !GetCursorPos(out var point) ||
                !ScreenToClient(window, ref point) || !GetClientRect(window, out var area) ||
                area.Right <= area.Left || area.Bottom <= area.Top) return false;
            pointer = new Vector2((point.X - area.Left) * (float)Screen.width / (area.Right - area.Left),
                (point.Y - area.Top) * (float)Screen.height / (area.Bottom - area.Top));
            return true;
        }
    }
}
