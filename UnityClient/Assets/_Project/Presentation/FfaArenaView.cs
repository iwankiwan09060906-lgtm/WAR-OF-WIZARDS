// 4인전과 다인전의 석재 마당, 발판과 외곽 장식을 ArenaGeometry 기준으로 배치한다.

using System.Collections.Generic;
using SpellboundVR.Arena;
using SpellboundVR.Contracts;
using SpellboundVR.Core;
using UnityEngine;

namespace SpellboundVR.Presentation
{
    [DefaultExecutionOrder(-100)] // 다인전 링 맞추기 — 구조물 · 아바타 · HUD 가 같은 프레임에 새 자리를 읽도록
    public sealed class FfaArenaView : MonoBehaviour
    {
        /// <summary>끌 씬 오브젝트 — 1:1 직사각형 전장 전용 (먼 절벽 Art_FarCliffs 는 남긴다)</summary>
        private static readonly string[] DuelOnly =
        {
            "Art_Bridge/Art_Walls", "Art_Bridge/Art_Ground", "Art_Bridge/Art_Decor", "Art_Walls", "Art_Ground", "Art_Decor", "Lanes", "Ground",
        };
        /// <summary>심연에 떠다니는 바위</summary>
        private static readonly string[] FloatRocks = { "Rock16", "Rock18", "Rock22", "Rock1", "Rock2" };

        /// <summary>바위 덩어리 깊이 · 바닥까지 안으로 좁아지는 정도 (m) — 1:1 절벽처럼 안개 속으로</summary>
        private const float CliffDepth = 30f;
        private const float CliffInset = 6f;
        /// <summary>돌 · 바위 텍스처 한 장이 덮는 길이 (m) — 1:1 바닥과 같다</summary>
        private const float UvMeters = 4f;

        /// <summary>그릴 레인 하나 — 반폭 · 바위 다리 · 가장자리 벽 여부 (2명 남은 다인전은 가운데 레인 하나가 3열 폭 다리)</summary>
        private struct DrawnLane
        {
            public int Lane;
            public float Half;
            public bool Slab;
        }

        /// <summary>장식 섬을 놓을 바깥쪽 한 곳 — 두 발판 사이 바깥</summary>
        private struct Side
        {
            public Vector2 A, B, Out;
        }

        /// <summary>바위 덩어리 하나 (가장자리 바위가 다른 덩어리 안쪽에 놓이지 않게)</summary>
        private struct Slab
        {
            public Vector2 Center, Dir;
            public float HalfWidth, HalfLength;

            public bool Contains(Vector2 p, float margin)
            {
                Vector2 d = p - Center;
                float along = Vector2.Dot(d, Dir), lateral = Vector2.Dot(d, new Vector2(Dir.y, -Dir.x));
                return Mathf.Abs(along) < HalfLength - margin && Mathf.Abs(lateral) < HalfWidth - margin;
            }
        }

        private ClientSession _session;
        private VFXCatalog _catalog;
        private ArenaGeometry _arena;
        private Transform _root;
        /// <summary>링이 바뀌면 지우고 다시 짓는 부분 (다인전)</summary>
        private Transform _content;
        private int _builtMask = -1;
        private readonly List<DrawnLane> _lanes = new List<DrawnLane>(6);
        private readonly List<int> _chords = new List<int>(9);
        /// <summary>대각선 레인 → 빛줄기 (평소엔 꺼 두고 조준할 때만 켠다)</summary>
        private readonly List<Team> _seats = new List<Team>(6);
        /// <summary>다인전 자리마다 발판 세 칸 (한 번 만들어 두고 옮긴다)</summary>
        private readonly GameObject[,] _polyPlatforms = new GameObject[TeamUtil.TeamCount, TeamUtil.ColumnCount];
        private Material _rock, _stone, _arenaRock, _arenaStone;
        private readonly List<Slab> _slabs = new List<Slab>(12);
        /// <summary>레인 번호 → 그 레인 바위 덩어리의 _slabs 번호</summary>
        private readonly List<Mesh> _meshes = new List<Mesh>(12);
        private readonly List<Transform> _floaters = new List<Transform>(20);
        private readonly List<Vector3> _floatBase = new List<Vector3>(20);

