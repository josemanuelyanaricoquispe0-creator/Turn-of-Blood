using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Prepara el puesto del guardia: el jugador empieza en la garita (fuera del hospital), la silla se puede usar para
    /// sentarse, la computadora muestra las cámaras de seguridad (hospital, sótano, exterior) y un director de anomalías.
    /// Turn of Blood → Guardia → Garita, silla y cámaras CCTV. Se ejecuta DESPUÉS de «Preparar el juego».
    /// </summary>
    public static class TOBGuardSetup
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private static readonly StringBuilder Log = new();

        [MenuItem("Turn of Blood/Guardia/Garita, silla y cámaras CCTV")]
        public static void Run()
        {
            Log.Clear();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Guardia")) { Dump("Ya existe TOB_Guardia."); return; }
            var all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Renderer R(string n) => all.FirstOrDefault(r => r.gameObject.name == n);
            var chair = R("SM_V3_BoothChair"); var mon0 = R("SM_V3_CCTVMonitor_0"); var mon1 = R("SM_V3_CCTVMonitor_1");
            if (!chair || !mon0) { Dump("FALTAN silla o monitores de la garita"); return; }

            var root = new GameObject("TOB_Guardia").transform;
            var post = root.gameObject.AddComponent<TOBGuardPost>();

            // ---- anclas (ojos sentado, de pie, punto de la pantalla)
            Bounds cb = chair.bounds; Bounds mb = mon0.bounds; if (mon1) mb.Encapsulate(mon1.bounds);
            Vector3 monitorC = mb.center;
            var eye = new GameObject("Ojos_Sentado").transform; eye.SetParent(root, false);
            eye.position = new Vector3(cb.center.x, cb.min.y + 1.30f, cb.center.z + 0.04f);
            eye.rotation = Quaternion.LookRotation(monitorC - eye.position);
            var stand = new GameObject("Punto_De_Pie").transform; stand.SetParent(root, false);
            stand.position = new Vector3(cb.center.x - 1.2f, cb.min.y, cb.center.z - 0.35f); stand.rotation = Quaternion.Euler(0f, 90f, 0f);
            var monP = new GameObject("Punto_Monitor").transform; monP.SetParent(root, false); monP.position = monitorC;
            post.seatEye = eye; post.standPoint = stand; post.monitorPoint = monP;
            var chairA = new GameObject("Ancla_Silla").transform; chairA.SetParent(root, false); chairA.position = new Vector3(cb.center.x, cb.min.y, cb.center.z);
            var kb = new GameObject("Punto_Teclado").transform; kb.SetParent(root, false); kb.position = new Vector3(monitorC.x, 0.80f, monitorC.z - 0.12f);
            post.chairAnchor = chairA; post.keyboardPoint = kb;

            // ---- silla interactiva
            var go = chair.gameObject;
            if (!go.GetComponent<Collider>()) go.AddComponent<BoxCollider>();
            var it = go.AddComponent<TOBInteractable>(); it.prompt = "E — Sentarse";
            // el delegado se reasigna en ejecución (TOBGuardBoot)
            root.gameObject.AddComponent<TOBGuardBoot>().chair = it;

            // ---- cámaras
            float P0 = 0f, P1 = 3.67f, P2 = 7.27f, P3 = 10.87f, B1 = -3.6f;
            var defs = new List<(string label, Vector3 pos, Vector3 look)>
            {
                ("EXTERIOR — ENTRADA PRINCIPAL", new Vector3(-25f, 5.2f, 14f), new Vector3(-25f, 1.4f, 0f)),
                ("GARITA — CARRETERA", new Vector3(-13f, 3.4f, 55.6f), new Vector3(-13f, 1.2f, 75f)),
                ("VESTÍBULO PLANTA BAJA", new Vector3(-25f, P0 + 2.5f, -30f), new Vector3(-25f, P0 + 1.2f, -2f)),
                ("PASILLO SUR PLANTA BAJA", new Vector3(-3f, P0 + 2.5f, -10f), new Vector3(-40f, P0 + 1.2f, -10f)),
                ("PASILLO NORTE PLANTA BAJA", new Vector3(-3f, P0 + 2.5f, -26f), new Vector3(-40f, P0 + 1.2f, -26f)),
                ("CORREDOR PISO 1", new Vector3(-25f, P1 + 2.5f, -30f), new Vector3(-25f, P1 + 1.2f, -2f)),
                ("PASILLO SUR PISO 1", new Vector3(-3f, P1 + 2.5f, -10f), new Vector3(-40f, P1 + 1.2f, -10f)),
                ("CORREDOR PISO 2 — UTI", new Vector3(-25f, P2 + 2.5f, -30f), new Vector3(-25f, P2 + 1.2f, -2f)),
                ("CORREDOR PISO 3", new Vector3(-25f, P3 + 2.5f, -30f), new Vector3(-25f, P3 + 1.2f, -2f)),
                ("SÓTANO — CORREDOR CENTRAL", new Vector3(-25f, B1 + 2.5f, -30f), new Vector3(-25f, B1 + 1.2f, -2f)),
                ("SÓTANO — PASILLO SUR", new Vector3(-3f, B1 + 2.5f, -10f), new Vector3(-40f, B1 + 1.2f, -10f)),
                ("RECEPCIÓN — PUERTAS PRINCIPALES", new Vector3(-25f, P0 + 2.6f, -9f), new Vector3(-25f, P0 + 1.3f, -0.5f)),
                ("VESTÍBULO PLANTA BAJA — FONDO", new Vector3(-25f, P0 + 2.5f, -4f), new Vector3(-25f, P0 + 1.2f, -32f)),
                ("PASILLO SUR PLANTA BAJA — OESTE", new Vector3(-47f, P0 + 2.5f, -10f), new Vector3(-8f, P0 + 1.2f, -10f)),
                ("CORREDOR PISO 1 — NORTE", new Vector3(-3f, P1 + 2.5f, -26f), new Vector3(-40f, P1 + 1.2f, -26f)),
                ("CORREDOR PISO 1 — FONDO", new Vector3(-25f, P1 + 2.5f, -4f), new Vector3(-25f, P1 + 1.2f, -32f)),
                ("PASILLO SUR PISO 2", new Vector3(-3f, P2 + 2.5f, -10f), new Vector3(-40f, P2 + 1.2f, -10f)),
                ("PASILLO NORTE PISO 2", new Vector3(-3f, P2 + 2.5f, -26f), new Vector3(-40f, P2 + 1.2f, -26f)),
                ("CORREDOR PISO 2 — FONDO", new Vector3(-25f, P2 + 2.5f, -4f), new Vector3(-25f, P2 + 1.2f, -32f)),
                ("PASILLO SUR PISO 3", new Vector3(-3f, P3 + 2.5f, -10f), new Vector3(-40f, P3 + 1.2f, -10f)),
                ("PASILLO NORTE PISO 3", new Vector3(-3f, P3 + 2.5f, -26f), new Vector3(-40f, P3 + 1.2f, -26f)),
                ("CORREDOR PISO 3 — FONDO", new Vector3(-25f, P3 + 2.5f, -4f), new Vector3(-25f, P3 + 1.2f, -32f)),
                ("SÓTANO — PASILLO NORTE", new Vector3(-3f, B1 + 2.5f, -26f), new Vector3(-40f, B1 + 1.2f, -26f)),
                ("SÓTANO — CORREDOR — FONDO", new Vector3(-25f, B1 + 2.5f, -4f), new Vector3(-25f, B1 + 1.2f, -32f)),
                ("SÓTANO — PASILLO SUR OESTE", new Vector3(-47f, B1 + 2.5f, -10f), new Vector3(-8f, B1 + 1.2f, -10f)),
                ("EXTERIOR — ESTACIONAMIENTO", new Vector3(-13f, 3.4f, 55.8f), new Vector3(-13f, 1.6f, 30f)),
            };
            var list = new List<TOBGuardPost.Cam>();
            var camRoot = new GameObject("Camaras_CCTV").transform; camRoot.SetParent(root, false);
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.08f, 0.08f, 0.09f) };
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                var g = new GameObject($"CCTV_{i + 1:00}"); g.transform.SetParent(camRoot, false);
                g.transform.position = d.pos; g.transform.rotation = Quaternion.LookRotation(d.look - d.pos);
                var cam = g.AddComponent<Camera>(); cam.fieldOfView = 78f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 90f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.02f, 0.03f, 0.03f); cam.enabled = false;
                var lg = new GameObject("Relleno"); lg.transform.SetParent(g.transform, false); lg.transform.localPosition = new Vector3(0f, -0.3f, 1.5f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = d.label.StartsWith("EXTERIOR") || d.label.StartsWith("GARITA") ? 38f : 14f; l.intensity = d.label.StartsWith("EXTERIOR") || d.label.StartsWith("GARITA") ? 9f : 3.2f; l.color = new Color(0.85f, 1f, 0.9f); l.shadows = LightShadows.None; l.enabled = false;
                // soporte visible de la cámara (caja con lente) para que se vea cuando uno la mira
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube); body.name = "Cuerpo_Camara"; Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(g.transform, false); body.transform.localScale = new Vector3(0.14f, 0.12f, 0.3f); body.transform.localPosition = new Vector3(0f, 0f, -0.1f);
                body.GetComponent<Renderer>().sharedMaterial = dark;
                if (d.pos.y > 4f && d.pos.z < 30f && d.label.StartsWith("EXTERIOR"))
                {   // poste
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.name = "Poste_Camara"; Object.DestroyImmediate(pole.GetComponent<Collider>());
                    pole.transform.SetParent(g.transform, false); pole.transform.position = new Vector3(d.pos.x, d.pos.y / 2f - 0.05f, d.pos.z - 0.2f); pole.transform.localScale = new Vector3(0.12f, d.pos.y / 2f, 0.12f);
                    pole.GetComponent<Renderer>().sharedMaterial = dark;
                }
                list.Add(new TOBGuardPost.Cam { label = d.label, camera = cam, fill = l });
            }
            post.cams = list.ToArray();
            // luz de la garita: brillo azulado de los monitores y la lámpara del escritorio (sin esto la garita queda negra)
            var glow = new GameObject("Luz_Monitores"); glow.transform.SetParent(root, false); glow.transform.position = monitorC + new Vector3(0f, 0.15f, -0.45f);
            var gl = glow.AddComponent<Light>(); gl.type = LightType.Point; gl.color = new Color(0.45f, 0.9f, 0.85f); gl.intensity = 1.0f; gl.range = 4.0f; gl.shadows = LightShadows.None;
            var lamp = new GameObject("Luz_Lampara_Escritorio"); lamp.transform.SetParent(root, false); lamp.transform.position = new Vector3(-11.16f, 1.12f, 54.9f);
            var ll = lamp.AddComponent<Light>(); ll.type = LightType.Point; ll.color = new Color(1f, 0.78f, 0.5f); ll.intensity = 1.0f; ll.range = 3.6f; ll.shadows = LightShadows.None;
            lamp.AddComponent<TOBLightFlicker>();
            root.gameObject.AddComponent<TOBAnomalyDirector>();

            // ---- la puerta de la garita (modelada abierta) pasa a ser una puerta real, cerrada, con bisagra y manilla
            var bd = R("SM_V3_BoothDoor"); var bh = R("SM_V3_BoothDoorHandle");
            if (bd)
            {
                var pivot = new GameObject("Puerta_Garita_Pivote").transform; pivot.SetParent(bd.transform.parent, true);
                pivot.position = new Vector3(-15.4f, bd.bounds.min.y, 53.85f);
                bd.transform.SetParent(pivot, true); if (bh) bh.transform.SetParent(pivot, true);
                pivot.rotation = Quaternion.Euler(0f, -90f, 0f);      // la hoja pasa de estar abierta hacia fuera a cerrar el hueco
                var td = pivot.gameObject.AddComponent<TOBDoor>(); td.openAngle = 100f;
                pivot.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                if (!bd.GetComponent<Collider>()) bd.gameObject.AddComponent<BoxCollider>();
                Log.AppendLine("Puerta de la garita convertida en puerta real (cerrada).");
            }
            // ---- el armario de la garita (GARITA / REFUGIO) pasa a ser un escondite de verdad
            var cdr = R("SM_V3_TOB_HIDE_GARITA_01_Door"); var chd = R("SM_V3_TOB_HIDE_GARITA_01_Handle"); var ctx = R("TXT_V3_TOB_HIDE_GARITA_01_ID");
            if (cdr)
            {
                var pv = new GameObject("Armario_Garita").transform; pv.SetParent(cdr.transform.parent, true);
                pv.position = new Vector3(-13.85f, cdr.bounds.min.y, 52.645f);      // bisagra en el borde este de la puerta
                cdr.transform.SetParent(pv, true); if (chd) chd.transform.SetParent(pv, true); if (ctx) ctx.transform.SetParent(pv, true);
                if (!cdr.GetComponent<Collider>()) cdr.gameObject.AddComponent<BoxCollider>();
                var dr = pv.gameObject.AddComponent<TOBDoor>(); dr.isLocker = true; dr.openAngle = 105f; dr.swingTime = 0.5f;
                var ins = new GameObject("Interior").transform; ins.SetParent(pv, true); ins.position = new Vector3(-14.36f, 0.06f, 52.15f);
                var ext = new GameObject("Salida").transform; ext.SetParent(pv, true); ext.position = new Vector3(-14.36f, 0.05f, 53.35f);
                var sp = pv.gameObject.AddComponent<TOBHidingSpot>(); sp.door = dr; sp.inside = ins; sp.exitPoint = ext;
                pv.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                Log.AppendLine("Armario de la garita convertido en escondite.");
            }
            // ---- los armarios de las salas NW3 (descanso/administración, junto a la esquina norte) también son escondites de verdad
            foreach (var cid in new[] { "B01", "P00", "P01", "P02", "P03" })
            {
                var d0 = R($"SM_V3_TOB_HIDE_{cid}_01_Door"); var h0 = R($"SM_V3_TOB_HIDE_{cid}_01_Handle"); var t0 = R($"TXT_V3_TOB_HIDE_{cid}_01_ID");
                var hg = R($"SM_V3_TOB_HIDE_{cid}_01_Hinge"); var fl = R($"SM_V3_TOB_HIDE_{cid}_01_Floor"); var sh = R($"SM_V3_TOB_HIDE_{cid}_01_Shell");
                if (!d0 || !hg || !fl || !sh || d0.GetComponentInParent<TOBDoor>()) continue;
                var pv0 = new GameObject($"Armario_Descanso_{cid}").transform; pv0.SetParent(d0.transform.parent, true);
                pv0.position = new Vector3(hg.bounds.center.x, d0.bounds.min.y, d0.bounds.center.z);
                d0.transform.SetParent(pv0, true); if (h0) h0.transform.SetParent(pv0, true); if (t0) t0.transform.SetParent(pv0, true);
                if (!d0.GetComponent<Collider>()) d0.gameObject.AddComponent<BoxCollider>();
                var dr0 = pv0.gameObject.AddComponent<TOBDoor>(); dr0.isLocker = true; dr0.openAngle = 105f; dr0.swingTime = 0.5f;
                float top = fl.bounds.max.y;
                var in0 = new GameObject("Interior").transform; in0.SetParent(pv0, true); in0.position = new Vector3(sh.bounds.center.x, top + 0.03f, sh.bounds.center.z);
                var ex0 = new GameObject("Salida").transform; ex0.SetParent(pv0, true); ex0.position = new Vector3(sh.bounds.center.x, top, d0.bounds.center.z + 0.7f);
                var sp0 = pv0.gameObject.AddComponent<TOBHidingSpot>(); sp0.door = dr0; sp0.inside = in0; sp0.exitPoint = ex0;
                pv0.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                Log.AppendLine($"Armario del cuarto NW3 {cid} convertido en escondite en {pv0.position:F2}");
            }
            // ---- el jugador empieza en la garita
            var mateo = Object.FindFirstObjectByType<MateoPlayerController>();
            if (mateo)
            {
                var cc = mateo.GetComponent<CharacterController>(); bool was = cc && cc.enabled; if (cc) cc.enabled = false;
                mateo.transform.position = new Vector3(cb.center.x - 2.4f, cb.min.y + 0.02f, cb.center.z + 0.1f);
                mateo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                if (cc) cc.enabled = was;
                Log.AppendLine($"Mateo ahora empieza en la garita: {mateo.transform.position:F2}");
            }
            Log.AppendLine($"silla {cb.center:F2}, ojos {eye.position:F2}, monitor {monitorC:F2}, cámaras {list.Count}");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Dump("OK");
        }

        private static void Dump(string end)
        {
            Log.AppendLine(end); Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/GuardSetup.txt", Log.ToString()); Debug.Log("[TOBGuardSetup]\n" + Log);
        }
    }
}
