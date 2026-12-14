// 모드별 분위기 — 같은 전장 아트 위에 하늘 · 안개 · 해 · 주변광 · 바닥 돌 색 · 떠다니는 입자만 바꿔 모드마다 다른 곳처럼 보이게 한다.
//   1:1 = 산 정상 (맑은 하늘)   2대2 = 설원 (눈)   자유 이동전 = 노을 진 성채 (금빛 먼지)
//   4인 개인전 = 화산 (불티)   다인전 = 별빛 성소 (마력 입자)
// 입자는 점으로만 (줄처럼 늘어나는 입자는 전장을 가린다). 표시 전용. 씬의 RenderSettings 를 바꾸지만 전투가 끝나면 씬을 다시 불러오므로 되돌리지 않는다 (하늘 재질은 복사본).

using SpellboundVR.Arena;
using UnityEngine;

namespace SpellboundVR.Presentation
{
    internal static class ModeAtmosphere
    {
        public enum Particles { None, Snow, Dust, Embers, Motes }

        public struct Theme
        {
            public Color Sky, SkyGround, Fog, Sun, AmbientSky, AmbientEquator, AmbientGround, Stone, Rock, ParticleColor;
            public float Exposure, Atmosphere, FogDensity, SunIntensity;
            public Vector3 SunEuler;
            public Particles Particles;
        }

        public static Theme For(ArenaMode mode)
        {
            switch (mode)
            {
                case ArenaMode.Team2: // 설원
                    return new Theme
                    {
                        Sky = C(0.78f, 0.86f, 0.95f), SkyGround = C(0.70f, 0.74f, 0.80f), Exposure = 1.0f, Atmosphere = 1.3f,
                        Fog = C(0.80f, 0.85f, 0.90f), FogDensity = 0.022f,
                        Sun = C(0.86f, 0.92f, 1f), SunIntensity = 0.95f, SunEuler = new Vector3(25f, 40f, 0f),
                        AmbientSky = C(0.70f, 0.78f, 0.88f), AmbientEquator = C(0.60f, 0.66f, 0.74f), AmbientGround = C(0.35f, 0.38f, 0.42f),
                        Stone = C(0.74f, 0.79f, 0.86f), Rock = C(0.60f, 0.65f, 0.72f),
                        Particles = Particles.Snow, ParticleColor = C(1f, 1f, 1f, 0.85f),
                    };
                case ArenaMode.Free: // 노을 진 성채
                    return new Theme
                    {
                        Sky = C(0.95f, 0.55f, 0.32f), SkyGround = C(0.30f, 0.22f, 0.18f), Exposure = 1.1f, Atmosphere = 1.4f,
                        Fog = C(0.62f, 0.42f, 0.30f), FogDensity = 0.011f,
                        Sun = C(1f, 0.72f, 0.45f), SunIntensity = 1.15f, SunEuler = new Vector3(18f, 60f, 0f),
                        AmbientSky = C(0.70f, 0.55f, 0.45f), AmbientEquator = C(0.50f, 0.40f, 0.33f), AmbientGround = C(0.18f, 0.14f, 0.12f),
                        Stone = C(0.62f, 0.54f, 0.42f), Rock = C(0.42f, 0.36f, 0.30f),
                        Particles = Particles.Dust, ParticleColor = C(1f, 0.82f, 0.50f, 0.7f),
                    };
                case ArenaMode.Ffa4: // 화산
                    return new Theme
                    {
                        Sky = C(0.45f, 0.14f, 0.08f), SkyGround = C(0.12f, 0.05f, 0.04f), Exposure = 0.65f, Atmosphere = 2.2f,
                        Fog = C(0.28f, 0.11f, 0.07f), FogDensity = 0.02f,
                        Sun = C(1f, 0.50f, 0.28f), SunIntensity = 1.0f, SunEuler = new Vector3(30f, -60f, 0f),
                        AmbientSky = C(0.50f, 0.24f, 0.18f), AmbientEquator = C(0.36f, 0.18f, 0.13f), AmbientGround = C(0.20f, 0.06f, 0.04f),
                        Stone = C(0.34f, 0.30f, 0.30f), Rock = C(0.22f, 0.19f, 0.19f),
                        Particles = Particles.Embers, ParticleColor = C(1f, 0.45f, 0.12f, 0.95f),
                    };
                case ArenaMode.Polygon: // 별빛 성소
                    return new Theme
                    {
                        Sky = C(0.16f, 0.20f, 0.45f), SkyGround = C(0.05f, 0.06f, 0.10f), Exposure = 0.5f, Atmosphere = 0.6f,
                        Fog = C(0.09f, 0.11f, 0.20f), FogDensity = 0.014f,
                        Sun = C(0.62f, 0.72f, 1f), SunIntensity = 0.85f, SunEuler = new Vector3(50f, 20f, 0f),
                        AmbientSky = C(0.36f, 0.42f, 0.66f), AmbientEquator = C(0.22f, 0.26f, 0.40f), AmbientGround = C(0.08f, 0.08f, 0.12f),
                        Stone = C(0.34f, 0.43f, 0.49f), Rock = C(0.26f, 0.29f, 0.36f),
                        Particles = Particles.Motes, ParticleColor = C(0.55f, 0.70f, 1f, 0.9f),
                    };
                default: // 1:1 — 산 정상
                    return new Theme
                    {
                        Sky = C(0.42f, 0.58f, 0.82f), SkyGround = C(0.35f, 0.38f, 0.42f), Exposure = 1.15f, Atmosphere = 0.7f,
                        Fog = C(0.66f, 0.74f, 0.84f), FogDensity = 0.009f,
                        Sun = C(1f, 0.95f, 0.86f), SunIntensity = 1.25f, SunEuler = new Vector3(38f, -30f, 0f),
                        AmbientSky = C(0.58f, 0.66f, 0.78f), AmbientEquator = C(0.46f, 0.50f, 0.56f), AmbientGround = C(0.20f, 0.20f, 0.22f),
                        Stone = C(0.55f, 0.56f, 0.58f), Rock = C(0.38f, 0.40f, 0.43f),
                    };
            }
        }

