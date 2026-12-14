// §25.2 OnSpellFx 구독 → VFX 프리팹 재생 (ㅊㄱㅇ: VFX 연결 코드)
//   · 프리팹 이름: SpellDefinition.GetVfxPrefabName(part) = VFX_{SkillId}_{Name}_{Part}
//     (Spellbound > Skills > Build Skill Assets 가 에셋 팩으로 만든다 — 실제 크기로 제작, 코드에서 크기를 바꾸지 않는다)
//   · 방향: 레인 방향으로 정렬, 시전자 쪽에서 상대 쪽을 바라보게 (장판 · 띠 · 빔이 레인을 따라 놓인다, 4인 개인전은 레인마다 다르다)
//   · 수명: Field · Loop = 스킬 지속 시간, Telegraph = 예고 시간, 그 외 = oneShotMaxLifetime
//     수명이 끝나면 파티클 방출만 멈추고 남은 입자가 사라진 뒤 풀로 돌려보낸다 (뚝 끊기지 않게)
//   · H02 레이저 빔(Field · Telegraph)은 길이 1m(+Z)로 제작 → 전장 길이만큼 Z 스케일
//   · 프리팹이 없으면 대체 연출(FallbackFxAnimator)을 쓴다.
//   · 스킬별 연출 보강 (표시 전용):
//     S01 연막 착탄 ×5 · S02 독 장판은 판정 범위(FieldHalfDepth)만큼 길고 높게 · S03 파이어볼 폭발 ×2
//     S06 번개 ×2 크기 · 낙뢰 하나마다 둘레에 2줄기 더 (서버는 그대로, 화면에서만 3배) · 먹구름이 사방에서 날아와 자리 잡는다
//     H01 프리즈 = 시전자 자리에서 푸른 얼음이 전장(레인 · 발판 자리) 위로만 퍼진다 · H02 레이저 = 진한 심 + 지금 빔을 겉에 덮고, 빔을 따라 S06 번개가 친다
//     H03 흡혈 = 주변이 어두워지고 대상마다 가는 선이 이어졌다가 1초 뒤 사라진다
//   · EzTornado 처럼 월드 공간 · 큰 단위로 만든 파티클은 크기를 바꿀 수 있게 고친다 (MakeScalable).

using System.Collections.Generic;
using SpellboundVR.Contracts;
using SpellboundVR.Core;
using SpellboundVR.Pooling;
using SpellboundVR.Spells;
using SpellboundVR.Spells.Behaviors;
using UnityEngine;

namespace SpellboundVR.Presentation
{
    public sealed class VFXPlayer : MonoBehaviour
    {
        private struct TimedFx
        {
            public GameObject Instance;
            public float ReleaseTime;
            public bool Stopping;
            public bool IsLoop;
            public int SpellId;
        }

        public float oneShotMaxLifetime = 4f;
        [Tooltip("방출을 멈춘 뒤 남은 입자가 사라지길 기다리는 시간 (초)")]
        public float fadeOutSeconds = 1.2f;
        public int prewarmPerPrefab = 2;
        public int fallbackPrewarm = 24;
        [Tooltip("피격 연출 최소 간격 (초)")]
        public float hitFxInterval = 0.08f;

        [Header("스킬 연출 보강")]
        [Tooltip("S06 먹구름이 맵 밖에서 자리까지 날아오는 시간 (초) — 번개 예고 시간(TelegraphDelay)보다 짧게")]
        public float cloudFlightSeconds = 0.8f;
        [Tooltip("H03 흡혈 선이 남아 있는 시간 (초)")]
        public float drainLineSeconds = 1f;
        [Tooltip("H03 흡혈 때 주변 밝기 (1 = 그대로)")]
        [Range(0f, 1f)] public float drainDarkness = 0.3f;
        [Tooltip("H01 얼음 덮개가 퍼지는 앞쪽 경계의 번짐 폭 (m)")]
        public float freezeEdgeSoftness = 4f;
        [Tooltip("S06 낙뢰 하나마다 둘레에 더 치는 번개 수 (표시 전용)")]
        public int extraBoltsPerStrike = 2;

        /// <summary>S03 착탄 때 사방으로 튀는 총난사 불꽃 (표시 전용, 피해 없음)</summary>
        private struct Spark
        {
            public GameObject Go;
            public Vector3 Velocity;
            public float End;
        }

        private struct FallingArrow
        {
            public Vector3 From, To;
            public float Start, Lands, Arc;
            public TrailRenderer Trail;
        }

        private ObjectPool _arrowRainPool;
        private readonly List<FallingArrow> _fallingArrows = new List<FallingArrow>(72);

        [Tooltip("S03 파이어볼이 땅에 닿을 때 사방으로 튀는 총난사 불꽃 수")]
        public int fireballSparks = 10;
        private readonly List<Spark> _sparks = new List<Spark>(16);

        private struct GroundRing
        {
            public LineRenderer Line;
            public Color Color;
            public float Start;
            public float Duration;
            public float From;
            public float To;
            public bool Warning;
        }

        private readonly List<GroundRing> _groundRings = new List<GroundRing>(16);
        private ObjectPool _groundRingPool;
        private ParticleSystem _spellSparks;

