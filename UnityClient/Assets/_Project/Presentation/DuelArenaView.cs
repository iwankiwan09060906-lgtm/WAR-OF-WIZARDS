// 1:1 전장 너비 맞추기 — 발판 · 레인 띠는 만들 때의 열 간격(Home_Commander_R 의 x)으로 놓여 있다.
// ArenaLayout.columnSpacing 이 그와 다르면 실행 중에 좌우 발판 · 레인 띠를 옮긴다 (표시 전용 — 판정은 ArenaGeometry).
// 바닥 아트(Art_Bridge)는 아트 빌더가 ArenaLayout.columnSpacing 으로 만들므로 1:1 은 그대로 둔다.
// 자유 이동전: 바닥 끝 벽이 이동 한계(MaxU) 바로 바깥에 오도록 바닥을 좌우로 늘리고 벽 · 절벽을 바깥으로 옮긴다
// (그래서 아트는 Batching Static 이 아니어야 한다 — 정적 배칭된 메시는 실행 중에 움직이지 않는다).

using SpellboundVR.Core;
using UnityEngine;

namespace SpellboundVR.Presentation
{
    public sealed class DuelArenaView : MonoBehaviour
    {
        private Material _floor, _rock;
        private Renderer[] _laneMarks;
        private bool _frosted;

        public void Initialize(ClientSession session)
        {
            var arena = GameObject.Find("/Arena");
            if (arena == null) return;
            var root = arena.transform;
            RedressFloor(root, ModeAtmosphere.For(session.Arena.Mode));
            ArenaFloorArt.SetInlay(_floor, session.Arena.ToWorld(session.Arena.Center), session.Arena.ColumnSpacing * 1.2f, 4);
            var reference = root.Find("Home/Home_Commander_R");
            float built = reference != null ? Mathf.Abs(reference.localPosition.x) : 0f;
            float spacing = session.Arena.ColumnSpacing;
            if (session.Arena.IsFree)
            {
                // 자유 이동전: 발판 · 3열 레인 띠 없이 바닥만 넓게 — 벽 안쪽 면이 플레이어 이동 한계 바로 바깥에 오게
                // (토네이도에 밀려도 벽에 막혀 선 것처럼 보인다. 씬은 전투가 끝나면 다시 불러온다)
                var ground = root.Find("Art_Bridge/Art_Ground");
                float half = ground != null && ground.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null
                    ? mf.sharedMesh.bounds.extents.x * ground.localScale.x : 0f;
                float rim = SideWallDepth(root) + 0.1f; // 벽 안쪽 면 ≈ MaxU — 이동 한계(MaxU - 0.6)에 선 플레이어가 벽에 붙어 선다
                WidenArt(root, half > 1f ? (session.Arena.MaxU + rim) / half : SpellboundVR.Arena.ArenaGeometry.FreeWidthScale);
                SeatBorderBlocks(root, session.Arena.GroundY);
                var decor = root.Find("Art_Bridge/Art_Decor"); // 어깨에 흩어진 바위 — 넓힌 전장에선 경계가 지저분해 보인다
                if (decor != null) decor.gameObject.SetActive(false);
                foreach (var side in new[] { "Home", "Away" })
                    foreach (var slot in new[] { "L", "C", "R" })
                    {
                        var platform = root.Find(side + "/" + side + "_Commander_" + slot);
                        if (platform != null) platform.gameObject.SetActive(false);
                    }
                var lanes = root.Find("Lanes");
                if (lanes != null) lanes.gameObject.SetActive(false);
            }
            else if (built >= 0.1f && Mathf.Abs(built - spacing) >= 0.01f) FitWidth(root, spacing / built);
        }

        /// <summary>옆벽(전장 길이 방향으로 놓인 토막) 두께 — 좌우 방향 크기</summary>
        private static float SideWallDepth(Transform root)
        {
            var art = root.Find("Art_Bridge");
            var walls = art != null ? art.Find("Art_Walls") : null;
            if (walls == null) return 1f;
            Vector3 r = art.right;
            foreach (Transform piece in walls)
            {
                if (!piece.name.EndsWith("Wall") || Mathf.Abs(Vector3.Dot(piece.right, r)) > 0.3f) continue;
                var renderers = piece.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                return 2f * (Mathf.Abs(r.x) * b.extents.x + Mathf.Abs(r.y) * b.extents.y + Mathf.Abs(r.z) * b.extents.z);
            }
            return 1f;
        }

        private static void FitWidth(Transform root, float k)
        {
            foreach (var side in new[] { "Home", "Away" })
                foreach (var slot in new[] { "L", "R" })
                    StretchX(root.Find(side + "/" + side + "_Commander_" + slot), k, false);
            var lanes = root.Find("Lanes");
            if (lanes != null)
                foreach (Transform lane in lanes) StretchX(lane, k, true);
        }

