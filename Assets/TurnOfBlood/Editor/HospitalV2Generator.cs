using System.Collections.Generic;
using TurnOfBlood;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TurnOfBlood.Editor
{
    /// <summary>
    /// Second, self-contained hospital generator. Its U stair core has identical structural voids in
    /// every floor slab, so it is safe to traverse from basement to administration.
    /// </summary>
    public static class HospitalV2Generator
    {
        private const float FloorHeight = 4.5f;
        private const float HalfWidth = 32f;
        private const float HalfLength = 38f;
        private const float StairMinX = 18f;
        private const float StairMaxX = 30f;
        private const float StairMinZ = 17f;
        private const float StairMaxZ = 35f;
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static readonly float[] RoomZ = { -25f, -13f, -1f, 11f, 25f };

        [MenuItem("Tools/Turn Of Blood/Generar Hospital V2", false, 21)]
        public static void GenerateHospitalV2()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Mats.Clear();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Hospital_Prototype_3D_V2";
            CreateMaterials();

            Transform root = Group("TURN OF BLOOD - Hospital Santa Lucia V2 (Ficticio)", null);
            BuildSite(root);
            BuildBasement(root);
            BuildGroundFloor(root);
            BuildPatientFloor(root);
            BuildMedicalFloor(root);
            BuildAdministrationFloor(root);
            BuildRoof(root);
            BuildFacadeAndExterior(root);
            BuildLighting(root);
            CreatePlayer(root);

            const string folder = "Assets/TurnOfBlood/Scenes";
            if (!AssetDatabase.IsValidFolder("Assets/TurnOfBlood")) AssetDatabase.CreateFolder("Assets", "TurnOfBlood");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/TurnOfBlood", "Scenes");
            const string path = "Assets/TurnOfBlood/Scenes/Hospital_Prototype_3D_V2.unity";
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root.gameObject;
            EditorUtility.DisplayDialog("Turn Of Blood", "Hospital V2 creado y guardado. Pulsa Play para recorrerlo.", "Entendido");
        }

        private static void CreateMaterials()
        {
            AddMat("Floor", new Color(0.38f, 0.42f, 0.42f), .15f, .25f);
            AddMat("Vinyl", new Color(.68f, .70f, .66f), .05f, .42f);
            AddMat("Wall", new Color(.83f, .81f, .74f), .03f, .1f);
            AddMat("Ceiling", new Color(.94f, .93f, .88f), 0f, .1f);
            AddMat("Wood", new Color(.45f, .31f, .20f), .05f, .23f);
            AddMat("WoodLight", new Color(.67f, .53f, .35f), .05f, .28f);
            AddMat("Blue", new Color(.07f, .31f, .43f), .1f, .28f);
            AddMat("BlueLight", new Color(.20f, .53f, .67f), .12f, .35f);
            AddMat("Steel", new Color(.25f, .29f, .31f), .78f, .64f);
            AddMat("Black", new Color(.035f, .045f, .055f), .35f, .3f);
            AddMat("Red", new Color(.48f, .035f, .025f), .05f, .23f);
            AddMat("Basement", new Color(.17f, .18f, .16f), .3f, .22f);
            AddMat("Road", new Color(.075f, .083f, .095f), .4f, .3f);
            AddMat("Green", new Color(.065f, .23f, .10f), .05f, .15f);
            AddMat("Screen", new Color(.035f, .52f, .58f), .05f, .2f, false, true);
            AddMat("Warm", new Color(1f, .54f, .15f), .05f, .2f, false, true);
            AddMat("Glass", new Color(.14f, .43f, .55f, .36f), .15f, .82f, true);
        }

        private static void AddMat(string key, Color color, float metallic, float smoothness, bool transparent = false, bool emission = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material material = new Material(shader) { name = "TOB_V2_" + key };
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (transparent && material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 1.8f);
            }
            Mats.Add(key, material);
        }

        private static void BuildSite(Transform root)
        {
            Transform site = Group("TERRENO Y ACCESOS", root);
            Cube("Terreno", new Vector3(0f, -.65f, 0f), new Vector3(170f, 1f, 165f), "Green", site);
            Cube("Avenida", new Vector3(0f, -.07f, -52f), new Vector3(170f, .16f, 15f), "Road", site);
            Cube("Acera frontal", new Vector3(0f, .02f, -42f), new Vector3(100f, .18f, 5f), "Ceiling", site);
            Cube("Anden ambulancias", new Vector3(43f, .03f, 18f), new Vector3(31f, .2f, 34f), "Ceiling", site);
            Cube("Limite oeste", new Vector3(-84f, 1.25f, 0f), new Vector3(.3f, 2.5f, 155f), "Black", site);
            Cube("Limite este", new Vector3(84f, 1.25f, 0f), new Vector3(.3f, 2.5f, 155f), "Black", site);
            Cube("Limite posterior", new Vector3(0f, 1.25f, 77f), new Vector3(168f, 2.5f, .3f), "Black", site);
        }

        private static void BuildBasement(Transform root)
        {
            Transform floor = Group("SOTANO - MORGUE Y ZONA DE TERROR", root);
            const float y = -FloorHeight;
            BuildFloorPlate(floor, y, "Basement");
            BuildShell(floor, y, true, false);
            BuildStandardPlan(floor, y,
                new[] { "Morgue", "Camaras frigorificas", "Laboratorio abandonado", "Archivos secretos", "Sala clandestina ficticia" },
                new[] { "Deposito", "Generadores", "Mantenimiento", "Limpieza", "Escalera B1" }, true);
            BuildStairConnection(floor, y, "Conexion sotano - planta baja");
            AddMorgue(floor, y, new Vector3(-18f, y, -25f));
            AddAbandonedLab(floor, y, new Vector3(-18f, y, -1f));
            AddGenerators(floor, y, new Vector3(11f, y, -13f));
            AddArchiveShelves(floor, y, new Vector3(-18f, y, 25f));
        }

        private static void BuildGroundFloor(Transform root)
        {
            Transform floor = Group("PLANTA BAJA - RECEPCION, SEGURIDAD Y URGENCIAS", root);
            BuildFloorPlate(floor, 0f, "Vinyl");
            BuildShell(floor, 0f, false, true);
            BuildLobbyArchitecture(floor);
            BuildGroundRooms(floor);
            BuildStairConnection(floor, 0f, "Conexion planta baja - piso 1");
            AddReception(floor);
            AddWaitingRoom(floor);
            AddSecurityOffice(floor);
            AddLaboratory(floor, 0f, new Vector3(-18f, 0f, 8f));
            AddEmergencyBay(floor, new Vector3(-18f, 0f, 25f));
        }

        private static void BuildPatientFloor(Transform root)
        {
            Transform floor = Group("PISO 1 - HABITACIONES DE PACIENTES", root);
            float y = FloorHeight;
            BuildFloorPlate(floor, y, "Vinyl");
            BuildShell(floor, y, false, false);
            BuildStandardPlan(floor, y,
                new[] { "Habitacion 201", "Habitacion 202", "Habitacion 203 - LUCIA", "Habitacion 204", "Habitacion 205" },
                new[] { "Habitacion 206", "Estacion enfermeria", "Sala visitas", "Suministros", "Escalera piso 1" }, false);
            BuildStairConnection(floor, y, "Conexion piso 1 - piso 2");
            for (int i = 0; i < RoomZ.Length; i++) AddPatientRoom(floor, y, new Vector3(-18f, y, RoomZ[i]), i == 2, 201 + i);
            AddNurseStation(floor, y);
            AddPatientRoom(floor, y, new Vector3(11f, y, -25f), false, 206);
        }

        private static void BuildMedicalFloor(Transform root)
        {
            Transform floor = Group("PISO 2 - AREA MEDICA", root);
            float y = FloorHeight * 2f;
            BuildFloorPlate(floor, y, "Vinyl");
            BuildShell(floor, y, false, false);
            BuildStandardPlan(floor, y,
                new[] { "Quirofano A", "Quirofano B", "Recuperacion", "Consultorio 1", "Consultorio 2" },
                new[] { "Esterilizacion", "Deposito clinico", "Radiologia", "Cuarto limpieza", "Escalera piso 2" }, false);
            BuildStairConnection(floor, y, "Conexion piso 2 - piso 3");
            AddOperatingTheatre(floor, y, new Vector3(-18f, y, -25f), "A");
            AddOperatingTheatre(floor, y, new Vector3(-18f, y, -13f), "B");
            AddRecovery(floor, y, new Vector3(-18f, y, -1f));
            AddLaboratory(floor, y, new Vector3(11f, y, -25f));
        }

        private static void BuildAdministrationFloor(Transform root)
        {
            Transform floor = Group("PISO 3 - ADMINISTRACION", root);
            float y = FloorHeight * 3f;
            BuildFloorPlate(floor, y, "Vinyl");
            BuildShell(floor, y, false, false);
            BuildStandardPlan(floor, y,
                new[] { "Oficina del director", "Administracion", "Sala de reuniones", "Archivos", "Sala restringida" },
                new[] { "Recursos humanos", "Contabilidad", "Oficinas", "Servidor", "Llegada escalera" }, false);
            AddStairArrivalGuardrail(floor, y);
            AddAdministrationFurniture(floor, y);
        }

        private static void BuildFloorPlate(Transform parent, float y, string material)
        {
            // Three slabs surround exactly the same 12 x 18 m vertical void on every accessible level.
            Cube("Losa oeste", new Vector3(-7f, y, 0f), new Vector3(50f, .26f, 76f), material, parent);
            Cube("Losa este frontal", new Vector3(24f, y, -10.5f), new Vector3(12f, .26f, 55f), material, parent);
            Cube("Losa este posterior", new Vector3(24f, y, 36.5f), new Vector3(12f, .26f, 3f), material, parent);
        }

        private static void BuildShell(Transform parent, float y, bool basement, bool hasMainDoor)
        {
            string wall = basement ? "Basement" : "Wall";
            Cube("Muro exterior oeste", new Vector3(-HalfWidth, y + 2.25f, 0f), new Vector3(.36f, 4.5f, 76f), wall, parent);
            Cube("Muro exterior este", new Vector3(HalfWidth, y + 2.25f, 0f), new Vector3(.36f, 4.5f, 76f), wall, parent);
            Cube("Muro exterior posterior", new Vector3(0f, y + 2.25f, HalfLength), new Vector3(64f, 4.5f, .36f), wall, parent);
            if (hasMainDoor)
            {
                Cube("Fachada oeste", new Vector3(-22f, y + 2.25f, -HalfLength), new Vector3(20f, 4.5f, .36f), wall, parent);
                Cube("Fachada este", new Vector3(22f, y + 2.25f, -HalfLength), new Vector3(20f, 4.5f, .36f), wall, parent);
            }
            else Cube("Fachada", new Vector3(0f, y + 2.25f, -HalfLength), new Vector3(64f, 4.5f, .36f), wall, parent);
            if (!basement) AddExteriorWindows(parent, y);
        }

        private static void AddExteriorWindows(Transform parent, float y)
        {
            for (int x = -27; x <= 27; x += 9)
            {
                Cube("Ventana fachada", new Vector3(x, y + 2.5f, -38.22f), new Vector3(5.8f, 1.55f, .05f), "Glass", parent, false);
                Cube("Ventana posterior", new Vector3(x, y + 2.5f, 38.22f), new Vector3(5.8f, 1.55f, .05f), "Glass", parent, false);
            }
            for (int z = -30; z <= 30; z += 10)
            {
                Cube("Ventana lateral", new Vector3(-32.22f, y + 2.5f, z), new Vector3(.05f, 1.55f, 6f), "Glass", parent, false);
                Cube("Ventana lateral", new Vector3(32.22f, y + 2.5f, z), new Vector3(.05f, 1.55f, 6f), "Glass", parent, false);
            }
        }

        private static void BuildStandardPlan(Transform parent, float y, string[] leftNames, string[] rightNames, bool basement)
        {
            Transform plan = Group("Pasillos y habitaciones", parent);
            string wall = basement ? "Basement" : "Wall";
            for (int i = 0; i < RoomZ.Length; i++)
            {
                DoorWall(plan, y, -4f, RoomZ[i], leftNames[i], -1, wall, basement);
                DoorWall(plan, y, 4f, RoomZ[i], rightNames[i], 1, wall, basement);
                Label(leftNames[i], new Vector3(-5.4f, y + 2.85f, RoomZ[i]), Quaternion.Euler(0f, 90f, 0f), basement ? "Red" : "Blue", plan, .31f);
                Label(rightNames[i], new Vector3(5.4f, y + 2.85f, RoomZ[i]), Quaternion.Euler(0f, -90f, 0f), basement ? "Red" : "Blue", plan, .31f);
            }
            float[] borders = { -31f, -19f, -7f, 5f, 17f, 33f };
            foreach (float z in borders)
            {
                Cube("Division izquierda", new Vector3(-18f, y + 2.25f, z), new Vector3(28f, 4.5f, .18f), wall, plan);
                // The right rooms end at the stair core; no wall crosses the 18..30m stair opening.
                Cube("Division derecha", new Vector3(11f, y + 2.25f, z), new Vector3(14f, 4.5f, .18f), wall, plan);
            }
            AddCorridorDetails(plan, y, basement);
        }

        private static void DoorWall(Transform parent, float y, float x, float z, string name, int direction, string wall, bool basement)
        {
            const float roomDepth = 12f;
            const float doorWidth = 1.7f;
            float sideLength = (roomDepth - doorWidth) * .5f;
            Cube("Muro puerta " + name, new Vector3(x, y + 2.25f, z - doorWidth * .5f - sideLength * .5f), new Vector3(.22f, 4.5f, sideLength), wall, parent);
            Cube("Muro puerta " + name, new Vector3(x, y + 2.25f, z + doorWidth * .5f + sideLength * .5f), new Vector3(.22f, 4.5f, sideLength), wall, parent);
            Cube("Dintel " + name, new Vector3(x, y + 3.72f, z), new Vector3(.22f, 1.55f, doorWidth), wall, parent);
            Door(name, new Vector3(x, y + .1f, z - .85f), direction, basement ? "Basement" : "Wood", parent);
        }

        private static void BuildGroundRooms(Transform parent)
        {
            Transform rooms = Group("Servicios planta baja", parent);
            // The main lobby remains entirely open from the entrance to z = -7.
            Cube("Muro laboratorio", new Vector3(-18f, 2.25f, -6.5f), new Vector3(28f, 4.5f, .2f), "Wall", rooms);
            Cube("Muro seguridad", new Vector3(11f, 2.25f, -6.5f), new Vector3(14f, 4.5f, .2f), "Wall", rooms);
            DoorWall(rooms, 0f, -4f, 8f, "Laboratorio", -1, "Wall", false);
            DoorWall(rooms, 0f, 4f, 8f, "Seguridad Mateo", 1, "Wall", false);
            DoorWall(rooms, 0f, -4f, 25f, "Emergencias", -1, "Wall", false);
            DoorWall(rooms, 0f, 4f, 25f, "Escalera planta baja", 1, "Wall", false);
            Cube("Division laboratorio", new Vector3(-18f, 2.25f, 17f), new Vector3(28f, 4.5f, .18f), "Wall", rooms);
            Cube("Division este", new Vector3(11f, 2.25f, 17f), new Vector3(14f, 4.5f, .18f), "Wall", rooms);
            Label("LABORATORIO", new Vector3(-5.3f, 2.8f, 8f), Quaternion.Euler(0f, 90f, 0f), "Blue", rooms, .34f);
            Label("SEGURIDAD", new Vector3(5.3f, 2.8f, 8f), Quaternion.Euler(0f, -90f, 0f), "Blue", rooms, .34f);
        }

        private static void BuildLobbyArchitecture(Transform parent)
        {
            Transform lobby = Group("Gran recepcion explorable", parent);
            for (int x = -18; x <= 18; x += 9)
            {
                Cube("Columna lobby", new Vector3(x, 2.25f, -19f), new Vector3(.55f, 4.5f, .55f), "Wall", lobby);
                Cube("Lampara techo lobby", new Vector3(x, 4.25f, -17f), new Vector3(3.6f, .1f, 1.25f), "Warm", lobby, false);
            }
            Cube("Techo suspendido lobby", new Vector3(0f, 4.3f, -20f), new Vector3(39f, .18f, 24f), "Ceiling", lobby);
            Cube("Pared acento recepcion", new Vector3(0f, 2.2f, -6.7f), new Vector3(12f, 4.2f, .18f), "WoodLight", lobby);
            Label("HOSPITAL SANTA LUCIA", new Vector3(0f, 3.25f, -6.9f), Quaternion.Euler(0f, 180f, 0f), "Blue", lobby, .63f);
        }

        // Two parallel flights and an intermediate landing fit inside the permanent rectangular void.
        private static void BuildStairConnection(Transform parent, float baseY, string name)
        {
            Transform stairs = Group(name + " - HUECO 12x18", parent);
            const int stepsPerFlight = 10;
            float rise = (FloorHeight * .5f) / stepsPerFlight;
            const float run = .68f;
            for (int i = 0; i < stepsPerFlight; i++)
            {
                float h = (i + 1) * rise;
                Cube("Tramo inferior " + (i + 1), new Vector3(21.2f, baseY + h * .5f, 18.35f + i * run), new Vector3(3.15f, h, run + .025f), "Steel", stairs);
            }
            // Solid landing at half height joins both flights and prevents any jump/gap in traversal.
            Cube("Descanso intermedio", new Vector3(24f, baseY + FloorHeight * .25f, 27.7f), new Vector3(12f, FloorHeight * .5f, 6.6f), "Steel", stairs);
            for (int i = 0; i < stepsPerFlight; i++)
            {
                float h = FloorHeight * .5f + (i + 1) * rise;
                Cube("Tramo superior " + (i + 1), new Vector3(26.8f, baseY + h * .5f, 31.05f - i * run), new Vector3(3.15f, h, run + .025f), "Steel", stairs);
            }
            // This upper bridge is flush with the next floor slab and reaches both the corridor and the next flight.
            Cube("Descanso llegada", new Vector3(24f, baseY + FloorHeight, 20.9f), new Vector3(12f, .28f, 8.2f), "Steel", stairs);
            AddStairRailings(stairs, baseY);
            string levelLabel = baseY < 0f ? "B1" : "P" + (int)(baseY / FloorHeight);
            Label("ESCALERA - " + levelLabel, new Vector3(17.6f, baseY + 2.5f, 25f), Quaternion.Euler(0f, 90f, 0f), "Warm", stairs, .3f);
        }

        private static void AddStairRailings(Transform parent, float y)
        {
            for (int z = 18; z <= 32; z += 2)
            {
                Cube("Poste baranda", new Vector3(19.55f, y + 1.1f, z), new Vector3(.06f, 2.2f, .06f), "Steel", parent, false);
                Cube("Poste baranda", new Vector3(28.45f, y + 3.3f, z), new Vector3(.06f, 2.2f, .06f), "Steel", parent, false);
            }
            Cube("Pasamanos inferior", new Vector3(19.55f, y + 2.05f, 21.5f), new Vector3(.08f, .08f, 7.2f), "BlueLight", parent, false);
            Cube("Pasamanos superior", new Vector3(28.45f, y + 4.3f, 28f), new Vector3(.08f, .08f, 7.2f), "BlueLight", parent, false);
        }

        private static void AddStairArrivalGuardrail(Transform parent, float y)
        {
            Transform rail = Group("Proteccion llegada escalera", parent);
            Cube("Baranda abertura", new Vector3(18.2f, y + 1.15f, 26f), new Vector3(.08f, 2.1f, 16f), "Steel", rail, false);
            for (int z = 19; z < 34; z += 2) Cube("Poste", new Vector3(18.2f, y + 1.1f, z), new Vector3(.06f, 2.2f, .06f), "Steel", rail, false);
        }

        private static void AddReception(Transform parent)
        {
            Transform set = Group("Mostrador profesional de recepcion", parent);
            Cube("Mostrador frontal", new Vector3(0f, .8f, -13f), new Vector3(16f, 1.6f, 1.15f), "WoodLight", set);
            Cube("Superficie mostrador", new Vector3(0f, 1.68f, -13f), new Vector3(16.4f, .16f, 1.38f), "Wall", set);
            Cube("Ala mostrador izquierda", new Vector3(-7.55f, .8f, -10.7f), new Vector3(.9f, 1.6f, 4.8f), "WoodLight", set);
            Cube("Ala mostrador derecha", new Vector3(7.55f, .8f, -10.7f), new Vector3(.9f, 1.6f, 4.8f), "WoodLight", set);
            for (int i = -2; i <= 2; i++)
            {
                Cube("Monitor recepcion", new Vector3(i * 2.5f, 2.2f, -12.65f), new Vector3(1.5f, .92f, .1f), "Screen", set, false);
                Cube("Base monitor", new Vector3(i * 2.5f, 1.78f, -12.45f), new Vector3(.12f, .35f, .12f), "Steel", set, false);
            }
            Label("RECEPCION", new Vector3(0f, 1.85f, -13.62f), Quaternion.Euler(0f, 180f, 0f), "Blue", set, .45f);
            for (int i = -3; i <= 3; i += 2) QueuePost(set, new Vector3(i, 0f, -17f));
        }

        private static void AddWaitingRoom(Transform parent)
        {
            Transform waiting = Group("Sala de espera", parent);
            for (int row = 0; row < 2; row++)
                for (int seat = 0; seat < 5; seat++)
                    BenchSeat(waiting, new Vector3(-20f + seat * 2.1f, .55f, -25f + row * 4.2f), 90f);
            for (int row = 0; row < 2; row++)
                for (int seat = 0; seat < 4; seat++)
                    BenchSeat(waiting, new Vector3(14f + seat * 2.1f, .55f, -25f + row * 4.2f), 90f);
            Cube("Maquina agua", new Vector3(-23f, 1f, -11f), new Vector3(.85f, 2f, .85f), "BlueLight", waiting);
            Cube("Macetero lobby", new Vector3(23f, .65f, -12f), new Vector3(1.5f, 1.3f, 1.5f), "Wood", waiting);
            Sphere("Planta", new Vector3(23f, 2f, -12f), new Vector3(2.2f, 2.6f, 2.2f), "Green", waiting, false);
        }

        private static void AddSecurityOffice(Transform parent)
        {
            Transform office = Group("Oficina de seguridad de Mateo - V2", parent);
            Cube("Escritorio seguridad", new Vector3(10.5f, .8f, 6.2f), new Vector3(5.8f, 1.5f, 2.2f), "Wood", office);
            for (int i = 0; i < 4; i++)
            {
                Cube("Monitor CCTV " + (i + 1), new Vector3(8.4f + i * 1.45f, 2.05f, 5.15f), new Vector3(1.12f, .76f, .1f), "Screen", office, false);
                Cube("Soporte monitor", new Vector3(8.4f + i * 1.45f, 1.65f, 5.28f), new Vector3(.1f, .38f, .1f), "Steel", office, false);
            }
            Chair(office, new Vector3(10.5f, .48f, 8.3f), 180f);
            Cube("Rack radio", new Vector3(15.8f, 1.45f, 12f), new Vector3(2.2f, 2.8f, .55f), "Black", office);
            for (int i = 0; i < 5; i++) Cube("Indicador radio", new Vector3(15.8f, 1.1f + i * .35f, 11.7f), new Vector3(1.35f, .12f, .05f), "Warm", office, false);
            Cube("Panel electrico", new Vector3(17.75f, 1.7f, 5f), new Vector3(.15f, 2.7f, 2.3f), "Steel", office);
            Cube("Armario llaves", new Vector3(17.74f, 2.1f, 10.3f), new Vector3(.15f, 1.7f, 1.8f), "WoodLight", office);
            Cube("Tablero tareas", new Vector3(4.25f, 2.2f, 11f), new Vector3(.12f, 1.8f, 3.4f), "Wall", office);
            Label("RONDAS / CAMARAS", new Vector3(4.1f, 2.45f, 11f), Quaternion.Euler(0f, -90f, 0f), "Red", office, .22f);
        }

        private static void AddPatientRoom(Transform parent, float y, Vector3 origin, bool lucia, int number)
        {
            Transform room = Group("Mobiliario habitacion " + number, parent);
            Vector3 bed = origin + new Vector3(-3f, .66f, 1f);
            HospitalBed(room, bed, y);
            Cube("Mesa paciente", origin + new Vector3(3.6f, .75f, -2.6f), new Vector3(1.25f, 1.15f, .9f), "WoodLight", room);
            Chair(room, origin + new Vector3(6f, .48f, -2.5f), 90f);
            Cube("Sillon visita", origin + new Vector3(7f, .6f, 3.5f), new Vector3(1.45f, 1.15f, 1.35f), "Blue", room);
            Cube("Armario clinico", origin + new Vector3(-9.2f, 1.45f, -3.7f), new Vector3(1.7f, 2.8f, 2f), "WoodLight", room);
            Cube("Monitor pared", origin + new Vector3(8.8f, 2.4f, 2f), new Vector3(.12f, 1.2f, 1.8f), "Screen", room, false);
            if (lucia)
            {
                Cube("Monitor vital Lucia", origin + new Vector3(.3f, 1.75f, 1.8f), new Vector3(1.1f, 1.35f, .12f), "Screen", room, false);
                Cube("Bomba infusion Lucia", origin + new Vector3(-.5f, 1.25f, 1.6f), new Vector3(.45f, 1.9f, .45f), "Steel", room);
                Label("203 - LUCIA", origin + new Vector3(9.7f, 3.1f, 0f), Quaternion.Euler(0f, -90f, 0f), "Red", room, .36f);
            }
        }

        private static void HospitalBed(Transform parent, Vector3 position, float floorY)
        {
            Cube("Cama hospitalaria", position, new Vector3(2.25f, .8f, 4.15f), "Steel", parent);
            Cube("Colchon", position + new Vector3(0f, .47f, 0f), new Vector3(2.03f, .24f, 3.85f), "Ceiling", parent);
            Cube("Almohada", position + new Vector3(0f, .65f, 1.35f), new Vector3(1.75f, .24f, .62f), "Wall", parent);
            Cube("Cabecera", position + new Vector3(0f, 1.15f, 1.86f), new Vector3(2.25f, 1.35f, .12f), "Blue", parent);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2) Cylinder("Rueda cama", position + new Vector3(x * .9f, -.52f, z * 1.65f), new Vector3(.28f, .12f, .28f), "Black", parent, false);
        }

        private static void AddNurseStation(Transform parent, float y)
        {
            Transform station = Group("Estacion de enfermeria equipada", parent);
            Cube("Mostrador enfermeria", new Vector3(0f, y + .85f, -13f), new Vector3(6.4f, 1.55f, 1.2f), "Blue", station);
            Cube("Encimera enfermeria", new Vector3(0f, y + 1.7f, -13f), new Vector3(6.7f, .14f, 1.4f), "Wall", station);
            for (int i = 0; i < 3; i++) Cube("Pantalla enfermeria", new Vector3(-2f + i * 2f, y + 2.15f, -12.35f), new Vector3(1.25f, .8f, .1f), "Screen", station, false);
            Cube("Carro medicacion", new Vector3(4.2f, y + .7f, -8f), new Vector3(1.25f, 1.35f, 1.4f), "Steel", station);
        }

        private static void AddLaboratory(Transform parent, float y, Vector3 origin)
        {
            Transform lab = Group("Laboratorio equipado", parent);
            Cube("Meson laboratorio", origin + new Vector3(0f, .85f, -3.7f), new Vector3(12f, 1.55f, 1.3f), "WoodLight", lab);
            Cube("Encimera laboratorio", origin + new Vector3(0f, 1.7f, -3.7f), new Vector3(12.3f, .14f, 1.55f), "Steel", lab);
            for (int i = -4; i <= 4; i += 2)
            {
                Cube("Analizador", origin + new Vector3(i, 2.15f, -3.7f), new Vector3(1.25f, .75f, .8f), "Ceiling", lab);
                Cube("Pantalla analizador", origin + new Vector3(i, 2.35f, -4.15f), new Vector3(.65f, .42f, .06f), "Screen", lab, false);
            }
            Cube("Isla laboratorio", origin + new Vector3(0f, .85f, 2.3f), new Vector3(5.5f, 1.55f, 1.4f), "WoodLight", lab);
            Cube("Refrigerador muestras", origin + new Vector3(-9.2f, 1.5f, 2.5f), new Vector3(1.5f, 2.9f, 1.7f), "Steel", lab);
            Cube("Lavamanos", origin + new Vector3(7.5f, 1.05f, 2.7f), new Vector3(2.1f, 1.9f, 1.5f), "Steel", lab);
        }

        private static void AddEmergencyBay(Transform parent, Vector3 origin)
        {
            Transform bay = Group("Emergencias", parent);
            HospitalBed(bay, origin + new Vector3(-3f, .66f, -2f), 0f);
            HospitalBed(bay, origin + new Vector3(4f, .66f, -2f), 0f);
            MedicalCart(bay, origin + new Vector3(0f, .7f, 4f));
            Cube("Cortina separadora", origin + new Vector3(0f, 2.2f, -1.5f), new Vector3(.12f, 3.4f, 8f), "BlueLight", bay, false);
        }

        private static void AddOperatingTheatre(Transform parent, float y, Vector3 origin, string letter)
        {
            Transform room = Group("Quirofano " + letter + " equipado", parent);
            Cube("Mesa operaciones", origin + new Vector3(0f, .9f, 0f), new Vector3(2.6f, 1.3f, 5.1f), "Steel", room);
            Cube("Colchon quirurgico", origin + new Vector3(0f, 1.55f, 0f), new Vector3(2.35f, .16f, 4.75f), "Blue", room);
            Cylinder("Lampara cirugia", origin + new Vector3(0f, 3.95f, 0f), new Vector3(2.4f, .14f, 2.4f), "Ceiling", room, false);
            Cube("Brazo lampara", origin + new Vector3(0f, 4.1f, 0f), new Vector3(.18f, 1.2f, .18f), "Steel", room, false);
            Cube("Monitor anestesia", origin + new Vector3(4f, 1.9f, 1f), new Vector3(1.25f, 1.35f, .12f), "Screen", room, false);
            MedicalCart(room, origin + new Vector3(-4.5f, .7f, 2.5f));
            Cube("Lavamanos quirurgico", origin + new Vector3(8.5f, 1.1f, -2.8f), new Vector3(2.3f, 2f, 1.2f), "Steel", room);
        }

        private static void AddRecovery(Transform parent, float y, Vector3 origin)
        {
            Transform recovery = Group("Sala recuperacion", parent);
            for (int i = 0; i < 3; i++)
            {
                HospitalBed(recovery, origin + new Vector3(-6f + i * 5.5f, .66f, 0f), y);
                Cube("Separador recuperacion", origin + new Vector3(-3.3f + i * 5.5f, y + 2f, 0f), new Vector3(.1f, 3.2f, 7f), "BlueLight", recovery, false);
            }
        }

        private static void AddMorgue(Transform parent, float y, Vector3 origin)
        {
            Transform morgue = Group("Morgue detallada", parent);
            for (int i = 0; i < 3; i++)
            {
                Vector3 drawer = origin + new Vector3(-6f + i * 5f, 1.3f, 0f);
                Cube("Camara morgue", drawer, new Vector3(4.2f, 2.5f, 7f), "Steel", morgue);
                Cube("Manija camara", drawer + new Vector3(0f, 0f, -3.55f), new Vector3(1.3f, .18f, .12f), "Black", morgue, false);
            }
            Cube("Mesa autopsia", origin + new Vector3(0f, .95f, 5.8f), new Vector3(3f, 1.4f, 5.4f), "Steel", morgue);
            Cube("Lampara morgue", origin + new Vector3(0f, 4f, 5.8f), new Vector3(2.6f, .14f, 2.6f), "Ceiling", morgue, false);
            MedicalCart(morgue, origin + new Vector3(8f, .7f, 5f));
        }

        private static void AddAbandonedLab(Transform parent, float y, Vector3 origin)
        {
            Transform lab = Group("Laboratorio abandonado", parent);
            Cube("Mesa oxidada", origin + new Vector3(0f, .8f, 0f), new Vector3(8f, 1.45f, 2f), "Steel", lab);
            for (int i = 0; i < 4; i++) Cube("Caja archivo", origin + new Vector3(-6f + i * 3.6f, .55f, 4f), new Vector3(2.2f, 1f, 1.5f), "Wood", lab);
            Cube("Biombos abandonados", origin + new Vector3(7.2f, 2f, -1f), new Vector3(.16f, 3.4f, 6f), "Blue", lab);
            Cube("Camilla cubierta", origin + new Vector3(-4f, .85f, -4f), new Vector3(2.3f, 1.3f, 4.2f), "Green", lab);
        }

        private static void AddGenerators(Transform parent, float y, Vector3 origin)
        {
            Transform generators = Group("Cuarto generadores", parent);
            for (int i = 0; i < 3; i++)
            {
                Cube("Generador " + (i + 1), origin + new Vector3(-4.6f + i * 4.6f, 1.2f, 0f), new Vector3(3.5f, 2.2f, 3.2f), "Red", generators);
                Cylinder("Ventilador generador", origin + new Vector3(-4.6f + i * 4.6f, 1.2f, -1.65f), new Vector3(.75f, .08f, .75f), "Black", generators, false);
            }
        }

        private static void AddArchiveShelves(Transform parent, float y, Vector3 origin)
        {
            Transform archive = Group("Archivos secretos", parent);
            for (int row = 0; row < 3; row++)
                for (int shelf = 0; shelf < 3; shelf++)
                    Cube("Estanteria archivo", origin + new Vector3(-7f + shelf * 6f, 1.8f, -3f + row * 3f), new Vector3(4.2f, 3.5f, .55f), "Wood", archive);
        }

        private static void AddAdministrationFurniture(Transform parent, float y)
        {
            Transform admin = Group("Mobiliario administracion", parent);
            Desk(admin, new Vector3(-18f, y + .8f, -25f), 0f, "Escritorio director");
            Chair(admin, new Vector3(-18f, y + .5f, -22.5f), 180f);
            Cube("Biblioteca director", new Vector3(-27f, y + 1.7f, -20f), new Vector3(2f, 3.2f, 7f), "Wood", admin);
            Cube("Mesa reuniones", new Vector3(-18f, y + .8f, -1f), new Vector3(10f, 1.35f, 3.8f), "WoodLight", admin);
            for (int i = 0; i < 8; i++) Chair(admin, new Vector3(-22f + (i % 4) * 2.7f, y + .5f, -4f + (i / 4) * 6f), i < 4 ? 0f : 180f);
            Cube("Archivador", new Vector3(-18f, y + 1.5f, 25f), new Vector3(11f, 2.8f, 1.2f), "Steel", admin);
        }

        private static void AddCorridorDetails(Transform parent, float y, bool basement)
        {
            for (int z = -28; z <= 28; z += 8)
            {
                Cube("Lampara pasillo", new Vector3(0f, y + 4.18f, z), new Vector3(2.6f, .08f, .75f), basement ? "Red" : "Warm", parent, false);
                Cube("Protector pared", new Vector3(-3.82f, y + 1.25f, z), new Vector3(.08f, .32f, 5.5f), "BlueLight", parent, false);
                Cube("Protector pared", new Vector3(3.82f, y + 1.25f, z), new Vector3(.08f, .32f, 5.5f), "BlueLight", parent, false);
            }
        }

        private static void BuildRoof(Transform root)
        {
            Transform roof = Group("CUBIERTA TECNICA", root);
            float y = FloorHeight * 4f;
            Cube("Losa cubierta", new Vector3(0f, y, 0f), new Vector3(64.5f, .3f, 76.5f), "Wall", roof);
            for (int x = -20; x <= 20; x += 10)
            {
                Cube("Equipo HVAC", new Vector3(x, y + .9f, 15f), new Vector3(6f, 1.5f, 4f), "Steel", roof);
                Cylinder("Ventilador HVAC", new Vector3(x, y + 1.7f, 15f), new Vector3(1.25f, .1f, 1.25f), "Black", roof, false);
            }
        }

        private static void BuildFacadeAndExterior(Transform root)
        {
            Transform exterior = Group("FACHADA, CRISTALES Y ESTACIONAMIENTO", root);
            // Curved, multi-panel glazed main volume; it is decorative and has no collider over the true entrance.
            for (int i = -6; i <= 6; i++)
            {
                float x = i * 1.85f;
                float z = -39.3f - Mathf.Cos(i * .24f) * 1.25f;
                GameObject panel = Cube("Panel curvo vidrio", new Vector3(x, 2.6f, z), new Vector3(1.78f, 4.8f, .07f), "Glass", exterior, false);
                panel.transform.rotation = Quaternion.Euler(0f, -i * 6.2f, 0f);
            }
            Cube("Marquesina entrada", new Vector3(0f, 5.15f, -42f), new Vector3(27f, .38f, 7f), "Ceiling", exterior);
            Cube("Franja marquesina", new Vector3(0f, 4.85f, -44.9f), new Vector3(27f, .5f, .22f), "Blue", exterior);
            for (int x = -11; x <= 11; x += 11) Cube("Columna entrada", new Vector3(x, 2.35f, -42f), new Vector3(.42f, 4.7f, .42f), "WoodLight", exterior);
            Label("HOSPITAL SANTA LUCIA", new Vector3(0f, 5.5f, -45f), Quaternion.Euler(0f, 0f, 0f), "Blue", exterior, .92f);
            Cube("Rampa entrada", new Vector3(0f, .08f, -42.5f), new Vector3(10f, .16f, 7.8f), "Ceiling", exterior);
            Cube("Estacionamiento", new Vector3(-48f, 0f, -18f), new Vector3(35f, .17f, 37f), "Road", exterior);
            for (int z = -32; z <= -5; z += 5)
                Cube("Linea estacionamiento", new Vector3(-48f, .1f, z), new Vector3(30f, .035f, .12f), "Ceiling", exterior, false);
            for (int i = 0; i < 8; i++) Tree(exterior, new Vector3(-42f + i * 12f, 0f, -46f));
            Cube("Cubierta ambulancias", new Vector3(44f, 5f, 18f), new Vector3(27f, .35f, 13f), "Ceiling", exterior);
            for (int i = 0; i < 4; i++) Cube("Columna ambulancias", new Vector3(33f + (i % 2) * 22f, 2.4f, 12f + (i / 2) * 12f), new Vector3(.4f, 4.8f, .4f), "WoodLight", exterior);
            Ambulance(exterior, new Vector3(44f, .95f, 12f));
        }

        private static void BuildLighting(Transform root)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.045f, .06f, .085f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.025f, .032f, .05f);
            RenderSettings.fogDensity = .005f;
            Transform lights = Group("ILUMINACION OPTIMIZADA", root);
            Light moon = new GameObject("Luz nocturna").AddComponent<Light>();
            moon.transform.SetParent(lights);
            moon.type = LightType.Directional;
            moon.color = new Color(.32f, .45f, .7f);
            moon.intensity = .52f;
            moon.transform.rotation = Quaternion.Euler(35f, -32f, 0f);
            for (int level = -1; level <= 3; level++)
            {
                float y = level * FloorHeight + 3.8f;
                Color color = level < 0 ? new Color(.48f, .09f, .06f) : new Color(.68f, .8f, 1f);
                PointLight(lights, "Luz corredor " + level, new Vector3(0f, y, -15f), color, 12f, 2.1f);
                PointLight(lights, "Luz corredor posterior " + level, new Vector3(0f, y, 12f), color, 12f, 2.1f);
            }
            PointLight(lights, "Luz recepcion", new Vector3(0f, 4f, -22f), new Color(1f, .76f, .5f), 20f, 4f);
            PointLight(lights, "Luz fachada", new Vector3(0f, 6f, -43f), new Color(.45f, .65f, 1f), 24f, 3.2f);
            PointLight(lights, "Luz ambulancias", new Vector3(44f, 5.3f, 18f), new Color(.56f, .75f, 1f), 18f, 3f);
        }

        private static void CreatePlayer(Transform root)
        {
            GameObject player = new GameObject("Mateo - Jugador FPS V2");
            player.transform.SetParent(root);
            player.transform.position = new Vector3(0f, .35f, -32f);
            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = .32f;
            controller.center = new Vector3(0f, .9f, 0f);
            controller.stepOffset = .35f;
            controller.slopeLimit = 55f;
            HospitalFirstPersonController fps = player.AddComponent<HospitalFirstPersonController>();
            GameObject cameraObject = new GameObject("Camara Mateo");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(player.transform);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = .03f;
            camera.farClipPlane = 190f;
            camera.fieldOfView = 72f;
            cameraObject.AddComponent<AudioListener>();
            SerializedObject serialized = new SerializedObject(fps);
            serialized.FindProperty("cameraPivot").objectReferenceValue = cameraObject.transform;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Door(string name, Vector3 hinge, int direction, string material, Transform parent)
        {
            GameObject pivot = new GameObject("Puerta interactiva - " + name);
            pivot.transform.SetParent(parent);
            pivot.transform.position = hinge;
            pivot.transform.rotation = Quaternion.Euler(0f, direction > 0 ? 0f : 180f, 0f);
            pivot.AddComponent<HospitalDoor>();
            GameObject leaf = Cube("Hoja", Vector3.zero, new Vector3(.14f, 2.7f, 1.6f), material, pivot.transform);
            leaf.transform.localPosition = new Vector3(0f, 1.35f, .8f);
        }

        private static void MedicalCart(Transform parent, Vector3 position)
        {
            Cube("Carro medico", position, new Vector3(1.3f, 1.4f, 1.75f), "Steel", parent);
            Cube("Bandeja carro", position + new Vector3(0f, .8f, 0f), new Vector3(1.5f, .12f, 1.9f), "Ceiling", parent);
        }

        private static void BenchSeat(Transform parent, Vector3 position, float rotation)
        {
            GameObject seat = Cube("Asiento sala espera", position, new Vector3(1.65f, .7f, .7f), "Steel", parent);
            seat.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
            GameObject back = Cube("Respaldo asiento", position + new Vector3(0f, .55f, .27f), new Vector3(1.65f, .65f, .1f), "Blue", parent);
            back.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
        }

        private static void QueuePost(Transform parent, Vector3 position)
        {
            Cylinder("Poste fila", position + new Vector3(0f, .55f, 0f), new Vector3(.12f, 1.1f, .12f), "Steel", parent, false);
            Cylinder("Base fila", position + new Vector3(0f, .05f, 0f), new Vector3(.36f, .1f, .36f), "Steel", parent, false);
        }

        private static void Desk(Transform parent, Vector3 position, float rotation, string name)
        {
            GameObject desk = Cube(name, position, new Vector3(3.6f, 1.35f, 1.65f), "WoodLight", parent);
            desk.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
        }

        private static void Chair(Transform parent, Vector3 position, float rotation)
        {
            GameObject chair = Cube("Silla", position, new Vector3(.95f, .95f, .95f), "Black", parent);
            chair.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
        }

        private static void Tree(Transform parent, Vector3 position)
        {
            Cube("Tronco", position + Vector3.up * 1.7f, new Vector3(.32f, 3.4f, .32f), "Wood", parent);
            Sphere("Copa arbol", position + Vector3.up * 4.2f, new Vector3(2.8f, 3.3f, 2.8f), "Green", parent, false);
        }

        private static void Ambulance(Transform parent, Vector3 position)
        {
            Transform ambulance = Group("Ambulancia", parent);
            Cube("Carroceria", position, new Vector3(3.3f, 1.9f, 6.6f), "Ceiling", ambulance);
            Cube("Cabina", position + new Vector3(0f, 1.35f, -2.1f), new Vector3(3.2f, 1.2f, 2.1f), "Ceiling", ambulance);
            Cube("Franja roja", position + new Vector3(0f, .95f, -3.35f), new Vector3(3.4f, .35f, .08f), "Red", ambulance, false);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -2; z <= 2; z += 4) Cylinder("Rueda", position + new Vector3(x * 1.7f, -.7f, z), new Vector3(.52f, .14f, .52f), "Black", ambulance, false);
        }

        private static void PointLight(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            Light light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        private static Transform Group(string name, Transform parent)
        {
            GameObject obj = new GameObject(name);
            if (parent != null) obj.transform.SetParent(parent);
            return obj.transform;
        }

        private static GameObject Cube(string name, Vector3 position, Vector3 size, string material, Transform parent, bool collider = true)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.transform.localScale = size;
            if (!collider) Object.DestroyImmediate(obj.GetComponent<Collider>());
            Apply(obj, material);
            return obj;
        }

        private static void Sphere(string name, Vector3 position, Vector3 size, string material, Transform parent, bool collider)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = name;
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.transform.localScale = size;
            if (!collider) Object.DestroyImmediate(obj.GetComponent<Collider>());
            Apply(obj, material);
        }

        private static void Cylinder(string name, Vector3 position, Vector3 size, string material, Transform parent, bool collider)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.transform.localScale = size;
            if (!collider) Object.DestroyImmediate(obj.GetComponent<Collider>());
            Apply(obj, material);
        }

        private static void Apply(GameObject obj, string material)
        {
            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = Mats[material];
        }

        private static void Label(string text, Vector3 position, Quaternion rotation, string material, Transform parent, float size)
        {
            GameObject obj = new GameObject("Rotulo - " + text);
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.transform.rotation = rotation;
            TextMesh mesh = obj.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.characterSize = size;
            mesh.fontSize = 38;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = Mats[material].color;
            obj.GetComponent<MeshRenderer>().sharedMaterial = Mats[material];
        }
    }
}