        public void Initialize(ClientSession session, VFXCatalog catalog)
        {
            _session = session;
            _catalog = catalog;
            _arena = session.Arena;
            _root = new GameObject("[FFA Arena]").transform;
            _root.SetParent(transform, false);

            TakeDuelMaterials();
            if (_arena.IsPolygon) CreatePolygonPlatforms(); // 씬의 1번 발판을 숨기기 전에 복제
            HideDuelArt();
            Build();
        }

        private void OnDestroy()
        {
            if (_arenaRock != null) Destroy(_arenaRock);
            if (_arenaStone != null) Destroy(_arenaStone);
            for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
        }

        /// <summary>지금 링(다인전) 또는 마름모(4인)로 전장을 짓는다</summary>
        private void Build()
        {
            _builtMask = _arena.RingMask;
            int crestPoints = _arena.IsPolygon ? Mathf.Max(3, _arena.RingCount) : 4;
            ArenaFloorArt.SetInlay(_arenaStone, _arena.ToWorld(_arena.Center), _arena.ColumnSpacing * (_arena.IsPolygon ? 2f : 0.95f), crestPoints);
            _content = new GameObject("Field").transform;
            _content.SetParent(_root, false);
            CollectLayout();
            BuildGround();
            if (_arena.PolygonDuelStage)
            {
                foreach (var lane in _lanes)
                {
                    if (!lane.Slab) continue;
                    var frame = _arena.GetLane(Team.Home, lane.Lane);
                    AddSlab("Final bridge", frame.Point(frame.Length * 0.5f), frame.Dir, lane.Half * 2f + 3f, frame.Length);
                }
            }
            BuildCourtLandmarks();
            BuildScenery();
            if (_arena.IsPolygon) PlacePolygonPlatforms();
            else ClonePlatforms();
            foreach (var team in _seats) BuildSeatSign(team);
        }

        private void Rebuild()
        {
            if (_content != null) Destroy(_content.gameObject);
            for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
            _meshes.Clear();
            _slabs.Clear();
            _floaters.Clear();
            _floatBase.Clear();
            Build();
        }

        /// <summary>그릴 자리 · 레인 · 대각선 — 4인: 네 자리 · 레인 6개, 다인전: 링 · 변 레인 + 대각선, 2명: 1:1 레인 3개</summary>
        private void CollectLayout()
        {
            _seats.Clear();
            _lanes.Clear();
            _chords.Clear();
            float half = _arena.LaneHalfWidth;
            if (!_arena.IsPolygon)
            {
                for (int t = 0; t < _arena.TeamCount; t++) _seats.Add((Team)t);
                for (int lane = 0; lane < _arena.LaneCount; lane++) _lanes.Add(new DrawnLane { Lane = lane, Half = half });
                return;
            }
            int n = _arena.RingCount;
            for (int i = 0; i < n; i++) _seats.Add(_arena.RingTeam(i));
            if (_arena.PolygonDuelStage)
            {
                for (int c = 0; c < TeamUtil.ColumnCount; c++)
                {
                    bool middle = c == 1;
                    _lanes.Add(new DrawnLane { Lane = ArenaGeometry.PolygonDuelLaneBase + c, Half = middle ? _arena.BandHalfWidth : half, Slab = middle });
                }
                return;
            }
            if (_arena.FilledPolygon)
            {
                // 바닥은 BuildFilledFloor 가 통째로 — 레인은 테두리만 (바깥 변 + 대각선 모두)
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        _lanes.Add(new DrawnLane { Lane = _arena.LaneBetween(_arena.RingTeam(i), _arena.RingTeam(j)), Half = half });
                    }
                return;
            }
            for (int i = 0; i < n; i++)
            {
                _lanes.Add(new DrawnLane { Lane = _arena.LaneBetween(_arena.RingTeam(i), _arena.RingTeam(i + 1)), Half = half });
                for (int j = i + 2; j < n; j++)
                    if (!(i == 0 && j == n - 1)) _chords.Add(_arena.LaneBetween(_arena.RingTeam(i), _arena.RingTeam(j)));
            }
        }