        /// <summary>날아오는 먹구름 (S06)</summary>
        private struct FlyingCloud
        {
            public Transform Cloud;
            public Vector3 From;
            public Vector3 To;
            public float Start;
        }

        /// <summary>흡혈 선 (H03)</summary>
        private struct DrainLine
        {
            public LineRenderer Line;
            public float End;
        }

        private readonly List<FlyingCloud> _clouds = new List<FlyingCloud>(8);
        private readonly List<DrainLine> _drainLines = new List<DrainLine>(16);
        private readonly List<LineRenderer> _linePool = new List<LineRenderer>(16);
        private Vector3 _drainOrigin;
        private float _darkUntil = -1f;
        private float _darkness = 1f;
        private Light _sun;
        private float _sunIntensity = -1f;
        private Color _ambient;
        private Vector3 _freezeOrigin;
        private float _freezeStart = -1f;
        private float _freezeEnd;

        private ClientSession _session;
        private VFXCatalog _catalog;
        private readonly Dictionary<string, ObjectPool> _pools = new Dictionary<string, ObjectPool>();
        private readonly List<TimedFx> _timed = new List<TimedFx>(64);
        private readonly List<ParticleSystem> _psBuffer = new List<ParticleSystem>(16);
        private readonly List<MeshRenderer> _meshBuffer = new List<MeshRenderer>(8);
        private ObjectPool _fallbackPool;
        private Transform _root;
        private float _nextHitFx;

        public void Initialize(ClientSession session, VFXCatalog catalog)
        {
            _session = session;
            _catalog = catalog;
            _root = new GameObject("[VFX Pool]").transform;
            _root.SetParent(transform, false);
            _fallbackPool = new ObjectPool(CreateFallbackFx, _root, fallbackPrewarm, "FallbackFx");
            _groundRingPool = new ObjectPool(CreateGroundRing, _root, 16, "SpellGroundRing");
            _spellSparks = CreateSpellSparks();
            _session.Events.OnSpellFxLane += HandleSpellFx;
            _session.Events.OnHitFeedback += HandleHit;
            _session.Events.OnMatchEnded += HandleMatchEnded;
        }

        private void OnDestroy()
        {
            ArenaFloorArt.ClearFrost();
            if (_session == null) return;
            _session.Events.OnSpellFxLane -= HandleSpellFx;
            _session.Events.OnHitFeedback -= HandleHit;
            _session.Events.OnMatchEnded -= HandleMatchEnded;
        }

        private static GameObject CreateFallbackFx()
        {
            var go = FallbackVisuals.Primitive(PrimitiveType.Sphere, "FallbackFx", FallbackVisuals.Transparent(Color.white));
            go.AddComponent<FallbackFxAnimator>();
            return go;
        }

        /// <summary>
        /// 이름으로 VFX 한 번 재생 (표시 전용 — ArenaStateView의 유닛 공격 · 등장 연출도 이 경로를 쓴다).
        /// 프리팹이 없으면 false.
        /// </summary>
        public bool PlayNamed(string prefabName, Vector3 position, Quaternion rotation, float lifetime, Vector3? scale = null)
        {
            if (_catalog == null || !_catalog.TryGet(prefabName, out var prefab)) return false;
            return PlayNamed(prefab, position, rotation, lifetime, scale ?? prefab.transform.localScale);
        }

        /// <summary>프리팹 크기 × multiplier 로 한 번 재생</summary>
        public bool PlayScaled(string prefabName, Vector3 position, Quaternion rotation, float lifetime, float multiplier)
        {
            if (_catalog == null || !_catalog.TryGet(prefabName, out var prefab)) return false;
            return PlayNamed(prefab, position, rotation, lifetime, prefab.transform.localScale * multiplier);
        }

        private bool PlayNamed(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime, Vector3 scale)
        {
            var inst = GetPool(prefab).Get(position, rotation);
            inst.transform.localScale = scale;
            RestartParticles(inst);
            _timed.Add(new TimedFx { Instance = inst, ReleaseTime = Time.time + Mathf.Max(0.1f, lifetime), IsLoop = false });
            return true;
        }

        /// <summary>피격 연출 (이펙트 팩 VFX_S00_hit) — 한꺼번에 맞아도 터지지 않게 간격을 둔다</summary>
        private void HandleHit(int targetId, Vector3 position, int amount, Network.HitResultKind kind)
        {
            if (kind != Network.HitResultKind.Damage || amount <= 0 || Time.time < _nextHitFx) return;
            _nextHitFx = Time.time + hitFxInterval;
            PlayNamed("VFX_S00_hit", position, Quaternion.identity, 0.6f);
        }

