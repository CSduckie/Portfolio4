#if UNITY_EDITOR
// Temporary EDITOR QA harness draft, not production gameplay. The parent may compile/install
// only for verification, then remove it. Synthetic input, ordinary RoomMotor walking and real E.
// Never teleports, grants inventory, disables cameras/transitions, ticks physics or ejects directly.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using MirrorOfLife;

public static class StudentRoomRuntimeQA
{
    const string Folder="E:/Portfolio4/Documentation/Verification/StudentRoom_20261022";
    static readonly string[] Ids={"game_console","lighter","baseball_bat","suitcase","student_weight_1","student_weight_2","student_weight_3"};
    sealed class Step { public string kind,id; public Vector2 point; public Step(string k,string i,Vector2 p){kind=k;id=i;point=p;} }
    static GameSession session;
    static RoomInteractor user;
    static Keyboard keyboard,previousKeyboard;
    static Mouse mouse,previousMouse;
    static Key[] keys=new Key[0];
    static readonly List<Step> steps=new List<Step>();
    static readonly List<object> log=new List<object>();
    static Dictionary<string,LabInteractable> pickups;
    static FieldInfo pitchField;
    static MethodInfo syncCamera;
    static int stepIndex,lastFrame,phase,phaseInputFrame,inputFrame;
    static double started,stepStarted,lastMotionTime,lastTraceTime;
    static Vector3 lastPosition;
    static bool running,cleaning;
    static string failure;
    static string reportPath;

    public static string Status()
    {
        return Newtonsoft.Json.JsonConvert.SerializeObject(new{running,step=stepIndex,total=steps.Count,phase,inputFrame,
            current=running&&stepIndex<steps.Count?steps[stepIndex].kind+":"+steps[stepIndex].id:null,
            mode=session!=null&&session.State!=null?session.State.Mode.ToString():null,
            transitioning=session!=null&&session.IsTransitioning,failure,reportPath,
            position=session!=null&&session.room!=null?V(session.room.transform.position):null},Newtonsoft.Json.Formatting.Indented);
    }