        /// <summary>1:1 전장 덩어리(Art_Ground)의 재질 — [0] 바위 절벽, [1] 돌 바닥 (없으면 단색)</summary>
        private void TakeDuelMaterials()
        {
            var ground = GameObject.Find("/Arena/Art_Bridge/Art_Ground");
            var r = ground != null ? ground.GetComponent<MeshRenderer>() : null;
            if (r != null && r.sharedMaterials.Length >= 2)
            {
                _rock = r.sharedMaterials[0];
                _stone = r.sharedMaterials[1];
            }
            if (_rock == null) _rock = FallbackVisuals.Opaque(new Color(0.24f, 0.22f, 0.24f));
            var stoneColor = _arena.IsPolygon ? new Color(0.34f, 0.43f, 0.49f) : new Color(0.43f, 0.38f, 0.49f);
            _arenaRock = ArenaFloorArt.Create(_rock, new Color(0.32f, 0.33f, 0.32f), false);
            _arenaStone = ArenaFloorArt.Create(_stone, stoneColor);
            _rock = _arenaRock != null ? _arenaRock : _rock;
            _stone = _arenaStone != null ? _arenaStone : _stone;
            if (_stone == null) _stone = FallbackVisuals.Opaque(stoneColor);
        }

        private void HideDuelArt()
        {
            var arena = GameObject.Find("/Arena");
            if (arena == null) return;
            foreach (var name in DuelOnly)
            {
                var t = arena.transform.Find(name);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        /// <summary>발판 자리 · 대각선 레인이 만나는 가운데</summary>
        private void BuildGround()
        {
            float spacing = _arena.ColumnSpacing;
            if (!_arena.PolygonDuelStage)
            {
                BuildFilledFloor(spacing * 3f + 3f, _arena.NexusDepth + spacing + 4f);
                return;
            }
            foreach (var team in _seats)
            {
                Vector2 fwd = _arena.SeatForward(team);
                AddSlab("Seat" + (int)team, _arena.BasePosition(team) + fwd * (_arena.NexusDepth * 0.5f), fwd, spacing * 3f + 3f, _arena.NexusDepth + spacing + 4f);
            }


        }

        /// <summary>
        /// 시연 전장: 자리마다 발판 판(폭 seatWidth · 길이 seatLength, 일반 다인전 발판과 같은 크기)의 바깥 두 모서리를 꼭짓점으로 하는
        /// 깎은 다각형 하나로 정N각형 안을 채운다 (모든 꼭짓점이 한 원 위라 볼록). 윗면 = 지면(0), 옆면 = 아래로 좁아지는 절벽
        /// </summary>
        private void BuildFilledFloor(float seatWidth, float seatLength)
        {
            Vector2 c = _arena.Center;
            var corners = new List<Vector2>(_seats.Count * 2);
            float back = seatLength * 0.5f - _arena.NexusDepth * 0.5f; // 발판 판의 뒤 끝 (BasePosition 뒤쪽 거리)
            foreach (var team in _seats)
            {
                Vector2 b = _arena.BasePosition(team), f = _arena.SeatForward(team), r = _arena.SeatRight(team);
                corners.Add(b - f * back - r * seatWidth * 0.5f - c);
                corners.Add(b - f * back + r * seatWidth * 0.5f - c);
            }
            corners.Sort((x, y) => Mathf.Atan2(x.y, x.x).CompareTo(Mathf.Atan2(y.y, y.x)));
            float radius = 0f;
            foreach (var p in corners) radius = Mathf.Max(radius, p.magnitude);
            // 장식 · 떠다니는 바위가 바닥을 뚫지 않게 막는 판 (외접 정사각형)
            _slabs.Add(new Slab { Center = c, Dir = Vector2.up, HalfWidth = radius, HalfLength = radius });

            var go = new GameObject("FilledFloor", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_content, false);
            go.transform.SetPositionAndRotation(_arena.ToWorld(c), Quaternion.LookRotation(_arena.ToWorldDirection(Vector2.up), Vector3.up)); // 로컬 x = u, z = v
            var mesh = FilledMesh(corners, radius);
            _meshes.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { _rock, _stone };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>볼록 다각형 윗면(서브메시 1, 가운데에서 부채꼴) + 아래로 좁아지는 옆면(서브메시 0) — CliffMesh 와 같은 재질 · UV 규칙</summary>
        private static Mesh FilledMesh(List<Vector2> corners, float radius)
        {
            int n = corners.Count;
            float shrink = Mathf.Max(0.1f, (radius - CliffInset) / Mathf.Max(0.01f, radius));
            var verts = new List<Vector3>(n * 5 + 1);
            var uvs = new List<Vector2>(n * 5 + 1);
            var sides = new List<int>(n * 6);
            var cap = new List<int>(n * 3);
            verts.Add(Vector3.zero);
            uvs.Add(Vector2.zero);
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(corners[i].x, 0f, corners[i].y));
                uvs.Add(corners[i] / UvMeters);
            }
            for (int i = 0; i < n; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % n;
                if (Vector3.Cross(verts[a] - verts[0], verts[b] - verts[0]).y > 0f) cap.AddRange(new[] { 0, a, b }); // 위를 향하게
                else cap.AddRange(new[] { 0, b, a });
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 t0 = verts[1 + i], t1 = verts[1 + (i + 1) % n];
                Vector3 b0 = new Vector3(t0.x * shrink, -CliffDepth, t0.z * shrink), b1 = new Vector3(t1.x * shrink, -CliffDepth, t1.z * shrink);
                int k = verts.Count;
                float run = Vector3.Distance(t0, t1) / UvMeters;
                verts.Add(t0); verts.Add(t1); verts.Add(b1); verts.Add(b0);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(run, 0f));
                uvs.Add(new Vector2(run, -CliffDepth / UvMeters)); uvs.Add(new Vector2(0f, -CliffDepth / UvMeters));
                Vector3 outward = (t0 + t1) * 0.5f;
                Vector3 normal = Vector3.Cross(t1 - t0, b0 - t0);
                if (Vector3.Dot(normal, outward) > 0f) sides.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                else sides.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            var mesh = new Mesh { name = "FilledPolygon" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sides, 0);
            mesh.SetTriangles(cap, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>윗면 = 지면(0)의 돌 바닥, 옆면 = 아래로 좁아지는 바위 절벽</summary>
        private void AddSlab(string name, Vector2 center, Vector2 dir, float width, float length, float height = 0f, bool blocks = true)
        {
            if (blocks) _slabs.Add(new Slab { Center = center, Dir = dir, HalfWidth = width * 0.5f, HalfLength = length * 0.5f });
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_content, false);
            go.transform.SetPositionAndRotation(_arena.ToWorld(center, height), Quaternion.LookRotation(_arena.ToWorldDirection(dir), Vector3.up));
            var mesh = CliffMesh(width, length);
            _meshes.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { _rock, _stone };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>서브메시 0 = 옆면(바위), 1 = 윗면(돌 바닥). 텍스처는 UvMeters 마다 반복 — 크기가 달라도 늘어나 보이지 않게</summary>
        private static Mesh CliffMesh(float width, float length)
        {
            float w = width * 0.5f, l = length * 0.5f;
            float bw = Mathf.Max(0.5f, w - CliffInset), bl = Mathf.Max(0.5f, l - CliffInset);
            var top = new[] { new Vector3(-w, 0f, -l), new Vector3(-w, 0f, l), new Vector3(w, 0f, l), new Vector3(w, 0f, -l) };
            var bottom = new[] { new Vector3(-bw, -CliffDepth, -bl), new Vector3(-bw, -CliffDepth, bl), new Vector3(bw, -CliffDepth, bl), new Vector3(bw, -CliffDepth, -bl) };
            var verts = new List<Vector3>(20);
            var uvs = new List<Vector2>(20);
            var sides = new List<int>(24);
            var cap = new List<int>(6);

            for (int i = 0; i < 4; i++)
            {
                verts.Add(top[i]);
                uvs.Add(new Vector2(top[i].x, top[i].z) / UvMeters);
            }
            cap.AddRange(new[] { 0, 1, 2, 0, 2, 3 }); // 위에서 보면 시계 방향 = 위를 향함

            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                int b = verts.Count;
                float run = Vector3.Distance(top[i], top[j]) / UvMeters;
                verts.Add(top[i]); verts.Add(top[j]); verts.Add(bottom[j]); verts.Add(bottom[i]);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(run, 0f));
                uvs.Add(new Vector2(run, -CliffDepth / UvMeters)); uvs.Add(new Vector2(0f, -CliffDepth / UvMeters));
                // 바깥을 향하도록 감는 방향을 고른다
                Vector3 outward = (top[i] + top[j]) * 0.5f;
                outward.y = 0f;
                Vector3 n = Vector3.Cross(top[j] - top[i], bottom[i] - top[i]);
                if (Vector3.Dot(n, outward) > 0f) sides.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                else sides.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }

            var mesh = new Mesh { name = "FfaCliff" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sides, 0);
            mesh.SetTriangles(cap, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Bounds RenderBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int r = 1; r < renderers.Length; r++) b.Encapsulate(renderers[r].bounds);
            return b;
        }

        private static float MaxExtent(GameObject go)
        {
            var s = RenderBounds(go).size;
            float m = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            return m > 0.01f ? m : 1f;
        }

        /// <summary>그 지점에서 가장 가까운 레인 중심선까지 거리 (장식이 레인을 덮지 않게)</summary>
        private float LaneClearance(Vector2 p)
        {
            // 넓은 다리(2명 남은 다인전)는 그만큼 더 떨어져야 한다 — 레인 폭이 LaneHalfWidth 인 것처럼 맞춘 거리
            float best = float.MaxValue;
            foreach (var d in _lanes) best = Mathf.Min(best, Distance(p, d.Lane) - d.Half + _arena.LaneHalfWidth);
            foreach (int lane in _chords) best = Mathf.Min(best, Distance(p, lane));
            return best;
        }

        private float Distance(Vector2 p, int lane)
        {
            var f = _arena.GetLane(Team.Home, lane);
            return Vector2.Distance(p, f.Point(Mathf.Clamp(f.Along(p), 0f, f.Length)));
        }

        /// <summary>장식 섬 자리 — 4인: 마름모 네 변, 다인전: 변마다 바깥, 2명: 다리 양옆</summary>
        private List<Side> Sides()
        {
            var sides = new List<Side>(6);
            Vector2 c = _arena.Center;
            if (!_arena.IsPolygon)
            {
                foreach (var a in new[] { Team.Home, Team.Away })
                foreach (var b in new[] { Team.Seat2, Team.Seat4 })
                {
                    Vector2 pa = _arena.BasePosition(a), pb = _arena.BasePosition(b);
                    sides.Add(new Side { A = pa, B = pb, Out = ((pa + pb) * 0.5f - c).normalized });
                }
                return sides;
            }
            if (_arena.PolygonDuelStage)
            {
                Vector2 right = _arena.SeatRight(_arena.RingTeam(0));
                sides.Add(new Side { A = c, B = c, Out = right });
                sides.Add(new Side { A = c, B = c, Out = -right });
                return sides;
            }
            for (int i = 0; i < _arena.RingCount; i++)
            {
                Vector2 pa = _arena.BasePosition(_arena.RingTeam(i)), pb = _arena.BasePosition(_arena.RingTeam(i + 1));
                sides.Add(new Side { A = pa, B = pb, Out = ((pa + pb) * 0.5f - c).normalized });
            }
            return sides;
        }

        /// <summary>마당 안쪽의 낮은 석재 이정표.</summary>
        private void BuildCourtLandmarks()
        {
            if (_arena.PolygonDuelStage || _catalog == null) return;
            foreach (var side in Sides())
            {
                Vector2 middle = (side.A + side.B) * 0.5f;
                Vector2 at = Vector2.Lerp(middle, _arena.Center, 0.11f);
                if (LaneClearance(at) < _arena.LaneHalfWidth + 1f) continue;
                Prop("Column", at, 0f, 2.3f, -side.Out);
                Prop("Rubble", at - side.Out * 1.3f, 0f, 0.9f, -side.Out);
            }
        }

        private void BuildScenery()
        {
            if (_catalog == null) return;
            Vector2 c = _arena.Center;
            float clearNeed = _arena.LaneHalfWidth + 2.2f; // 레인 반폭 + 가장자리 바위
            foreach (var s in Sides())
            {
                Vector2 pa = s.A, pb = s.B;
                Vector2 outDir = s.Out;
                Vector2 side = new Vector2(outDir.y, -outDir.x);

                // 바깥 성채 섬 — 레인 너머로 섬 반폭만큼 더 밀어낸다
                const float keepW = 18f, keepL = 12f, kh = -1.2f;
                Vector2 keep = (pa + pb) * 0.5f;
                for (int i = 0; i < 40 && LaneClearance(keep) < clearNeed + keepW * 0.5f + 1f; i++) keep += outDir;
                AddSlab("Keep", keep, outDir, keepW, keepL, kh);
                Vector2 face = -outDir; // 전장을 바라보게
                Prop("Castle", keep + outDir * 2f, kh, 11f, face);
                Prop("Tower A", keep + side * 7f + outDir * 2.5f, kh, 8f, face);
                Prop("Tower B", keep - side * 7f + outDir * 2.5f, kh, 8f, face);
                Prop("Wall", keep + side * 4.6f + outDir * 3.5f, kh, 4.5f, face);
                Prop("Wall", keep - side * 4.6f + outDir * 3.5f, kh, 4.5f, face);
                Prop("House A", keep + side * 4f - outDir * 3.5f, kh, 3.8f, face);
                Prop("House B", keep - side * 4f - outDir * 3.5f, kh, 3.8f, face);
                Prop("Rock18", keep + side * 8.2f - outDir * 4.5f, kh, 2.5f, side);
                Prop("Rock22", keep - side * 8.5f - outDir * 4f, kh, 2f, side);
            }
            BuildFloaters(clearNeed);
        }

        /// <summary>마름모 안팎의 심연에 떠서 천천히 오르내리는 바위 (지면 아래 — 레인 · 섬 아래는 피한다)</summary>
        private void BuildFloaters(float clearNeed)
        {
            var rng = new System.Random(77);
            float reach = _arena.FieldLength * 0.75f;
            for (int tries = 0; tries < 200 && _floaters.Count < 18; tries++)
            {
                Vector2 p = _arena.Center + new Vector2((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f) * reach;
                if (LaneClearance(p) < clearNeed + 4f) continue;
                bool blocked = false;
                for (int s = 0; s < _slabs.Count && !blocked; s++) blocked = _slabs[s].Contains(p, -5f);
                if (blocked) continue;
                float yaw = (float)rng.NextDouble() * 360f;
                var t = Prop(FloatRocks[rng.Next(FloatRocks.Length)], p, -3f - (float)rng.NextDouble() * 7f, 1.5f + (float)rng.NextDouble() * 3.5f,
                             new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)));
                if (t == null) continue;
                _floaters.Add(t);
                _floatBase.Add(t.position);
            }
        }