        /// <summary>레인 방향으로 눕힌 회전 — 1:1 은 위치가 어느 쪽 절반인지, 개인전은 가까운 발판에서 먼 쪽으로</summary>
        private Quaternion FacingFor(VfxPart part, Vector3 position, int lane)
        {
            var arena = _session.Arena;
            Vector2 uv = arena.ToArena(position);
            // 자유 이동전: 서버가 레인 자리에 방향(EncodeHeading)을 담아 보낸다 — 0 ~ 2 는 예전 열과 겹치므로 1:1 규칙대로
            if (arena.IsFree && lane > 2)
                return Quaternion.LookRotation(arena.ToWorldDirection(SpellboundVR.Arena.ArenaGeometry.DecodeHeading(lane)), Vector3.up);
            if (arena.IsDuel)
            {
                Vector3 facing = arena.Forward * (uv.y <= arena.FieldLength * 0.5f ? 1f : -1f);
                if (part != VfxPart.Cast && part != VfxPart.Projectile) facing = arena.Forward;
                return Quaternion.LookRotation(facing, Vector3.up);
            }
            if (part == VfxPart.Cast)
            {
                // 시전 연출의 column 은 시전자가 선 칸이라 레인을 모른다 — 가까운 발판이 바라보는 쪽
                Team nearest = Team.Home;
                float best = float.MaxValue;
                for (int t = 0; t < arena.TeamCount; t++)
                {
                    if (!arena.HasTeam((Team)t)) continue; // 다인전: 탈락한 자리의 옛 발판은 빼고
                    float d = (arena.BasePosition((Team)t) - uv).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        nearest = (Team)t;
                    }
                }
                return arena.FacingRotation(nearest);
            }
            var frame = arena.GetLane(Team.Home, lane);
            Vector2 dir = frame.Along(uv) <= frame.Length * 0.5f ? frame.Dir : -frame.Dir;
            return Quaternion.LookRotation(arena.ToWorldDirection(dir), Vector3.up);
        }

        private static bool EnhanceSpell(int spellId) =>
            (spellId is >= SpellIds.S01_Smoke and <= SpellIds.S10_Focus && spellId != SpellIds.S09_TowerBuff) ||
            spellId is >= SpellIds.H01_Freeze and <= SpellIds.H05_Rage;

        /// <summary>모든 스킬 이펙트 크기 배율 (표시 전용 — 판정 범위는 그대로). 예고(Telegraph)는 실제 범위를 보여 주므로 제외</summary>
        internal const float AllSkillFx = 1.4f;

        internal static float PartScale(int spellId, VfxPart part)
        {
            if (part == VfxPart.Telegraph) return 1f;
            if (spellId == SpellIds.S09_TowerBuff) return 1.1f; // 타워 버프 시전 연출은 조금 작게
            return BasePartScale(spellId, part) * AllSkillFx;
        }

        private static float BasePartScale(int spellId, VfxPart part)
        {
            if (!EnhanceSpell(spellId)) return 1f;
            if (part == VfxPart.Impact)
            {
                if (spellId == SpellIds.S01_Smoke) return 6f;
                if (spellId == SpellIds.S03_Fireball) return 2.55f;
                if (spellId == SpellIds.S06_Lightning) return 3.65f;
            }
            if (part == VfxPart.Projectile)
            {
                if (spellId == SpellIds.S04_ArrowRain) return 1f;
                if (spellId == SpellIds.S03_Fireball) return 1.25f;
            }
            return 1.4f;
        }

