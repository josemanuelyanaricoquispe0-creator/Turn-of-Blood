using System.Collections.Generic;
using TurnOfBlood;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TurnOfBlood.Editor
{
    /// <summary>Builds a complete, deliberately low-poly playable hospital using only Unity primitives.</summary>
    public static class HospitalPrototypeGenerator
    {
        private const float FloorHeight = 4.2f;
        private const float BuildingHalfWidth = 29f;
        private const float BuildingHalfLength = 35f;
        private const float CorridorHalfWidth = 3.1f;
        private static readonly float[] RoomCenters = { -25f, -15f, -5f, 5f, 15f, 25f };
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Tools/Turn Of Blood/Generar Hospital 3D", false, 20)]
        public static void GenerateHospital()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Materials.Clear();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Hospital_Prototype_3D";

            CreateMaterials();
            GameObject root = new GameObject("TURN OF BLOOD - Hospital San Gabriel (Ficticio)");
            BuildEnvironment(root.transform);
            BuildBasement(root.transform);
            BuildGroundFloor(root.transform);
            BuildPatientFloor(root.transform, 1, new[] { "Habitacion 201", "Habitacion 202", "Habitacion 203 - LUCIA", "Habitacion 204", "Habitacion 205", "Habitacion 206" },
                new[] { "Estacion de enfermeria", "Banos", "Suministros", "Sala de visitas", "Aislamiento", "Escaleras" });
            BuildMedicalFloor(root.transform);
            BuildAdministrationFloor(root.transform);
            BuildRoof(root.transform);
            BuildExterior(root.transform);
            CreateLighting(root.transform);
            CreatePlayer(root.transform);

            string directory = "Assets/TurnOfBlood/Scenes";
            if (!AssetDatabase.IsValidFolder("Assets/TurnOfBlood")) AssetDatabase.CreateFolder("Assets", "TurnOfBlood");
            if (!AssetDatabase.IsValidFolder(directory)) AssetDatabase.CreateFolder("Assets/TurnOfBlood", "Scenes");
            const string path = "Assets/TurnOfBlood/Scenes/Hospital_Prototype_3D.unity";
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            EditorUtility.DisplayDialog("Turn Of Blood", "Hospital 3D creado. Abre Hospital_Prototype_3D y pulsa Play.", "Entendido");
        }

        private static void CreateMaterials()
        {
            AddMaterial("Floor", new Color(0.38f, 0.42f, 0.43f), 0.35f, 0.05f);
            AddMaterial("Wall", new Color(0.83f, 0.82f, 0.76f), 0.15f, 0.05f);
            AddMaterial("White", new Color(0.91f, 0.9f, 0.84f), 0.05f, 0f);
            AddMaterial("Beige", new Color(0.67f, 0.56f, 0.43f), 0.1f, 0f);
            AddMaterial("Dark", new Color(0.065f, 0.08f, 0.09f), 0.55f, 0f);
            AddMaterial("Door", new Color(0.24f, 0.17f, 0.12f), 0.25f, 0f);
            AddMaterial("Glass", new Color(0.08f, 0.30f, 0.38f, 0.6f), 0.85f, 0.15f, true);
            AddMaterial("HospitalBlue", new Color(0.12f, 0.37f, 0.48f), 0.3f, 0.05f);
            AddMaterial("Emergency", new Color(0.55f, 0.06f, 0.04f), 0.25f, 0f);
            AddMaterial("Basement", new Color(0.20f, 0.22f, 0.20f), 0.55f, 0f);
            AddMaterial("Vegetation", new Color(0.08f, 0.25f, 0.11f), 0.6f, 0f);
            AddMaterial("Road", new Color(0.09f, 0.10f, 0.12f), 0.7f, 0f);
            AddMaterial("Screen", new Color(0.05f, 0.52f, 0.56f), 0.1f, 0.15f, false, true);
        }

        private static void AddMaterial(string key, Color color, float metallic, float smoothness, bool transparent = false, bool emission = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader) { name = "TOB_" + key };
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
            Materials.Add(key, material);
        }

        private static void BuildEnvironment(Transform root)
        {
            Transform environment = CreateGroup("Exterior y limites", root);
            Block("Terreno", new Vector3(0f, -0.6f, 0f), new Vector3(150f, 1f, 150f), "Vegetation", environment);
            Block("Calle exterior", new Vector3(0f, -0.03f, -47f), new Vector3(150f, 0.12f, 13f), "Road", environment);
            Block("Acera principal", new Vector3(0f, 0.03f, -38f), new Vector3(75f, 0.16f, 5f), "White", environment);
            Block("Limite norte", new Vector3(0f, 1.2f, 72f), new Vector3(150f, 2.4f, 0.25f), "Dark", environment);
            Block("Limite oeste", new Vector3(-75f, 1.2f, 0f), new Vector3(0.25f, 2.4f, 144f), "Dark", environment);
            Block("Limite este", new Vector3(75f, 1.2f, 0f), new Vector3(0.25f, 2.4f, 144f), "Dark", environment);
        }

        private static void BuildBasement(Transform root)
        {
            Transform floor = CreateGroup("SOTANO - Zona de terror", root);
            float y = -FloorHeight;
            BuildFloorSlab(floor, y, "Basement");
            BuildOuterShell(floor, y, "Basement", false);
            string[] left = { "Morgue", "Deposito frio", "Laboratorio abandonado", "Archivos secretos", "Sala clandestina ficticia", "Generadores" };
            string[] right = { "Deposito", "Cuarto electrico", "Limpieza", "Material incautado", "Pasillo deteriorado", "Escaleras" };
            BuildRoomWing(floor, y, left, right, "Basement", true);
            AddStaircase(floor, y, "Escalera sotano a planta baja");
            AddBasementProps(floor, y);
        }

        private static void BuildGroundFloor(Transform root)
        {
            Transform floor = CreateGroup("PLANTA BAJA - Recepcion y seguridad", root);
            BuildFloorSlab(floor, 0f, "Floor");
            BuildOuterShell(floor, 0f, "Wall", true);
            string[] left = { "Laboratorio", "Emergencias", "Banos", "Almacen", "Cuarto electrico", "Escaleras" };
            string[] right = { "Recepcion", "Sala de espera", "Oficina de seguridad - MATEO", "Ascensor decorativo", "Emergencias", "Acceso ambulancias" };
            BuildRoomWing(floor, 0f, left, right, "Wall", false);
            AddStaircase(floor, 0f, "Escalera planta baja a piso 1");
            AddGroundFloorProps(floor);
            AddMainEntrance(floor);
        }

        private static void BuildPatientFloor(Transform root, int level, string[] left, string[] right)
        {
            Transform floor = CreateGroup("PISO " + level + " - Pacientes", root);
            float y = level * FloorHeight;
            BuildFloorSlab(floor, y, "Floor");
            BuildOuterShell(floor, y, "Wall", false);
            BuildRoomWing(floor, y, left, right, "Wall", false);
            AddStaircase(floor, y, "Escalera piso " + level + " a piso " + (level + 1));
            for (int i = 0; i < RoomCenters.Length; i++) AddPatientRoomFurniture(floor, y, -15f, RoomCenters[i], left[i].Contains("LUCIA"), left[i]);
            AddNurseStation(floor, y);
        }

        private static void BuildMedicalFloor(Transform root)
        {
            Transform floor = CreateGroup("PISO 2 - Area medica", root);
            float y = 2f * FloorHeight;
            BuildFloorSlab(floor, y, "Floor");
            BuildOuterShell(floor, y, "Wall", false);
            BuildRoomWing(floor, y,
                new[] { "Quirofano A", "Quirofano B", "Recuperacion", "Consultorio 1", "Consultorio 2", "Escaleras" },
                new[] { "Deposito esteril", "Deposito medico", "Cuarto limpieza", "Consultorio 3", "Radiologia", "Suministros" }, "Wall", false);
            AddStaircase(floor, y, "Escalera piso 2 a piso 3");
            AddMedicalProps(floor, y);
        }

        private static void BuildAdministrationFloor(Transform root)
        {
            Transform floor = CreateGroup("PISO 3 - Administracion", root);
            float y = 3f * FloorHeight;
            BuildFloorSlab(floor, y, "Floor");
            BuildOuterShell(floor, y, "Wall", false);
            BuildRoomWing(floor, y,
                new[] { "Oficina del director", "Administracion", "Sala de reuniones", "Archivos", "Sala restringida", "Escaleras" },
                new[] { "Recursos humanos", "Contabilidad", "Oficina administrativa", "Archivo medico", "Servidor", "Terraza tecnica" }, "Wall", false);
            AddStaircase(floor, y, "Escalera administracion");
            AddAdministrationProps(floor, y);
        }

        private static void BuildRoof(Transform root)
        {
            Transform roof = CreateGroup("Techo", root);
            float y = 4f * FloorHeight;
            Block("Losa techo", new Vector3(0f, y, 0f), new Vector3(58.6f, 0.28f, 70.6f), "Wall", roof);
            for (int x = -22; x <= 22; x += 11)
                Block("Equipo HVAC", new Vector3(x, y + 0.8f, 12f), new Vector3(5f, 1.3f, 4f), "Dark", roof);
        }

        private static void BuildFloorSlab(Transform parent, float y, string material)
        {
            // The rear-right opening is deliberately left empty so the stairwell crosses floors.
            Block("Losa principal", new Vector3(-5.5f, y, 0f), new Vector3(47.5f, 0.28f, 70.5f), material, parent);
            Block("Losa junto a escalera", new Vector3(23.5f, y, -8.5f), new Vector3(10f, 0.28f, 53.5f), material, parent);
            Block("Losa trasera", new Vector3(23.5f, y, -31.75f), new Vector3(10f, 0.28f, 7f), material, parent);
        }

        private static void BuildOuterShell(Transform parent, float y, string material, bool groundFloor)
        {
            // Side and rear shells; the front has a true central entrance opening only on the ground floor.
            Block("Muro oeste", new Vector3(-BuildingHalfWidth, y + 2.1f, 0f), new Vector3(0.35f, 4.2f, 70f), material, parent);
            Block("Muro este", new Vector3(BuildingHalfWidth, y + 2.1f, 0f), new Vector3(0.35f, 4.2f, 70f), material, parent);
            Block("Muro trasero", new Vector3(0f, y + 2.1f, BuildingHalfLength), new Vector3(58f, 4.2f, 0.35f), material, parent);
            if (groundFloor)
            {
                Block("Fachada izquierda", new Vector3(-19f, y + 2.1f, -BuildingHalfLength), new Vector3(20f, 4.2f, 0.35f), material, parent);
                Block("Fachada derecha", new Vector3(19f, y + 2.1f, -BuildingHalfLength), new Vector3(20f, 4.2f, 0.35f), material, parent);
            }
            else Block("Fachada", new Vector3(0f, y + 2.1f, -BuildingHalfLength), new Vector3(58f, 4.2f, 0.35f), material, parent);
            AddWindowRows(parent, y, groundFloor);
        }

        private static void AddWindowRows(Transform parent, float y, bool groundFloor)
        {
            if (groundFloor) return;
            for (int x = -24; x <= 24; x += 8)
            {
                Block("Ventana fachada", new Vector3(x, y + 2.35f, -35.2f), new Vector3(4.8f, 1.45f, 0.07f), "Glass", parent, false);
                Block("Ventana trasera", new Vector3(x, y + 2.35f, 35.2f), new Vector3(4.8f, 1.45f, 0.07f), "Glass", parent, false);
            }
            for (int z = -27; z <= 27; z += 9)
            {
                Block("Ventana lateral", new Vector3(-29.2f, y + 2.35f, z), new Vector3(0.07f, 1.45f, 4.8f), "Glass", parent, false);
                Block("Ventana lateral", new Vector3(29.2f, y + 2.35f, z), new Vector3(0.07f, 1.45f, 4.8f), "Glass", parent, false);
            }
        }

        private static void BuildRoomWing(Transform parent, float y, string[] leftNames, string[] rightNames, string material, bool basement)
        {
            // Six rooms on each side of the 6.2m-wide central corridor.
            for (int i = 0; i < RoomCenters.Length; i++)
            {
                float z = RoomCenters[i];
                AddDoorWall(parent, y, -CorridorHalfWidth, z, leftNames[i], -1, material, basement);
                AddDoorWall(parent, y, CorridorHalfWidth, z, rightNames[i], 1, material, basement);
                CreateLabel(leftNames[i], new Vector3(-5.2f, y + 2.8f, z), Quaternion.Euler(0f, 90f, 0f), parent, basement ? "Emergency" : "HospitalBlue");
                CreateLabel(rightNames[i], new Vector3(5.2f, y + 2.8f, z), Quaternion.Euler(0f, -90f, 0f), parent, basement ? "Emergency" : "HospitalBlue");
            }
            for (int i = 0; i <= 6; i++)
            {
                float z = -30f + i * 10f;
                Block("Division habitaciones izquierda", new Vector3(-16f, y + 2.1f, z), new Vector3(25.8f, 4.2f, 0.18f), material, parent);
                // Leave the rear-right 8m bay open at both ends: it is the vertical stairwell.
                if (Mathf.Approximately(z, 20f) || Mathf.Approximately(z, 30f))
                {
                    Block("Division habitaciones derecha", new Vector3(11f, y + 2.1f, z), new Vector3(16f, 4.2f, 0.18f), material, parent);
                    Block("Borde escalera", new Vector3(28.5f, y + 2.1f, z), new Vector3(0.8f, 4.2f, 0.18f), material, parent);
                }
                else
                {
                    Block("Division habitaciones derecha", new Vector3(16f, y + 2.1f, z), new Vector3(25.8f, 4.2f, 0.18f), material, parent);
                }
            }
        }

        private static void AddDoorWall(Transform parent, float y, float x, float z, string roomName, int side, string material, bool basement)
        {
            const float roomSection = 10f;
            const float doorWidth = 1.7f;
            float remaining = (roomSection - doorWidth) * 0.5f;
            Block("Muro con puerta " + roomName, new Vector3(x, y + 2.1f, z - doorWidth * 0.5f - remaining * 0.5f), new Vector3(0.2f, 4.2f, remaining), material, parent);
            Block("Muro con puerta " + roomName, new Vector3(x, y + 2.1f, z + doorWidth * 0.5f + remaining * 0.5f), new Vector3(0.2f, 4.2f, remaining), material, parent);
            Block("Dintel " + roomName, new Vector3(x, y + 3.55f, z), new Vector3(0.2f, 1.3f, doorWidth), material, parent);
            CreateDoor(roomName, new Vector3(x, y + 0.15f, z - doorWidth * 0.5f), side, parent, basement);
        }

        private static void CreateDoor(string name, Vector3 hingePosition, int side, Transform parent, bool basement)
        {
            GameObject pivot = new GameObject("Puerta interactiva - " + name);
            pivot.transform.SetParent(parent);
            pivot.transform.position = hingePosition;
            pivot.transform.rotation = Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f);
            pivot.AddComponent<HospitalDoor>();
            GameObject leaf = Block("Hoja", Vector3.zero, new Vector3(0.14f, 2.7f, 1.6f), basement ? "Basement" : "Door", pivot.transform);
            leaf.transform.localPosition = new Vector3(0f, 1.35f, 0.8f);
            Block("Marco", new Vector3(0f, 2.7f, 0.8f), new Vector3(0.26f, 0.15f, 1.9f), "Dark", pivot.transform);
        }

        private static void AddStaircase(Transform parent, float baseY, string name)
        {
            Transform stairs = CreateGroup(name, parent);
            const int steps = 10;
            const float rise = FloorHeight / steps;
            const float run = 1.25f;
            for (int i = 0; i < steps; i++)
            {
                float height = (i + 1) * rise;
                Block("Peldano " + (i + 1), new Vector3(23.5f, baseY + height * 0.5f, 20f + i * run), new Vector3(7.5f, height, run + 0.04f), "Dark", stairs);
            }
            Block("Baranda izquierda", new Vector3(19.9f, baseY + 2.2f, 25.5f), new Vector3(0.08f, 2.2f, 12.5f), "HospitalBlue", stairs, false);
            Block("Baranda derecha", new Vector3(27.1f, baseY + 2.2f, 25.5f), new Vector3(0.08f, 2.2f, 12.5f), "HospitalBlue", stairs, false);
        }

        private static void AddMainEntrance(Transform parent)
        {
            Transform entry = CreateGroup("Entrada principal acristalada", parent);
            Block("Marquesina", new Vector3(0f, 4.3f, -39f), new Vector3(24f, 0.35f, 7f), "White", entry);
            Block("Soporte marquesina izquierda", new Vector3(-10f, 2f, -39f), new Vector3(0.4f, 4f, 0.4f), "Beige", entry);
            Block("Soporte marquesina derecha", new Vector3(10f, 2f, -39f), new Vector3(0.4f, 4f, 0.4f), "Beige", entry);
            Block("Vidrio entrada izquierda", new Vector3(-4.4f, 2f, -35.15f), new Vector3(7.2f, 3.8f, 0.08f), "Glass", entry, false);
            Block("Vidrio entrada derecha", new Vector3(4.4f, 2f, -35.15f), new Vector3(7.2f, 3.8f, 0.08f), "Glass", entry, false);
            Block("Puertas de vidrio", new Vector3(0f, 1.55f, -35.25f), new Vector3(3.4f, 2.8f, 0.12f), "Glass", entry, false);
            CreateLabel("HOSPITAL SAN GABRIEL", new Vector3(0f, 4.8f, -39.1f), Quaternion.Euler(0f, 0f, 0f), entry, "HospitalBlue", 1.15f);
            // A stepped ramp connects the street side to the actual opening.
            Block("Rampa acceso", new Vector3(0f, 0.05f, -38f), new Vector3(8f, 0.18f, 6f), "White", entry);
        }

        private static void AddGroundFloorProps(Transform parent)
        {
            Transform props = CreateGroup("Mobiliario planta baja", parent);
            // Reception and waiting room, both directly visible from main entry.
            Desk(props, new Vector3(12f, 0.85f, -24f), 0f, "Mostrador de recepcion");
            for (int i = 0; i < 5; i++) Chair(props, new Vector3(14f + (i % 2) * 3f, 0.55f, -14f + (i / 2) * 3f), 180f);
            CreateSecurityOffice(props, Vector3.zero);
            // Elevator is a prop only, labeled as required.
            Block("Ascensor decorativo", new Vector3(16f, 1.6f, 5f), new Vector3(3f, 3.1f, 0.3f), "Dark", props);
            CreateLabel("ASCENSOR", new Vector3(14.4f, 3.1f, 5f), Quaternion.Euler(0f, -90f, 0f), props, "HospitalBlue", 0.35f);
            Block("Mostrador emergencias", new Vector3(-14f, 0.85f, -15f), new Vector3(5f, 1.5f, 1.2f), "Emergency", props);
        }

        private static void CreateSecurityOffice(Transform parent, Vector3 unused)
        {
            Transform office = CreateGroup("Oficina de seguridad de Mateo", parent);
            Desk(office, new Vector3(14f, 0.85f, -5f), 180f, "Escritorio Mateo");
            Chair(office, new Vector3(14f, 0.55f, -7.5f), 0f);
            for (int i = 0; i < 3; i++)
            {
                GameObject monitor = Block("Monitor vigilancia " + (i + 1), new Vector3(12.2f + i * 1.8f, 1.75f, -4.35f), new Vector3(1.35f, 0.9f, 0.12f), "Screen", office, false);
                monitor.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }
            Block("Panel electrico", new Vector3(25.6f, 1.5f, -5f), new Vector3(0.18f, 2.5f, 1.5f), "Dark", office);
            Block("Radio", new Vector3(15.6f, 1.45f, -4.5f), new Vector3(0.5f, 0.35f, 0.35f), "Dark", office);
            Block("Tablero de tareas", new Vector3(25.5f, 2.5f, -1f), new Vector3(0.12f, 1.4f, 2.2f), "White", office);
            CreateLabel("SEGURIDAD", new Vector3(5.3f, 3.1f, -5f), Quaternion.Euler(0f, -90f, 0f), office, "HospitalBlue");
        }

        private static void AddPatientRoomFurniture(Transform parent, float y, float x, float z, bool luciaRoom, string roomName)
        {
            Transform room = CreateGroup("Mobiliario " + roomName, parent);
            Vector3 bed = new Vector3(x, y + 0.65f, z + 1.4f);
            Block("Cama hospitalaria", bed, new Vector3(2.1f, 0.75f, 4f), "White", room);
            Block("Colchon", bed + new Vector3(0f, 0.48f, 0f), new Vector3(1.85f, 0.25f, 3.7f), "Wall", room);
            Block("Cabecera", bed + new Vector3(0f, 1.15f, 1.65f), new Vector3(2.1f, 1.4f, 0.15f), "HospitalBlue", room);
            Block("Mesa auxiliar", new Vector3(x + 3.2f, y + 0.55f, z - 1.5f), new Vector3(1.1f, 0.9f, 1.1f), "Beige", room);
            if (luciaRoom)
            {
                CreateLabel("LUCIA", new Vector3(-5.1f, y + 2.9f, z), Quaternion.Euler(0f, 90f, 0f), room, "Emergency", 0.55f);
                Block("Monitor vital Lucia", new Vector3(x + 2.7f, y + 1.5f, z + 1.4f), new Vector3(0.75f, 1.25f, 0.12f), "Screen", room, false);
            }
        }

        private static void AddNurseStation(Transform parent, float y)
        {
            Transform station = CreateGroup("Estacion de enfermeria", parent);
            Block("Mostrador enfermeria", new Vector3(0f, y + 0.85f, -15f), new Vector3(4.8f, 1.5f, 1.2f), "HospitalBlue", station);
            for (int i = 0; i < 2; i++) Block("Pantalla estacion", new Vector3(-1.1f + i * 2.2f, y + 1.75f, -14.35f), new Vector3(1.2f, 0.8f, 0.12f), "Screen", station, false);
        }

        private static void AddMedicalProps(Transform parent, float y)
        {
            Transform props = CreateGroup("Equipo medico", parent);
            for (int i = 0; i < 2; i++)
            {
                float z = -25f + i * 10f;
                Block("Mesa quirofano", new Vector3(-15f, y + 0.8f, z), new Vector3(2.4f, 1.2f, 4.2f), "White", props);
                Block("Lampara quirofano", new Vector3(-15f, y + 3.4f, z), new Vector3(2.6f, 0.25f, 2.6f), "HospitalBlue", props);
            }
            for (int i = 0; i < 3; i++) Block("Cama recuperacion", new Vector3(-16f + i * 3f, y + 0.6f, -5f), new Vector3(1.8f, 0.7f, 3.5f), "White", props);
        }

        private static void AddAdministrationProps(Transform parent, float y)
        {
            Transform props = CreateGroup("Mobiliario administracion", parent);
            Desk(props, new Vector3(-15f, y + 0.85f, -25f), 0f, "Escritorio director");
            Chair(props, new Vector3(-15f, y + 0.55f, -22.5f), 180f);
            Block("Mesa reuniones", new Vector3(-15f, y + 0.8f, -5f), new Vector3(8f, 1.2f, 3.4f), "Beige", props);
            for (int i = 0; i < 6; i++) Chair(props, new Vector3(-18f + i * 1.2f, y + 0.55f, -7.5f), 0f);
            Block("Puerta restringida", new Vector3(-3.25f, y + 1.5f, 15f), new Vector3(0.18f, 2.8f, 2f), "Emergency", props);
        }

        private static void AddBasementProps(Transform parent, float y)
        {
            Transform props = CreateGroup("Atrezzo sotano", parent);
            for (int i = 0; i < 3; i++) Block("Camara morgue", new Vector3(-17f + i * 3f, y + 1.2f, -25f), new Vector3(2.5f, 2f, 4.3f), "Dark", props);
            for (int i = 0; i < 3; i++) Block("Generador " + (i + 1), new Vector3(-17f + i * 3.5f, y + 1.1f, 25f), new Vector3(2.8f, 2f, 2.4f), "Emergency", props);
            for (int i = 0; i < 6; i++) Block("Archivo secreto", new Vector3(13f + (i % 3) * 4f, y + 1.4f, 5f + (i / 3) * 3f), new Vector3(2.8f, 2.6f, 0.7f), "Dark", props);
        }

        private static void BuildExterior(Transform root)
        {
            Transform exterior = CreateGroup("Estacionamiento, jardines y ambulancias", root);
            Block("Estacionamiento", new Vector3(-42f, 0f, -19f), new Vector3(37f, 0.15f, 31f), "Road", exterior);
            for (int z = -29; z <= -9; z += 5)
            {
                Block("Linea estacionamiento", new Vector3(-42f, 0.1f, z), new Vector3(31f, 0.03f, 0.12f), "White", exterior, false);
            }
            for (int i = 0; i < 7; i++) AddTree(exterior, new Vector3(-34f + i * 9f, 0f, -40f));
            Block("Zona ambulancias", new Vector3(41f, 0f, 15f), new Vector3(22f, 0.15f, 28f), "White", exterior);
            Block("Techo ambulancias", new Vector3(41f, 4.2f, 20f), new Vector3(18f, 0.35f, 11f), "White", exterior);
            for (int i = 0; i < 4; i++) Block("Columna ambulancias", new Vector3(33f + (i % 2) * 16f, 2.1f, 15f + (i / 2) * 10f), new Vector3(0.35f, 4.2f, 0.35f), "Beige", exterior);
            Block("Puerta mantenimiento", new Vector3(-29.2f, 1.5f, 25f), new Vector3(0.14f, 2.8f, 4f), "Door", exterior);
            AddAmbulance(exterior, new Vector3(42f, 0.9f, 10f));
        }

        private static void AddAmbulance(Transform parent, Vector3 position)
        {
            Transform ambulance = CreateGroup("Ambulancia", parent);
            Block("Carroceria", position, new Vector3(3.2f, 1.8f, 6.3f), "White", ambulance);
            Block("Cabina", position + new Vector3(0f, 1.4f, -2f), new Vector3(3.1f, 1.15f, 2.1f), "White", ambulance);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -2; z <= 2; z += 4) Block("Rueda", position + new Vector3(x * 1.65f, -0.55f, z), new Vector3(0.45f, 0.85f, 0.85f), "Dark", ambulance);
            Block("Cruz ambulancia", position + new Vector3(0f, 1.4f, 3.2f), new Vector3(0.9f, 0.9f, 0.08f), "Emergency", ambulance, false);
        }

        private static void AddTree(Transform parent, Vector3 position)
        {
            Block("Tronco", position + Vector3.up * 1.5f, new Vector3(0.35f, 3f, 0.35f), "Beige", parent);
            GameObject foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            foliage.name = "Arbol";
            foliage.transform.SetParent(parent);
            foliage.transform.position = position + Vector3.up * 4f;
            foliage.transform.localScale = new Vector3(2.5f, 3f, 2.5f);
            ApplyMaterial(foliage, "Vegetation");
        }

        private static void CreateLighting(Transform root)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.055f, 0.065f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.025f, 0.035f, 0.05f);
            RenderSettings.fogDensity = 0.006f;
            Transform lights = CreateGroup("Iluminacion optimizada", root);
            Light sun = new GameObject("Luz luna").AddComponent<Light>();
            sun.transform.SetParent(lights);
            sun.type = LightType.Directional;
            sun.color = new Color(0.35f, 0.46f, 0.7f);
            sun.intensity = 0.55f;
            sun.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            for (int level = -1; level <= 3; level++)
            {
                float y = level * FloorHeight + 3.5f;
                AddPointLight(lights, "Luz pasillo " + level, new Vector3(0f, y, -14f), level < 0 ? new Color(0.45f, 0.09f, 0.06f) : new Color(0.7f, 0.82f, 0.9f), 11f, 2.2f);
                AddPointLight(lights, "Luz pasillo posterior " + level, new Vector3(0f, y, 13f), level < 0 ? new Color(0.25f, 0.35f, 0.22f) : new Color(0.7f, 0.82f, 0.9f), 11f, 2.2f);
            }
            AddPointLight(lights, "Luz entrada", new Vector3(0f, 5f, -39f), new Color(0.55f, 0.72f, 0.95f), 17f, 4f);
            AddPointLight(lights, "Luz ambulancias", new Vector3(41f, 5f, 19f), new Color(0.65f, 0.8f, 1f), 15f, 3f);
        }

        private static void AddPointLight(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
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

        private static void CreatePlayer(Transform root)
        {
            GameObject player = new GameObject("Mateo - Jugador FPS");
            player.transform.SetParent(root);
            player.transform.position = new Vector3(0f, 0.35f, -31f);
            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.32f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.45f;
            controller.slopeLimit = 55f;
            HospitalFirstPersonController fps = player.AddComponent<HospitalFirstPersonController>();
            GameObject cameraObject = new GameObject("Camara Mateo");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(player.transform);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 180f;
            camera.fieldOfView = 72f;
            cameraObject.AddComponent<AudioListener>();
            SerializedObject serialized = new SerializedObject(fps);
            serialized.FindProperty("cameraPivot").objectReferenceValue = cameraObject.transform;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Desk(Transform parent, Vector3 position, float yRotation, string name)
        {
            GameObject desk = Block(name, position, new Vector3(3.2f, 1.25f, 1.35f), "Beige", parent);
            desk.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);
        }

        private static void Chair(Transform parent, Vector3 position, float yRotation)
        {
            GameObject chair = Block("Silla", position, new Vector3(0.9f, 0.9f, 0.9f), "Dark", parent);
            chair.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);
        }

        private static Transform CreateGroup(string groupName, Transform parent)
        {
            GameObject group = new GameObject(groupName);
            group.transform.SetParent(parent);
            return group.transform;
        }

        private static GameObject Block(string objectName, Vector3 position, Vector3 scale, string material, Transform parent, bool collider = true)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = objectName;
            block.transform.SetParent(parent);
            block.transform.position = position;
            block.transform.localScale = scale;
            if (!collider)
            {
                Collider existing = block.GetComponent<Collider>();
                if (existing != null) Object.DestroyImmediate(existing);
            }
            ApplyMaterial(block, material);
            return block;
        }

        private static void ApplyMaterial(GameObject gameObject, string material)
        {
            Renderer renderer = gameObject.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = Materials[material];
        }

        private static void CreateLabel(string text, Vector3 position, Quaternion rotation, Transform parent, string material, float characterSize = 0.38f)
        {
            GameObject label = new GameObject("Rotulo - " + text);
            label.transform.SetParent(parent);
            label.transform.position = position;
            label.transform.rotation = rotation;
            TextMesh mesh = label.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.characterSize = characterSize;
            mesh.fontSize = 36;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = Materials[material].color;
            MeshRenderer renderer = label.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials[material];
        }
    }
}