        /// <summary>가장 긴 변 = size (m), facing = 앞 방향</summary>
        private Transform Prop(string name, Vector2 at, float groundY, float size, Vector2 facing) =>
            Place(name, at, groundY, Quaternion.LookRotation(_arena.ToWorldDirection(facing), Vector3.up), size, 0f);

        /// <summary>카탈로그 모델 하나를 충돌체 없이 놓는다 — 프리팹 크기의 scale 배 (0 이면 가장 긴 변 = size m), 모델 중심 = at, 바닥면 = groundY</summary>
        private Transform Place(string name, Vector2 at, float groundY, Quaternion rotation, float size, float scale)
        {
            if (!_catalog.TryGet(name, out var prefab)) return null;
            var go = Instantiate(prefab, _content);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
            var t = go.transform;
            Vector3 target = _arena.ToWorld(at, groundY);
            t.SetPositionAndRotation(target, rotation);
            t.localScale *= scale > 0f ? scale : size / MaxExtent(go);
            var b = RenderBounds(go);
            if (b.size != Vector3.zero) t.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z); // 피벗이 바닥 · 가운데가 아니어도
            return t;
        }

        private void ClonePlatforms()
        {
            for (int t = 0; t < _arena.TeamCount; t++)
            {
                var team = (Team)t;
                if (team == Team.Home) continue;
                if (team == Team.Away)
                {
                    MoveAwayPlatforms();
                    continue;
                }
                for (int c = 0; c < TeamUtil.ColumnCount; c++)
                {
                    Vector3 pos = _arena.ToWorld(_arena.PlayerPosition(team, c));
                    var rot = _arena.FacingRotation(team);
                    var source = GameObject.Find("/Arena/Home/Home_Commander_" + "LCR"[c]);
                    GameObject go;
                    if (source != null)
                    {
                        go = Instantiate(source, _content);
                        foreach (var art in go.GetComponentsInChildren<TeamArt>(true)) art.team = team;
                        go.transform.SetPositionAndRotation(pos, rot);
                    }
                    else
                    {
                        go = FallbackVisuals.Primitive(PrimitiveType.Cube, "Commander_" + team + c, FallbackVisuals.Opaque(FallbackVisuals.TeamColor(team)));
                        go.transform.SetParent(_content, false);
                        go.transform.SetPositionAndRotation(pos, rot);
                        go.transform.localScale = new Vector3(_arena.ColumnSpacing * 0.9f, 0.3f, _arena.ColumnSpacing * 0.9f);
                    }
                    go.name = "Commander_" + team + "_" + c;
                }
            }
        }

        /// <summary>다인전: 1번 발판 세 칸을 자리마다 복제해 둔다 (씬의 1 · 3번 발판은 숨긴다 — 링마다 자리가 바뀌므로 전부 복제본을 옮긴다)</summary>
        private void CreatePolygonPlatforms()
        {
            for (int c = 0; c < TeamUtil.ColumnCount; c++)
            {
                var source = GameObject.Find("/Arena/Home/Home_Commander_" + "LCR"[c]);
                for (int t = 0; t < TeamUtil.TeamCount; t++)
                {
                    var team = (Team)t;
                    GameObject go;
                    if (_arena.FilledPolygon) go = CleanPad(team); // 시연: 채운 바닥 위에 씬 발판 모델 대신 낮은 돌 원판 + 팀 색 테두리
                    else if (source != null)
                    {
                        go = Instantiate(source, _root);
                        foreach (var art in go.GetComponentsInChildren<TeamArt>(true)) art.team = team;
                    }
                    else
                    {
                        go = FallbackVisuals.Primitive(PrimitiveType.Cube, "Commander", FallbackVisuals.Opaque(FallbackVisuals.TeamColor(team)));
                        go.transform.SetParent(_root, false);
                        go.transform.localScale = new Vector3(_arena.ColumnSpacing * 0.9f, 0.3f, _arena.ColumnSpacing * 0.9f);
                    }
                    go.name = "Commander_" + team + "_" + c;
                    _polyPlatforms[t, c] = go;
                }
                if (source != null) source.SetActive(false);
                var away = GameObject.Find("/Arena/Away/Away_Commander_" + "LCR"[c]);
                if (away != null) away.SetActive(false);
            }
        }

        /// <summary>시연 전장의 이동 칸 하나 — 바닥에서 살짝 솟은 돌 원판, 둘레에 팀 색 테두리 (피벗 = 바닥 가운데)</summary>
        private GameObject CleanPad(Team team)
        {
            float d = _arena.ColumnSpacing * 0.8f;
            var pad = new GameObject("Pad");
            pad.transform.SetParent(_root, false);
            var rim = FallbackVisuals.Primitive(PrimitiveType.Cylinder, "Rim", FallbackVisuals.Transparent(UiColor(FallbackVisuals.TeamColor(team), 0.6f)));
            rim.transform.SetParent(pad.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            rim.transform.localScale = new Vector3(d * 1.08f, 0.01f, d * 1.08f);
            var disc = FallbackVisuals.Primitive(PrimitiveType.Cylinder, "Disc", _stone);
            disc.transform.SetParent(pad.transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            disc.transform.localScale = new Vector3(d, 0.04f, d);
            return pad;
        }

        private static Color UiColor(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>다인전: 링에 있는 자리의 발판만 그 자리 세 칸에 놓는다</summary>
        private void PlacePolygonPlatforms()
        {
            for (int t = 0; t < TeamUtil.TeamCount; t++)
            {
                var team = (Team)t;
                bool used = _arena.HasTeam(team);
                for (int c = 0; c < TeamUtil.ColumnCount; c++)
                {
                    var go = _polyPlatforms[t, c];
                    if (go == null) continue;
                    if (go.activeSelf != used) go.SetActive(used);
                    if (used) go.transform.SetPositionAndRotation(_arena.ToWorld(_arena.PlayerPosition(team, c)), _arena.FacingRotation(team));
                }
            }
        }

        /// <summary>씬의 3번 발판은 1:1 거리에 있다 — 개인전 전장 길이에 맞춰 옮긴다 (좌우는 그대로)</summary>
        private void MoveAwayPlatforms()
        {
            foreach (var slot in new[] { "L", "C", "R" })
            {
                var t = GameObject.Find("/Arena/Away/Away_Commander_" + slot);
                if (t == null) continue;
                Vector2 uv = _arena.ToArena(t.transform.position);
                uv.y = _arena.FieldLength;
                t.transform.position = _arena.ToWorld(uv, t.transform.position.y - _arena.GroundY);
            }
        }

        /// <summary>발판 뒤에 세운 석재 좌석 표지판.</summary>
        private void BuildSeatSign(Team team)
        {
            var sign = new GameObject("Seat" + TeamUtil.SeatNumber(team));
            sign.transform.SetParent(_content, false);
            sign.transform.position = _arena.ToWorld(_arena.BasePosition(team) - _arena.SeatForward(team) * 3f, 4.15f);
            sign.transform.rotation = Quaternion.LookRotation(_arena.ToWorldDirection(-_arena.SeatForward(team)), Vector3.up);

            var stone = FallbackVisuals.Opaque(new Color(0.29f, 0.27f, 0.22f));
            var support = FallbackVisuals.Primitive(PrimitiveType.Cube, "Stone post", stone).transform;
            support.SetParent(sign.transform, false);
            support.localPosition = new Vector3(0f, -2.05f, 0.22f);
            support.localScale = new Vector3(0.44f, 4.1f, 0.42f);

            var rim = FallbackVisuals.Primitive(PrimitiveType.Cube, "Bronze surround",
                FallbackVisuals.Opaque(new Color(0.57f, 0.46f, 0.30f))).transform;
            rim.SetParent(sign.transform, false);
            rim.localPosition = new Vector3(0f, 0f, 0.16f);
            rim.localScale = new Vector3(1.24f, 1.12f, 0.28f);

            var plate = FallbackVisuals.Primitive(PrimitiveType.Cube, "Plaque", stone).transform;
            plate.SetParent(sign.transform, false);
            plate.localPosition = new Vector3(0f, 0f, 0.059f);
            plate.localScale = new Vector3(1.12f, 1.0f, 0.075f);
            var text = sign.AddComponent<TextMesh>();
            text.text = TeamUtil.SeatNumber(team).ToString();
            text.font = FallbackVisuals.DefaultFont;
            text.fontSize = 96;
            text.characterSize = 0.16f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.Lerp(new Color(0.91f, 0.82f, 0.62f), FallbackVisuals.TeamColor(team), 0.16f);
            sign.GetComponent<MeshRenderer>().sharedMaterial = FallbackVisuals.DefaultFont.material;
        }

        private void Update()
        {
            // 다인전: 스냅샷의 링으로 전장을 맞추고 (서버 · 로컬 경기는 이미 같은 값), 바뀌었으면 다시 짓는다
            var latest = _session != null ? _session.Events.Latest : null;
            if (_arena.IsPolygon && latest != null)
            {
                int mask = latest.RingMask();
                if (mask != 0) _arena.SetRing(mask);
                if (_arena.RingMask != _builtMask) Rebuild();
            }
            for (int i = 0; i < _floaters.Count; i++)
            {
                _floaters[i].position = _floatBase[i] + Vector3.up * (0.6f * Mathf.Sin(Time.time * 0.35f + i * 1.7f));
                _floaters[i].Rotate(0f, (i % 2 == 0 ? 4f : -4f) * Time.deltaTime, 0f, Space.World);
            }


        }
    }
}