        private void HandleSpellFx(int spellId, VfxPart part, Vector3 position, int lane)
        {
            if (SpellIds.IsBasicAttack(spellId))
            {
                if (part == VfxPart.Impact)
                {
                    var c = BattleSpellArt.BasicAttackColor(spellId);
                    EmitSpellSparks(position, c, 16, 1.2f);
                    PlayFallback(null, VfxPart.Impact, position, new Color(c.r, c.g, c.b, 0.7f), 0.55f); // 퍼지며 사라지는 빛 구
                }
                return;
            }
            var def = _session.Catalog.Get(spellId);
            if (def != null && spellId == SpellIds.S04_ArrowRain)
            {
                Vector3 floor = new Vector3(position.x, _session.Arena.GroundY + 0.045f, position.z);
                if (part == VfxPart.Telegraph)
                {
                    float spreadRadius = ArrowVolleyRoutine.Spread + def.Radius;
                    float duration = def.OffMapFlightSeconds + (Mathf.CeilToInt(def.ShotCount / (float)ArrowVolleyRoutine.ArrowsPerWave) - 1) * def.ShotInterval;
                    ScheduleArrowRain(def, floor);
                    ShowGroundRing(floor, new Color(def.ThemeColor.r, def.ThemeColor.g, def.ThemeColor.b, 0.78f), spreadRadius, spreadRadius, duration, true);
                    ShowGroundRing(floor + Vector3.up * 0.012f, new Color(0.56f, 1f, 0.78f, 0.58f), spreadRadius * 0.34f, spreadRadius * 0.94f, 0.55f);
                    EmitSpellSparks(floor, def.ThemeColor, 20, 1.25f);
                }
                else if (part == VfxPart.Impact)
                {
                    ShowGroundRing(floor, new Color(0.59f, 1f, 0.81f, 0.95f), 0.15f, def.Radius * 1.22f, 0.4f);
                    EmitSpellSparks(floor, def.ThemeColor, 8, 0.9f);
                }
                return;
            }
            if (def != null)
            {
                PlayExtras(def, part, position, lane);
                if (EnhanceSpell(spellId))
                {
                    if (part == VfxPart.Cast) EmitSpellSparks(position, def.ThemeColor, 22, 1.4f);
                    else if (part == VfxPart.Impact && spellId != SpellIds.S07_Gatling)
                        EmitSpellSparks(position, def.ThemeColor, spellId == SpellIds.S06_Lightning ? 10 : 18, 1.55f);
                }
            }
            Color color = def != null ? def.ThemeColor : Color.white;
            color.a = 0.8f;
            var arena = _session.Arena;
            Quaternion rotation = FacingFor(part, position, lane);

            if (def != null && _catalog != null && _catalog.TryGet(def.GetVfxPrefabName(part), out var prefab))
            {
                var inst = GetPool(prefab).Get(position, rotation);
                Vector3 scale = prefab.transform.localScale;
                if (spellId == SpellIds.H02_Laser && (part == VfxPart.Field || part == VfxPart.Telegraph))
                    scale = new Vector3(scale.x * Mathf.Min(def.Radius, arena.LaneHalfWidth) / 1.2f,
                                        scale.y, scale.z * arena.GetLane(Team.Home, lane).Length);
                // 띠 장판은 3열 폭으로 제작 → 개인전은 레인 폭으로 줄인다
                if ((def.Behavior == SpellBehaviorType.PoisonField || def.Behavior == SpellBehaviorType.RageField) && (part == VfxPart.Field || part == VfxPart.Impact))
                    scale.x *= (arena.IsFree && def.Behavior == SpellBehaviorType.PoisonField ? arena.FreePoisonRadius : arena.BandHalfWidth) / (arena.ColumnSpacing * 1.5f);
                // 독 장판: 독병 크기는 그대로, 장판은 판정 범위만큼 길고 높게 (프리팹은 반폭 2.5m 기준)
                if (def.Behavior == SpellBehaviorType.PoisonField && (part == VfxPart.Field || part == VfxPart.Impact))
                {
                    scale.z *= Mathf.Max(1f, (arena.IsFree ? arena.FreePoisonRadius : def.FieldHalfDepth) / 2.5f);
                    scale.y *= 2f;
                }
                // 자유 이동전 분노: 원(반경 = 전장 반폭)을 덮도록 세로도 늘린다
                if (arena.IsFree && def.Behavior == SpellBehaviorType.RageField && (part == VfxPart.Field || part == VfxPart.Impact))
                    scale.z *= arena.FreeFieldRadius / Mathf.Max(0.5f, RageRoutine.HalfDepth(def, arena));
                float emphasis = PartScale(spellId, part);
                bool laneSized = (spellId == SpellIds.H02_Laser && (part == VfxPart.Field || part == VfxPart.Telegraph)) ||
                                 ((def.Behavior == SpellBehaviorType.PoisonField || def.Behavior == SpellBehaviorType.RageField) &&
                                  (part == VfxPart.Field || part == VfxPart.Impact));
                if (laneSized) scale.y *= emphasis;
                else scale *= emphasis;
                inst.transform.localScale = scale;
                RestartParticles(inst);
                if (spellId == SpellIds.S06_Lightning && part == VfxPart.Telegraph) FlyCloudIn(inst, prefab, position);
                bool loop = part == VfxPart.Loop || part == VfxPart.Field;
                float life = loop ? Lifetime(def, part) : Mathf.Min(Lifetime(def, part), PlayLength(inst));
                _timed.Add(new TimedFx { Instance = inst, ReleaseTime = Time.time + life, IsLoop = loop, SpellId = spellId });
                return;
            }

            float radius = def != null && (part == VfxPart.Impact || part == VfxPart.Field) && def.Executor == SpellExecutorType.Area
                ? def.Radius
                : 0f;
            PlayFallback(def, part, position, color, radius);
        }

        /// <summary>이펙트 팩의 일회성 연출은 Looping 인 것이 많다 — 한 바퀴만 돌고 멈추도록 파티클 길이까지만</summary>
        private float PlayLength(GameObject inst)
        {
            inst.GetComponentsInChildren(true, _psBuffer);
            float length = 0f;
            for (int i = 0; i < _psBuffer.Count; i++)
                if (_psBuffer[i].main.loop) length = Mathf.Max(length, _psBuffer[i].main.duration);
            return length > 0f ? length : oneShotMaxLifetime;
        }

        private float Lifetime(SpellDefinition def, VfxPart part)
        {
            switch (part)
            {
                case VfxPart.Field:
                    return def.EffectDuration > 0f ? def.EffectDuration : oneShotMaxLifetime;
                case VfxPart.Loop:
                    return def.EffectDuration > 0f ? Mathf.Min(def.EffectDuration, 2.5f) : 2f;
                case VfxPart.Telegraph:
                    // 맵 밖에서 날아오는 스킬은 도착할 때까지 예고 표시를 남긴다
                    float warning = Mathf.Max(def.TelegraphDelay, def.FromOffMap ? def.OffMapFlightSeconds : 0f);
                    // 번개: 먹구름이 낙뢰가 끝날 때까지 떠 있다
                    if (def.Behavior == SpellBehaviorType.LightningStrikes) warning += def.ShotCount * def.ShotInterval;
                    return warning > 0f ? warning + 0.15f : 1.2f;
                default:
                    return oneShotMaxLifetime;
            }
        }

