using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TurnOfBlood.V013
{
 [Serializable] public class TOBRoute13 { public string name,level; public Vector3[] points; }
 [Serializable] public class TOBRoutes13 { public TOBRoute13[] routes; }
 [Serializable] public class TOBRenderEntry13 { public Renderer renderer;public string group,role;public float distance; }
 public sealed class TOBMapRuntimeV013:MonoBehaviour
 {
  public Transform player;public Camera playerCamera;public Light flashlight;
  public TOBRenderEntry13[] entries;public Light[] referenceLights;
  public string routeJson;public string reportFolder;
  public int visibleRenderers;public float smoothedFPS;
  float nextRefresh;bool running;float averageDt=.033f;
  public readonly List<string> routeResults=new List<string>();
  [Serializable] public class BenchSample {public string view;public float averageFPS,p95FrameMs;public int frames,visible;public long workingSetBytes;}
  [Serializable] public class BenchReport {public string gpu,cpu;public int width,height;public BenchSample[] samples;}
  static public Vector3 FromBlender(Vector3 p)=>new Vector3(-p.x,p.z,-p.y);
  void Start(){if(Environment.GetCommandLineArgs().Contains("-tobBenchmark"))StartCoroutine(Benchmark());}
  void Update()
  {
   averageDt=Mathf.Lerp(averageDt,Time.unscaledDeltaTime,.025f);smoothedFPS=1f/Mathf.Max(.001f,averageDt);
   var k=Keyboard.current;
   if(k!=null&&!running)
   {
    if(k.fKey.wasPressedThisFrame)flashlight.enabled=!flashlight.enabled;
    if(k.f1Key.wasPressedThisFrame)Teleport(FromBlender(new Vector3(25,10,-3.55f)));
    if(k.f2Key.wasPressedThisFrame)Teleport(FromBlender(new Vector3(25,4,.05f)));
    if(k.f3Key.wasPressedThisFrame)Teleport(FromBlender(new Vector3(25,10,3.65f)));
    if(k.f4Key.wasPressedThisFrame)Teleport(FromBlender(new Vector3(25,10,7.25f)));
    if(k.f5Key.wasPressedThisFrame)Teleport(FromBlender(new Vector3(25,10,10.85f)));
    if(k.f6Key.wasPressedThisFrame)Teleport(FromBlender(new Vector3(25,-8,.05f)));
   }
   if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.4f;RefreshVisibility();}
  }
  public void Teleport(Vector3 p)
  {var cc=player.GetComponent<CharacterController>();cc.enabled=false;player.position=p;cc.enabled=true;Physics.SyncTransforms();RefreshVisibility();}
  public void RefreshVisibility()
  {
   if(!player)return;Vector3 b=new Vector3(-player.position.x,-player.position.z,player.position.y);
   bool inside=b.x>.2f&&b.x<49.8f&&b.y>.2f&&b.y<35.8f;bool staircase=b.y>27&&((b.x<8)||(b.x>42));int floor=Mathf.Clamp(Mathf.FloorToInt((b.z+.3f)/3.6f),-1,3);visibleRenderers=0;
   foreach(var e in entries)
   {
    if(!e.renderer)continue;bool on=true;
    if(inside&&e.group.StartsWith("Hospital_P")&&int.TryParse(e.group.Substring(e.group.Length-2),out int n))on=Mathf.Abs(n-floor)<=(staircase?1:0);
    if(inside&&e.group=="Hospital_B01")on=floor==-1||(staircase&&floor==0);
    float distance=Vector3.Distance(player.position,e.renderer.bounds.ClosestPoint(player.position));
    if(!e.group.StartsWith("Hospital"))on=distance<e.distance;
    if(e.group.StartsWith("City")&&inside&&b.x>4&&b.x<46&&b.y>4&&b.y<32)on=false;
    bool furnishing=e.role=="furniture"||e.role=="equipment"||e.role=="v011_clutter"||e.role=="v012_dressing";
    if(e.group.StartsWith("Hospital")&&furnishing)
    {
     on&=distance<36;
     if(!inside&&e.group.StartsWith("Hospital_P")&&int.TryParse(e.group.Substring(e.group.Length-2),out int otherFloor))on&=Mathf.Abs(otherFloor-floor)<1;
    }
    e.renderer.enabled=on;if(on)visibleRenderers++;
   }
   var nearest=referenceLights.Where(x=>x!=null).OrderBy(x=>(x.transform.position-player.position).sqrMagnitude).Take(8).ToHashSet();
   foreach(var l in referenceLights)if(l)l.enabled=TOBPower.Online&&nearest.Contains(l)&&Vector3.Distance(l.transform.position,player.position)<65;
  }
  public bool showHud=false;
  void OnGUI()
  {
   if(!showHud)return;GUI.color=new Color(.8f,.86f,.8f,.88f);GUI.Label(new Rect(12,10,1100,28),"TURN OF BLOOD · prueba del mapa · WASD mover · Shift correr · F linterna · Esc cursor");
   GUI.Label(new Rect(12,32,1100,28),"F1 sótano · F2 planta baja · F3/F4/F5 pisos · F6 exterior     "+Mathf.RoundToInt(smoothedFPS)+" FPS");
   if(running)GUI.Label(new Rect(12,54,1100,28),"Prueba automática en curso…");
  }
  public void StartStairTests(){if(!running)StartCoroutine(AllStairs());}
  IEnumerator AllStairs()
  {
   running=true;routeResults.Clear();Directory.CreateDirectory(reportFolder);File.WriteAllText(Path.Combine(reportFolder,"STAIR_PLAY_PROGRESS.txt"),"Started "+DateTime.UtcNow.ToString("O")+"\n");var control=player.GetComponent<HospitalFirstPersonController>();bool enabled=control.enabled;control.enabled=false;
   var routes=JsonUtility.FromJson<TOBRoutes13>(routeJson).routes.Where(r=>r.name.Contains("STAIR")).ToArray();
   foreach(var r in routes){yield return Drive(r,false);yield return Drive(r,true);}
   control.enabled=enabled;running=false;Directory.CreateDirectory(reportFolder);File.WriteAllLines(Path.Combine(reportFolder,"STAIR_PLAY_RESULTS.txt"),routeResults);Teleport(FromBlender(new Vector3(25,4,.05f)));
  }
  IEnumerator Drive(TOBRoute13 route,bool reverse)
  {
   Vector3[] points=route.points.Select(FromBlender).ToArray();if(reverse)Array.Reverse(points);Teleport(points[0]+Vector3.up*.025f);var cc=player.GetComponent<CharacterController>();bool ok=true;string reason="";float velocity=0;
   foreach(Vector3 target in points.Skip(1))
   {
    float timer=0;
    while(true)
    {
     Vector3 delta=target-player.position;Vector3 horizontal=new Vector3(delta.x,0,delta.z);
     if(horizontal.magnitude<.075f&&Mathf.Abs(delta.y)<.32f)break;
     if(timer>10){ok=false;reason="stuck at "+player.position.ToString("F2")+" target "+target.ToString("F2");break;}
     float dt=Time.fixedDeltaTime;if(cc.isGrounded&&velocity<0)velocity=-2;else velocity-=22*dt;
     Vector3 motion=horizontal.normalized*Mathf.Min(4.2f*dt,horizontal.magnitude);motion.y=velocity*dt;
     if(horizontal.sqrMagnitude>.001f)player.rotation=Quaternion.LookRotation(horizontal);
     cc.Move(motion);timer+=dt;yield return new WaitForFixedUpdate();
    }
    if(!ok)break;
   }
   string result=route.name+(reverse?" UP":" DOWN")+": "+(ok?"PASS":"FAIL "+reason);routeResults.Add(result);File.AppendAllText(Path.Combine(reportFolder,"STAIR_PLAY_PROGRESS.txt"),result+"\n");Debug.Log("[TOB V013] "+result);
  }
  IEnumerator Benchmark()
  {
   Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Screen.SetResolution(1280,720,FullScreenMode.Windowed);running=true;player.GetComponent<HospitalFirstPersonController>().enabled=false;flashlight.enabled=true;
   var views=new[]{"Exterior_Entrada","Recepcion","Bosque_Ronda","P02_Quirófano"};
   var places=new[]{new Vector3(25,-10,.05f),new Vector3(25,4,.05f),new Vector3(-117.1f,18,.065f),new Vector3(38.2f,12.2f,7.25f)};
   var directions=new[]{Vector3.up,new Vector3(-5,2,0),Vector3.right,Vector3.up};var samples=new List<BenchSample>();Directory.CreateDirectory(reportFolder);
   for(int k=0;k<places.Length;k++)
   {
    Teleport(FromBlender(places[k]));player.rotation=Quaternion.LookRotation(FromBlender(directions[k]));playerCamera.transform.localRotation=Quaternion.identity;yield return new WaitForSecondsRealtime(3);
    var times=new List<float>();float until=Time.realtimeSinceStartup+8;
    while(Time.realtimeSinceStartup<until){yield return null;times.Add(Time.unscaledDeltaTime);}
    float[] sorted=times.OrderBy(x=>x).ToArray();samples.Add(new BenchSample{view=views[k],averageFPS=times.Count/times.Sum(),p95FrameMs=sorted[(int)((sorted.Length-1)*.95f)]*1000,frames=times.Count,visible=visibleRenderers,workingSetBytes=System.Diagnostics.Process.GetCurrentProcess().WorkingSet64});
    ScreenCapture.CaptureScreenshot(Path.Combine(reportFolder,"BUILD_"+views[k]+".png"));yield return new WaitForSecondsRealtime(.5f);
   }
   File.WriteAllText(Path.Combine(reportFolder,"WINDOWS_720P_BENCHMARK.json"),JsonUtility.ToJson(new BenchReport{gpu=SystemInfo.graphicsDeviceName,cpu=SystemInfo.processorType,width=Screen.width,height=Screen.height,samples=samples.ToArray()},true));Application.Quit();
  }
 }
}

