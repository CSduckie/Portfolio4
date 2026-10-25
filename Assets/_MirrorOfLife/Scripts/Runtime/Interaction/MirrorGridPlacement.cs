using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife
{
    // Optional on a room actor: scenes without this component retain free placement.
    [DisallowMultipleComponent]
    public sealed class MirrorGridPlacement : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor interactor;
        public Material gridMaterial;
        [Min(.05f)] public float cellSize=1f;
        [Min(.1f)] public float planeDistance=1f;
        public Vector2 gridOrigin=Vector2.zero;
        [Min(.05f)] public float repeatDelay=.30f;
        [Min(.03f)] public float repeatInterval=.12f;
        [Tooltip("Distance towards the 2D camera; keep the grid in front of the map's visible face.")]
        [Min(.01f)] public float gridFrontOffset=1.03f;
        [Tooltip("Align and unfold the mirror image before opening the placement board.")]
        public bool animatePlacementEntry=true;
        public bool IsActive { get; private set; }
        public bool IsReady { get { return IsActive && session!=null && !session.IsTransitioning; } }
        public Vector2Int Cell { get; private set; }
        public bool BlocksRoomInput { get { return IsActive || stoppedFrame==Time.frameCount; } }
        private LabInteractable prop;
        private int quarterTurns, stoppedFrame=-1;
        private Vector2Int repeatDirection;
        private float nextRepeat;
        private bool roomEnabled, sideEnabled, roomAudio, sideAudio;
        private GameObject gridRoot;
        private readonly Dictionary<Renderer,Color> originalPreviewColors=new Dictionary<Renderer,Color>();
        private Transform Surface { get { return session.projection.mirrorSurface; } }
        private float Size { get { return Mathf.Max(.05f,cellSize); } }
        public Rect WorldRect
        {
            get
            {
                if(session==null || session.sideCamera==null || session.projection==null || Surface==null)
                    return new Rect();
                var camera=session.sideCamera;
                Vector3 scale=Surface.lossyScale;
                Rect crop=MirrorTransition.FitView(Mathf.Abs(scale.x/scale.y),camera.aspect);
                float z=session.side.transform.position.z;
                float depth=Vector3.Dot(new Vector3(camera.transform.position.x,camera.transform.position.y,z)
                    -camera.transform.position,camera.transform.forward);
                Vector3 a=camera.ViewportToWorldPoint(new Vector3(crop.xMin,crop.yMin,depth));
                Vector3 b=camera.ViewportToWorldPoint(new Vector3(crop.xMax,crop.yMax,depth));
                return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
            }
        }
        public Vector2 CellCenter(Vector2Int cell)
        { return gridOrigin+new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size); }
        private void Awake()
        {
            if(interactor==null) interactor=GetComponent<RoomInteractor>();
            if(session==null && interactor!=null) session=interactor.session;
            if(interactor!=null) interactor.gridPlacement=this;
        }
        public bool Begin(LabInteractable block)
        {
            if(!isActiveAndEnabled) return false;
            if(IsActive) return prop==block;
            if(block==null || session==null || session.State==null || session.projection==null ||
                session.State.Mode!=WorldMode.Room || session.MenuOpen || session.IsTransitioning) return false;
            // The presentation applies the same composition to the feed and the playable camera.
            session.presentation.SyncMirrorView();
            prop=block; quarterTurns=0;
            var roomListener=session.roomCamera.GetComponent<AudioListener>();
            var sideListener=session.sideCamera.GetComponent<AudioListener>();
            roomEnabled=session.roomCamera.enabled; sideEnabled=session.sideCamera.enabled;
            roomAudio=roomListener!=null && roomListener.enabled; sideAudio=sideListener!=null && sideListener.enabled;
            IsActive=true;
            prop.transform.rotation=Surface.rotation;
            Vector2 min,max;
            if(!Footprint(out min,out max)) { Stop(); return false; }
            Vector2Int lo,hi;
            if(!CellRange(max-min,out lo,out hi)) { Stop(); return false; }
            var jay=session.side.transform.position;
            Cell=new Vector2Int(Mathf.FloorToInt((jay.x+2f-gridOrigin.x)/Size),
                Mathf.FloorToInt((jay.y-gridOrigin.y)/Size));
            Cell=new Vector2Int(Mathf.Clamp(Cell.x,lo.x,hi.x),Mathf.Clamp(Cell.y,lo.y,hi.y));
            ApplyPose();
            repeatDirection=Vector2Int.zero; nextRepeat=0f;
            DrawGrid();
            UpdatePreviewColor();
            if(animatePlacementEntry && session.transition!=null && session.transition.isActiveAndEnabled)
            {
                if(!session.transition.BeginPlacement(this)) { Stop(); return false; }
            }
            else CompleteEntry();
            return true;
        }
        public void CompleteEntry()
        {
            if(!IsReady || !isActiveAndEnabled || session.State==null || session.State.Mode!=WorldMode.Room) return;
            var roomListener=session.roomCamera.GetComponent<AudioListener>();
            var sideListener=session.sideCamera.GetComponent<AudioListener>();
            if(roomListener!=null) roomListener.enabled=false;
            if(sideListener!=null) sideListener.enabled=false;
            session.roomCamera.enabled=false;
            session.sideCamera.enabled=true;
            if(sideListener!=null) sideListener.enabled=true;
            session.UpdateCursor();
            session.Notify();
        }
        private Vector2 MirrorToWorld(Vector3 roomPoint)
        {
            Vector3 local=Surface.InverseTransformPoint(roomPoint);
            Rect rect=WorldRect;
            return new Vector2(rect.xMin+(local.x+.5f)*rect.width,rect.yMin+(local.y+.5f)*rect.height);
        }
        private Vector3 WorldToMirror(Vector2 point)
        {
            Rect rect=WorldRect;
            return Surface.TransformPoint(new Vector3((point.x-rect.xMin)/rect.width-.5f,
                (point.y-rect.yMin)/rect.height-.5f,0f))-Surface.forward*Mathf.Clamp(planeDistance,.1f,session.tuning.projectionMaxDistance);
        }
        private bool Footprint(out Vector2 min,out Vector2 max)
        {
            min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            if(prop==null) return false;
            bool found=false;
            foreach(var filter in prop.GetComponentsInChildren<MeshFilter>())
            {
                if(filter.sharedMesh==null) continue;
                foreach(var vertex in filter.sharedMesh.vertices)
                {
                    Vector3 roomPoint=session.projection.BlockProjectionPoint(prop,filter.transform.TransformPoint(vertex));
                    Vector2 point=MirrorToWorld(roomPoint);
                    min=Vector2.Min(min,point); max=Vector2.Max(max,point); found=true;
                }
            }
            return found && max.x-min.x>.001f && max.y-min.y>.001f;
        }
        private bool CellRange(Vector2 footprint,out Vector2Int lo,out Vector2Int hi)
        {
            Rect rect=WorldRect;
            var count=new Vector2Int(Mathf.Max(1,Mathf.CeilToInt(footprint.x/Size-.001f)),
                Mathf.Max(1,Mathf.CeilToInt(footprint.y/Size-.001f)));
            lo=new Vector2Int(Mathf.CeilToInt((rect.xMin-gridOrigin.x)/Size-.0001f),
                Mathf.CeilToInt((rect.yMin-gridOrigin.y)/Size-.0001f));
            hi=new Vector2Int(Mathf.FloorToInt((rect.xMax-gridOrigin.x)/Size+.0001f)-count.x,
                Mathf.FloorToInt((rect.yMax-gridOrigin.y)/Size+.0001f)-count.y);
            return hi.x>=lo.x && hi.y>=lo.y;
        }
        private void ApplyPose()
        {
            prop.transform.rotation=Surface.rotation*Quaternion.Euler(0f,0f,quarterTurns*90f);
            Vector2 min,max;
            if(!Footprint(out min,out max)) return;
            Vector2 width=max-min;
            Vector2 occupied=new Vector2(Mathf.Max(1,Mathf.CeilToInt(width.x/Size-.001f))*Size,
                Mathf.Max(1,Mathf.CeilToInt(width.y/Size-.001f))*Size);
            Vector2 targetCenter=gridOrigin+new Vector2(Cell.x*Size,Cell.y*Size)+occupied*.5f;
            Vector2 centerOffset=(min+max)*.5f-MirrorToWorld(prop.transform.position);
            prop.transform.position=WorldToMirror(targetCenter-centerOffset);
            Physics.SyncTransforms();
        }
        public bool TryMove(Vector2Int direction)
        {
            if(!CanAcceptInput() || Mathf.Abs(direction.x)+Mathf.Abs(direction.y)!=1) return false;
            Vector2 min,max; Vector2Int lo,hi;
            if(!Footprint(out min,out max) || !CellRange(max-min,out lo,out hi)) return false;
            Vector2Int next=Cell+direction;
            if(next.x<lo.x || next.x>hi.x || next.y<lo.y || next.y>hi.y) return false;
            Cell=next; ApplyPose(); UpdatePreviewColor(); return true;
        }
        public bool Rotate(int turns)
        {
            if(!CanAcceptInput() || turns==0) return false;
            int previous=quarterTurns; Quaternion rotation=prop.transform.rotation; Vector3 position=prop.transform.position;
            quarterTurns=((quarterTurns+turns)%4+4)%4;
            prop.transform.rotation=Surface.rotation*Quaternion.Euler(0f,0f,quarterTurns*90f);
            Vector2 min,max; Vector2Int lo,hi;
            if(!Footprint(out min,out max) || !CellRange(max-min,out lo,out hi) ||
                Cell.x<lo.x || Cell.x>hi.x || Cell.y<lo.y || Cell.y>hi.y)
            { quarterTurns=previous; prop.transform.SetPositionAndRotation(position,rotation); return false; }
            ApplyPose(); UpdatePreviewColor(); return true;
        }
        private bool CanAcceptInput()
        { return isActiveAndEnabled && IsReady && prop!=null && session.State.Mode==WorldMode.Room && !session.MenuOpen && !session.IsTransitioning; }
        public void Tick()
        {
            if(!IsActive) return;
            if(session.State.Mode!=WorldMode.Room)
            { if(interactor!=null) interactor.ReturnHeld(); else Stop(); return; }
            if(session.IsTransitioning)
            {
                // Our own entrance keeps the frozen board alive; C can still abort it cleanly.
                if(session.transition.IsPlacementTransition)
                {
                    if(session.input.CancelPressed)
                    { if(interactor!=null) interactor.ReturnHeld(); else Stop(); }
                    return;
                }
                if(interactor!=null) interactor.ReturnHeld(); else Stop();
                return;
            }
            if(gridRoot!=null) gridRoot.SetActive(!session.MenuOpen);
            if(session.MenuOpen) { repeatDirection=Vector2Int.zero; return; }
            var pressed=session.input.GridMovePressed;
            var held=session.input.GridMoveHeld;
            Vector2Int direction=pressed!=Vector2Int.zero ? Cardinal(pressed) : Cardinal(held);
            if(direction==Vector2Int.zero) repeatDirection=Vector2Int.zero;
            else if(pressed!=Vector2Int.zero || repeatDirection!=direction)
            {
                TryMove(direction); repeatDirection=direction; nextRepeat=Time.unscaledTime+repeatDelay;
            }
            else if(Time.unscaledTime>=nextRepeat)
            { TryMove(direction); nextRepeat=Time.unscaledTime+repeatInterval; }
            int turn=session.input.GridQuarterTurn;
            if(turn!=0) Rotate(turn);
            UpdatePreviewColor();
        }
        private static Vector2Int Cardinal(Vector2Int value)
        { return value.x!=0 ? new Vector2Int(value.x,0) : new Vector2Int(0,value.y); }
        public bool CanConfirm()
        {
            if(!CanAcceptInput()) return false;
            Vector2 min,max;
            if(!Footprint(out min,out max)) return false;
            Rect rect=WorldRect;
            if(min.x<rect.xMin-.001f || min.y<rect.yMin-.001f ||
                max.x>rect.xMax+.001f || max.y>rect.yMax+.001f) return false;
            var carryable=prop.GetComponent<CarryableBlock>();
            if(carryable==null || !carryable.CanOccupyCurrentPose()) return false;
            session.projection.UpdatePreview();
            Vector2[] hull=session.projection.GetCandidateHull(carryable.blockId);
            string reason;
            return ProjectedPlacementValidator.CanPlace(session,prop,hull,out reason);
        }
        private void UpdatePreviewColor()
        {
            if(prop==null || session.projection==null) return;
            bool valid=CanConfirm();
            var block=prop.GetComponent<CarryableBlock>();
            if(block==null) return;
            var preview=session.projection.GetPreview(block.blockId);
            if(preview==null) return;
            var renderer=preview.GetComponent<Renderer>();
            if(renderer==null) return;
            if(!originalPreviewColors.ContainsKey(renderer))
                originalPreviewColors[renderer]=renderer.sharedMaterial!=null && renderer.sharedMaterial.HasProperty("_BaseColor")
                    ? renderer.sharedMaterial.GetColor("_BaseColor") : Color.white;
            var properties=new MaterialPropertyBlock(); renderer.GetPropertyBlock(properties);
            properties.SetColor("_BaseColor",valid ? originalPreviewColors[renderer] : new Color(1f,.22f,.2f,.8f));
            renderer.SetPropertyBlock(properties);
        }
        private void DrawGrid()
        {
            if(gridRoot!=null) Destroy(gridRoot);
            gridRoot=new GameObject("MirrorPlacementGrid_Runtime"); gridRoot.hideFlags=HideFlags.DontSave;
            Rect rect=WorldRect; float z=session.side.transform.position.z-Mathf.Max(gridFrontOffset,session.tuning.projectionDepth*.5f+.03f);
            int minX=Mathf.CeilToInt((rect.xMin-gridOrigin.x)/Size);
            int maxX=Mathf.FloorToInt((rect.xMax-gridOrigin.x)/Size);
            int minY=Mathf.CeilToInt((rect.yMin-gridOrigin.y)/Size);
            int maxY=Mathf.FloorToInt((rect.yMax-gridOrigin.y)/Size);
            for(int x=minX;x<=maxX;x++)
                Line(new Vector3(gridOrigin.x+x*Size,rect.yMin,z),new Vector3(gridOrigin.x+x*Size,rect.yMax,z));
            for(int y=minY;y<=maxY;y++)
                Line(new Vector3(rect.xMin,gridOrigin.y+y*Size,z),new Vector3(rect.xMax,gridOrigin.y+y*Size,z));
        }
        private void Line(Vector3 a,Vector3 b)
        {
            var go=new GameObject("GridLine",typeof(LineRenderer)); go.transform.SetParent(gridRoot.transform,false);
            var line=go.GetComponent<LineRenderer>();
            line.sharedMaterial=gridMaterial; line.useWorldSpace=true; line.positionCount=2;
            line.SetPosition(0,a); line.SetPosition(1,b); line.startWidth=line.endWidth=.012f;
            line.startColor=line.endColor=Color.white;
            line.shadowCastingMode=ShadowCastingMode.Off; line.receiveShadows=false;
        }
        public void Stop()
        {
            bool active=IsActive; IsActive=false; prop=null; repeatDirection=Vector2Int.zero;
            if(session!=null && session.transition!=null) session.transition.CancelPlacement(this);
            if(gridRoot!=null) { gridRoot.SetActive(false); Destroy(gridRoot); gridRoot=null; }
            foreach(var entry in originalPreviewColors)
            {
                if(entry.Key==null) continue;
                var properties=new MaterialPropertyBlock(); entry.Key.GetPropertyBlock(properties);
                properties.SetColor("_BaseColor",entry.Value); entry.Key.SetPropertyBlock(properties);
            }
            originalPreviewColors.Clear();
            if(!active || session==null || session.State==null) return;
            stoppedFrame=Time.frameCount;
            if(session.State.Mode==WorldMode.Room && !session.IsTransitioning)
            {
                var roomListener=session.roomCamera.GetComponent<AudioListener>();
                var sideListener=session.sideCamera.GetComponent<AudioListener>();
                if(roomListener!=null) roomListener.enabled=false;
                if(sideListener!=null) sideListener.enabled=false;
                session.roomCamera.enabled=roomEnabled; session.sideCamera.enabled=sideEnabled;
                if(roomListener!=null) roomListener.enabled=roomAudio;
                if(sideListener!=null) sideListener.enabled=sideAudio;
            }
            else session.RestoreWorldView();
        }
        private void OnDisable()
        { if(IsActive && interactor!=null) interactor.ReturnHeld(); Stop(); }
        private void OnDestroy() { Stop(); }
    }
}