        private void RestartParticles(GameObject inst)
        {
            inst.GetComponentsInChildren(true, _meshBuffer);
            for (int i = 0; i < _meshBuffer.Count; i++) _meshBuffer[i].enabled = true; // 지난 재생에서 끈 빔 · 판 메시
            inst.GetComponentsInChildren(true, _psBuffer);
            for (int i = 0; i < _psBuffer.Count; i++)
            {
                var ps = _psBuffer[i];
                if (ps.transform.parent != null && ps.transform.parent.GetComponentInParent<ParticleSystem>() != null) continue;
                ps.Clear(true);
                ps.Play(true);
            }
        }

        private void PlayFallback(SpellDefinition def, VfxPart part, Vector3 position, Color color, float radius)
        {
            var go = _fallbackPool.Get(position, Quaternion.identity);
            var anim = go.GetComponent<FallbackFxAnimator>();
            float size = def != null ? PartScale(def.SpellId, part) : 1f;
            switch (part)
            {
                case VfxPart.Cast:
                    anim.Play(color, position, position, 0.2f * size, 0.7f * size, 0.3f, false);
                    break;
                case VfxPart.Projectile:
                    anim.Play(color, position + Vector3.up * 7f, position, 0.6f * size, 0.9f * size, 0.25f, false);
                    break;
                case VfxPart.Impact:
                    float r = radius > 0f ? radius : 0.35f;
                    anim.Play(color, position, position, r * 0.5f * size, r * 2f * size, 0.45f, false);
                    break;
                case VfxPart.Loop:
                case VfxPart.Field:
                    float life = def != null && def.EffectDuration > 0f ? def.EffectDuration : 3f;
                    var c = color;
                    c.a = 0.35f;
                    anim.Play(c, position, position, 1.6f * size, 1.8f * size, life, true);
                    _timed.Add(new TimedFx { Instance = go, ReleaseTime = Time.time + life, IsLoop = true, SpellId = def != null ? def.SpellId : 0 });
                    break;
                default:
                    anim.Play(color, position, position, 0.3f * size, 0.6f * size, 0.4f, false);
                    break;
            }
        }

        private ObjectPool GetPool(GameObject prefab)
        {
            if (!_pools.TryGetValue(prefab.name, out var pool))
            {
                int prewarm = prefab.name.Contains("Gatling_Impact") ? 24
                            : prefab.name.Contains("Lightning_Impact") ? 36
                            : prefab.name.Contains("ArrowRain_Impact") ? 12
                            : prefab.name.Contains("Tornado_Field") || prefab.name.Contains("Rage_Field") ? 4
                            : prewarmPerPrefab;
                var source = prefab;
                pool = new ObjectPool(() =>
                {
                    var go = Instantiate(source);
                    go.name = source.name;
                    MakeScalable(go);
                    return go;
                }, _root, prewarm, prefab.name);
                _pools.Add(prefab.name, pool);
            }
            return pool;
        }

        private void HandleMatchEnded(MatchResult result, MatchEndReason reason, float duration)
        {
            for (int i = 0; i < _timed.Count; i++)
                if (_timed[i].Instance != null) _timed[i].Instance.SetActive(false);
            _timed.Clear();
            _clouds.Clear();
            _arrowRainPool?.ReleaseAll();
            _fallingArrows.Clear();
            _spellSparks.Clear();
            _groundRingPool.ReleaseAll();
            _groundRings.Clear();
            for (int i = 0; i < _sparks.Count; i++) if (_sparks[i].Go != null) _sparks[i].Go.SetActive(false);
            _sparks.Clear();
            for (int i = 0; i < _drainLines.Count; i++) _drainLines[i].Line.gameObject.SetActive(false);
            _drainLines.Clear();
            _darkUntil = -1f;
            _freezeStart = -1f;
            ArenaFloorArt.ClearFrost();
        }