    public static string Start()
    {
        if(running)throw new InvalidOperationException("QA already running; poll Status or Stop first.");
        if(!EditorApplication.isPlaying)throw new InvalidOperationException("Fresh Play Mode required.");
        var scene=SceneManager.GetActiveScene();
        if(scene.path!="Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity")throw new InvalidOperationException("Formal Level02 required.");
        session=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<GameSession>(true)).Single();
        if(!session.HasStarted||session.State.Age!=LifeAge.Student||session.State.Mode!=WorldMode.Room||session.IsTransitioning||session.MenuOpen)
            throw new InvalidOperationException("Wait for fresh student Room initialization and no transition/menu.");
        pickups=Ids.ToDictionary(id=>id,id=>scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<LabInteractable>(true)).Single(p=>p.itemId==id&&p.kind==InteractionKind.Acquire));
        foreach(string id in Ids)if(session.State.Item(id)!=ItemStatus.Available)throw new InvalidOperationException("Fresh available inventory required: "+id);
        user=session.room.GetComponent<RoomInteractor>();
        if(user==null||user.view==null||!session.room.isActiveAndEnabled||!user.isActiveAndEnabled)throw new InvalidOperationException("Production room input/camera must remain enabled.");
        pitchField=typeof(RoomMotor).GetField("pitch",BindingFlags.NonPublic|BindingFlags.Instance);
        syncCamera=typeof(RoomMotor).GetMethod("SyncCamera",BindingFlags.NonPublic|BindingFlags.Instance);
        if(pitchField==null||syncCamera==null)throw new InvalidOperationException("RoomMotor aim API differs; review harness before use.");
        if(InputSystem.devices.Any(d=>d.name=="StudentRoomQA_Keyboard"||d.name=="StudentRoomQA_Mouse"))throw new InvalidOperationException("Another QA input burst is active.");
        steps.Clear();log.Clear();failure=null;stepIndex=0;phase=0;inputFrame=0;lastFrame=-1;keys=new Key[0];
        // Authored room XY ground coordinates in Unity XZ. Waypoints use the central clear lane.
        Walk(0,-.45f);Walk(2.45f,-3.7f);Walk(2.45f,-4.35f);Acquire("suitcase");
        Walk(2.45f,-3.7f);Walk(0,-.45f);Walk(-3.20f,-2.0f);Walk(-3.25f,-3.85f);Acquire("student_weight_1");
        Walk(-3.25f,-3.345f);Acquire("student_weight_2");Walk(-3.25f,-2.84f);Acquire("student_weight_3");
        Walk(-3.25f,-2.05f);Acquire("baseball_bat");Walk(-3.20f,-1.2f);Walk(0,-.45f);
        Walk(3.8f,2.6f);Walk(3.12f,3.55f);Acquire("game_console");Acquire("lighter");
        Walk(3.8f,2.6f);Walk(0,-.45f);Walk(2.6f,-.45f);steps.Add(new Step("mirror","",Vector2.zero));
        previousKeyboard=Keyboard.current;previousMouse=Mouse.current;
        keyboard=InputSystem.AddDevice<Keyboard>("StudentRoomQA_Keyboard");mouse=InputSystem.AddDevice<Mouse>("StudentRoomQA_Mouse");
        started=stepStarted=lastMotionTime=lastTraceTime=EditorApplication.timeSinceStartup;lastPosition=session.room.transform.position;
        reportPath=Path.Combine(Folder,"Runtime_AutomatedTraversal_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+".json");
        running=true;cleaning=false;
        InputSystem.onBeforeUpdate+=BeforeInput;InputSystem.onAfterUpdate+=AfterInput;EditorApplication.update+=Update;
        log.Add(new{kind="start",syntheticInput=true,normalCharacterControllerWalking=true,teleport=false,disableCamera=false,disableTransition=false,
            route=steps.Select(s=>new{s.kind,s.id,point=new[]{s.point.x,s.point.y}}).ToArray()});
        return Status();
    }
    static void Walk(float x,float z){steps.Add(new Step("walk","",new Vector2(x,z)));}
    static void Acquire(string id){steps.Add(new Step("pickup",id,Vector2.zero));}
    static float[] V(Vector3 v){return new[]{v.x,v.y,v.z};}
    static void BeforeInput()
    {
        if(!running||InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
        if(keyboard!=null&&keyboard.added)InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
        if(mouse!=null&&mouse.added)InputSystem.QueueStateEvent(mouse,new MouseState());
    }
    static void AfterInput()
    {
        if(!running||InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
        inputFrame++;if(keyboard!=null&&keyboard.added)keyboard.MakeCurrent();if(mouse!=null&&mouse.added)mouse.MakeCurrent();
    }
    static void Aim(Vector3 target)
    {
        Vector3 d=target-user.view.transform.position;
        float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
        float pitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
        pitch=Mathf.Clamp(pitch,-74,74);
        session.room.transform.rotation=Quaternion.Euler(0,yaw,0); // orientation only; position never assigned
        pitchField.SetValue(session.room,pitch);session.room.view.localRotation=Quaternion.Euler(pitch,0,0);
        syncCamera.Invoke(session.room,new object[]{true});
    }
    static bool RayMatches(LabInteractable target,out float distance)
    {
        RaycastHit hit;distance=-1;
        if(!Physics.Raycast(user.view.transform.position,user.view.transform.forward,out hit,session.tuning.interactionDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
        distance=hit.distance;return hit.collider.GetComponentInParent<LabInteractable>()==target;
    }
    static void Next()
    {
        keys=new Key[0];stepIndex++;phase=0;phaseInputFrame=inputFrame;stepStarted=lastMotionTime=EditorApplication.timeSinceStartup;lastPosition=session.room.transform.position;
    }
    static void Update()
    {
        if(!running)return;
        try{
            if(!EditorApplication.isPlaying||session==null){Fail("Play ended before traversal completed.");return;}
            if(SceneManager.GetActiveScene().path!="Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity"){Fail("Active scene changed unexpectedly.");return;}
            if(Time.frameCount==lastFrame)return;lastFrame=Time.frameCount;
            double now=EditorApplication.timeSinceStartup;
            if(now-started>180){Fail("Overall traversal timed out.");return;}
            if(now-stepStarted>20){Fail("Step timed out: "+steps[stepIndex].kind+" "+steps[stepIndex].id);return;}
            if(now-lastTraceTime>.4){lastTraceTime=now;log.Add(new{kind="trace",step=stepIndex,phase,frame=Time.frameCount,position=V(session.room.transform.position),mode=session.State.Mode.ToString()});}
            if(stepIndex>=steps.Count){Complete();return;}
            var step=steps[stepIndex];
            if(step.kind=="walk"){
                if(!session.RoomInputActive)throw new InvalidOperationException("Room input blocked during natural walk.");
                var p=session.room.transform.position;var d=new Vector3(step.point.x-p.x,0,step.point.y-p.z);
                if(d.magnitude<=.16f){keys=new Key[0];log.Add(new{kind="waypoint",step=stepIndex,position=V(p),remaining=d.magnitude});Next();return;}
                if((p-lastPosition).sqrMagnitude>.0025f){lastPosition=p;lastMotionTime=now;}
                if(now-lastMotionTime>2){Fail("Walking stalled on real collision at step "+stepIndex+"; inspect room geometry instead of teleporting.");return;}
                session.room.AlignView(Quaternion.LookRotation(d,Vector3.up));keys=new[]{Key.W};return;
            }
            var target=step.kind=="pickup"?pickups[step.id]:session.transition.mirrorSurface.GetComponent<LabInteractable>();
            if(target==null)throw new InvalidOperationException("Target functional root missing.");
            if(phase==0){keys=new Key[0];phaseInputFrame=inputFrame;phase=1;}
            if(phase==1){
                var solid=target.GetComponent<Collider>();if(solid==null||!solid.enabled)throw new InvalidOperationException("Target root Collider unavailable.");
                Aim(solid.bounds.center);
                if(inputFrame-phaseInputFrame<2)return;
                float distance;if(!RayMatches(target,out distance)){
                    if(now-stepStarted>3)throw new InvalidOperationException("Real current-view ray cannot reach "+(step.kind=="pickup"?step.id:"mirror")+" from authored approach.");return;
                }
                log.Add(new{kind="realRayPassed",id=step.kind=="pickup"?step.id:"mirror",distance,position=V(session.room.transform.position),eye=V(user.view.transform.position)});
                keys=new[]{Key.E};phaseInputFrame=inputFrame;phase=2;return;
            }
            if(phase==2){
                if(inputFrame-phaseInputFrame<3)return;
                keys=new Key[0];phaseInputFrame=inputFrame;phase=3;return;
            }
            if(phase==3){
                if(inputFrame-phaseInputFrame<2)return;
                if(step.kind=="pickup"){
                    bool owned=session.State.Item(step.id)==ItemStatus.Owned;
                    int count=session.State.OwnedItems.Count(id=>id==step.id);
                    int visible=target.GetComponentsInChildren<Renderer>(true).Count(r=>r.enabled&&r.gameObject.activeInHierarchy);
                    int colliders=target.GetComponentsInChildren<Collider>(true).Count(c=>c.enabled&&c.gameObject.activeInHierarchy);
                    log.Add(new{kind="pickedWithSyntheticE",id=step.id,owned,ownedOccurrences=count,visibleRenderers=visible,activeColliders=colliders});
                    if(!owned||count!=1||visible!=0||colliders!=0||user.IsHolding||user.IsPlacing)throw new InvalidOperationException("Pickup state/hide invariant failed: "+step.id);
                    Next();return;
                }
                if(session.IsTransitioning)return;
                if(session.State.Mode!=WorldMode.Side)throw new InvalidOperationException("Real E did not complete mirror entry.");
                log.Add(new{kind="naturalMirrorEntryComplete",frame=Time.frameCount,mode=session.State.Mode.ToString(),ownedItems=session.State.OwnedItems.ToArray()});Next();Complete();
            }
        }catch(Exception e){Fail(e.ToString());}
    }
    static void Fail(string reason){failure=reason;log.Add(new{kind="failure",reason,frame=Time.frameCount});Cleanup(false);}
    static void Complete(){Cleanup(true);}
    public static string Stop(){if(running){failure="Stopped by operator";Cleanup(false);}return Status();}
    static void Cleanup(bool success)
    {
        if(cleaning)return;cleaning=true;running=false;keys=new Key[0];
        InputSystem.onBeforeUpdate-=BeforeInput;InputSystem.onAfterUpdate-=AfterInput;EditorApplication.update-=Update;
        if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
        if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
        if(previousKeyboard!=null&&previousKeyboard.added)previousKeyboard.MakeCurrent();
        if(previousMouse!=null&&previousMouse.added)previousMouse.MakeCurrent();
        var report=new{success,failure,syntheticInput=true,ordinaryRoomMotor=true,inventoryGranted=false,playerTeleported=false,camerasDisabled=false,transitionDisabled=false,
            temporaryDevicesRemoved=true,elapsed=EditorApplication.timeSinceStartup-started,stepsCompleted=stepIndex,totalSteps=steps.Count,log};
        Directory.CreateDirectory(Folder);File.WriteAllText(reportPath,Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
        Debug.Log("StudentRoomRuntimeQA "+(success?"PASS":"STOP")+": "+reportPath+(failure!=null?" / "+failure:""));
        cleaning=false;
    }
}
#endif
