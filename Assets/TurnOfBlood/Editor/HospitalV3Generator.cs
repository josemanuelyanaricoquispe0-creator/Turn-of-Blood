using System.Collections.Generic;
using TurnOfBlood;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TurnOfBlood.Editor
{
    /// <summary>Professional modular hospital prototype. V3 replaces the V2 stair geometry, not V1/V2 scenes.</summary>
    public static class HospitalV3Generator
    {
        private const float H = 4.5f;
        private const float W = 32f;
        private const float L = 38f;
        private static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();
        private static readonly float[] Z = { -25f, -13f, -1f, 11f, 25f };
        private static Transform routes;

        [MenuItem("Tools/Turn Of Blood/Generar Hospital V3 Profesional", false, 22)]
        public static void Generate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            M.Clear();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Hospital_Prototype_3D_V3";
            MakeMaterials();
            Transform root = Group("TURN OF BLOOD - Hospital Santa Lucia V3 (Ficticio)", null);
            routes = Group("V3_RouteMarkers", root);

            Site(root);
            Basement(root);
            Ground(root);
            Patients(root);
            Medical(root);
            Admin(root);
            Roof(root);
            Exterior(root);
            Lighting(root);
            Player(root);

            const string folder = "Assets/TurnOfBlood/Scenes";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/TurnOfBlood", "Scenes");
            const string path = "Assets/TurnOfBlood/Scenes/Hospital_Prototype_3D_V3.unity";
            EditorSceneManager.SaveScene(scene, path);
            HospitalV3RouteValidator.ValidateActiveScene();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root.gameObject;
            EditorUtility.DisplayDialog("Turn Of Blood", "Hospital V3 generado. Revisa la consola de Unity para la validacion de ruta.", "Entendido");
        }

        private static void MakeMaterials()
        {
            Mat("Floor", new Color(.44f, .46f, .45f), .06f, .35f);
            Mat("Wall", new Color(.84f, .82f, .75f), .02f, .12f);
            Mat("Ceiling", new Color(.94f, .93f, .88f), 0f, .08f);
            Mat("Blue", new Color(.06f, .28f, .39f), .12f, .28f);
            Mat("BlueLight", new Color(.18f, .52f, .67f), .1f, .35f);
            Mat("Wood", new Color(.48f, .34f, .22f), .04f, .22f);
            Mat("WoodLight", new Color(.69f, .55f, .37f), .04f, .25f);
            Mat("Metal", new Color(.29f, .32f, .33f), .78f, .63f);
            Mat("Black", new Color(.035f, .045f, .055f), .35f, .28f);
            Mat("Red", new Color(.48f, .045f, .028f), .06f, .22f);
            Mat("Basement", new Color(.18f, .19f, .17f), .32f, .2f);
            Mat("Road", new Color(.075f, .085f, .1f), .25f, .3f);
            Mat("Plant", new Color(.055f, .25f, .11f), .02f, .12f);
            Mat("Screen", new Color(.025f, .55f, .62f), .02f, .2f, false, true);
            Mat("Warm", new Color(1f, .54f, .14f), .02f, .18f, false, true);
            Mat("Glass", new Color(.13f, .45f, .60f, .34f), .1f, .8f, true);
        }

        private static void Mat(string key, Color color, float metallic, float smoothness, bool transparent = false, bool emission = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material material = new Material(shader) { name = "TOB_V3_" + key, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (transparent && material.HasProperty("_Surface")) { material.SetFloat("_Surface", 1f); material.SetFloat("_ZWrite", 0f); material.renderQueue = (int)RenderQueue.Transparent; }
            if (emission) { material.EnableKeyword("_EMISSION"); if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 1.8f); }
            M.Add(key, material);
        }

        private static void Site(Transform root)
        {
            Transform t = Group("TERRENO Y ACCESOS", root);
            // Decorative terrain must not extend its collider through the basement volume.
            Cube("Terreno", new Vector3(0, -.6f, 0), new Vector3(170, 1, 165), "Plant", t, false);
            Cube("Avenida", new Vector3(0, -.05f, -52), new Vector3(170, .15f, 16), "Road", t);
            Cube("Acera", new Vector3(0, .04f, -42), new Vector3(100, .18f, 5), "Ceiling", t);
            Cube("Estacionamiento", new Vector3(-48, 0, -18), new Vector3(35, .18f, 37), "Road", t);
            for (int z = -32; z <= -5; z += 5) Cube("Linea estacionamiento", new Vector3(-48, .11f, z), new Vector3(30, .03f, .12f), "Ceiling", t, false);
            Cube("Acceso ambulancias", new Vector3(45, .04f, 18), new Vector3(31, .2f, 34), "Ceiling", t);
        }

        private static void Basement(Transform root)
        {
            float y = -H; Transform t = Group("SOTANO - MORGUE Y MANTENIMIENTO", root);
            Slab(t, y, "Basement"); Shell(t, y, true, false); StandardPlan(t, y,
                new[] { "Morgue", "Camaras frias", "Laboratorio abandonado", "Archivos secretos", "Sala clandestina ficticia" },
                new[] { "Deposito", "Generadores", "Mantenimiento", "Limpieza", "Escalera B1" }, true);
            Stair(t, y, "B1 a Planta Baja"); Morgue(t, y, new Vector3(-18, y, -25)); Generators(t, y, new Vector3(11, y, -13)); Archive(t, y, new Vector3(-18, y, 25));
        }

        private static void Ground(Transform root)
        {
            Transform t = Group("PLANTA BAJA - VESTIBULO Y SERVICIOS", root);
            Slab(t, 0, "Floor"); Shell(t, 0, false, true); LobbyArchitecture(t); GroundPlan(t); Stair(t, 0, "Planta Baja a Piso 1");
            Reception(t); Waiting(t); Security(t); Laboratory(t, 0, new Vector3(-18, 0, 8)); Emergency(t, new Vector3(-18, 0, 25));
        }

        private static void Patients(Transform root)
        {
            float y = H; Transform t = Group("PISO 1 - PACIENTES", root);
            Slab(t, y, "Floor"); Shell(t, y, false, false); StandardPlan(t, y,
                new[] { "Habitacion 201", "Habitacion 202", "Habitacion 203 - LUCIA", "Habitacion 204", "Habitacion 205" },
                new[] { "Habitacion 206", "Enfermeria", "Sala visitas", "Suministros", "Escalera Piso 1" }, false);
            Stair(t, y, "Piso 1 a Piso 2"); for (int i = 0; i < 5; i++) PatientRoom(t, y, new Vector3(-18, y, Z[i]), i == 2, 201 + i); PatientRoom(t, y, new Vector3(11, y, -25), false, 206); NurseStation(t, y);
        }

        private static void Medical(Transform root)
        {
            float y = H * 2; Transform t = Group("PISO 2 - AREA MEDICA", root);
            Slab(t, y, "Floor"); Shell(t, y, false, false); StandardPlan(t, y,
                new[] { "Quirofano A", "Quirofano B", "Recuperacion", "Consultorio 1", "Consultorio 2" },
                new[] { "Esterilizacion", "Laboratorio", "Radiologia", "Limpieza", "Escalera Piso 2" }, false);
            Stair(t, y, "Piso 2 a Piso 3"); Operating(t, y, new Vector3(-18, y, -25), "A"); Operating(t, y, new Vector3(-18, y, -13), "B"); Recovery(t, y, new Vector3(-18, y, -1)); Laboratory(t, y, new Vector3(11, y, -13));
        }

        private static void Admin(Transform root)
        {
            float y = H * 3; Transform t = Group("PISO 3 - ADMINISTRACION", root);
            Slab(t, y, "Floor"); Shell(t, y, false, false); StandardPlan(t, y,
                new[] { "Oficina Director", "Administracion", "Sala reuniones", "Archivos", "Sala restringida" },
                new[] { "Recursos humanos", "Contabilidad", "Oficinas", "Servidor", "Llegada escalera" }, false);
            Guardrail(t, y); Desk(t, new Vector3(-18, y + .8f, -25), 0, "Escritorio director"); Chair(t, new Vector3(-18, y + .5f, -22.5f), 180); Cube("Mesa reuniones", new Vector3(-18, y + .8f, -1), new Vector3(10, 1.3f, 3.8f), "WoodLight", t); for (int i = 0; i < 8; i++) Chair(t, new Vector3(-22 + i % 4 * 2.7f, y + .5f, -4 + i / 4 * 6), i < 4 ? 0 : 180);
        }

        private static void Slab(Transform t, float y, string mat)
        {
            // Identical 12 x 18 m stair void from basement through administration.
            Cube("Losa oeste", new Vector3(-7, y, 0), new Vector3(50, .24f, 76), mat, t);
            Cube("Losa este frontal", new Vector3(24, y, -10.5f), new Vector3(12, .24f, 55), mat, t);
            Cube("Losa este posterior", new Vector3(24, y, 36.5f), new Vector3(12, .24f, 3), mat, t);
        }

        private static void Shell(Transform t, float y, bool basement, bool entrance)
        {
            string wall = basement ? "Basement" : "Wall";
            Cube("Fachada oeste", new Vector3(-W, y + 2.25f, 0), new Vector3(.35f, 4.5f, 76), wall, t);
            Cube("Fachada este", new Vector3(W, y + 2.25f, 0), new Vector3(.35f, 4.5f, 76), wall, t);
            Cube("Fachada trasera", new Vector3(0, y + 2.25f, L), new Vector3(64, 4.5f, .35f), wall, t);
            if (entrance) { Cube("Fachada frontal izquierda", new Vector3(-22, y + 2.25f, -L), new Vector3(20, 4.5f, .35f), wall, t); Cube("Fachada frontal derecha", new Vector3(22, y + 2.25f, -L), new Vector3(20, 4.5f, .35f), wall, t); }
            else Cube("Fachada frontal", new Vector3(0, y + 2.25f, -L), new Vector3(64, 4.5f, .35f), wall, t);
            if (!basement) Windows(t, y);
        }

        private static void Windows(Transform t, float y)
        {
            for (int x = -27; x <= 27; x += 9) { Cube("Ventana frontal", new Vector3(x, y + 2.5f, -38.2f), new Vector3(5.8f, 1.5f, .05f), "Glass", t, false); Cube("Ventana posterior", new Vector3(x, y + 2.5f, 38.2f), new Vector3(5.8f, 1.5f, .05f), "Glass", t, false); }
            for (int z = -30; z <= 30; z += 10) { Cube("Ventana lateral", new Vector3(-32.2f, y + 2.5f, z), new Vector3(.05f, 1.5f, 6), "Glass", t, false); Cube("Ventana lateral", new Vector3(32.2f, y + 2.5f, z), new Vector3(.05f, 1.5f, 6), "Glass", t, false); }
        }

        private static void StandardPlan(Transform t, float y, string[] left, string[] right, bool basement)
        {
            Transform p = Group("Pasillos, puertas y acabados", t); string wall = basement ? "Basement" : "Wall";
            for (int i = 0; i < 5; i++) { DoorWall(p, y, -4, Z[i], left[i], -1, wall); DoorWall(p, y, 4, Z[i], right[i], 1, wall); Sign(p, left[i], new Vector3(-5.2f, y + 2.8f, Z[i]), Quaternion.Euler(0, 90, 0), basement ? "Red" : "Blue", .28f); Sign(p, right[i], new Vector3(5.2f, y + 2.8f, Z[i]), Quaternion.Euler(0, -90, 0), basement ? "Red" : "Blue", .28f); }
            float[] borders = { -31, -19, -7, 5, 17, 33 };
            foreach (float z in borders)
            {
                Cube("Tabique izquierdo", new Vector3(-18, y + 2.25f, z), new Vector3(28, 4.5f, .18f), wall, p);
                // The rear-right bay is a continuous stair lobby: no transverse wall may cut its route.
                if (!Mathf.Approximately(z, 17f) && !Mathf.Approximately(z, 33f))
                    Cube("Tabique derecho", new Vector3(11, y + 2.25f, z), new Vector3(14, 4.5f, .18f), wall, p);
            }
            // Closes the clinical rooms while deliberately stopping before the stair lobby at z = 17.
            Cube("Muro nucleo escalera", new Vector3(18, y + 2.25f, -7), new Vector3(.18f, 4.5f, 48), wall, p);
            CorridorFinish(p, y, basement);
        }

        private static void GroundPlan(Transform t)
        {
            Transform p = Group("Servicios y accesos planta baja", t);
            Cube("Tabique lobby oeste", new Vector3(-18, 2.25f, -6.5f), new Vector3(28, 4.5f, .18f), "Wall", p); Cube("Tabique lobby este", new Vector3(11, 2.25f, -6.5f), new Vector3(14, 4.5f, .18f), "Wall", p);
            DoorWall(p, 0, -4, 8, "Laboratorio", -1, "Wall"); DoorWall(p, 0, 4, 8, "Seguridad Mateo", 1, "Wall"); DoorWall(p, 0, -4, 25, "Emergencias", -1, "Wall"); DoorWall(p, 0, 4, 25, "Puerta acceso sotano y escaleras", 1, "Wall");
            Cube("Tabique laboratorio", new Vector3(-18, 2.25f, 17), new Vector3(28, 4.5f, .18f), "Wall", p);
            // No east partition here: this is the continuous lobby to the stair and basement door.
            Cube("Muro nucleo escalera", new Vector3(18, 2.25f, -7), new Vector3(.18f, 4.5f, 48), "Wall", p);
            Sign(p, "ESCALERAS / SOTANO B1", new Vector3(5.25f, 3.1f, 25f), Quaternion.Euler(0, -90, 0), "Warm", .31f);
            Cube("Franja acceso escalera", new Vector3(3.78f, 1.3f, 25f), new Vector3(.08f, .38f, 4.2f), "BlueLight", p, false);
            CorridorFinish(p, 0, false);
        }

        private static void DoorWall(Transform t, float y, float x, float z, string name, int side, string wall)
        {
            const float dw = 1.7f; float part = 5.15f;
            Cube("Muro puerta", new Vector3(x, y + 2.25f, z - 3.425f), new Vector3(.22f, 4.5f, part), wall, t); Cube("Muro puerta", new Vector3(x, y + 2.25f, z + 3.425f), new Vector3(.22f, 4.5f, part), wall, t);
            Cube("Dintel", new Vector3(x, y + 3.72f, z), new Vector3(.22f, 1.55f, dw), wall, t); Cube("Marco puerta A", new Vector3(x, y + 1.48f, z - .92f), new Vector3(.30f, 2.95f, .12f), "Wood", t); Cube("Marco puerta B", new Vector3(x, y + 1.48f, z + .92f), new Vector3(.30f, 2.95f, .12f), "Wood", t);
            GameObject pivot = new GameObject("Puerta interactiva - " + name); pivot.transform.SetParent(t); pivot.transform.position = new Vector3(x, y + .1f, z - .85f); pivot.transform.rotation = Quaternion.Euler(0, side > 0 ? 0 : 180, 0); pivot.AddComponent<HospitalDoor>(); GameObject leaf = Cube("Hoja", Vector3.zero, new Vector3(.14f, 2.7f, 1.6f), "Wood", pivot.transform); leaf.transform.localPosition = new Vector3(0, 1.35f, .8f);
        }

        private static void CorridorFinish(Transform t, float y, bool basement)
        {
            for (int z = -28; z <= 28; z += 7) { Cube("Panel techo", new Vector3(0, y + 4.22f, z), new Vector3(7.6f, .06f, 2.8f), "Ceiling", t, false); Cube("Luminaria techo", new Vector3(0, y + 4.15f, z), new Vector3(2.5f, .07f, .55f), basement ? "Red" : "Warm", t, false); Cube("Rodapie", new Vector3(-3.82f, y + .18f, z), new Vector3(.08f, .35f, 5.8f), "BlueLight", t, false); Cube("Rodapie", new Vector3(3.82f, y + .18f, z), new Vector3(.08f, .35f, 5.8f), "BlueLight", t, false); }
        }

        // 12 physical 18.75cm risers per flight are below Mateo's 0.30m step offset.
        // Every landing overlaps its adjacent tread; this removes the V3 ramp-transfer jump.
        private static void Stair(Transform t, float baseY, string title)
        {
            Transform s = Group("ESCALERA FUNCIONAL - " + title, t); const int steps = 12; float flightRise = H * .5f; const float flightRun = 7f;
            PhysicalSteps(s, baseY, 21.2f, 17.5f, 1, 0f, steps, flightRise, flightRun);
            // 3m deep, full-width turning landing: first flight ends at z=24.5 and next begins at z=27.5.
            Cube("Descanso medio continuo", new Vector3(24f, baseY + flightRise * .5f, 26f), new Vector3(10f, flightRise, 3f), "Metal", s);
            PhysicalSteps(s, baseY, 26.8f, 34.5f, -1, flightRise, steps, flightRise, flightRun);
            // Flush with the next floor and overlapping the final tread by 0.7m.
            Cube("Desembarco superior continuo", new Vector3(24f, baseY + H - .12f, 34.3f), new Vector3(12f, .24f, 1.4f), "Metal", s);
            Rails(s, baseY); StairSafety(s, baseY); Sign(s, title, new Vector3(17.55f, baseY + 2.5f, 25), Quaternion.Euler(0, 90, 0), "Warm", .25f);
            if (baseY < 0f) Sign(s, "SOTANO B1 - MORGUE / GENERADORES", new Vector3(17.55f, baseY + .9f, 19.5f), Quaternion.Euler(0, 90, 0), "Red", .22f);
            Route(title + " - inicio", new Vector3(14.5f, baseY + .02f, 21));
            for (int i = 1; i <= 4; i++) Route(title + " - inferior " + i, new Vector3(21.2f, baseY + flightRise * i / 5f, 17.5f + flightRun * i / 5f));
            Route(title + " - descanso", new Vector3(24f, baseY + flightRise + .02f, 26f));
            for (int i = 1; i <= 4; i++) Route(title + " - superior " + i, new Vector3(26.8f, baseY + flightRise + flightRise * i / 5f, 34.5f - flightRun * i / 5f));
            Route(title + " - llegada", new Vector3(18.2f, baseY + H + .02f, 34.3f));
        }
        private static void PhysicalSteps(Transform t, float baseY, float x, float startZ, int direction, float startElevation, int count, float totalRise, float totalRun)
        {
            float riser = totalRise / count;
            float tread = totalRun / count;
            for (int i = 0; i < count; i++)
            {
                float height = (i + 1) * riser;
                float top = baseY + startElevation + height;
                float z = startZ + direction * (i * tread + tread * .5f);
                Cube("Peldano fisico " + (i + 1), new Vector3(x, baseY + startElevation + height * .5f, z), new Vector3(3.4f, height, tread + .015f), "Ceiling", t);
                Cube("Borde antideslizante", new Vector3(x, top + .015f, z + direction * (tread * .46f)), new Vector3(3.45f, .03f, .045f), "BlueLight", t, false);
            }
        }
        private static void Rails(Transform t, float y)
        {
            for (int z = 18; z <= 32; z += 2)
            {
                Cube("Poste baranda fisica", new Vector3(19.55f, y + 1.1f, z), new Vector3(.09f, 2.2f, .09f), "Metal", t);
                Cube("Poste baranda fisica", new Vector3(28.45f, y + 3.3f, z), new Vector3(.09f, 2.2f, .09f), "Metal", t);
            }
            Cube("Pasamanos inferior fisico", new Vector3(19.55f, y + 2f, 21.5f), new Vector3(.12f, .12f, 7.3f), "BlueLight", t);
            Cube("Pasamanos superior fisico", new Vector3(28.45f, y + 4.28f, 28f), new Vector3(.12f, .12f, 7.3f), "BlueLight", t);
        }
        private static void StairSafety(Transform t, float y)
        {
            // Solid guards replace the decorative open edges that allowed the player to fall.
            Cube("Muro proteccion exterior escalera", new Vector3(29.65f, y + 2.25f, 26f), new Vector3(.25f, 4.5f, 18f), "Wall", t);
            Cube("Barrera central tramo inferior", new Vector3(23.03f, y + 1.125f, 21f), new Vector3(.16f, 2.25f, 7f), "Metal", t);
            Cube("Barrera central tramo superior", new Vector3(24.97f, y + 3.375f, 31f), new Vector3(.16f, 2.25f, 7f), "Metal", t);
            Cube("Proteccion descanso izquierda", new Vector3(19.15f, y + 3.25f, 26f), new Vector3(.16f, 2f, 3f), "Metal", t);
            Cube("Proteccion desembarco", new Vector3(24f, y + H + .85f, 35f), new Vector3(12f, 1.7f, .16f), "Metal", t);
        }
        private static void Guardrail(Transform t, float y) { Cube("Baranda hueco", new Vector3(18.2f, y + 1.1f, 26), new Vector3(.1f, 2.2f, 16), "Metal", t, false); }

        private static void LobbyArchitecture(Transform t)
        {
            Transform l = Group("Vestibulo profesional", t); Cube("Techo suspendido lobby", new Vector3(0, 4.27f, -20), new Vector3(40, .16f, 24), "Ceiling", l);
            for (int x = -18; x <= 18; x += 9) { Cube("Columna lobby", new Vector3(x, 2.25f, -19), new Vector3(.55f, 4.5f, .55f), "Wall", l); Cube("Luminaria lobby", new Vector3(x, 4.16f, -17), new Vector3(3.8f, .08f, 1.1f), "Warm", l, false); }
            Cube("Muro directorio", new Vector3(0, 2.25f, -6.7f), new Vector3(12, 4.2f, .18f), "WoodLight", l); Sign(l, "HOSPITAL SANTA LUCIA", new Vector3(0, 3.25f, -6.9f), Quaternion.Euler(0, 180, 0), "Blue", .58f);
            Cube("Directorio", new Vector3(0, 2f, -6.92f), new Vector3(4.8f, 2.3f, .08f), "Screen", l, false); Sign(l, "URGENCIAS   |   LABORATORIO   |   PISOS 1-3", new Vector3(0, 1.6f, -7.0f), Quaternion.Euler(0, 180, 0), "Ceiling", .19f);
        }

        private static void Reception(Transform t)
        {
            Transform r = Group("Recepcion detallada", t); Cube("Mostrador frontal", new Vector3(0, .8f, -13), new Vector3(16, 1.6f, 1.15f), "WoodLight", r); Cube("Encimera", new Vector3(0, 1.68f, -13), new Vector3(16.4f, .15f, 1.4f), "Ceiling", r); Cube("Ala izquierda", new Vector3(-7.55f, .8f, -10.8f), new Vector3(.9f, 1.6f, 4.8f), "WoodLight", r); Cube("Ala derecha", new Vector3(7.55f, .8f, -10.8f), new Vector3(.9f, 1.6f, 4.8f), "WoodLight", r);
            for (int i = -2; i <= 2; i++) { Cube("Monitor recepcion", new Vector3(i * 2.5f, 2.2f, -12.62f), new Vector3(1.5f, .9f, .1f), "Screen", r, false); Cube("Teclado", new Vector3(i * 2.5f, 1.82f, -12.15f), new Vector3(.8f, .05f, .3f), "Black", r, false); }
            Sign(r, "RECEPCION", new Vector3(0, 1.85f, -13.62f), Quaternion.Euler(0, 180, 0), "Blue", .42f); for (int x = -3; x <= 3; x += 2) QueuePost(r, new Vector3(x, 0, -17));
        }

        private static void Waiting(Transform t)
        {
            Transform w = Group("Sala espera y orientacion", t); for (int row = 0; row < 2; row++) for (int i = 0; i < 5; i++) Bench(w, new Vector3(-21 + i * 2.1f, .55f, -25 + row * 4.2f)); for (int row = 0; row < 2; row++) for (int i = 0; i < 4; i++) Bench(w, new Vector3(14 + i * 2.1f, .55f, -25 + row * 4.2f)); Cube("Dispensador agua", new Vector3(-24, 1, -11), new Vector3(.8f, 2, .8f), "BlueLight", w); Plant(w, new Vector3(23, 0, -12));
        }

        private static void Security(Transform t)
        {
            Transform s = Group("Oficina Seguridad Mateo detallada", t); Desk(s, new Vector3(10.5f, .8f, 6.2f), 0, "Escritorio Mateo"); for (int i = 0; i < 4; i++) { Cube("CCTV", new Vector3(8.35f + i * 1.45f, 2.05f, 5.15f), new Vector3(1.1f, .75f, .1f), "Screen", s, false); Cube("Base CCTV", new Vector3(8.35f + i * 1.45f, 1.65f, 5.27f), new Vector3(.1f, .4f, .1f), "Metal", s, false); } Chair(s, new Vector3(10.5f, .5f, 8.25f), 180); Cube("Rack radio", new Vector3(15.8f, 1.45f, 12), new Vector3(2.2f, 2.8f, .55f), "Black", s); Cube("Panel electrico", new Vector3(17.75f, 1.7f, 5), new Vector3(.15f, 2.7f, 2.3f), "Metal", s); Cube("Tablero rondas", new Vector3(4.25f, 2.2f, 11), new Vector3(.12f, 1.8f, 3.4f), "Ceiling", s); Sign(s, "RONDAS / CAMARAS", new Vector3(4.1f, 2.4f, 11), Quaternion.Euler(0, -90, 0), "Red", .2f);
        }

        private static void PatientRoom(Transform t, float y, Vector3 o, bool lucia, int number)
        {
            Transform r = Group("Habitacion equipada " + number, t); Bed(r, o + new Vector3(-3, .65f, 1)); Cube("Mesa auxiliar", o + new Vector3(3.5f, .75f, -2.5f), new Vector3(1.3f, 1.1f, .9f), "WoodLight", r); Chair(r, o + new Vector3(6, .5f, -2.5f), 90); Cube("Sillon visita", o + new Vector3(7, .6f, 3.5f), new Vector3(1.5f, 1.1f, 1.4f), "Blue", r); Cube("Armario", o + new Vector3(-9.2f, 1.5f, -3.8f), new Vector3(1.7f, 2.9f, 2), "WoodLight", r); Cube("Cortina privacidad", o + new Vector3(.2f, 2.1f, -1.7f), new Vector3(.08f, 3.4f, 6.8f), "BlueLight", r, false); Cube("Monitor pared", o + new Vector3(8.8f, 2.4f, 2), new Vector3(.12f, 1.2f, 1.8f), "Screen", r, false);
            if (lucia) { Cube("Monitor vital Lucia", o + new Vector3(.4f, 1.75f, 1.8f), new Vector3(1.1f, 1.35f, .12f), "Screen", r, false); Cube("Bomba infusion Lucia", o + new Vector3(-.5f, 1.25f, 1.6f), new Vector3(.45f, 1.9f, .45f), "Metal", r); Sign(r, "203 - LUCIA", o + new Vector3(9.8f, 3.1f, 0), Quaternion.Euler(0, -90, 0), "Red", .34f); }
        }

        private static void Bed(Transform t, Vector3 p) { Cube("Cama hospitalaria", p, new Vector3(2.25f, .8f, 4.15f), "Metal", t); Cube("Colchon", p + new Vector3(0, .47f, 0), new Vector3(2.03f, .23f, 3.85f), "Ceiling", t); Cube("Almohada", p + new Vector3(0, .65f, 1.35f), new Vector3(1.75f, .22f, .62f), "Wall", t); Cube("Cabecera", p + new Vector3(0, 1.15f, 1.86f), new Vector3(2.25f, 1.35f, .12f), "Blue", t); }
        private static void NurseStation(Transform t, float y) { Transform n = Group("Estacion enfermeria", t); Cube("Mostrador enfermeria", new Vector3(0, y + .85f, -13), new Vector3(6.4f, 1.55f, 1.2f), "Blue", n); Cube("Encimera", new Vector3(0, y + 1.7f, -13), new Vector3(6.7f, .14f, 1.4f), "Ceiling", n); for (int i = 0; i < 3; i++) Cube("Pantalla enfermeria", new Vector3(-2 + i * 2, y + 2.15f, -12.35f), new Vector3(1.25f, .8f, .1f), "Screen", n, false); Cart(n, new Vector3(4.2f, y + .7f, -8)); }
        private static void Laboratory(Transform t, float y, Vector3 o) { Transform l = Group("Laboratorio equipado", t); Cube("Meson laboratorio", o + new Vector3(0, .85f, -3.7f), new Vector3(12, 1.55f, 1.3f), "WoodLight", l); Cube("Encimera acero", o + new Vector3(0, 1.7f, -3.7f), new Vector3(12.3f, .14f, 1.55f), "Metal", l); for (int i = -4; i <= 4; i += 2) { Cube("Analizador", o + new Vector3(i, 2.15f, -3.7f), new Vector3(1.25f, .75f, .8f), "Ceiling", l); Cube("Pantalla analizador", o + new Vector3(i, 2.35f, -4.15f), new Vector3(.65f, .42f, .06f), "Screen", l, false); } Cube("Isla laboratorio", o + new Vector3(0, .85f, 2.3f), new Vector3(5.5f, 1.55f, 1.4f), "WoodLight", l); Cube("Refrigerador muestras", o + new Vector3(-9.2f, 1.5f, 2.5f), new Vector3(1.5f, 2.9f, 1.7f), "Metal", l); }
        private static void Emergency(Transform t, Vector3 o) { Transform e = Group("Emergencias equipada", t); Bed(e, o + new Vector3(-3, .65f, -2)); Bed(e, o + new Vector3(4, .65f, -2)); Cart(e, o + new Vector3(0, .7f, 4)); Cube("Cortina emergencia", o + new Vector3(0, 2.2f, -1.5f), new Vector3(.08f, 3.4f, 8), "BlueLight", e, false); }
        private static void Operating(Transform t, float y, Vector3 o, string letter) { Transform q = Group("Quirofano " + letter, t); Cube("Mesa operaciones", o + new Vector3(0, .9f, 0), new Vector3(2.6f, 1.3f, 5.1f), "Metal", q); Cube("Colchon quirurgico", o + new Vector3(0, 1.55f, 0), new Vector3(2.35f, .16f, 4.75f), "Blue", q); Cylinder("Lampara cirugia", o + new Vector3(0, 3.95f, 0), new Vector3(2.4f, .14f, 2.4f), "Ceiling", q, false); Cube("Monitor anestesia", o + new Vector3(4, 1.9f, 1), new Vector3(1.25f, 1.35f, .12f), "Screen", q, false); Cart(q, o + new Vector3(-4.5f, .7f, 2.5f)); }
        private static void Recovery(Transform t, float y, Vector3 o) { Transform r = Group("Sala recuperacion", t); for (int i = 0; i < 3; i++) { Bed(r, o + new Vector3(-6 + i * 5.5f, .65f, 0)); Cube("Separador", o + new Vector3(-3.3f + i * 5.5f, 2f, 0), new Vector3(.08f, 3.2f, 7), "BlueLight", r, false); } }
        private static void Morgue(Transform t, float y, Vector3 o) { Transform m = Group("Morgue detallada", t); for (int i = 0; i < 3; i++) { Vector3 p = o + new Vector3(-6 + i * 5, 1.3f, 0); Cube("Camara morgue", p, new Vector3(4.2f, 2.5f, 7), "Metal", m); Cube("Manija camara", p + new Vector3(0, 0, -3.55f), new Vector3(1.3f, .18f, .12f), "Black", m, false); } Cube("Mesa autopsia", o + new Vector3(0, .95f, 5.8f), new Vector3(3, 1.4f, 5.4f), "Metal", m); Cart(m, o + new Vector3(8, .7f, 5)); }
        private static void Generators(Transform t, float y, Vector3 o) { Transform g = Group("Generadores", t); for (int i = 0; i < 3; i++) Cube("Generador", o + new Vector3(-4.6f + i * 4.6f, 1.2f, 0), new Vector3(3.5f, 2.2f, 3.2f), "Red", g); }
        private static void Archive(Transform t, float y, Vector3 o) { Transform a = Group("Archivos secretos", t); for (int row = 0; row < 3; row++) for (int i = 0; i < 3; i++) Cube("Estanteria", o + new Vector3(-7 + i * 6, 1.8f, -3 + row * 3), new Vector3(4.2f, 3.5f, .55f), "Wood", a); }

        private static void Roof(Transform root) { Transform r = Group("CUBIERTA TECNICA", root); float y = H * 4; Cube("Losa cubierta", new Vector3(0, y, 0), new Vector3(64.5f, .3f, 76.5f), "Wall", r); for (int x = -20; x <= 20; x += 10) Cube("Equipo HVAC", new Vector3(x, y + .9f, 15), new Vector3(6, 1.5f, 4), "Metal", r); }
        private static void Exterior(Transform root)
        {
            Transform e = Group("FACHADA Y EXTERIOR", root); for (int i = -6; i <= 6; i++) { float x = i * 1.85f; GameObject p = Cube("Cristal curvo", new Vector3(x, 2.6f, -39.3f - Mathf.Cos(i * .24f) * 1.25f), new Vector3(1.78f, 4.8f, .07f), "Glass", e, false); p.transform.rotation = Quaternion.Euler(0, -i * 6.2f, 0); }
            Cube("Marquesina", new Vector3(0, 5.15f, -42), new Vector3(27, .38f, 7), "Ceiling", e); Cube("Franja azul", new Vector3(0, 4.85f, -44.9f), new Vector3(27, .5f, .22f), "Blue", e); for (int x = -11; x <= 11; x += 11) Cube("Columna entrada", new Vector3(x, 2.35f, -42), new Vector3(.42f, 4.7f, .42f), "WoodLight", e); Sign(e, "HOSPITAL SANTA LUCIA", new Vector3(0, 5.5f, -45), Quaternion.identity, "Blue", .88f); Cube("Rampa acceso", new Vector3(0, .08f, -42.5f), new Vector3(10, .16f, 7.8f), "Ceiling", e); for (int i = 0; i < 8; i++) Plant(e, new Vector3(-42 + i * 12, 0, -46));
        }
        private static void Lighting(Transform root) { RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.05f, .065f, .09f); RenderSettings.fog = true; RenderSettings.fogColor = new Color(.025f, .032f, .05f); RenderSettings.fogDensity = .004f; Transform l = Group("ILUMINACION OPTIMIZADA", root); Light moon = new GameObject("Luz luna").AddComponent<Light>(); moon.transform.SetParent(l); moon.type = LightType.Directional; moon.color = new Color(.34f, .47f, .72f); moon.intensity = .55f; moon.transform.rotation = Quaternion.Euler(35, -32, 0); for (int level = -1; level <= 3; level++) { Color c = level < 0 ? new Color(.5f, .09f, .06f) : new Color(.72f, .83f, 1); Point(l, new Vector3(0, level * H + 3.8f, -15), c, 12, 2.1f); Point(l, new Vector3(0, level * H + 3.8f, 12), c, 12, 2.1f); } Point(l, new Vector3(0, 4, -22), new Color(1, .76f, .5f), 20, 4); Point(l, new Vector3(0, 6, -43), new Color(.45f, .65f, 1), 24, 3); }
        private static void Point(Transform t, Vector3 p, Color c, float range, float intensity) { Light l = new GameObject("Luz").AddComponent<Light>(); l.transform.SetParent(t); l.transform.position = p; l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None; }
        private static void Player(Transform root) { GameObject p = new GameObject("Mateo - Jugador FPS V3"); p.transform.SetParent(root); p.transform.position = new Vector3(0, .35f, -32); CharacterController cc = p.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = .32f; cc.center = new Vector3(0, .9f, 0); cc.stepOffset = .30f; cc.slopeLimit = 55; HospitalFirstPersonController fps = p.AddComponent<HospitalFirstPersonController>(); GameObject cam = new GameObject("Camara Mateo"); cam.tag = "MainCamera"; cam.transform.SetParent(p.transform); cam.transform.localPosition = new Vector3(0, 1.62f, 0); Camera camera = cam.AddComponent<Camera>(); camera.nearClipPlane = .03f; camera.farClipPlane = 190; cam.AddComponent<AudioListener>(); SerializedObject so = new SerializedObject(fps); so.FindProperty("cameraPivot").objectReferenceValue = cam.transform; so.ApplyModifiedPropertiesWithoutUndo(); }

        private static void Cart(Transform t, Vector3 p) { Cube("Carro medico", p, new Vector3(1.3f, 1.4f, 1.75f), "Metal", t); Cube("Bandeja carro", p + new Vector3(0, .8f, 0), new Vector3(1.5f, .12f, 1.9f), "Ceiling", t); }
        private static void Bench(Transform t, Vector3 p) { Cube("Asiento espera", p, new Vector3(1.65f, .7f, .7f), "Metal", t); Cube("Respaldo espera", p + new Vector3(0, .55f, .27f), new Vector3(1.65f, .65f, .1f), "Blue", t); }
        private static void QueuePost(Transform t, Vector3 p) { Cylinder("Poste fila", p + new Vector3(0, .55f, 0), new Vector3(.12f, 1.1f, .12f), "Metal", t, false); Cylinder("Base fila", p + new Vector3(0, .05f, 0), new Vector3(.36f, .1f, .36f), "Metal", t, false); }
        private static void Desk(Transform t, Vector3 p, float r, string name) { GameObject d = Cube(name, p, new Vector3(3.6f, 1.35f, 1.65f), "WoodLight", t); d.transform.rotation = Quaternion.Euler(0, r, 0); }
        private static void Chair(Transform t, Vector3 p, float r) { GameObject c = Cube("Silla", p, new Vector3(.95f, .95f, .95f), "Black", t); c.transform.rotation = Quaternion.Euler(0, r, 0); }
        private static void Plant(Transform t, Vector3 p) { Cube("Macetero", p + new Vector3(0, .55f, 0), new Vector3(1.4f, 1.1f, 1.4f), "Wood", t); Sphere("Planta", p + new Vector3(0, 2, 0), new Vector3(2.4f, 2.8f, 2.4f), "Plant", t, false); }
        private static void Route(string name, Vector3 p) { GameObject m = new GameObject("Route_" + name); m.transform.SetParent(routes); m.transform.position = p; }
        private static Transform Group(string name, Transform parent) { GameObject o = new GameObject(name); if (parent != null) o.transform.SetParent(parent); return o.transform; }
        private static GameObject Cube(string name, Vector3 p, Vector3 scale, string mat, Transform parent, bool collider = true) { GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = name; o.transform.SetParent(parent); o.transform.position = p; o.transform.localScale = scale; if (!collider) Object.DestroyImmediate(o.GetComponent<Collider>()); o.GetComponent<Renderer>().sharedMaterial = M[mat]; return o; }
        private static void Sphere(string name, Vector3 p, Vector3 scale, string mat, Transform parent, bool collider) { GameObject o = GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name = name; o.transform.SetParent(parent); o.transform.position = p; o.transform.localScale = scale; if (!collider) Object.DestroyImmediate(o.GetComponent<Collider>()); o.GetComponent<Renderer>().sharedMaterial = M[mat]; }
        private static void Cylinder(string name, Vector3 p, Vector3 scale, string mat, Transform parent, bool collider) { GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); o.name = name; o.transform.SetParent(parent); o.transform.position = p; o.transform.localScale = scale; if (!collider) Object.DestroyImmediate(o.GetComponent<Collider>()); o.GetComponent<Renderer>().sharedMaterial = M[mat]; }
        private static void Sign(Transform t, string text, Vector3 p, Quaternion q, string mat, float size) { GameObject o = new GameObject("Rotulo - " + text); o.transform.SetParent(t); o.transform.position = p; o.transform.rotation = q; TextMesh mesh = o.AddComponent<TextMesh>(); mesh.text = text; mesh.characterSize = size; mesh.fontSize = 38; mesh.anchor = TextAnchor.MiddleCenter; mesh.alignment = TextAlignment.Center; mesh.color = M[mat].color; o.GetComponent<MeshRenderer>().sharedMaterial = M[mat]; }
    }
}