        /// <summary>
        /// 월드 공간 · 자기 스케일만 쓰는 파티클(EzTornado 등)은 위치를 옮기거나 크기를 바꾸면 따라오지 않는다 —
        /// 로컬 공간 · 계층 스케일로 바꿔 다른 VFX 처럼 Transform 하나로 옮기고 키운다. 소리는 게임 효과음(SoundManager)이 낸다.
        /// </summary>
        public static void MakeScalable(GameObject go)
        {
            if (!go.name.Contains("Tornado") || go.name.StartsWith("VFX_")) return; // 게임용으로 만든 VFX_* 는 그대로
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            foreach (var audio in go.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
        }

        // ── 스킬 연출 보강 ───────────────────────────────────

        private void PlayExtras(SpellDefinition def, VfxPart part, Vector3 position, int lane)
        {
            switch (def.SpellId)
            {
                case SpellIds.H01_Freeze when part == VfxPart.Cast:
                    StartFreezeCover(def, position);
                    break;
                case SpellIds.H02_Laser when part == VfxPart.Field:
                    PlayBeamSeals(def, position, lane);
                    break;
                case SpellIds.H03_Drain when part == VfxPart.Telegraph:
                    _drainOrigin = position;
                    _darkUntil = Time.time + drainLineSeconds + 0.2f; // 주변이 갑자기 어두워진다
                    break;
                case SpellIds.H03_Drain when part == VfxPart.Impact:
                    DrainLineTo(position);
                    break;
                case SpellIds.S06_Lightning when part == VfxPart.Impact:
                    ExtraBolts(position, lane);
                    break;
                case SpellIds.S03_Fireball when part == VfxPart.Impact:
                    SplashSparks(position);
                    var floor = new Vector3(position.x, _session.Arena.GroundY + 0.035f, position.z);
                    ShowGroundRing(floor, new Color(1f, 0.74f, 0.3f, 0.96f), 0.3f, def.Radius * 3.35f, 0.78f);
                    ShowGroundRing(floor + Vector3.up * 0.015f, new Color(1f, 0.28f, 0.08f, 0.8f), 0.3f, def.Radius * 2.4f, 0.58f);
                    break;
            }
        }

        /// <summary>S06 storm clouds fly into their positions from outside the field.</summary>
        private void FlyCloudIn(GameObject inst, GameObject prefab, Vector3 position)
        {
            var cloud = inst.transform.Find("StormCloud");
            var original = prefab.transform.Find("StormCloud");
            if (cloud == null || original == null) return;
            cloud.localScale = original.localScale * 3.65f; // 풀에서 재사용 — 프리팹 값 기준으로
            Vector3 to = original.localPosition;
            to.y *= 2.5f;
            Vector3 center = _session.Arena.ToWorld(_session.Arena.Center);
            Vector3 outward = position - center;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1f) outward = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            outward = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * outward.normalized;
            Vector3 from = to + inst.transform.InverseTransformDirection(outward) * 40f + Vector3.up * 6f;
            cloud.localPosition = from;
            _clouds.Add(new FlyingCloud { Cloud = cloud, From = from, To = to, Start = Time.time });
        }

        /// <summary>S03: 땅에 닿은 자리에서 총난사 불꽃이 사방으로 포물선을 그리며 튄다 (총난사 탄과 같은 2배 크기)</summary>
        private void SplashSparks(Vector3 position)
        {
            if (_catalog == null || !_catalog.TryGet("VFX_S07_Gatling_Projectile", out var prefab)) return;
            float ground = _session.Arena.GroundY;
            for (int i = 0; i < fireballSparks; i++)
            {
                float angle = (i + Random.Range(-0.3f, 0.3f)) / fireballSparks * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(6f, 10f) + Vector3.up * Random.Range(4f, 7f);
                var go = GetPool(prefab).Get(new Vector3(position.x, ground + 0.5f, position.z), Quaternion.LookRotation(v));
                go.transform.localScale = prefab.transform.localScale * (2f * AllSkillFx);
                RestartParticles(go);
                var trail = go.GetComponentInChildren<TrailRenderer>();
                if (trail != null) trail.Clear();
                _sparks.Add(new Spark { Go = go, Velocity = v, End = Time.time + Random.Range(0.7f, 1f) });
            }
        }

        /// <summary>S06: 낙뢰 둘레(레인 폭 안)에 번개를 더 친다</summary>
        private void ExtraBolts(Vector3 position, int lane)
        {
            var facing = FacingFor(VfxPart.Impact, position, lane);
            float half = _session.Arena.LaneHalfWidth * 0.7f;
            for (int i = 0; i < extraBoltsPerStrike; i++)
            {
                Vector3 offset = facing * new Vector3(Random.Range(-half, half), 0f, Random.Range(-2.5f, 2.5f));
                PlayScaled("VFX_S06_Lightning_Impact", position + offset, facing, 1f, PartScale(SpellIds.S06_Lightning, VfxPart.Impact));
            }
        }

        private void PlayBeamSeals(SpellDefinition def, Vector3 center, int lane)
        {
            var arena = _session.Arena;
            float halfLength = arena.GetLane(Team.Home, lane).Length * 0.5f;
            var rotation = FacingFor(VfxPart.Field, center, lane);
            Vector3 offset = rotation * Vector3.forward * (halfLength * 0.91f);
            center.y = arena.GroundY + 0.06f;
            PlayScaled("VFX_S10_Focus_Loop", center - offset, rotation, def.EffectDuration, 1.25f * AllSkillFx);
            PlayScaled("VFX_S10_Focus_Loop", center + offset, rotation, def.EffectDuration, 1.25f * AllSkillFx);
        }

        private void ScheduleArrowRain(SpellDefinition def, Vector3 center)
        {
            const int arrowsPerShot = 3;
            int arrowsPerWave = ArrowVolleyRoutine.ArrowsPerWave * arrowsPerShot;
            float flight = Mathf.Max(0.35f, def.OffMapFlightSeconds);
            float now = Time.time;
            _arrowRainPool ??= new ObjectPool(BattleSpellArt.CreateArrow, _root, 36, "FallingArrow");
            for (int i = 0; i < def.ShotCount * arrowsPerShot; i++)
            {
                int wave = i / arrowsPerWave;
                int arrowInWave = i % arrowsPerWave;
                float angle = (arrowInWave / (float)arrowsPerWave + wave * 0.061f) * 2f * Mathf.PI;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float distance = Random.Range(10f, 16f);
                var target = center + radial * Random.Range(0.1f, 1.55f);
                float start = now + wave * def.ShotInterval + arrowInWave * def.ShotInterval * 0.43f / arrowsPerWave;
                _fallingArrows.Add(new FallingArrow
                {
                    From = center + radial * distance + Vector3.up * Random.Range(17f, 23f),
                    To = target, Start = start, Lands = start + flight, Arc = Random.Range(1.1f, 3.4f),
                });
            }
        }

