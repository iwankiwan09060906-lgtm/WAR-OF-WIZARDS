using UnityEngine;

namespace SpellboundVR.Presentation
{
    internal static class ArenaFloorArt
    {
        private static readonly int FrostOrigin = Shader.PropertyToID("_ArenaFrostOrigin");
        private static readonly int FrostSpread = Shader.PropertyToID("_ArenaFrostSpread");

        public static Material Create(Material source, Color stone, bool masonry = true)
        {
            var shader = Shader.Find("Spellbound/ArenaStone");
            if (shader == null) return null;
            var material = new Material(shader) { name = masonry ? "Arena flagstone" : "Arena bedrock", color = stone };
            material.SetFloat("_Masonry", masonry ? 1f : 0f);
            if (source != null && source.mainTexture != null)
            {
                material.mainTexture = source.mainTexture;
                material.mainTextureScale = source.mainTextureScale;
                material.mainTextureOffset = source.mainTextureOffset;
            }
            return material;
        }

        public static void SetInlay(Material floor, Vector3 center, float radius, int points)
        {
            if (floor != null) floor.SetVector("_Inlay", new Vector4(center.x, center.z, radius, points));
        }

        public static bool IsFrosted { get; private set; }

        public static void SetFrost(Vector3 origin, float radius, float softness, float opacity)
        {
            IsFrosted = opacity > 0.10f;
            Shader.SetGlobalVector(FrostOrigin, origin);
            Shader.SetGlobalVector(FrostSpread, new Vector4(radius, softness, opacity, 0f));
        }

        public static void ClearFrost()
        {
            IsFrosted = false;
            Shader.SetGlobalVector(FrostSpread, Vector4.zero);
        }
    }
}
