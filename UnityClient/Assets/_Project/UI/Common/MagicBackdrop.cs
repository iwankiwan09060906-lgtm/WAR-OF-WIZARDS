using UnityEngine;
using UnityEngine.UI;

namespace SpellboundVR.UI
{
    public sealed class MagicBackdrop : MonoBehaviour
    {
        private Image _paper, _seal, _edge;
        private static Sprite s_grain;

        public static MagicBackdrop Build(RectTransform canvasRoot)
        {
            var root = UiKit.Stretch(UiKit.Node(canvasRoot, "MenuBackdrop"));
            root.SetAsFirstSibling();
            var backdrop = root.gameObject.AddComponent<MagicBackdrop>();
            var bg = UiKit.Panel(root, UiTheme.Bg0, null, "Base");
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            backdrop._paper = UiKit.Panel(root, UiTheme.Bg1, Grain(), "Paper");
            UiKit.Stretch(backdrop._paper.rectTransform, 24f, 24f, 24f, 24f);
            backdrop._paper.raycastTarget = false;
            backdrop._edge = UiKit.Panel(root, UiTheme.Line, null, "Top rule");
            UiKit.Anchor(backdrop._edge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(24f, -26f), new Vector2(-24f, -24f));
            backdrop._edge.raycastTarget = false;
            backdrop._seal = UiKit.Panel(root, UiTheme.Alpha(UiTheme.PlayHi, 0.1f), UiTheme.MagicCircle(false), "Seal");
            var seal = backdrop._seal.rectTransform;
            seal.anchorMin = seal.anchorMax = new Vector2(0.84f, 0.28f);
            seal.sizeDelta = new Vector2(730f, 730f);
            backdrop._seal.raycastTarget = false;
            return backdrop;
        }

        public void SetMood(Color tint, float circleAlpha)
        {
            _paper.color = Color.Lerp(UiTheme.Bg1, tint, 0.055f);
            _edge.color = Color.Lerp(UiTheme.Line, tint, 0.35f);
            _seal.color = UiTheme.Alpha(tint, Mathf.Clamp01(circleAlpha * 0.48f));
        }

        private static Sprite Grain()
        {
            if (s_grain != null) return s_grain;
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var random = new System.Random(671);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float falloff = Mathf.Abs((float)x / size - 0.42f) + Mathf.Abs((float)y / size - 0.67f) * 0.5f;
                byte value = (byte)(255 - falloff * 32f - random.Next(0, 9));
                pixels[y * size + x] = new Color32(value, value, value, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            s_grain = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
            return s_grain;
        }
    }
}
