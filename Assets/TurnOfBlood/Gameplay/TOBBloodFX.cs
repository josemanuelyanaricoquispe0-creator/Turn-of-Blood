using System.Collections.Generic;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Salpicadura de sangre real: chorro de gotas que caen y chocan con el mundo, y manchas que se quedan pegadas en suelo y
    /// paredes (no desaparecen al instante). Materiales en Resources/TOBFX (los crea TOBAmbientSetup).
    /// </summary>
    public static class TOBBloodFX
    {
        private static ParticleSystem ps;
        private static Material[] splats;
        private static readonly Queue<GameObject> stains = new();
        private const int MaxStains = 90;

        private static void Init()
        {
            if (ps) return;
            var go = new GameObject("TOB_SangreFX"); Object.DontDestroyOnLoad(go);
            ps = go.AddComponent<ParticleSystem>();
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 6f); m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.05f);
            m.gravityModifier = 1.4f; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 600;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.02f, 0.02f), new Color(0.2f, 0f, 0f));
            var e = ps.emission; e.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 32f; sh.radius = 0.04f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
            col.dampen = 0.6f; col.bounce = 0.05f; col.lifetimeLoss = 0.55f; col.quality = ParticleSystemCollisionQuality.Medium;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = Resources.Load<Material>("TOBFX/M_BloodParticle");
            if (mat) r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1.6f;
            splats = new[] { Resources.Load<Material>("TOBFX/M_Blood_Splat_0"), Resources.Load<Material>("TOBFX/M_Blood_Splat_1"), Resources.Load<Material>("TOBFX/M_Blood_Splat_2"),
                             Resources.Load<Material>("TOBFX/M_Blood_Splat_3"), Resources.Load<Material>("TOBFX/M_Blood_Pool_0") };
        }

        /// <summary>Chorro de sangre desde <paramref name="pos"/> hacia <paramref name="dir"/> y manchas alrededor.</summary>
        public static void Splash(Vector3 pos, Vector3 dir, float amount = 1f)
        {
            Init();
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            ps.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized));
            ps.Emit(Mathf.RoundToInt(70f * amount));
            int n = Mathf.RoundToInt(5 * amount);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (dir.normalized * Random.Range(0.4f, 1.1f) + Random.insideUnitSphere * 0.9f + Vector3.down * Random.Range(0.3f, 1.1f)).normalized;
                if (!Physics.Raycast(pos, d, out RaycastHit h, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (h.collider.GetComponentInParent<MateoPlayerController>()) continue;
                Stain(h.point + h.normal * 0.006f, h.normal, Random.Range(0.35f, 1.0f) * (0.7f + amount * 0.5f));
            }
        }

        private static void Stain(Vector3 p, Vector3 normal, float size)
        {
            var mat = splats != null && splats.Length > 0 ? splats[Random.Range(0, splats.Length)] : null; if (!mat) return;
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = "Mancha_Sangre";
            Object.Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.transform.position = p; g.transform.rotation = Quaternion.LookRotation(-normal, Random.insideUnitSphere) * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            g.transform.localScale = new Vector3(size, size, 1f);
            stains.Enqueue(g);
            while (stains.Count > MaxStains) { var old = stains.Dequeue(); if (old) Object.Destroy(old); }
        }
    }
}
