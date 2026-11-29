// 1:1 전장 너비 맞추기 — 씬 아트(발판 · 레인 띠 · 다리 바닥 · 벽 · 절벽)는 만들 때의 열 간격(Home_Commander_R 의 x)으로 놓여 있다.
// ArenaLayout.columnSpacing 이 그와 다르면 실행 중에 좌우 발판 · 레인 띠를 옮기고 바닥 아트를 옆으로 늘린다 (표시 전용 — 판정은 ArenaGeometry).
// 씬을 새 간격으로 다시 만들면(Spellbound > 5 · 6 메뉴) 비율이 1 이 되어 아무것도 하지 않는다.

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
            RedressFloor(root);
            ArenaFloorArt.SetInlay(_floor, session.Arena.ToWorld(session.Arena.Center), session.Arena.ColumnSpacing * 1.2f, 4);
            var reference = root.Find("Home/Home_Commander_R");
            float built = reference != null ? Mathf.Abs(reference.localPosition.x) : 0f;
            float spacing = session.Arena.ColumnSpacing;
            if (built >= 0.1f && Mathf.Abs(built - spacing) >= 0.01f) FitWidth(root, spacing / built);
            SeatBorderBlocks(root, session.Arena.GroundY);
        }

        private static void FitWidth(Transform root, float k)
        {

            foreach (var side in new[] { "Home", "Away" })
                foreach (var slot in new[] { "L", "R" })
                    StretchX(root.Find(side + "/" + side + "_Commander_" + slot), k, false);
            var lanes = root.Find("Lanes");
            if (lanes != null)
                foreach (Transform lane in lanes) StretchX(lane, k, true);
            var art = root.Find("Art_Bridge");
            if (art != null)
            {
                var s = art.localScale;
                s.x *= k;
                art.localScale = s;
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

        private void RedressFloor(Transform root)
        {
            var ground = root.Find("Art_Bridge/Art_Ground") ?? root.Find("Art_Ground") ?? root.Find("Ground");
            if (ground == null || !ground.TryGetComponent<Renderer>(out var renderer)) return;
            var materials = renderer.sharedMaterials;
            if (materials.Length == 0) return;
            int floor = materials.Length - 1;
            _floor = ArenaFloorArt.Create(materials[floor], new Color(0.51f, 0.50f, 0.455f));
            if (_floor == null) return;
            materials[floor] = _floor;
            if (floor > 0)
            {
                _rock = ArenaFloorArt.Create(materials[0], new Color(0.32f, 0.33f, 0.32f), false);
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
