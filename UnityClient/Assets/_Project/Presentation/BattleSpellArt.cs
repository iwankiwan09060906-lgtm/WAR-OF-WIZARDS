using UnityEngine;

namespace SpellboundVR.Presentation
{
    internal static class BattleSpellArt
    {
        private static Mesh s_turretGem;
        private static Material s_gemMaterial;
        private static readonly Color TurretGold = new Color(1f, 0.72f, 0.24f);

        private static Material Metal(Color color)
        {
            var material = FallbackVisuals.Opaque(color);
            material.SetFloat("_Metallic", 0.65f);
            material.SetFloat("_Glossiness", 0.55f);
            return material;
        }

        private static Transform Part(Transform parent, PrimitiveType shape, string name, Material material,
                                      Vector3 position, Vector3 scale, Quaternion rotation = default)
        {
            var part = FallbackVisuals.Primitive(shape, name, material).transform;
            part.SetParent(parent, false);
            part.localPosition = position;
            part.localScale = scale;
            part.localRotation = rotation == default ? Quaternion.identity : rotation;
            return part;
        }

        private static void AddTrail(GameObject go, Color start, Color end, float width, float seconds)
        {
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = FallbackVisuals.Transparent(Color.white);
            trail.startColor = start;
            trail.endColor = end;
            trail.startWidth = width;
            trail.endWidth = 0f;
            trail.time = seconds;
            trail.minVertexDistance = width * 0.5f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
        }

        public static GameObject CreateArrow()
        {
            var go = new GameObject("SkyArrow");
            var parent = go.transform;
            var wood = FallbackVisuals.Opaque(new Color(0.20f, 0.12f, 0.08f));
            var steel = Metal(new Color(0.55f, 0.72f, 0.65f));
            var feather = FallbackVisuals.Opaque(new Color(0.15f, 0.70f, 0.52f));
            wood.enableInstancing = steel.enableInstancing = feather.enableInstancing = true;
            var along = Quaternion.Euler(90f, 0f, 0f);
            Part(parent, PrimitiveType.Cylinder, "Shaft", wood, new Vector3(0f, 0f, -0.1f),
                 new Vector3(0.06f, 0.56f, 0.06f), along);
            Part(parent, PrimitiveType.Cube, "Broadhead", steel, new Vector3(0f, 0f, 0.51f),
                 new Vector3(0.24f, 0.045f, 0.24f), Quaternion.Euler(0f, 45f, 0f));
            for (int i = 0; i < 3; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, i * 120f);
                Part(parent, PrimitiveType.Cube, "Fletching", feather, turn * new Vector3(0.09f, 0f, -0.5f),
                     new Vector3(0.15f, 0.025f, 0.27f), turn * Quaternion.Euler(0f, 18f, 0f));
            }
            AddTrail(go, new Color(0.78f, 1f, 0.85f, 0.85f), new Color(0.2f, 0.65f, 0.48f, 0f), 0.095f, 0.19f);
            return go;
        }

        public static GameObject CreateBullet()
        {
            var go = new GameObject("BarrageRound");
            var jacket = Metal(new Color(0.68f, 0.35f, 0.16f));
            var baseMetal = Metal(new Color(0.27f, 0.22f, 0.18f));
            Part(go.transform, PrimitiveType.Sphere, "CopperJacket", jacket, new Vector3(0f, 0f, 0.04f),
                 new Vector3(0.085f, 0.085f, 0.24f));
            Part(go.transform, PrimitiveType.Cylinder, "FlatBase", baseMetal, new Vector3(0f, 0f, -0.035f),
                 new Vector3(0.085f, 0.047f, 0.085f), Quaternion.Euler(90f, 0f, 0f));
            AddTrail(go, new Color(1f, 0.91f, 0.66f, 0.9f), new Color(1f, 0.46f, 0.12f, 0f), 0.053f, 0.095f);
            return go;
        }

