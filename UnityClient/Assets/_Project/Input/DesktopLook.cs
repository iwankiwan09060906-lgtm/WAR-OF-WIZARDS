// PC (헤드셋 없음) 시점 회전 — 우클릭을 누른 채 마우스를 움직이면 발판 위에서 둘러본다 (1:1 · 2대2 · 개인전 · 다인전).
// 자유 이동전은 FreeMoveController 가 같은 일을 한다. 관전 중에는 SpectatorView 가 리그를 잡으므로 손대지 않는다.

using SpellboundVR.Arena;
using SpellboundVR.Presentation;
using SpellboundVR.Utils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellboundVR.Input
{
    public sealed class DesktopLook : MonoBehaviour
    {
        public float mouseSensitivity = 0.12f;

        private ArenaLayout _layout;
        private CommanderPlatform _platform;
        private float _yaw, _pitch;

        public void Initialize(ArenaLayout layout, CommanderPlatform platform)
        {
            _layout = layout;
            _platform = platform;
        }

        private void LateUpdate()
        {
            var rig = _platform != null ? _platform.playerRig : null;
            if (rig == null || _layout == null) return;
            var spectator = GetComponent<SpectatorView>();
            if (spectator != null && spectator.Active) return;
            if (KeyInput.MouseHeld(1))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Vector2 d = Mouse.current != null ? Mouse.current.delta.ReadValue() * mouseSensitivity : Vector2.zero;
                _yaw = Mathf.Clamp(_yaw + d.x, -150f, 150f);
                _pitch = Mathf.Clamp(_pitch - d.y, -_platform.viewPitch - 10f, 60f - _platform.viewPitch);
            }
            else if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
            rig.rotation = _layout.Geometry.FacingRotation(_platform.Team) * Quaternion.Euler(0f, _yaw, 0f) *
                           Quaternion.Euler(_platform.viewPitch + _pitch, 0f, 0f);
        }

        private void OnDestroy()
        {
            if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
        }
    }
}