        /// <summary>바닥 덩어리는 옆으로 늘리고, 벽 · 바위 · 먼 절벽은 늘리지 않고 바깥으로 옮긴다 (앞뒤 벽 토막은 길이 방향으로 늘린다)</summary>
        private static void WidenArt(Transform root, float k)
        {
            var art = root.Find("Art_Bridge");
            if (art == null) return;
            StretchX(art.Find("Art_Ground"), k, true);
            foreach (var group in new[] { "Art_Walls", "Art_FarCliffs" })
            {
                var parent = art.Find(group);
                if (parent == null) continue;
                foreach (Transform piece in parent)
                {
                    var p = piece.localPosition;
                    p.x *= k;
                    piece.localPosition = p;
                    // 앞뒤 벽 (토막의 로컬 x 가 월드 x 를 따라 놓인 것) — 길이 방향으로 늘려 빈틈을 메운다
                    if (group == "Art_Walls" && piece.name.EndsWith("Wall") && Mathf.Abs(Vector3.Dot(piece.right, art.right)) > 0.7f)
                    {
                        var s = piece.localScale;
                        s.x *= k;
                        piece.localScale = s;
                    }
                }
            }
        }

        private static void SeatBorderBlocks(Transform root, float groundY)
        {
            var ground = root.Find("Art_Bridge/Art_Ground") ?? root.Find("Art_Ground");
            var walls = root.Find("Art_Bridge/Art_Walls") ?? root.Find("Art_Walls");
            if (ground == null || walls == null || !ground.TryGetComponent<Renderer>(out var floor)) return;
            Bounds surface = floor.bounds;
            foreach (Transform block in walls)
            {
                var pieces = block.GetComponentsInChildren<Renderer>();
                if (pieces.Length == 0) continue;
                Bounds bounds = pieces[0].bounds;
                for (int i = 1; i < pieces.Length; i++) bounds.Encapsulate(pieces[i].bounds);
                Vector3 center = bounds.center;
                float edgeX = Mathf.Max(0f, surface.extents.x - bounds.extents.x - 0.08f);
                float edgeZ = Mathf.Max(0f, surface.extents.z - bounds.extents.z - 0.08f);
                Vector3 offset = center - surface.center;
                bool side = Mathf.Abs(offset.x) / Mathf.Max(0.01f, surface.extents.x) >
                            Mathf.Abs(offset.z) / Mathf.Max(0.01f, surface.extents.z);
                var target = new Vector3(
                    surface.center.x + (side ? Mathf.Sign(offset.x) * edgeX : Mathf.Clamp(offset.x, -edgeX, edgeX)),
                    center.y + groundY - bounds.min.y,
                    surface.center.z + (side ? Mathf.Clamp(offset.z, -edgeZ, edgeZ) : Mathf.Sign(offset.z) * edgeZ));
                block.position += target - center;
            }
        }

        private void RedressFloor(Transform root, ModeAtmosphere.Theme theme)
        {
            var ground = root.Find("Art_Bridge/Art_Ground") ?? root.Find("Art_Ground") ?? root.Find("Ground");
            if (ground == null || !ground.TryGetComponent<Renderer>(out var renderer)) return;
            var materials = renderer.sharedMaterials;
            if (materials.Length == 0) return;
            int floor = materials.Length - 1;
            _floor = ArenaFloorArt.Create(materials[floor], theme.Stone);
            if (_floor == null) return;
            materials[floor] = _floor;
            if (floor > 0)
            {
                _rock = ArenaFloorArt.Create(materials[0], theme.Rock, false);
                if (_rock != null) materials[0] = _rock;
            }
            renderer.sharedMaterials = materials;
            var lanes = root.Find("Lanes");
            if (lanes == null) return;
            var laneMaterial = FallbackVisuals.Transparent(new Color(0.64f, 0.52f, 0.34f, 0.10f));
            _laneMarks = lanes.GetComponentsInChildren<Renderer>();
            foreach (var lane in _laneMarks) lane.sharedMaterial = laneMaterial;
        }

        private void LateUpdate()
        {
            if (_laneMarks == null || _frosted == ArenaFloorArt.IsFrosted) return;
            _frosted = ArenaFloorArt.IsFrosted;
            foreach (var lane in _laneMarks) lane.enabled = !_frosted;
        }

        private void OnDestroy()
        {
            if (_floor != null) Destroy(_floor);
            if (_rock != null) Destroy(_rock);
        }

        private static void StretchX(Transform t, float k, bool widen)
        {
            if (t == null) return;
            var p = t.localPosition;
            p.x *= k;
            t.localPosition = p;
            if (!widen) return;
            var s = t.localScale;
            s.x *= k;
            t.localScale = s;
        }
    }
}