        public static void Apply(ArenaGeometry arena, Transform parent)
        {
            var t = For(arena.Mode);
            if (RenderSettings.skybox != null)
            {
                var sky = new Material(RenderSettings.skybox); // 에셋은 건드리지 않는다
                sky.SetColor("_SkyTint", t.Sky);
                sky.SetColor("_GroundColor", t.SkyGround);
                sky.SetFloat("_Exposure", t.Exposure);
                sky.SetFloat("_AtmosphereThickness", t.Atmosphere);
                RenderSettings.skybox = sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = t.Fog;
            RenderSettings.fogDensity = t.FogDensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.AmbientSky;
            RenderSettings.ambientEquatorColor = t.AmbientEquator;
            RenderSettings.ambientGroundColor = t.AmbientGround;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.color = t.Sun;
                sun.intensity = t.SunIntensity;
                sun.transform.rotation = Quaternion.Euler(t.SunEuler);
            }
            if (t.Particles != Particles.None) CreateParticles(arena, parent, t);
        }

        /// <summary>전장을 덮는 상자에서 계속 나오는 입자 하나 (화면 전체에 최대 수백 개)</summary>
        private static void CreateParticles(ArenaGeometry arena, Transform parent, Theme t)
        {
            var go = new GameObject("[Atmosphere] " + t.Particles);
            go.transform.SetParent(parent, false);
            float width = arena.MaxU - arena.MinU + 16f, length = arena.FieldLength + 16f;
            Vector3 center = arena.ToWorld(arena.Center);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 700;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = t.ParticleColor;
            var emission = ps.emission;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FallbackVisuals.Transparent(Color.white);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Vector3 wind = arena.ToWorldDirection(new Vector2(1f, 0.3f)).normalized;

            switch (t.Particles)
            {
                case Particles.Snow: // 위에서 천천히 흩날리며 내린다
                    go.transform.position = center + Vector3.up * 14f;
                    shape.scale = new Vector3(width, 1f, length);
                    main.startLifetime = 9f;
                    main.startSpeed = 0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                    emission.rateOverTime = 70f;
                    Velocity(vel, wind * 0.6f + Vector3.down * 1.6f, 0.4f);
                    break;
                case Particles.Embers: // 전장 아래 심연에서 올라오는 불티
                    go.transform.position = center + Vector3.down * 6f;
                    shape.scale = new Vector3(width + 20f, 1f, length + 20f);
                    main.startLifetime = 9f;
                    main.startSpeed = 0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                    emission.rateOverTime = 55f;
                    Velocity(vel, Vector3.up * 2.4f + wind * 0.3f, 0.6f);
                    Fade(ps);
                    break;
                default: // 금빛 먼지 · 마력 입자 — 떠다니며 천천히 오른다
                    go.transform.position = center + Vector3.up * 4f;
                    shape.scale = new Vector3(width, 8f, length);
                    main.startLifetime = 7f;
                    main.startSpeed = 0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.04f, t.Particles == Particles.Motes ? 0.11f : 0.08f);
                    emission.rateOverTime = 45f;
                    Velocity(vel, Vector3.up * 0.25f + wind * 0.2f, 0.3f);
                    Fade(ps);
                    break;
            }
            ps.Play();
        }

        private static void Velocity(ParticleSystem.VelocityOverLifetimeModule vel, Vector3 v, float jitter)
        {
            vel.x = new ParticleSystem.MinMaxCurve(v.x - jitter, v.x + jitter);
            vel.y = new ParticleSystem.MinMaxCurve(v.y - jitter * 0.5f, v.y + jitter * 0.5f);
            vel.z = new ParticleSystem.MinMaxCurve(v.z - jitter, v.z + jitter);
        }

        /// <summary>나타났다 사라지게 (갑자기 생기고 꺼지지 않게)</summary>
        private static void Fade(ParticleSystem ps)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
    }
}
