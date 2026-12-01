using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace TurnOfBlood.V013.Editor
{
 [Serializable] public class P13 { public string role,surface,asset_kind,room_id,core,door_id;public bool decorative_no_collider; }
 [Serializable] public class O13 { public string name,mesh,group;public float[] matrix;public P13 props; }
 [Serializable] public class Proto13 { public string id,source,group;public string[] mats; }
 [Serializable] public class M13 { public string name,baseTexture,grimeTexture,heightTexture;public float[] color,emission;public float metallic,roughness,emissionStrength,grime,texScale,mapSpace;public int mode;public bool transparent,alphaClip; }
 [Serializable] public class L13 {public string name,type;public float energy;public float[] color,position,rotation;public bool interior;}
 [Serializable] public class Proxy13 {public string name;public float[] matrix,center,size;}
 [Serializable] public class Map13 { public string source_file;public O13[] objects;public Proto13[] prototypes;public M13[] materials;public L13[] lights;public Proxy13[] collisionProxies; }
 public static class TOBImportV013
 {
  public const string Root="Assets/TOB_Blender_V013";
  public const string ScenePath=Root+"/Scenes/TOB_Hospital_Prueba_V013.unity";
  public const string Report=@"D:\TurnOfBlood_Blender\UNITY_TRANSFER_V013";
  static Matrix4x4 C{get{var m=Matrix4x4.zero;m[0,0]=-1;m[1,2]=1;m[2,1]=-1;m[3,3]=1;return m;}}
  static Matrix4x4 Mat(float[] a){var m=Matrix4x4.zero;for(int r=0;r<4;r++)for(int c=0;c<4;c++)m[r,c]=a[r*4+c];return m;}
  static Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
  static Color ColorOf(float[] c)=>new Color(c[0],c[1],c[2],c.Length>3?c[3]:1);
  static string Safe(string n)=>string.Concat(n.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_'));
  static void Pose(Transform t,float[] values)
  {var m=C*Mat(values)*C.inverse;Vector3 scale=new Vector3(m.GetColumn(0).magnitude,m.GetColumn(1).magnitude,m.GetColumn(2).magnitude);if(m.determinant<0)scale.x=-scale.x;t.localPosition=m.GetColumn(3);t.localRotation=Quaternion.LookRotation(m.GetColumn(2),m.GetColumn(1));t.localScale=scale;}
  static Texture2D Texture(string path)=>string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/"+path);
  public static void QueueBuild(){EditorApplication.delayCall+=()=>{try{Build();}catch(Exception e){File.WriteAllText(Report+"/BUILD_ERROR.txt",e.ToString());Debug.LogException(e);}};}
  [MenuItem("Tools/Turn Of Blood/Importar mapa Blender V013")]
  public static void Build()
  {
   if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before importing.");
   if(File.Exists(ScenePath))throw new InvalidOperationException("V013 scene already exists; refusing to overwrite.");
   Directory.CreateDirectory(Root+"/Materials");Directory.CreateDirectory(Root+"/Scenes");Directory.CreateDirectory(Root+"/Backups");
   for(int i=0;i<SceneManager.sceneCount;i++){var sc=SceneManager.GetSceneAt(i);if(sc.isDirty)EditorSceneManager.SaveScene(sc,Root+"/Backups/"+Safe(sc.name)+"_Sesion.unity",true);}
   var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   Map13 data=JsonUtility.FromJson<Map13>(File.ReadAllText(Root+"/MapManifest.json"));
   var shader=Shader.Find("TurnOfBlood/V013 Hospital Lit");if(shader==null)throw new Exception("Hospital shader not compiled.");
   var mat=new Dictionary<string,Material>();int counter=0;
   AssetDatabase.StartAssetEditing();
   try
   {
    foreach(var m in data.materials)
    {
     var target=new Material(m.transparent?Shader.Find("Universal Render Pipeline/Lit"):shader);target.name=m.name;target.enableInstancing=true;
     target.SetColor("_BaseColor",ColorOf(m.color));target.SetFloat("_Metallic",m.metallic);target.SetFloat("_Smoothness",Mathf.Clamp01(1-m.roughness));
     if(Texture(m.baseTexture))target.SetTexture("_BaseMap",Texture(m.baseTexture));
     if(m.transparent){target.SetFloat("_Surface",1);target.SetFloat("_Blend",0);target.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);target.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);target.SetInt("_ZWrite",0);target.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");var col=ColorOf(m.color);col.a=.24f;target.SetColor("_BaseColor",col);target.renderQueue=3000;target.SetOverrideTag("RenderType","Transparent");}
     else {target.SetFloat("_Mode",m.mode);target.SetFloat("_GrimeStrength",m.grime);target.SetFloat("_TexScale",m.texScale);target.SetFloat("_MapSpace",m.mapSpace);target.SetFloat("_Cutoff",m.alphaClip?.3f:0);if(Texture(m.grimeTexture))target.SetTexture("_GrimeMap",Texture(m.grimeTexture));if(Texture(m.heightTexture))target.SetTexture("_HeightMap",Texture(m.heightTexture));}
     var emission=ColorOf(m.emission)*Mathf.Min(m.emissionStrength,.8f);target.SetColor("_EmissionColor",emission);
     AssetDatabase.CreateAsset(target,Root+"/Materials/M_"+(counter++).ToString("D3")+".mat");mat[m.name]=target;
    }
   }
   finally{AssetDatabase.StopAssetEditing();}
   var meshes=new Dictionary<string,Mesh>();var importedMaterials=new Dictionary<string,string[]>();
   foreach(string path in Directory.GetFiles(Root+"/Models","Library_*.fbx").OrderBy(p=>p))
   {
    var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\','/'));
    foreach(var f in asset.GetComponentsInChildren<MeshFilter>(true))
    {
     string id=f.gameObject.name;meshes[id]=f.sharedMesh;importedMaterials[id]=f.GetComponent<Renderer>().sharedMaterials.Select(m=>m?m.name:"").ToArray();
     if((f.transform.localToWorldMatrix.GetColumn(3)).sqrMagnitude>.001f && f.transform.position.sqrMagnitude>.001f)throw new Exception("Unexpected prototype transform "+id);
    }
   }
   if(meshes.Count!=data.prototypes.Length)throw new Exception("Prototype count mismatch: "+meshes.Count+" / "+data.prototypes.Length);
   var protos=data.prototypes.ToDictionary(p=>p.id);var root=new GameObject("TOB_MAPA_BLENDER_V013");var groups=new Dictionary<string,Transform>();var entries=new List<TOBRenderEntry13>();int colliderCount=0;
   foreach(var o in data.objects)
   {
    if(!groups.ContainsKey(o.group)){var group=new GameObject(o.group);group.transform.SetParent(root.transform);groups[o.group]=group.transform;}
    var g=new GameObject(o.name);g.transform.SetParent(groups[o.group],false);Pose(g.transform,o.matrix);if(o.name=="SM_P00_NW3_ArchiveShelf_4")g.transform.position+=TOBMapRuntimeV013.FromBlender(new Vector3(0,4,0));var filter=g.AddComponent<MeshFilter>();filter.sharedMesh=meshes[o.mesh];var renderer=g.AddComponent<MeshRenderer>();
    var names=importedMaterials[o.mesh];renderer.sharedMaterials=names.Select((n,i)=>mat.ContainsKey(n)?mat[n]:mat[protos[o.mesh].mats[Mathf.Min(i,protos[o.mesh].mats.Length-1)]]).ToArray();
    renderer.shadowCastingMode=o.group.StartsWith("City")?ShadowCastingMode.Off:ShadowCastingMode.On;renderer.receiveShadows=true;
    entries.Add(new TOBRenderEntry13{renderer=renderer,group=o.group,role=o.props.role,distance=o.group.StartsWith("City")?380:180});
    if(AddCollider(g,filter.sharedMesh,o))colliderCount++;
   }
   var boundary=new GameObject("Perimetro_Colliders_Simplificados");boundary.transform.SetParent(root.transform);
   foreach(var p in data.collisionProxies){var g=new GameObject(p.name);g.transform.SetParent(boundary.transform);Pose(g.transform,p.matrix);var b=g.AddComponent<BoxCollider>();b.center=C.MultiplyPoint3x4(V(p.center));Vector3 sz=V(p.size);b.size=new Vector3(sz.x,sz.z,sz.y);colliderCount++;}
   var lights=new List<Light>();
   foreach(var l in data.lights)
   {
    if(l.type=="SUN")continue;var go=new GameObject(l.name);go.transform.SetParent(root.transform);go.transform.position=C.MultiplyPoint3x4(V(l.position));var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=ColorOf(l.color);light.intensity=Mathf.Clamp(l.energy/35f,.06f,3);light.range=l.interior?7:14;light.shadows=LightShadows.None;lights.Add(light);
   }
   var moon=new GameObject("Luna_Referencia").AddComponent<Light>();moon.type=LightType.Directional;moon.color=new Color(.50f,.64f,.85f);moon.intensity=.10f;moon.transform.rotation=Quaternion.Euler(38,-30,0);moon.shadows=LightShadows.Hard;
   RenderSettings.skybox=null;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.025f,.032f,.042f);RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.018f,.024f,.030f);RenderSettings.fogDensity=.004f;RenderSettings.reflectionIntensity=.10f;
   var player=new GameObject("Mateo_Prueba_V013");player.layer=2;player.transform.position=TOBMapRuntimeV013.FromBlender(new Vector3(25,-3,.04f));player.transform.rotation=Quaternion.LookRotation(Vector3.back);
   var cc=player.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.30f;cc.center=Vector3.up*.9f;cc.stepOffset=.30f;cc.slopeLimit=50;cc.skinWidth=.025f;cc.minMoveDistance=0;
   var cameraGO=new GameObject("Camara_Mateo");cameraGO.tag="MainCamera";cameraGO.transform.SetParent(player.transform,false);cameraGO.transform.localPosition=Vector3.up*1.65f;var cam=cameraGO.AddComponent<Camera>();cam.fieldOfView=72;cam.nearClipPlane=.05f;cam.farClipPlane=500;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.004f,.006f,.01f);cam.allowHDR=false;cam.allowMSAA=false;cameraGO.AddComponent<AudioListener>();var extra=cam.GetUniversalAdditionalCameraData();extra.renderPostProcessing=false;
   var control=player.AddComponent<HospitalFirstPersonController>();var so=new SerializedObject(control);so.FindProperty("cameraPivot").objectReferenceValue=cameraGO.transform;so.ApplyModifiedPropertiesWithoutUndo();
   var torchGO=new GameObject("Linterna_Mateo");torchGO.transform.SetParent(cameraGO.transform,false);torchGO.transform.localPosition=new Vector3(.16f,-.12f,.12f);var torch=torchGO.AddComponent<Light>();torch.type=LightType.Spot;torch.color=new Color(.91f,.95f,1);torch.lightUnit=LightUnit.Candela;torch.intensity=90;torch.range=23;torch.spotAngle=62;torch.innerSpotAngle=31;torch.shadows=LightShadows.Hard;torch.shadowBias=.025f;torch.shadowNormalBias=.15f;
   var runtime=root.AddComponent<TOBMapRuntimeV013>();runtime.player=player.transform;runtime.playerCamera=cam;runtime.flashlight=torch;runtime.entries=entries.ToArray();runtime.referenceLights=lights.ToArray();runtime.routeJson=File.ReadAllText(Root+"/Routes.json");runtime.reportFolder=Report;runtime.RefreshVisibility();
   EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();Selection.activeGameObject=player;
   File.WriteAllText(Report+"/BUILD_REPORT.json",JsonUtility.ToJson(new BuildReport{scene=ScenePath,objects=data.objects.Length,meshes=meshes.Count,materials=mat.Count,colliders=colliderCount,referenceLights=lights.Count,success=true},true));
   Debug.Log("[TOB V013] Importado mapa en "+ScenePath+"; objetos="+data.objects.Length+", mallas="+meshes.Count+", colliders="+colliderCount);
  }
  static bool AddCollider(GameObject g,Mesh mesh,O13 o)
  {
   string role=o.props.role??"";if(o.props.decorative_no_collider||o.name.StartsWith("TXT_")||o.group.StartsWith("City")||(o.group=="Perimeter"&&o.props.surface!="floor"))return false;
   Bounds b=mesh.bounds;
   if(role.Contains("tree")&&!role.Contains("fallen"))
   {
    var low=mesh.vertices.Where(v=>v.y<b.min.y+.45f).ToArray();float x=low.Length>0?low.Average(v=>v.x):b.center.x;float z=low.Length>0?low.Average(v=>v.z):b.center.z;var col=g.AddComponent<CapsuleCollider>();col.center=new Vector3(x,b.min.y+1.3f,z);col.height=2.6f;col.radius=.55f;return true;
   }
   bool core=o.group=="Hospital_Core"||o.name.Contains("Flight_")||o.name.Contains("MidLanding")||o.name.Contains("Stair")||o.name.Contains("Rail")||o.name.Contains("Guards");
   bool meshCollider=core||o.props.surface=="floor"||new[]{"wall","architecture","window","window_frame","door","door_mechanism","v3_architecture"}.Contains(role)||role.Contains("rock")||role=="city_surface"||(role.Contains("fallen")&&b.size.y>.25f);
   if(meshCollider){var mc=g.AddComponent<MeshCollider>();mc.sharedMesh=mesh;return true;}
   if((role=="furniture"||role=="equipment"||role=="v011_clutter")&&b.size.y>.15f){var bc=g.AddComponent<BoxCollider>();bc.center=b.center;bc.size=b.size;return true;}
   return false;
  }
  [Serializable] public class BuildReport{public bool success;public string scene;public int objects,meshes,materials,colliders,referenceLights;}
  public static string ValidateImport()
  {
   var root=GameObject.Find("TOB_MAPA_BLENDER_V013");if(!root)throw new Exception("No imported map.");var renderers=root.GetComponentsInChildren<MeshRenderer>(true);int bad=renderers.Count(r=>r.sharedMaterials.Any(m=>m==null||!m.shader||m.shader.name.Contains("InternalErrorShader")));Physics.SyncTransforms();
   string[] names={"SM_P00_MainReception","SM_P01_SW3_LuciaBed_0"};var sample=renderers.Take(4).Select(r=>r.name+" "+r.bounds.size.ToString("F3")).ToArray();
   string result="renderers="+renderers.Length+", bad_materials="+bad+", cc="+UnityEngine.Object.FindFirstObjectByType<HospitalFirstPersonController>().GetComponent<CharacterController>().height+"m; samples="+string.Join(";",sample);File.WriteAllText(Report+"/IMPORT_VALIDATION.txt",result);return result;
  }
  public static void QueueWindowsBuild(){EditorApplication.delayCall+=()=>{try{BuildWindows();}catch(Exception e){File.WriteAllText(Report+"/WINDOWS_BUILD_ERROR.txt",e.ToString());Debug.LogException(e);}};}
  public static string ApplyTransferRepairs()
  {
   if(EditorApplication.isPlaying)throw new Exception("Repairs require edit mode.");
   var data=JsonUtility.FromJson<Map13>(File.ReadAllText(Root+"/MapManifest.json"));var boundary=GameObject.Find("Perimetro_Colliders_Simplificados");
   foreach(var p in data.collisionProxies)Pose(boundary.transform.Find(p.name),p.matrix);
   var source=data.objects.First(o=>o.name=="SM_P00_NW3_ArchiveShelf_4");var shelf=GameObject.Find(source.name);Pose(shelf.transform,source.matrix);shelf.transform.position+=TOBMapRuntimeV013.FromBlender(new Vector3(0,4,0));
   Physics.SyncTransforms();var hits=Physics.OverlapBox(shelf.GetComponent<Renderer>().bounds.center,shelf.GetComponent<Renderer>().bounds.extents*.98f).Where(c=>c.gameObject!=shelf&&!c.name.Contains("Floor")).Select(c=>c.name).ToArray();
   if(hits.Length>0)throw new Exception("Relocated shelf overlaps "+string.Join(",",hits));
   EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());return "55 proxy transforms repaired; inherited shelf moved 4 m into its room, no other object overlaps.";
  }
  public static string ValidateCirculation()
  {
   Physics.SyncTransforms();var failures=new List<string>();int stations=0;
   for(int f=-1;f<=3;f++)
   {
    var positions=new List<Vector3>();for(float y=1;y<=35;y+=.6f)positions.Add(new Vector3(25,y,f*3.6f));foreach(float y in new[]{10f,26f})for(float x=1;x<=49;x+=.6f)positions.Add(new Vector3(x,y,f*3.6f));
    foreach(var p in positions)
    {
     Vector3 foot=TOBMapRuntimeV013.FromBlender(p);stations++;
     if(!Physics.Raycast(foot+Vector3.up*.35f,Vector3.down,out var ground,.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){failures.Add("NO_GROUND "+p);continue;}
     foot.y=ground.point.y+.02f;var hits=Physics.OverlapCapsule(foot+Vector3.up*.34f,foot+Vector3.up*1.46f,.30f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
     if(hits.Length>0)failures.Add("BLOCKED "+p+" : "+string.Join(",",hits.Select(h=>h.name)));
    }
   }
   var proxies=GameObject.Find("Perimetro_Colliders_Simplificados").GetComponentsInChildren<BoxCollider>();int boundaryMisses=0,boundaryTests=0;
   foreach(float height in new[]{.9f,1.65f})
   {
    for(float x=-119.5f;x<=169.5f;x+=5){TestBoundary(new Vector3(x,-124.8f,height),Vector3.down);TestBoundary(new Vector3(x,129.5f,height),Vector3.up);}
    for(float y=-124.8f;y<=129.5f;y+=5){TestBoundary(new Vector3(-119.5f,y,height),Vector3.left);TestBoundary(new Vector3(169.5f,y,height),Vector3.right);}
   }
   void TestBoundary(Vector3 p,Vector3 outB){Vector3 point=TOBMapRuntimeV013.FromBlender(p),outDir=TOBMapRuntimeV013.FromBlender(outB);var ray=new Ray(point+outDir*1.5f,-outDir);boundaryTests++;if(!proxies.Any(c=>c.Raycast(ray,out var hit,3.5f)))boundaryMisses++;}
   string text="Hall stations="+stations+"; hall issues="+failures.Count+"; boundary tests="+boundaryTests+"; boundary misses="+boundaryMisses+"\n"+string.Join("\n",failures);File.WriteAllText(Report+"/UNITY_PHYSICS_VALIDATION.txt",text);return text;
  }
  public static void BuildWindows()
  {
   if(EditorApplication.isPlaying)throw new Exception("Stop Play mode before building.");
   Directory.CreateDirectory(Report+"/Build");var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=Report+"/Build/TurnOfBlood_V013.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
   File.WriteAllText(Report+"/WINDOWS_BUILD_RESULT.txt",report.summary.result+"; errors="+report.summary.totalErrors+"; warnings="+report.summary.totalWarnings+"; bytes="+report.summary.totalSize+"; duration="+report.summary.totalTime);
  }
 }
}