        private void UpdateArrowRain(float now)
        {
            for (int i = _fallingArrows.Count - 1; i >= 0; i--)
            {
                var arrow = _fallingArrows[i];
                if (now < arrow.Start) continue;
                if (now >= arrow.Lands + 0.22f)
                {
                    if (arrow.Trail != null) _arrowRainPool.Release(arrow.Trail.gameObject);
                    _fallingArrows.RemoveAt(i);
                    continue;
                }

                float t = Mathf.Clamp01((now - arrow.Start) / (arrow.Lands - arrow.Start));
                Vector3 position = Vector3.Lerp(arrow.From, arrow.To, t) + Vector3.up * (arrow.Arc * 4f * t * (1f - t));
                Vector3 velocity = arrow.To - arrow.From + Vector3.up * (arrow.Arc * 4f * (1f - 2f * t));
                var rotation = Quaternion.LookRotation(velocity);
                if (arrow.Trail == null)
                {
                    var instance = _arrowRainPool.Get(position, rotation);
                    arrow.Trail = instance.GetComponent<TrailRenderer>();
                    arrow.Trail.Clear();
                    arrow.Trail.emitting = true;
                    _fallingArrows[i] = arrow;
                }
                arrow.Trail.transform.SetPositionAndRotation(position, rotation);
                if (t >= 1f && arrow.Trail.emitting) arrow.Trail.emitting = false;
            }
        }

        /// <summary>H03: 시전자에서 대상까지 가는 흡혈 선</summary>
        private void DrainLineTo(Vector3 target)
        {
            LineRenderer line = null;
            for (int i = 0; i < _linePool.Count; i++)
                if (!_linePool[i].gameObject.activeSelf) { line = _linePool[i]; break; }
            if (line == null)
            {
                var go = new GameObject("DrainLine");
                go.transform.SetParent(_root, false);
                line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.numCapVertices = 2;
                line.sharedMaterial = FallbackVisuals.Transparent(Color.white);
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                _linePool.Add(line);
            }
            line.gameObject.SetActive(true);
            line.widthMultiplier = 0.16f;
            line.startColor = new Color(1f, 0.15f, 0.25f, 0.95f);
            line.endColor = new Color(0.6f, 0f, 0.1f, 0.95f);
            line.SetPosition(0, _drainOrigin);
            line.SetPosition(1, target);
            _drainLines.Add(new DrainLine { Line = line, End = Time.time + drainLineSeconds });
        }

        private void StartFreezeCover(SpellDefinition def, Vector3 position)
        {
            float now = Time.time;
            float spread = _session.Arena.FieldLength * 1.5f / FreezeWave.Speed;
            if (_freezeStart < 0f)
            {
                _freezeStart = now;
                _freezeOrigin = position;
            }
            _freezeEnd = Mathf.Max(_freezeEnd, now + spread + def.EffectDuration);
        }

