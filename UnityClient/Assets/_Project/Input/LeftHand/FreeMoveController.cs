// 자유 이동전 이동 (LocalMovePredictor 대신)
//   VR  : 왼손 검지를 펴서 바닥을 가리키면 도착 지점 표시 → 엄지 · 검지를 맞대면(핀치) 그곳으로 순간 이동
//   PC  : WASD 로 바라보는 방향 기준 이동. 스킬을 준비(조준)하는 동안은 마우스가 시야를 돌리고 화면 가운데가 조준점
//   부활 대기 중에는 같은 조작으로 화면만 전장 어디로든 움직인다 (서버에 보내지 않음)
// 클라이언트가 먼저 옮겨 보이고 서버에 목표 지점을 보낸다 (초당 10회 이하). 서버 위치(스냅숏)와 크게 어긋나면 서버를 따른다.

using SpellboundVR.Arena;
using SpellboundVR.Contracts;
using SpellboundVR.Core;
using SpellboundVR.Network;
using SpellboundVR.Presentation;
using SpellboundVR.Utils;
using SpellboundVR.XR;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellboundVR.Input
{
    public sealed class FreeMoveController : MonoBehaviour
    {
        public float walkSpeed = 6f;
        public float mouseSensitivity = 0.12f;
        public float sendInterval = 0.1f;
        /// <summary>검지로 가리킨 지점을 핀치 순간까지 기억하는 시간 (핀치하면 검지가 굽어 포인팅이 풀린다)</summary>
        public float pointMemorySeconds = 0.7f;

        private ClientSession _session;
        private ISpellInputSource _input;
        private CommanderPlatform _platform;
        private CastStateMachine _cast;
        private readonly PinchDetector _leftPinch = new PinchDetector();

        private Vector2 _pos;
        private Vector2 _lastSent;
        private float _lastSendTime = -999f;
        private float _lastLocalMove = -999f;
        private float _yaw, _pitch;
        private bool _hasTeam;
        private bool _frozen;
        private bool _dead;

        private int _posSerial = -1;
        private Vector2 _teleportTarget;
        private float _teleportSeenAt = -999f;
        private LineRenderer _ring, _beam;

        public event System.Action OnTeleported;

        public void Initialize(ClientSession session, ISpellInputSource input, CommanderPlatform platform, CastStateMachine cast)
        {
            _session = session;
            _input = input;
            _platform = platform;
            _cast = cast;
            _session.Events.OnLocalTeamAssigned += HandleTeamAssigned;
            if (_session.Events.HasLocalTeam) HandleTeamAssigned(_session.Events.LocalTeam);
            if (input is HandTrackingInput) CreateTeleportMarker();

        }

        private void OnDestroy()
        {
            if (_session != null) _session.Events.OnLocalTeamAssigned -= HandleTeamAssigned;
            ReleaseCursor();
        }

        private void HandleTeamAssigned(Team team)
        {
            _hasTeam = true;
            _pos = _lastSent = _session.Arena.FreeSpawn(team);
            _yaw = _pitch = 0f;
            ApplyRig();
        }

        private void Update()
        {
            if (_session == null || !_hasTeam) return;
            var arena = _session.Arena;
            var team = _session.Events.LocalTeam;
            var latest = _session.Events.Latest;
            bool alive = latest == null || latest.Players[(int)team].Alive != 0;
            bool inputOn = !(_input is MonoBehaviour mb) || mb.enabled;

            Vector2 server = arena.PlayerPosition(team, 1);
            // 서버가 강제로 옮겼으면 (토네이도에 밀림 · 부활) 바로 따른다
            int serial = latest != null ? latest.Players[(int)team].PosSerial : -1;
            if (serial != _posSerial)
            {
                if (_posSerial >= 0) _pos = _lastSent = server;
                _posSerial = serial;
            }
            _frozen = latest != null && (latest.Players[(int)team].Flags & PlayerFlags.Frozen) != 0;
            if (!inputOn)
            {
                ShowTeleport(false);
                ReleaseCursor();
                if (!alive) _pos = _lastSent = server;
                ApplyRig();
                return;
            }
            if (!alive)
            {
                // 부활 대기: 화면만 움직인다 — 부활하면 서버 출발점으로 돌아간다
                if (!_dead) _pos = server;
                _dead = true;
                if (_input is HandTrackingInput deadHands) UpdateHands(deadHands, arena, team, false);
                else UpdateDesktop(arena, team, false);
                _lastSent = _pos;
                ApplyRig();
                return;
            }
            if (_dead)
            {
                _dead = false;
                _pos = _lastSent = server;
            }

            bool towerAlive = latest == null || latest.Structure(TeamUtil.Opponent(team), false).Alive != 0;
            if (_input is HandTrackingInput hands) UpdateHands(hands, arena, team, towerAlive);
            else UpdateDesktop(arena, team, towerAlive);

            // 서버와 크게 어긋나면 (거절 · 부활 · 밀려남) 서버를 따른다 — 막 움직인 직후는 응답을 기다린다
            if (Time.time - _lastLocalMove > 0.5f && (server - _pos).sqrMagnitude > 0.25f)
            {
                bool far = (server - _pos).sqrMagnitude > 9f;
                _pos = _lastSent = server;
                if (far) OnTeleported?.Invoke();
            }

            if (_pos != _lastSent && Time.time - _lastSendTime >= sendInterval && _session.HasClient)
            {
                _session.Client.RequestMove(new MoveRequest { Direction = 0, Target = _pos });
                _lastSent = _pos;
                _lastSendTime = Time.time;
            }
            ApplyRig();
        }

        // ── PC ──────────────────────────────────────────────

        private void UpdateDesktop(ArenaGeometry arena, Team team, bool towerAlive)
        {
            var keyboard = _input as KeyboardInput;
            bool aiming = keyboard != null && _cast != null &&
                          (_cast.State == CastState.Aiming || _cast.State == CastState.Armed || _cast.State == CastState.RuneReady);
            bool look = keyboard != null && KeyInput.MouseHeld(1); // 우클릭을 누르고 있는 동안은 언제든 시점 회전
            if (aiming || look)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Vector2 d = Mouse.current != null ? Mouse.current.delta.ReadValue() * mouseSensitivity : Vector2.zero;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -_platform.viewPitch - 10f, 60f - _platform.viewPitch);
                keyboard.AimScreenOverride = aiming ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) : (Vector2?)null;
            }
            else ReleaseCursor();

            Vector2 move = Vector2.zero;
            if (KeyInput.Held(Key.W)) move.y += 1f;
            if (KeyInput.Held(Key.S)) move.y -= 1f;
            if (KeyInput.Held(Key.D)) move.x += 1f;
            if (KeyInput.Held(Key.A)) move.x -= 1f;
            if (move == Vector2.zero) return;

            // 바라보는 방향(리그 yaw) 기준 → 아레나 공간
            Quaternion yaw = arena.FacingRotation(team) * Quaternion.Euler(0f, _yaw, 0f);
            Vector3 world = yaw * new Vector3(move.x, 0f, move.y);
            Vector2 dir = new Vector2(Vector3.Dot(world, arena.Right), Vector3.Dot(world, arena.Forward)).normalized;
            if (_frozen) return; // H01 빙결
            _pos = Clamp(arena, team, _pos + dir * walkSpeed * Time.deltaTime, towerAlive);
            _lastLocalMove = Time.time;
        }

        /// <summary>살아 있으면 이동 한계 안, 부활 대기 중(관전)이면 전장 어디든</summary>
        private Vector2 Clamp(ArenaGeometry arena, Team team, Vector2 p, bool towerAlive) =>
            _dead ? arena.ClampToField(p) : arena.ClampFreeMove(team, p, towerAlive);

        private void ReleaseCursor()
        {
            if (_input is KeyboardInput keyboard) keyboard.AimScreenOverride = null;
            if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
        }

        // ── VR ──────────────────────────────────────────────

        private void UpdateHands(HandTrackingInput hands, ArenaGeometry arena, Team team, bool towerAlive)
        {
            var left = hands.leftHand;
            if (left == null || !left.IsTracked)
            {
                ShowTeleport(false);
                return;
            }

            if (hands.LeftPose == HandPose.Point &&
                left.TryGetJoint(HandJoint.IndexProximal, out var prox) &&
                left.TryGetJoint(HandJoint.IndexTip, out var tip))
            {
                Vector3 dir = (tip - prox).normalized;
                if (dir.y < -0.05f)
                {
                    float t = (arena.GroundY - tip.y) / dir.y;
                    _teleportTarget = Clamp(arena, team, arena.ToArena(tip + dir * t), towerAlive);
                    _teleportSeenAt = Time.time;
                    DrawTeleport(arena, tip);
                }
                else ShowTeleport(false);
            }
            else if (Time.time - _teleportSeenAt > pointMemorySeconds) ShowTeleport(false);

            if (_leftPinch.Update(left) > 0 && Time.time - _teleportSeenAt <= pointMemorySeconds && !_frozen)
            {
                _pos = _teleportTarget;
                _teleportSeenAt = -999f;
                _lastLocalMove = Time.time;
                ShowTeleport(false);
                OnTeleported?.Invoke();
            }
        }

        private void CreateTeleportMarker()
        {
            var mat = FallbackVisuals.Transparent(new Color(0.55f, 0.85f, 1f, 0.8f));
            _ring = NewLine("[TeleportRing]", mat, 0.04f, 33, true);
            _beam = NewLine("[TeleportBeam]", mat, 0.01f, 2, false);
            ShowTeleport(false);
        }

        private static LineRenderer NewLine(string name, Material mat, float width, int points, bool loop)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.sharedMaterial = mat;
            line.widthMultiplier = width;
            line.positionCount = points;
            line.loop = loop;
            line.useWorldSpace = true;
            return line;
        }

        private void DrawTeleport(ArenaGeometry arena, Vector3 fingertip)
        {
            if (_ring == null) return;
            Vector3 c = arena.ToWorld(_teleportTarget, 0.06f);
            for (int i = 0; i < _ring.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / _ring.positionCount;
                _ring.SetPosition(i, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.6f);
            }
            _beam.SetPosition(0, fingertip);
            _beam.SetPosition(1, c);
            ShowTeleport(true);
        }

        private void ShowTeleport(bool on)
        {
            if (_ring == null) return;
            _ring.gameObject.SetActive(on);
            _beam.gameObject.SetActive(on);
        }

        // ── 리그 ────────────────────────────────────────────

        private void ApplyRig()
        {
            var rig = _platform != null ? _platform.playerRig : null;
            if (rig == null) return;
            var arena = _session.Arena;
            var team = _session.Events.LocalTeam;
            rig.SetPositionAndRotation(arena.ToWorld(_pos, _platform.rigHeight),
                arena.FacingRotation(team) * Quaternion.Euler(0f, _yaw, 0f) * Quaternion.Euler(_platform.viewPitch + _pitch, 0f, 0f));
        }
    }
}
