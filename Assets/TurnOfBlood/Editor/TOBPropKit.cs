using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Atrezo de hospital abandonado hecho con piezas simples (mismo estilo low-poly del hospital): camillas, camas, sillas de ruedas,
    /// portasueros, estanterías con cajas, armarios, bolsas, cadáveres en bolsa, biombos, sillas volcadas. Lo reparte por cada sala según
    /// su uso (plan maestro V2) y por los pasillos, pegado a las paredes y sin tapar puertas ni el paso. Añade niebla y polvo.
    /// Lo llama TOBAmbientSetup.Run (antes del NavMesh, así el monstruo los esquiva).
    /// </summary>
    public static class TOBPropKit
    {
        private static readonly Dictionary<string, Material> M = new();
        private static System.Random rnd;
        private static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        private static Material Mat(string n, Color c, float smooth, float metal = 0f)
        {
            if (M.TryGetValue(n, out var m) && m) return m;
            string path = $"Assets/TurnOfBlood/Environment/Ambient/{n}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); m.enableInstancing = true;
            EditorUtility.SetDirty(m); M[n] = m; return m;
        }

        private static Material Metal => Mat("M_Atrezo_Metal", new Color(0.42f, 0.44f, 0.43f), 0.35f, 0.7f);
        private static Material Rust => Mat("M_Atrezo_Oxido", new Color(0.30f, 0.19f, 0.13f), 0.15f, 0.3f);
        private static Material Mattress => Mat("M_Atrezo_Colchon", new Color(0.58f, 0.56f, 0.48f), 0.1f);
        private static Material Sheet => Mat("M_Atrezo_Sabana", new Color(0.52f, 0.47f, 0.40f), 0.08f);
        private static Material Blood => Mat("M_Atrezo_Sangre", new Color(0.23f, 0.01f, 0.01f), 0.75f);
        private static Material Card => Mat("M_Atrezo_Carton", new Color(0.40f, 0.30f, 0.19f), 0.05f);
        private static Material Green => Mat("M_Atrezo_PlasticoVerde", new Color(0.22f, 0.34f, 0.30f), 0.3f);
        private static Material Rubber => Mat("M_Atrezo_Goma", new Color(0.04f, 0.04f, 0.04f), 0.2f);
        private static Material Bag => Mat("M_Atrezo_BolsaCadaver", new Color(0.05f, 0.06f, 0.06f), 0.65f);
        private static Material Cloth => Mat("M_Atrezo_Biombo", new Color(0.36f, 0.42f, 0.38f), 0.05f);
        private static Material Wood => Mat("M_Atrezo_Madera", new Color(0.27f, 0.19f, 0.12f), 0.2f);

        // ------------------------------------------------------------------ piezas
        private static GameObject P(PrimitiveType t, string n, Transform parent, Vector3 lp, Vector3 s, Material m, Vector3? euler = null, bool shadow = true)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localScale = s;
            if (euler.HasValue) g.transform.localEulerAngles = euler.Value;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        private static Transform Root(string n) => new GameObject(n).transform;

        private static Transform Gurney(bool body)
        {
            var t = Root("Atrezo_Camilla");
            P(PrimitiveType.Cube, "Bastidor", t, new Vector3(0, 0.72f, 0), new Vector3(0.62f, 0.05f, 1.9f), Metal);
            P(PrimitiveType.Cube, "Colchon", t, new Vector3(0, 0.79f, 0), new Vector3(0.58f, 0.09f, 1.82f), Mattress);
            foreach (var x in new[] { -0.27f, 0.27f }) foreach (var z in new[] { -0.85f, 0.85f })
            {
                P(PrimitiveType.Cylinder, "Pata", t, new Vector3(x, 0.38f, z), new Vector3(0.035f, 0.34f, 0.035f), Metal, null, false);
                P(PrimitiveType.Sphere, "Rueda", t, new Vector3(x, 0.05f, z), Vector3.one * 0.1f, Rubber, null, false);
            }
            if (body) { P(PrimitiveType.Capsule, "Bolsa_Cadaver", t, new Vector3(0, 0.95f, 0.02f), new Vector3(0.45f, 0.85f, 0.3f), Bag, new Vector3(90, 0, 0)); }
            else if (R(0, 1) < 0.6f) P(PrimitiveType.Cube, "Sabana_Sangre", t, new Vector3(R(-0.05f, 0.05f), 0.845f, R(-0.3f, 0.3f)), new Vector3(0.55f, 0.01f, R(0.6f, 1.1f)), R(0, 1) < 0.5f ? Blood : Sheet, new Vector3(0, R(-10, 10), 0), false);
            return t;
        }

        private static Transform Bed()
        {
            var t = Root("Atrezo_Cama");
            P(PrimitiveType.Cube, "Base", t, new Vector3(0, 0.45f, 0), new Vector3(0.95f, 0.12f, 2.05f), Metal);
            P(PrimitiveType.Cube, "Colchon", t, new Vector3(0, 0.6f, 0.02f), new Vector3(0.88f, 0.16f, 1.95f), Mattress);
            P(PrimitiveType.Cube, "Sabana", t, new Vector3(0, 0.69f, 0.25f), new Vector3(0.92f, 0.03f, 1.3f), Sheet, new Vector3(0, R(-6, 6), 0), false);
            P(PrimitiveType.Cube, "Almohada", t, new Vector3(0, 0.72f, -0.8f), new Vector3(0.55f, 0.1f, 0.32f), Sheet, null, false);
            P(PrimitiveType.Cube, "Cabecero", t, new Vector3(0, 0.7f, -1.02f), new Vector3(0.95f, 0.75f, 0.05f), Rust);
            P(PrimitiveType.Cube, "Piecero", t, new Vector3(0, 0.6f, 1.02f), new Vector3(0.95f, 0.5f, 0.05f), Rust);
            foreach (var x in new[] { -0.47f, 0.47f }) P(PrimitiveType.Cube, "Baranda", t, new Vector3(x, 0.78f, -0.3f), new Vector3(0.03f, 0.18f, 1.0f), Metal, null, false);
            if (R(0, 1) < 0.45f) P(PrimitiveType.Cube, "Mancha", t, new Vector3(R(-0.2f, 0.2f), 0.705f, R(-0.2f, 0.6f)), new Vector3(R(0.3f, 0.6f), 0.005f, R(0.3f, 0.7f)), Blood, null, false);
            return t;
        }

        private static Transform IVStand()
        {
            var t = Root("Atrezo_Portasueros");
            P(PrimitiveType.Cylinder, "Barra", t, new Vector3(0, 0.95f, 0), new Vector3(0.025f, 0.95f, 0.025f), Metal, null, false);
            for (int i = 0; i < 5; i++) { float a = i * 72f; P(PrimitiveType.Cube, "Pie", t, Quaternion.Euler(0, a, 0) * new Vector3(0, 0.03f, 0.16f), new Vector3(0.03f, 0.03f, 0.32f), Metal, new Vector3(0, a, 0), false); }
            P(PrimitiveType.Cube, "Gancho", t, new Vector3(0, 1.88f, 0), new Vector3(0.35f, 0.02f, 0.02f), Metal, null, false);
            P(PrimitiveType.Cube, "Bolsa", t, new Vector3(0.13f, 1.72f, 0), new Vector3(0.1f, 0.2f, 0.04f), R(0, 1) < 0.3f ? Blood : Green, null, false);
            return t;
        }

        private static Transform Wheelchair()
        {
            var t = Root("Atrezo_SillaRuedas");
            P(PrimitiveType.Cube, "Asiento", t, new Vector3(0, 0.5f, 0), new Vector3(0.48f, 0.05f, 0.45f), Rubber);
            P(PrimitiveType.Cube, "Respaldo", t, new Vector3(0, 0.78f, -0.22f), new Vector3(0.48f, 0.5f, 0.04f), Rubber);
            foreach (var x in new[] { -0.28f, 0.28f })
            {
                P(PrimitiveType.Cylinder, "Rueda", t, new Vector3(x, 0.3f, -0.05f), new Vector3(0.6f, 0.015f, 0.6f), Metal, new Vector3(0, 0, 90), false);
                P(PrimitiveType.Sphere, "Ruedita", t, new Vector3(x * 0.8f, 0.06f, 0.28f), Vector3.one * 0.1f, Rubber, null, false);
                P(PrimitiveType.Cube, "Brazo", t, new Vector3(x * 0.9f, 0.65f, 0f), new Vector3(0.03f, 0.03f, 0.4f), Metal, null, false);
            }
            return t;
        }

        private static Transform Shelf()
        {
            var t = Root("Atrezo_Estanteria");
            foreach (var x in new[] { -0.58f, 0.58f }) foreach (var z in new[] { -0.2f, 0.2f }) P(PrimitiveType.Cube, "Montante", t, new Vector3(x, 0.95f, z), new Vector3(0.035f, 1.9f, 0.035f), Metal, null, false);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.12f + i * 0.55f; P(PrimitiveType.Cube, "Balda", t, new Vector3(0, y, 0), new Vector3(1.2f, 0.025f, 0.44f), Metal);
                float x = -0.5f;
                while (x < 0.45f) { float w = R(0.22f, 0.4f); if (R(0, 1) < 0.75f) P(PrimitiveType.Cube, "Caja", t, new Vector3(x + w / 2, y + 0.13f, R(-0.03f, 0.03f)), new Vector3(w - 0.02f, R(0.18f, 0.26f), R(0.3f, 0.4f)), Card, new Vector3(0, R(-8, 8), 0), false); x += w; }
            }
            return t;
        }

        private static Transform Cabinet()
        {
            var t = Root("Atrezo_Armario_Clinico");
            P(PrimitiveType.Cube, "Cuerpo", t, new Vector3(0, 0.9f, 0), new Vector3(0.8f, 1.8f, 0.42f), Green);
            P(PrimitiveType.Cube, "Puerta", t, new Vector3(-0.2f, 1.2f, 0.215f), new Vector3(0.39f, 1.0f, 0.02f), Metal, new Vector3(0, R(-35, 0), 0));
            P(PrimitiveType.Cube, "Puerta", t, new Vector3(0.2f, 1.2f, 0.215f), new Vector3(0.39f, 1.0f, 0.02f), Metal);
            return t;
        }

        private static Transform Boxes()
        {
            var t = Root("Atrezo_Cajas"); int n = rnd.Next(2, 6); float y = 0f;
            for (int i = 0; i < n; i++) { float s = R(0.35f, 0.6f), h = R(0.25f, 0.45f); bool stack = i > 0 && R(0, 1) < 0.5f; Vector3 lp = stack ? new Vector3(R(-0.08f, 0.08f), y + h / 2, R(-0.08f, 0.08f)) : new Vector3(R(-0.45f, 0.45f), h / 2, R(-0.25f, 0.25f)); P(PrimitiveType.Cube, "Caja", t, lp, new Vector3(s, h, s * R(0.8f, 1.1f)), Card, new Vector3(0, R(0, 90), 0)); y = stack ? y + h : h; }
            return t;
        }

        private static Transform TrashBags()
        {
            var t = Root("Atrezo_Bolsas"); int n = rnd.Next(2, 5);
            for (int i = 0; i < n; i++) P(PrimitiveType.Sphere, "Bolsa", t, new Vector3(R(-0.4f, 0.4f), 0.2f, R(-0.25f, 0.25f)), new Vector3(R(0.45f, 0.6f), R(0.35f, 0.45f), R(0.4f, 0.55f)), R(0, 1) < 0.7f ? Rubber : Sheet);
            return t;
        }

        private static Transform Screen()
        {
            var t = Root("Atrezo_Biombo");
            for (int i = -1; i <= 1; i++)
            {
                var pan = new GameObject("Panel").transform; pan.SetParent(t, false); pan.localPosition = new Vector3(i * 0.58f, 0, 0); pan.localEulerAngles = new Vector3(0, i * 18f, 0);
                P(PrimitiveType.Cube, "Marco", pan, new Vector3(0, 0.95f, 0), new Vector3(0.58f, 1.75f, 0.03f), Metal, null, false);
                P(PrimitiveType.Cube, "Tela", pan, new Vector3(0, 1.0f, 0.02f), new Vector3(0.52f, 1.45f, 0.01f), R(0, 1) < 0.25f ? Blood : Cloth, null, false);
            }
            return t;
        }

        private static Transform Barrel()
        {
            var t = Root("Atrezo_Bidon");
            P(PrimitiveType.Cylinder, "Bidon", t, new Vector3(0, 0.45f, 0), new Vector3(0.55f, 0.45f, 0.55f), R(0, 1) < 0.5f ? Rust : Green);
            return t;
        }

        private static Transform Desk()
        {
            var t = Root("Atrezo_Mesa");
            P(PrimitiveType.Cube, "Tablero", t, new Vector3(0, 0.75f, 0), new Vector3(1.3f, 0.05f, 0.65f), Wood);
            foreach (var x in new[] { -0.6f, 0.6f }) foreach (var z in new[] { -0.28f, 0.28f }) P(PrimitiveType.Cube, "Pata", t, new Vector3(x, 0.37f, z), new Vector3(0.05f, 0.74f, 0.05f), Metal, null, false);
            for (int i = 0; i < rnd.Next(1, 4); i++) P(PrimitiveType.Cube, "Papeles", t, new Vector3(R(-0.5f, 0.5f), 0.785f + i * 0.012f, R(-0.2f, 0.2f)), new Vector3(0.22f, 0.012f, 0.3f), Sheet, new Vector3(0, R(0, 360), 0), false);
            return t;
        }

        // ------------------------------------------------------------------ modelos reales (Tripo/Meshy ya aligerados)
        // Para sumar uno: carpeta Environment/Props/<nombre>/ con <nombre>.fbx, T_<nombre>_color.png y T_<nombre>_normal.png
        // varias opciones por tipo: se elige una al azar (repetir un nombre la hace más frecuente)
        private static readonly Dictionary<string, (string[] names, float yaw)> Real = new()
        {
            ["silla"] = (new[] { "silla_ruedas" }, 90f), ["camilla"] = (new[] { "camilla_limpia", "camilla_limpia", "camilla_limpia", "camilla_sangre" }, 0f),
            ["cadaver"] = (new[] { "camilla_sangre" }, 0f), ["cuerpo"] = (new[] { "cuerpo_tapado" }, 0f), ["cama"] = (new[] { "cama", "cama_revuelta" }, 0f),
            ["suero"] = (new[] { "portasueros" }, 0f),
            // segunda tanda de Tripo
            ["mesa"] = (new[] { "escritorio" }, 0f), ["mesa_comida"] = (new[] { "mesa_comida" }, 0f), ["andadera"] = (new[] { "andadera" }, 0f),
            ["anestesia"] = (new[] { "anestesia" }, 0f), ["bolsa"] = (new[] { "bolsa_cadaver" }, 0f), ["autopsia"] = (new[] { "mesa_autopsia" }, 0f),
            ["generador"] = (new[] { "generador" }, 0f), ["tablero"] = (new[] { "tablero_electrico" }, 0f), ["lavadora"] = (new[] { "lavadora" }, 0f),
            ["carro_ropa"] = (new[] { "carro_ropa" }, 0f), ["tuberias"] = (new[] { "tuberias" }, 0f), ["banera"] = (new[] { "banera" }, 0f),
            ["ducha_silla"] = (new[] { "ducha_silla" }, 0f), ["negatoscopio"] = (new[] { "negatoscopio" }, 0f), ["gabinete"] = (new[] { "gabinete_manguera" }, 0f),
            ["botiquin"] = (new[] { "botiquin" }, 0f), ["bebedero"] = (new[] { "bebedero" }, 0f), ["ventana"] = (new[] { "ventana_rota" }, 0f),
            ["tablas"] = (new[] { "tablas" }, 0f), ["escombros"] = (new[] { "escombros" }, 0f), ["jaula"] = (new[] { "jaula" }, 0f),
            ["silla_electro"] = (new[] { "silla_electro" }, 0f), ["velas"] = (new[] { "velas" }, 0f), ["muneca"] = (new[] { "muneca" }, 0f),
            ["peluche"] = (new[] { "peluche" }, 0f), ["caja_musical"] = (new[] { "caja_musical" }, 0f), ["maniqui"] = (new[] { "maniqui" }, 0f),
            ["esqueleto"] = (new[] { "esqueleto" }, 0f), ["mesa_cafe"] = (new[] { "mesa_cafeteria" }, 0f), ["cocina"] = (new[] { "cocina" }, 0f),
            ["sofa"] = (new[] { "sofa" }, -90f), ["casillero"] = (new[] { "casillero_guardia" }, 0f), ["estanteria"] = (new[] { "estanteria" }, 0f), ["armario"] = (new[] { "armario_clinico" }, 0f),
            ["biombo"] = (new[] { "biombo" }, 0f), ["cajas"] = (new[] { "cajas" }, 0f), ["oxigeno"] = (new[] { "oxigeno" }, 0f),
            ["mesa_noche"] = (new[] { "mesa_noche" }, 0f), ["asientos"] = (new[] { "asientos", "asientos", "asientos_rotos" }, 0f), ["carrito"] = (new[] { "carrito" }, 0f),
            ["radiador"] = (new[] { "radiador" }, 0f), ["tacho"] = (new[] { "tacho" }, 0f), ["extintor"] = (new[] { "extintor" }, 0f),
            ["maceta"] = (new[] { "maceta" }, 0f), ["silla_madera"] = (new[] { "silla_caida" }, 0f), ["bebidas"] = (new[] { "maquina_bebidas" }, 0f),
            ["mesa_op"] = (new[] { "mesa_operaciones" }, 0f), ["lampara"] = (new[] { "lampara_quirurgica" }, 0f), ["monitor"] = (new[] { "monitor_vital" }, 0f),
            ["respirador"] = (new[] { "respirador" }, 0f), ["nevera"] = (new[] { "nevera_morgue" }, 0f), ["frascos"] = (new[] { "frascos" }, 0f),
            ["inodoro"] = (new[] { "inodoro" }, 90f), ["lavamanos"] = (new[] { "lavamanos" }, 0f), ["mostrador"] = (new[] { "mostrador" }, 0f),
            ["archivador"] = (new[] { "archivador" }, 90f), ["computadora"] = (new[] { "computadora" }, 0f), ["telefono"] = (new[] { "telefono" }, 0f),
        };

        // altura a la que se cuelga en la pared (los demás van en el suelo)
        private static float Mount(string kind) => kind switch
        {
            "lavamanos" => 0.36f, "negatoscopio" => 1.2f, "gabinete" => 0.75f, "botiquin" => 1.25f, "tablero" => 0.95f,
            "ventana" => 1.0f, "tuberias" => 0.1f, "bebedero" => 0.55f, _ => 0f,
        };
        private static bool OnWallKind(string kind) => Mount(kind) > 0f;

        // las piezas colgadas se arriman a la pared de verdad (si no hay pared detrás, no se ponen)
        private static bool SnapToWall(Transform t, ref Vector3 pos, Vector3 face)
        {
            var b = LocalBounds(t);
            float depth = Mathf.Abs(face.x) > 0.5f ? b.size.z : b.size.z;      // fondo del modelo (aún sin girar)
            if (!Physics.Raycast(pos + face * 0.9f + Vector3.up * 0.2f, -face, out RaycastHit h, 1.8f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!h.collider.name.Contains("_Wall")) return false;
            Vector3 q = h.point + face * (depth * 0.5f + 0.012f); pos.x = q.x; pos.z = q.z; return true;
        }

        private static Transform RealProp(string kind)
        {
            if (!Real.TryGetValue(kind, out var def)) return null;
            return Load(def.names[def.names.Length > 1 ? rnd.Next(def.names.Length) : 0], def.yaw);
        }

        /// <summary>Modelo real de Environment/Props/&lt;n&gt; con su material, centrado y con la base en y = 0.</summary>
        internal static Transform Load(string n, float yaw)
        {
            string dir = $"Assets/TurnOfBlood/Environment/Props/{n}";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{n}.fbx"); if (!model) return null;
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/M_{n}.mat");
            if (!mat)
            {
                foreach (var kindTex in new[] { "color", "normal" })
                {
                    var ti = AssetImporter.GetAtPath($"{dir}/T_{n}_{kindTex}.png") as TextureImporter; if (!ti) continue;
                    ti.maxTextureSize = 1024; if (kindTex == "normal") ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport();
                }
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_{n}_color.png"));
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_{n}_normal.png");
                if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetFloat("_Smoothness", 0.25f); mat.enableInstancing = true;
                AssetDatabase.CreateAsset(mat, $"{dir}/M_{n}.mat");
            }
            var t = new GameObject("Atrezo_" + n).transform;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model); inst.transform.SetParent(t, false);
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * inst.transform.localRotation;
            var rends = inst.GetComponentsInChildren<Renderer>();
            var bb = rends[0].bounds; foreach (var r in rends) { r.sharedMaterial = mat; bb.Encapsulate(r.bounds); }
            if (bb.size.y < 1.2f) foreach (var r in rends) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lg = t.gameObject.AddComponent<LODGroup>();            // ahorro: no se dibuja cuando ya casi no se ve
            lg.SetLODs(new[] { new LOD(bb.size.y < 0.6f ? 0.035f : 0.065f, rends) }); lg.RecalculateBounds();
            return t;
        }

        private static Transform Build(string kind) => RealProp(kind) ?? BuildSimple(kind);

        private static Transform BuildSimple(string kind) => kind switch
        {
            "camilla" => Gurney(false), "cadaver" => Gurney(true), "cama" => Bed(), "suero" => IVStand(), "silla" => Wheelchair(),
            "estanteria" => Shelf(), "armario" => Cabinet(), "cajas" => Boxes(), "bolsas" => TrashBags(), "biombo" => Screen(), "bidon" => Barrel(), "mesa" => Desk(),
            _ => Boxes(),
        };

        // ------------------------------------------------------------------ colocación
        private static readonly List<Vector3> DoorPts = new();

        private static bool NearDoor(Vector3 p)
        {
            foreach (var d in DoorPts) if (Mathf.Abs(d.y - p.y) < 1.8f && new Vector2(d.x - p.x, d.z - p.z).magnitude < 1.9f) return true;
            return false;
        }

        private static bool Place(Transform t, Vector3 pos, Quaternion rot, Transform parent, float tiltChance = 0f)
        {
            t.SetPositionAndRotation(pos, rot);
            if (NearDoor(pos)) { Object.DestroyImmediate(t.gameObject); return false; }
            var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Object.DestroyImmediate(t.gameObject); return false; }
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 c = b.center + Vector3.up * 0.04f, half = b.extents - new Vector3(0.02f, 0.06f, 0.02f);
            if (half.y < 0.02f) half.y = 0.02f;
            if (Physics.CheckBox(c, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) { Object.DestroyImmediate(t.gameObject); return false; }
            t.SetParent(parent, true);
            if (R(0, 1) < tiltChance) t.rotation = t.rotation * Quaternion.Euler(R(-6, 6), R(-25, 25), R(-6, 6));
            var col = t.gameObject.AddComponent<BoxCollider>(); col.center = t.InverseTransformPoint(b.center); col.size = Vector3.Scale(b.size, new Vector3(1f / Mathf.Max(t.lossyScale.x, 1e-3f), 1f / Mathf.Max(t.lossyScale.y, 1e-3f), 1f / Mathf.Max(t.lossyScale.z, 1e-3f)));
            col.size = Quaternion.Inverse(t.rotation) * b.size; col.size = new Vector3(Mathf.Abs(col.size.x), Mathf.Abs(col.size.y), Mathf.Abs(col.size.z));
            if (t.name is not ("Atrezo_muneca" or "Atrezo_silla_ruedas"))      // estas se mueven solas en los sustos
                foreach (var g in t.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(g.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            Physics.SyncTransforms();
            return true;
        }

        private static readonly (string id, float x0, float x1, float c)[] Cols = { ("W1", 0.3f, 7.8f, 4.05f), ("W2", 8.0f, 15.6f, 11.8f), ("W3", 15.8f, 23.4f, 19.6f), ("E1", 26.6f, 34.2f, 30.4f), ("E2", 34.4f, 42.0f, 38.2f), ("E3", 42.2f, 49.7f, 45.95f) };
        private static readonly (string id, float door, float back)[] Bands = { ("S", 8.5f, 0.3f), ("M", 11.5f, 17.9f), ("T", 24.5f, 18.1f), ("N", 27.5f, 35.7f) };
        private static readonly float[] LevelZ = { -3.6f, 0f, 3.6f, 7.2f, 10.8f };
        private static readonly string[] LevelId = { "B01", "P00", "P01", "P02", "P03" };

        // uso de cada sala (columna B01..P03) → qué atrezo le va
        internal static readonly Dictionary<string, string[]> Use = new()
        {
            ["SW1"] = new[] { "almacen", "cafeteria", "habitacion", "uti", "oficina" }, ["SW2"] = new[] { "taller", "cocina", "habitacion", "uti", "oficina" },
            ["SW3"] = new[] { "almacen", "-", "habitacion", "enfermeria", "archivo" }, ["SE1"] = new[] { "lavanderia", "-", "habitacion", "uti", "oficina" },
            ["SE2"] = new[] { "lavanderia", "farmacia", "habitacion", "uti", "vestuario" }, ["SE3"] = new[] { "almacen", "-", "habitacion", "almacen", "oficina" },
            ["MW1"] = new[] { "taller", "consulta", "habitacion", "uti", "laboratorio" }, ["MW2"] = new[] { "taller", "consulta", "habitacion", "almacen", "laboratorio" },
            ["MW3"] = new[] { "almacen", "consulta", "enfermeria", "almacen", "laboratorio" }, ["ME1"] = new[] { "lavanderia", "consulta", "oficina", "consulta", "laboratorio" },
            ["ME2"] = new[] { "almacen", "uti", "consulta", "quirofano", "laboratorio" }, ["ME3"] = new[] { "almacen", "uti", "consulta", "quirofano", "laboratorio" },
            ["TW1"] = new[] { "morgue", "consulta", "habitacion", "almacen", "archivo" }, ["TW2"] = new[] { "morgue", "consulta", "habitacion", "almacen", "archivo" },
            ["TW3"] = new[] { "morgue", "enfermeria", "almacen", "vestuario", "taller" }, ["TE1"] = new[] { "almacen", "consulta", "lavanderia", "vestuario", "oficina" },
            ["TE2"] = new[] { "morgue", "consulta", "lavanderia", "almacen", "oficina" }, ["TE3"] = new[] { "morgue", "almacen", "habitacion", "quirofano", "taller" },
            ["NW2"] = new[] { "vestuario", "-", "-", "almacen", "-" }, ["NW3"] = new[] { "oficina", "oficina", "oficina", "oficina", "oficina" },
            ["NE2"] = new[] { "taller", "espera", "oficina", "lavanderia", "oficina" },
        };

        private static readonly Dictionary<string, string[]> Kit = new()
        {
            ["habitacion"] = new[] { "cama", "cama", "suero", "mesa_noche", "armario", "biombo", "silla", "tacho", "radiador", "mesa_noche", "mesa_comida", "andadera", "ducha_silla" },
            ["uti"] = new[] { "cama", "camilla", "monitor", "respirador", "suero", "biombo", "oxigeno", "monitor", "anestesia" },
            ["quirofano"] = new[] { "mesa_op", "lampara", "carrito", "monitor", "respirador", "oxigeno", "tacho", "mesa_op", "anestesia", "negatoscopio" },
            ["consulta"] = new[] { "camilla", "armario", "suero", "mesa", "biombo", "carrito", "lavamanos", "mesa_noche", "maceta", "negatoscopio", "botiquin", "andadera" },
            ["enfermeria"] = new[] { "mostrador", "mesa", "armario", "carrito", "silla", "archivador", "tacho", "mostrador", "botiquin", "botiquin" },
            ["morgue"] = new[] { "nevera", "nevera", "cadaver", "cuerpo", "frascos", "carrito", "lavamanos", "cuerpo", "autopsia", "bolsa", "tuberias" },
            ["almacen"] = new[] { "estanteria", "estanteria", "cajas", "oxigeno", "tacho", "cajas", "escombros", "tablas", "andadera", "ventana" },
            ["archivo"] = new[] { "estanteria", "archivador", "archivador", "cajas", "mesa" },
            ["taller"] = new[] { "estanteria", "cajas", "oxigeno", "radiador", "mesa", "extintor", "tablero", "tuberias", "generador", "escombros" },
            ["lavanderia"] = new[] { "tacho", "tacho", "estanteria", "camilla", "cajas", "lavamanos", "lavadora", "lavadora", "carro_ropa", "carro_ropa", "tuberias" },
            ["laboratorio"] = new[] { "mesa", "frascos", "frascos", "armario", "estanteria", "monitor", "lavamanos", "maniqui", "esqueleto", "negatoscopio" },
            ["oficina"] = new[] { "mesa", "mesa", "archivador", "cajas", "silla_madera", "maceta", "radiador", "sofa", "ventana" },
            ["vestuario"] = new[] { "inodoro", "lavamanos", "inodoro", "cajas", "silla_madera", "tacho", "banera", "ducha_silla", "casillero" },
            ["farmacia"] = new[] { "estanteria", "armario", "armario", "cajas", "frascos" },
            ["cafeteria"] = new[] { "bebidas", "asientos", "tacho", "silla_madera", "maceta", "bebidas", "mesa_cafe", "mesa_cafe" },
            ["cocina"] = new[] { "tacho", "cajas", "estanteria", "lavamanos", "bebidas", "cocina", "cocina", "mesa_cafe" },
            ["espera"] = new[] { "asientos", "asientos", "asientos", "maceta", "bebidas", "silla", "tacho", "sofa", "bebedero" },
        };

        private static bool FloorAt(Vector3 p, float levelY, out float y)
        {
            y = 0f;
            if (!Physics.Raycast(new Vector3(p.x, levelY + 1.6f, p.z), Vector3.down, out RaycastHit h, 2.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (h.normal.y < 0.9f || Mathf.Abs(h.point.y - levelY) > 0.5f) return false;
            y = h.point.y; return true;
        }

        public static void Furnish(Transform root, StringBuilder log, int seed = 31)
        {
            M.Clear(); rnd = new System.Random(seed);
            AssetDatabase.Refresh();
            Physics.SyncTransforms();
            // zonas de puertas (hojas que ya existen y huecos del plan maestro): el atrezo nunca las tapa
            DoorPts.Clear();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.name.StartsWith("SM_D_") && (r.name.EndsWith("_OpenSlider") || r.name.Contains("_Jamb"))) DoorPts.Add(r.bounds.center);
            for (int l = 0; l < LevelZ.Length; l++) foreach (var bb in Bands) foreach (var cc in Cols) DoorPts.Add(new Vector3(-cc.c, LevelZ[l] + 1f, -bb.door));
            var holder = new GameObject("TOB_Atrezo").transform; holder.SetParent(root, false);
            int rooms = 0, props = 0, corridor = 0;
            for (int lv = 0; lv < LevelZ.Length; lv++)
            {
                var lvT = new GameObject(LevelId[lv]).transform; lvT.SetParent(holder, false);
                foreach (var b in Bands)
                    foreach (var c in Cols)
                    {
                        string cell = b.id + c.id; if (!Use.TryGetValue(cell, out var uses)) continue;
                        string use = uses[lv]; if (use == "-" || !Kit.TryGetValue(use, out var kit)) continue;
                        rooms++;
                        float zBack = -b.back, zDoor = -b.door, inward = Mathf.Sign(zDoor - zBack);
                        Vector3 door = new Vector3(-c.c, 0f, zDoor);
                        int want = 3 + rnd.Next(0, 3), got = 0;
                        var cands = new List<(Vector3 p, Vector3 face, bool alongWall)>();
                        for (float t = 0.7f; t <= (c.x1 - c.x0) - 0.7f; t += 0.45f) cands.Add((new Vector3(-(c.x0 + t), 0f, zBack), new Vector3(0, 0, inward), true));
                        for (float t = 0.7f; t <= Mathf.Abs(zDoor - zBack) - 0.9f; t += 0.45f)
                        {
                            cands.Add((new Vector3(-c.x0, 0f, zBack + inward * t), Vector3.left, true));
                            cands.Add((new Vector3(-c.x1, 0f, zBack + inward * t), Vector3.right, true));
                        }
                        foreach (var (wallP, face, _) in cands.OrderBy(_ => rnd.Next()))
                        {
                            if (got >= want) break;
                            string kind = kit[rnd.Next(kit.Length)];
                            var t = Build(kind);
                            // las cosas largas (camas, camillas) con la cabecera contra la pared; el resto de frente al cuarto
                            Bounds lb = LocalBounds(t);
                            float depth = (kind is "cama" or "camilla" or "cadaver") ? lb.extents.z : lb.extents.z;
                            Vector3 pos = wallP + face * (depth + 0.06f);
                            if (OnWallKind(kind) && !SnapToWall(t, ref pos, face)) { Object.DestroyImmediate(t.gameObject); continue; }
                            if ((new Vector2(pos.x - door.x, pos.z - door.z)).magnitude < 1.7f) { Object.DestroyImmediate(t.gameObject); continue; }
                            if (!FloorAt(pos, LevelZ[lv], out float fy)) { Object.DestroyImmediate(t.gameObject); continue; }
                            pos.y = fy + Mount(kind);
                            if (Place(t, pos, Quaternion.LookRotation(face), lvT, Tilt(kind))) { got++; props++; if (kind is "mesa" or "mesa_noche") OnTable(t, kind, use); }
                        }
                    }
                // pasillos CS (Y 8,6–11,4), CN (Y 24,6–27,4): cosas abandonadas contra las paredes, sin tapar puertas
                foreach (var (zc, zA, zB) in new[] { (-10f, -8.65f, -11.35f), (-26f, -24.65f, -27.35f) })
                    for (float x = -48.5f; x < -1.5f; x += R(2.2f, 4.0f))
                    {
                        if (x > -26.6f && x < -23.4f) continue;                                   // cruce con C0
                        if (Cols.Any(cc => Mathf.Abs(x + cc.c) < 1.5f)) continue;                 // delante de puertas
                        if (R(0, 1) < 0.15f) continue;
                        bool north = R(0, 1) < 0.5f; float wallZ = north ? zA : zB; Vector3 face = new Vector3(0, 0, north ? -1f : 1f);
                        string kind = CorridorKinds[rnd.Next(CorridorKinds.Length)];
                        var t = Build(kind); Bounds lb = LocalBounds(t);
                        bool lengthwise = kind is "camilla" or "cadaver" or "bolsa";
                        float off = (lengthwise ? lb.extents.x : lb.extents.z) + 0.05f;
                        Vector3 pos = new Vector3(x, 0f, wallZ) + face * off;
                        if (OnWallKind(kind)) { pos.y = LevelZ[lv] + 0.9f; if (!SnapToWall(t, ref pos, face)) { Object.DestroyImmediate(t.gameObject); continue; } }
                        if (!FloorAt(pos, LevelZ[lv], out float fy)) { Object.DestroyImmediate(t.gameObject); continue; }
                        pos.y = fy + Mount(kind);
                        var rot = lengthwise ? Quaternion.LookRotation(Vector3.right) : Quaternion.LookRotation(face);
                        if (Place(t, pos, rot, lvT, Tilt(kind))) { corridor++; props++; }
                    }
                // pasillo C0 (X 23,6–26,4) de norte a sur: también algo de atrezo pegado a sus paredes
                for (float z = -34f; z < -2f; z += R(2.5f, 4.5f))
                {
                    if ((z > -12f && z < -8f) || (z > -28f && z < -24f)) continue;           // cruces con CS y CN
                    if (R(0, 1) < 0.3f) continue;
                    bool west = R(0, 1) < 0.5f; float wallX = west ? -26.35f : -23.65f; Vector3 face = new Vector3(west ? 1f : -1f, 0, 0);
                    string kind = CorridorKinds[rnd.Next(CorridorKinds.Length)];
                    var t = Build(kind); Bounds lb = LocalBounds(t);
                    bool lengthwise = kind is "camilla" or "cadaver";
                    Vector3 pos = new Vector3(wallX, 0f, z) + face * ((lengthwise ? lb.extents.x : lb.extents.z) + 0.05f);
                    if (OnWallKind(kind)) { pos.y = LevelZ[lv] + 0.9f; if (!SnapToWall(t, ref pos, face)) { Object.DestroyImmediate(t.gameObject); continue; } }
                    if (!FloorAt(pos, LevelZ[lv], out float fy)) { Object.DestroyImmediate(t.gameObject); continue; }
                    pos.y = fy + Mount(kind);
                    var rot = lengthwise ? Quaternion.LookRotation(Vector3.forward) : Quaternion.LookRotation(face);
                    if (Place(t, pos, rot, lvT, Tilt(kind))) { corridor++; props++; }
                }
            }
            // piezas que deben verse sí o sí en sus salas (si el azar no las puso o no cupieron al primer intento)
            var must = new[] { ("nevera", 0, "TW1"), ("nevera", 0, "TW2"), ("nevera", 0, "TE2"), ("cuerpo", 0, "TE3"), ("mesa_op", 3, "ME2"), ("mesa_op", 3, "ME3"),
                ("lampara", 3, "ME2"), ("respirador", 3, "SW1"), ("respirador", 3, "SW2"), ("mostrador", 1, "TW3"), ("mostrador", 2, "MW3"), ("bebidas", 1, "SW1"),
                ("asientos", 1, "NE2"), ("cama", 2, "SW1"), ("cama", 2, "SW2"), ("cama", 2, "SE1"), ("cama", 2, "SE2"), ("cama", 2, "MW1"), ("frascos", 4, "MW1"),
                ("autopsia", 0, "TW1"), ("bolsa", 0, "TW2"), ("generador", 0, "SW2"), ("tablero", 0, "SW2"), ("lavadora", 0, "SE1"), ("carro_ropa", 0, "SE2"),
                ("silla_electro", 0, "TE3"), ("velas", 0, "TE3"), ("jaula", 0, "ME1"), ("tuberias", 0, "MW1"), ("banera", 0, "NW2"), ("banera", 3, "TW3"),
                ("cocina", 1, "SW2"), ("mesa_cafe", 1, "SW1"), ("mesa_cafe", 1, "SW1"), ("negatoscopio", 1, "MW1"), ("esqueleto", 1, "MW2"), ("anestesia", 3, "ME2"),
                ("maniqui", 4, "MW2"), ("esqueleto", 4, "ME1"), ("sofa", 4, "SW1"), ("muneca", 2, "SW1"), ("peluche", 2, "SW2"), ("caja_musical", 2, "SE1"),
                ("velas", 2, "SE2"), ("muneca", 4, "SW3"), ("bebedero", 1, "NE2"), ("botiquin", 2, "MW3") };
            foreach (var (kind, lv, cell) in must)
            {
                var b = Bands.First(x => x.id == cell.Substring(0, 1)); var c = Cols.First(x => x.id == cell.Substring(1));
                if (PlaceForced(kind, lv, b.door, b.back, c.x0, c.x1, c.c, holder.Find(LevelId[lv]))) props++;
                else log.AppendLine($"  no cupo {kind} en {LevelId[lv]}_{cell}");
            }
            var cuentaFinal = holder.GetComponentsInChildren<LODGroup>().GroupBy(g => g.name).OrderBy(g => g.Key).Select(g => $"{g.Key.Replace("Atrezo_", "")} {g.Count()}");
            log.AppendLine("MODELOS FINALES: " + string.Join(", ", cuentaFinal));
            Fog(log);
            var cuenta = holder.GetComponentsInChildren<LODGroup>().GroupBy(g => g.name).OrderBy(g => g.Key).Select(g => $"{g.Key.Replace("Atrezo_", "")} {g.Count()}");
            log.AppendLine("MODELOS REALES: " + string.Join(", ", cuenta));
            log.AppendLine($"ATREZO: {props} objetos ({rooms} salas amuebladas, {corridor} en pasillos)");
        }

        private static bool PlaceForced(string kind, int lv, float doorY, float backY, float x0, float x1, float cx, Transform parent)
        {
            float zBack = -backY, zDoor = -doorY, inward = Mathf.Sign(zDoor - zBack);
            var cands = new List<(Vector3 p, Vector3 face)>();
            for (float t = 0.5f; t <= (x1 - x0) - 0.5f; t += 0.2f) cands.Add((new Vector3(-(x0 + t), 0f, zBack), new Vector3(0, 0, inward)));
            for (float t = 0.5f; t <= Mathf.Abs(zDoor - zBack) - 0.5f; t += 0.2f)
            {
                cands.Add((new Vector3(-x0, 0f, zBack + inward * t), Vector3.left));
                cands.Add((new Vector3(-x1, 0f, zBack + inward * t), Vector3.right));
            }
            // si pegado a la pared no cabe, se separa un poco o se pone hacia el centro de la sala
            foreach (var extra in new[] { 0.06f, 0.5f, 1.2f, 2.0f })
                foreach (var (wallP, face) in cands.OrderBy(_ => rnd.Next()))
                {
                    var t = Build(kind);
                    Vector3 pos = wallP + face * (LocalBounds(t).extents.z + extra);
                    if (OnWallKind(kind)) { pos.y = LevelZ[lv] + 0.9f; if (!SnapToWall(t, ref pos, face)) { Object.DestroyImmediate(t.gameObject); continue; } }
                    if (!FloorAt(pos, LevelZ[lv], out float fy)) { Object.DestroyImmediate(t.gameObject); continue; }
                    pos.y = fy + Mount(kind);
                    if (Place(t, pos, Quaternion.LookRotation(face), parent, 0f)) return true;
                }
            return false;
        }

        private static readonly string[] CorridorKinds = { "camilla", "camilla", "silla", "silla", "suero", "cajas", "tacho", "cadaver", "asientos", "asientos", "carrito", "extintor", "oxigeno", "radiador", "silla_madera", "maceta",
            "escombros", "escombros", "andadera", "carro_ropa", "mesa_comida", "gabinete", "gabinete", "bebedero", "ducha_silla", "bolsa", "tablas" };

        private static float Tilt(string kind) => kind is "cajas" or "silla" or "silla_madera" or "tacho" or "bolsas" ? 0.35f : 0f;

        // altura real de la superficie del mueble bajo un punto (rayo contra su propia malla)
        internal static bool TopY(Transform furniture, Vector3 at, out float y)
        {
            y = float.MinValue;
            foreach (var mf in furniture.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; Physics.SyncTransforms();
                if (mc.Raycast(new Ray(new Vector3(at.x, at.y + 3f, at.z), Vector3.down), out RaycastHit h, 6f)) y = Mathf.Max(y, h.point.y);
                Object.DestroyImmediate(mc);
            }
            return y > float.MinValue;
        }

        // cosas encima de escritorios y mesas de noche
        private static void OnTable(Transform desk, string kind, string use)
        {
            if (R(0, 1) > 0.8f) return;
            string[] pool = kind == "mesa_noche"
                ? new[] { "muneca", "peluche", "caja_musical", "lampara_mesa", "telefono", "termo_taza", "desfibrilador", "bandeja" }
                : new[] { "computadora", "computadora", "teclado_guardia", "telefono", "lampara_mesa", "fotos_expedientes", "termo_taza", "cenicero_periodico", "radio", "ventilador", "microondas" };
            var item = Load(pool[rnd.Next(pool.Length)], 0f); if (!item) return;
            Vector3 at = desk.TransformPoint(new Vector3(kind == "mesa_noche" ? R(-0.08f, 0.08f) : R(-0.25f, 0.25f), 0f, kind == "mesa_noche" ? R(-0.05f, 0.05f) : R(-0.1f, 0.1f)));
            if (!TopY(desk, at, out float top)) { Object.DestroyImmediate(item.gameObject); return; }
            item.SetPositionAndRotation(new Vector3(at.x, top, at.z), desk.rotation * Quaternion.Euler(0f, R(-25f, 25f), 0f));
            item.SetParent(desk, true);
        }

        private static Bounds LocalBounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(); Bounds b = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
            foreach (var r in rs) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            b.center -= t.position; return b;
        }

        private static void Fog(StringBuilder log)
        {
            var g = new GameObject("TOB_NieblaInterior"); g.AddComponent<TOBIndoorFog>();
            log.AppendLine("NIEBLA: solo dentro del hospital (TOBIndoorFog, densidad 0,032); fuera se mantiene la noche");
        }
    }
}
