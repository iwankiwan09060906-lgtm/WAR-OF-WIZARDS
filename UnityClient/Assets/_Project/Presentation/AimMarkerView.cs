using SpellboundVR.Arena;
using SpellboundVR.Contracts;
using UnityEngine;

namespace SpellboundVR.Presentation
{
    public sealed class AimMarkerView : MonoBehaviour
    {
        private const int Segments = 48;
        private readonly Vector3[] _outlinePoints = new Vector3[Segments + 1];
        private readonly Vector3[] _progressPoints = new Vector3[Segments + 1];
        private LineRenderer _outline, _progress, _pin;
        private Transform _dot;
        private float _radius;
        private Vector2 _halfExtents;
        private bool _spanAllLanes;

        private void Awake()
        {
            _outline = GroundLine("Target footprint", 0.055f);
            _progress = GroundLine("Cast countdown", 0.10f);
            _pin = GroundLine("Target pin", 0.055f);
            _dot = FallbackVisuals.Primitive(PrimitiveType.Cylinder, "Target point", FallbackVisuals.Transparent(Color.white)).transform;
            _dot.SetParent(transform, false);
            _dot.localPosition = new Vector3(0f, 0.03f, 0f);
            _dot.localScale = new Vector3(0.22f, 0.012f, 0.22f);
            Hide();
        }

        private LineRenderer GroundLine(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = FallbackVisuals.Transparent(Color.white);
            line.widthMultiplier = width;
            line.numCornerVertices = 3;
            line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        public void Show(Color color, float radius)
        {
            _radius = radius > 0f ? radius : 0.72f;
            var accent = Color.Lerp(color, new Color(1f, 0.91f, 0.72f), 0.56f);
            _dot.GetComponent<Renderer>().sharedMaterial = FallbackVisuals.Transparent(accent);
            _pin.startColor = _pin.endColor = accent;
            _progress.startColor = _progress.endColor = accent;
            accent.a = 0.55f;
            _outline.startColor = _outline.endColor = accent;
            _progress.positionCount = 0;
            gameObject.SetActive(false);
        }

        public void SetShape(Vector2 halfExtents, bool spanAllLanes)
        {
            _halfExtents = halfExtents;
            _spanAllLanes = spanAllLanes;
            if (halfExtents.x > 0f)
            {
                float x = halfExtents.x, z = halfExtents.y;
                _outline.positionCount = 5;
                _outline.SetPosition(0, new Vector3(-x, 0f, -z));
                _outline.SetPosition(1, new Vector3(-x, 0f, z));
                _outline.SetPosition(2, new Vector3(x, 0f, z));
                _outline.SetPosition(3, new Vector3(x, 0f, -z));
                _outline.SetPosition(4, new Vector3(-x, 0f, -z));
            }
            else
            {
                for (int i = 0; i <= Segments; i++) _outlinePoints[i] = CirclePoint((float)i / Segments, _radius, 0f);
                _outline.positionCount = _outlinePoints.Length;
                _outline.SetPositions(_outlinePoints);
            }
            for (int i = 0; i <= Segments; i++) _outlinePoints[i] = CirclePoint((float)i / Segments, 0.36f, 0.024f);
            _pin.positionCount = _outlinePoints.Length;
            _pin.SetPositions(_outlinePoints);
        }

        public void UpdateMarker(Vector3 position, ArenaGeometry arena, Team team, int worldColumn, float progress)
        {
            Vector2 dir;
            if (arena.IsFree)
            {
                // 자유 이동전: 서 있는 곳에서 가리킨 곳 쪽으로 (띠 스냅 없음)
                dir = arena.ToArena(position) - arena.PlayerPosition(team, 1);
                if (dir.sqrMagnitude < 1e-4f) dir = arena.SeatForward(team);
            }
            else
            {
                var frame = arena.GetLane(team, worldColumn);
                dir = frame.Dir;
                if (_spanAllLanes && arena.DuelLike)
                {
                    var band = arena.BandFrame(team, worldColumn);
                    Vector2 uv = arena.ToArena(position);
                    position = arena.ToWorld(band.Point(band.Along(uv)), position.y - arena.GroundY);
                }
            }
            transform.SetPositionAndRotation(position + Vector3.up * 0.07f,
                Quaternion.LookRotation(arena.ToWorldDirection(dir), Vector3.up));
            gameObject.SetActive(true);

            int points = progress > 0f ? Mathf.Max(2, Mathf.CeilToInt(progress * Segments) + 1) : 0;
            _progress.positionCount = points;
            for (int i = 0; i < points; i++) _progressPoints[i] = CirclePoint(progress * i / (points - 1), 0.52f, 0.035f);
            if (points > 0) _progress.SetPositions(_progressPoints);
        }

        private static Vector3 CirclePoint(float fraction, float radius, float height)
        {
            float angle = fraction * Mathf.PI * 2f;
            return new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