        private ParticleSystem CreateSpellSparks()
        {
            var go = new GameObject("SpellSparks");
            go.SetActive(false);
            go.transform.SetParent(_root, false);
            var sparks = go.AddComponent<ParticleSystem>();
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 640;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.6f;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;

            var fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.28f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FallbackVisuals.Transparent(Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.14f;
            renderer.lengthScale = 1.6f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(true);
            sparks.Play();
            return sparks;
        }

        private void EmitSpellSparks(Vector3 position, Color color, int count, float scale)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value * 0.7f) * 2f * Mathf.PI / count;
                Vector3 direction = new Vector3(Mathf.Cos(angle), Random.Range(0.3f, 0.95f), Mathf.Sin(angle));
                var spark = new ParticleSystem.EmitParams
                {
                    position = position + direction * 0.12f,
                    velocity = direction * (Random.Range(2.1f, 4.6f) * scale),
                    startSize = Random.Range(0.065f, 0.14f) * scale,
                    startLifetime = Random.Range(0.26f, 0.62f),
                    startColor = Color.Lerp(color, Color.white, Random.Range(0.15f, 0.8f)),
                };
                _spellSparks.Emit(spark, 1);
            }
        }

        private static GameObject CreateGroundRing()
        {
            const int segments = 56;
            var go = new GameObject("GroundRing");
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FallbackVisuals.Transparent(Color.white);
            line.loop = true;
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
            }
            return go;
        }

        private void ShowGroundRing(Vector3 position, Color color, float from, float to, float seconds, bool warning = false)
        {
            if (seconds <= 0f) return;
            var instance = _groundRingPool.Get(position, Quaternion.Euler(90f, 0f, 0f));
            var line = instance.GetComponent<LineRenderer>();
            line.startColor = line.endColor = color;
            line.widthMultiplier = warning ? 0.09f : 0.13f;
            instance.transform.localScale = Vector3.one * from;
            _groundRings.Add(new GroundRing
            {
                Line = line, Color = color, Start = Time.time, Duration = seconds,
                From = from, To = to, Warning = warning,
            });
        }

        private void UpdateGroundRings(float now)
        {
            for (int i = _groundRings.Count - 1; i >= 0; i--)
            {
                var ring = _groundRings[i];
                float t = (now - ring.Start) / ring.Duration;
                if (t >= 1f)
                {
                    _groundRingPool.Release(ring.Line.gameObject);
                    _groundRings.RemoveAt(i);
                    continue;
                }
                var color = ring.Color;
                color.a *= ring.Warning ? 0.72f + 0.28f * Mathf.Cos(t * Mathf.PI * 8f) : 1f - t;
                ring.Line.startColor = ring.Line.endColor = color;
                ring.Line.transform.localScale = Vector3.one * Mathf.Lerp(ring.From, ring.To, t * (2f - t));
            }
        }

        private void UpdateExtras(float now)
        {
            UpdateGroundRings(now);
            UpdateArrowRain(now);
            for (int i = _clouds.Count - 1; i >= 0; i--)
            {
                var c = _clouds[i];
                if (c.Cloud == null || !c.Cloud.gameObject.activeInHierarchy) { _clouds.RemoveAt(i); continue; }
                float t = Mathf.Clamp01((now - c.Start) / Mathf.Max(0.05f, cloudFlightSeconds));
                c.Cloud.localPosition = Vector3.Lerp(c.From, c.To, 1f - (1f - t) * (1f - t));
                if (t >= 1f) _clouds.RemoveAt(i);
            }

            for (int i = _drainLines.Count - 1; i >= 0; i--)
            {
                var d = _drainLines[i];
                float left = d.End - now;
                if (left <= 0f)
                {
                    d.Line.gameObject.SetActive(false);
                    _drainLines.RemoveAt(i);
                    continue;
                }
                d.Line.widthMultiplier = 0.16f * Mathf.Clamp01(left / 0.25f); // 끝날 때 가늘어지며 사라진다
            }

            UpdateDarkness(now);

            float dt = Time.deltaTime;
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var sp = _sparks[i];
                if (sp.Go == null || now >= sp.End || sp.Go.transform.position.y < _session.Arena.GroundY)
                {
                    if (sp.Go != null) sp.Go.SetActive(false);
                    _sparks.RemoveAt(i);
                    continue;
                }
                sp.Velocity += Vector3.down * 9.8f * dt;
                sp.Go.transform.SetPositionAndRotation(sp.Go.transform.position + sp.Velocity * dt, Quaternion.LookRotation(sp.Velocity));
                _sparks[i] = sp;
            }

            if (_freezeStart >= 0f)
            {
                float radius = (now - _freezeStart) * FreezeWave.Speed + freezeEdgeSoftness;
                float opacity = Mathf.Clamp01(_freezeEnd - now);
                ArenaFloorArt.SetFrost(_freezeOrigin, radius, freezeEdgeSoftness, opacity);
                if (now >= _freezeEnd) _freezeStart = -1f;
            }
        }

        /// <summary>H03: 해 · 주변광을 잠깐 낮췄다가 되돌린다</summary>
        private void UpdateDarkness(float now)
        {
            float target = now < _darkUntil ? drainDarkness : 1f;
            if (Mathf.Approximately(_darkness, target) && Mathf.Approximately(target, 1f)) return;
            if (_sunIntensity < 0f)
            {
                _sun = RenderSettings.sun;
                if (_sun == null)
                    foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional) { _sun = l; break; }
                _sunIntensity = _sun != null ? _sun.intensity : 1f;
                _ambient = RenderSettings.ambientLight;
            }
            _darkness = Mathf.MoveTowards(_darkness, target, Time.deltaTime * (target < 1f ? 8f : 2.5f)); // 갑자기 어두워지고 천천히 밝아진다
            if (_sun != null) _sun.intensity = _sunIntensity * _darkness;
            RenderSettings.ambientLight = _ambient * _darkness;
        }

        private void Update()
        {
            float now = Time.time;
            UpdateExtras(now);
            for (int i = _timed.Count - 1; i >= 0; i--)
            {
                var t = _timed[i];
                if (t.Instance == null || !t.Instance.activeSelf)
                {
                    _timed.RemoveAt(i);
                    continue;
                }
                if (now < t.ReleaseTime) continue;

                if (!t.Stopping && StopEmitting(t.Instance))
                {
                    // 방출만 멈추고 남은 입자가 사라질 시간을 준다
                    t.Stopping = true;
                    t.ReleaseTime = now + fadeOutSeconds;
                    _timed[i] = t;
                    continue;
                }
                t.Instance.SetActive(false);
                _timed.RemoveAt(i);
            }
        }

        private bool StopEmitting(GameObject inst)
        {
            inst.GetComponentsInChildren(false, _psBuffer);
            if (_psBuffer.Count == 0) return false;
            bool anyAlive = false;
            for (int i = 0; i < _psBuffer.Count; i++)
            {
                _psBuffer[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
                if (_psBuffer[i].particleCount > 0) anyAlive = true;
            }
            // 메시 렌더러(빔 · 쉴드 판)는 바로 끈다
            inst.GetComponentsInChildren(false, _meshBuffer);
            for (int i = 0; i < _meshBuffer.Count; i++) _meshBuffer[i].enabled = false;
            return anyAlive;
        }
    }
}