        public static GameObject CreateTurret(string name, Transform stonePrefab)
        {
            var root = new GameObject(name);
            float roofHeight = BuildStoneKeepOutpost(root.transform, stonePrefab);

            var bronze = Metal(new Color(0.40f, 0.26f, 0.15f));
            var darkIron = Metal(new Color(0.19f, 0.18f, 0.16f));
            Part(root.transform, PrimitiveType.Cylinder, "LauncherMount", darkIron,
                 Vector3.up * (roofHeight + 0.48f), new Vector3(1.26f, 0.52f, 1.26f));

            var head = new GameObject("ArcaneHead").transform;
            head.SetParent(root.transform, false);
            head.localPosition = Vector3.up * (roofHeight + 1.29f);
            Part(head, PrimitiveType.Cylinder, "RotatingCollar", bronze, Vector3.down * 0.22f, new Vector3(1.36f, 0.14f, 1.36f));
            Part(head, PrimitiveType.Cylinder, "BoltGuide", darkIron,
                 Vector3.forward * 0.36f + Vector3.down * 0.11f, new Vector3(0.38f, 0.87f, 0.38f),
                 Quaternion.Euler(90f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
                Part(head, PrimitiveType.Capsule, "BronzeFork", bronze,
                     new Vector3(side * 0.42f, 0.08f, 0.34f), new Vector3(0.18f, 0.72f, 0.18f),
                     Quaternion.Euler(72f, side * 11f, 0f));

            var crystal = MakeTurretGem(head, new Vector3(0.27f, 0.49f, 0.27f));
            crystal.localPosition = Vector3.up * 0.19f + Vector3.forward * 0.26f;
            crystal.localRotation = Quaternion.Euler(65f, 0f, 0f);

            var muzzle = new GameObject("ArcaneMuzzle").transform;
            muzzle.SetParent(head, false);
            muzzle.localPosition = Vector3.forward * 1.23f + Vector3.up * 0.12f;
            return root;
        }

        private static float BuildStoneKeepOutpost(Transform root, Transform stonePrefab)
        {
            // These pieces occupy the upper storey of the authored StoneKeep model.
            const float floorLevel = 12f;
            const float roofLevel = 17f;
            var walls = stonePrefab != null ? stonePrefab.Find("Tower_d") : null;
            var battlements = stonePrefab != null ? stonePrefab.Find("Top_b") : null;
            var deck = stonePrefab != null ? stonePrefab.Find("RoofFloor") : null;
            if (walls == null || battlements == null || deck == null)
            {
                Part(root, PrimitiveType.Cylinder, "Plinth", FallbackVisuals.Opaque(new Color(0.28f, 0.25f, 0.23f)),
                     Vector3.up * 0.54f, new Vector3(3.95f, 0.54f, 3.95f));
                return 1.08f;
            }

            var masonry = new GameObject("StoneKeepOutpost").transform;
            masonry.SetParent(root, false);
            var scale = Vector3.Scale(stonePrefab.localScale, new Vector3(1.13f, 1f, 1.13f));
            masonry.localScale = scale;
            masonry.localPosition = Vector3.down * (floorLevel * scale.y);
            Object.Instantiate(walls, masonry, false);
            Object.Instantiate(battlements, masonry, false);
            Object.Instantiate(deck, masonry, false);
            var window = stonePrefab.Find("Window");
            if (window != null) Object.Instantiate(window, masonry, false);
            var entrance = stonePrefab.Find("Entrance_a (1)");
            if (entrance != null) Object.Instantiate(entrance, masonry, false);
            foreach (var collider in masonry.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return (roofLevel - floorLevel) * scale.y;
        }

        public static Color BasicAttackColor(int spellId) =>
            spellId == Spells.SpellIds.BasicFrost ? new Color(0.35f, 0.75f, 1f) :
            spellId == Spells.SpellIds.BasicNature ? new Color(0.4f, 1f, 0.45f) : new Color(1f, 0.5f, 0.12f);

        /// <summary>자유 이동전 기본 공격 마법탄: 빛나는 심 + 반투명 외피 + 꼬리</summary>
        public static GameObject CreateMagicOrb(Color color)
        {
            var orb = new GameObject("MagicOrb");
            var core = new Material(FallbackVisuals.Opaque(Color.Lerp(color, Color.white, 0.45f))); // 캐시된 공용 재질은 건드리지 않는다
            core.EnableKeyword("_EMISSION");
            core.SetColor("_EmissionColor", color * 2.2f);
            Part(orb.transform, PrimitiveType.Sphere, "Core", core, Vector3.zero, Vector3.one * 0.22f);
            Part(orb.transform, PrimitiveType.Sphere, "Glow", FallbackVisuals.Transparent(new Color(color.r, color.g, color.b, 0.35f)),
                 Vector3.zero, Vector3.one * 0.46f);
            AddTrail(orb, new Color(color.r, color.g, color.b, 0.85f), new Color(color.r, color.g, color.b, 0f), 0.2f, 0.22f);
            AddSparkles(orb.transform, color);
            return orb;
        }

        /// <summary>마법탄 뒤로 흩날리는 작은 불꽃 (월드 공간 — 지나간 자리에 남는다)</summary>
        private static void AddSparkles(Transform parent, Color color)
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.7f));
            var emission = ps.emission;
            emission.rateOverTime = 60f; // 거리 기준으로 뿜으면 풀에서 꺼내 옮길 때 줄이 생긴다
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FallbackVisuals.Transparent(Color.white);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
        }

        public static GameObject CreateTurretBolt()
        {
            var bolt = new GameObject("TurretBolt");
            var gem = MakeTurretGem(bolt.transform, new Vector3(0.075f, 0.24f, 0.075f));
            gem.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddTrail(bolt, new Color(1f, 0.87f, 0.55f, 0.92f), new Color(1f, 0.35f, 0.10f, 0f), 0.10f, 0.17f);
            return bolt;
        }

        private static Transform MakeTurretGem(Transform parent, Vector3 scale)
        {
            if (s_turretGem == null)
            {
                Vector3[] equator = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
                var vertices = new Vector3[24];
                var triangles = new int[vertices.Length];
                for (int face = 0; face < 4; face++)
                {
                    Vector3 a = equator[face], b = equator[(face + 1) % 4];
                    int i = face * 6;
                    vertices[i] = Vector3.up;
                    vertices[i + 1] = b;
                    vertices[i + 2] = a;
                    vertices[i + 3] = Vector3.down;
                    vertices[i + 4] = a;
                    vertices[i + 5] = b;
                }
                for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
                s_turretGem = new Mesh { name = "Faceted Turret Crystal", vertices = vertices, triangles = triangles };
                s_turretGem.RecalculateNormals();
            }
            if (s_gemMaterial == null)
            {
                s_gemMaterial = FallbackVisuals.Opaque(new Color(0.84f, 0.43f, 0.097f));
                s_gemMaterial.EnableKeyword("_EMISSION");
                s_gemMaterial.SetColor("_EmissionColor", TurretGold * 0.40f);
            }
            var gem = new GameObject("Crystal", typeof(MeshFilter), typeof(MeshRenderer));
            gem.transform.SetParent(parent, false);
            gem.transform.localScale = scale;
            gem.GetComponent<MeshFilter>().sharedMesh = s_turretGem;
            var renderer = gem.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = s_gemMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return gem.transform;
        }
    }
}
