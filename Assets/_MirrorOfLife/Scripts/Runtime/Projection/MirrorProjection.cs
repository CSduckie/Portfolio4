using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace MirrorOfLife
{
    // Each block keeps its own orthographic hull. Empty space between blocks stays empty.
    [DefaultExecutionOrder(100)]
    public sealed class MirrorProjection : MonoBehaviour
    {
        public GameSession session;
        public Transform mirrorSurface;
        [Tooltip("Magnifies carryable block silhouettes around each block's centre without resizing the physical toy. Keep at 1 for ordinary mirrors.")]
        [Min(.01f)] public float blockGeometryScale = 1f;
        [Header("Placed room blocks")]
        public CarryableBlock[] blocks = new CarryableBlock[0];
        public ProjectedPlatform platformPrefab;
        [Tooltip("Tint each projected silhouette with its room block's base color.")]
        public bool matchBlockColors;
        [Header("Confirmed platform gravity")]
        [Tooltip("Confirmed blocks become solid immediately and fall in room and mirror views. Disable for the previous static preview/entry workflow.")]
        public bool confirmedPlatformsUseGravity=true;
        [Tooltip("Student weights start falling after mirror entry; older scenes keep their existing live gravity.")]
        public bool gravityOnlyInSide;
        [Min(0f)] public float projectionGravityAcceleration=22f;
        [Min(.1f)] public float maximumProjectionFallSpeed=14f;
        [Min(.0005f)] public float projectionGroundClearance=.002f;
        [Header("Single-block prototype compatibility")]
        public LabInteractable source;
        public ProjectedPlatform preview;
        public ProjectedPlatform[] platforms;
        public bool IsCandidateVisible { get; private set; }
        public bool IsPending { get { return pending != null; } }
        public int CandidateCount { get { return candidates.Count; } }
        public Vector2[] CandidateHull { get { return candidateHull == null ? new Vector2[0] : (Vector2[])candidateHull.Clone(); } }
        private sealed class Snapshot
        {
            public string id;
            public LabInteractable prop;
            public CarryableBlock block;
            public Vector2[] hull;
            public float z;
            public ProjectedBlockGravity motion;
        }
        private readonly List<Snapshot> candidates = new List<Snapshot>();
        private List<Snapshot> pending;
        private CapsuleCollider gravityCharacterQuery;
        private int pendingAge;
        private Vector2[] candidateHull;
        private readonly Dictionary<int, Dictionary<string, ProjectedPlatform>> published =
            new Dictionary<int, Dictionary<string, ProjectedPlatform>>();
        private readonly Dictionary<int, Dictionary<string, ProjectedBlockGravity>> gravityMotions =
            new Dictionary<int, Dictionary<string, ProjectedBlockGravity>>();
        private readonly Dictionary<string, ProjectedPlatform> previews = new Dictionary<string, ProjectedPlatform>();
        private readonly List<GameObject> runtimeObjects = new List<GameObject>();
        private RoomInteractor Interactor { get { return session.checkpoints.interactor; } }


        public bool GravityRunning
        {
            get { return confirmedPlatformsUseGravity && session!=null && session.State!=null &&
                !session.MenuOpen && !session.IsTransitioning && !IsPending && (!gravityOnlyInSide || (session.State.Mode == WorldMode.Side && session.SideRunning)); }
        }
        private void Update() { TickGravity(Time.deltaTime); }
        public ProjectedBlockGravity GetGravity(string blockId,LifeAge age)
        {
            Dictionary<string,ProjectedBlockGravity> list;ProjectedBlockGravity motion;
            if(blockId==null || !gravityMotions.TryGetValue((int)age,out list)) return null;
            return list.TryGetValue(blockId,out motion) && motion!=null ? motion : null;
        }
        private ProjectedBlockGravity RegisterGravity(CarryableBlock block,Vector2[] hull,float z,int age)
        {
            string id=block.blockId;
            if(string.IsNullOrWhiteSpace(id)) return null;
            var existing=GetGravity(id,(LifeAge)age);
            if(existing!=null && existing.SourceBlock==block) return existing;
            var platform=PublishedFor(id,age);
            Vector2 min=hull[0],max=hull[0];
            foreach(var p in hull) { min=Vector2.Min(min,p);max=Vector2.Max(max,p); }
            Vector2 center=(min+max)*.5f;
            platform.transform.SetPositionAndRotation(new Vector3(center.x,center.y,z),Quaternion.identity);
            platform.transform.localScale=Vector3.one;
            platform.puzzleId=block.puzzleId;
            platform.Configure(hull,z,session.tuning.projectionDepth,true,BlockVisual(block.GetComponent<LabInteractable>()));
            var motion=platform.GetComponent<ProjectedBlockGravity>();
            if(motion==null) motion=platform.gameObject.AddComponent<ProjectedBlockGravity>();
            motion.Initialize(this,block,(LifeAge)age,hull,z);
            var sourceWeight = block.GetComponent<StudentWeight>();
            if (sourceWeight != null)
            {
                var weight = platform.GetComponent<StudentWeight>();
                if (weight == null) weight = platform.gameObject.AddComponent<StudentWeight>();
                weight.mass = sourceWeight.mass;
                weight.SetHeld(false);
                if (!matchBlockColors)
                    platform.GetComponent<Renderer>().sharedMaterial = block.GetComponentInChildren<Renderer>().sharedMaterial;
            }
            Dictionary<string,ProjectedBlockGravity> list;
            if(!gravityMotions.TryGetValue(age,out list))
            { list=new Dictionary<string,ProjectedBlockGravity>();gravityMotions[age]=list; }
            list[id]=motion;
            return motion;
        }
        // Capture before closing the grid, while its orthographic composition is still locked.
        public void ConfirmBlock(CarryableBlock block)
        {
            if(!confirmedPlatformsUseGravity || block==null || !block.IsSuspended || session==null || session.State==null) return;
            Vector2[] hull;
            if(TryProject(block.GetComponent<LabInteractable>(),out hull))
                RegisterGravity(block,hull,session.side.transform.position.z,(int)session.State.Age);
            UpdatePreview();
        }
        public bool CanRemoveBlock(CarryableBlock block)
        {
            if (block == null || block.GetComponent<BookProjectionSource>() == null || session == null ||
                session.State == null || session.side == null || session.side.SupportCollider == null) return true;
            var platform = GetPlatform(block.blockId, session.State.Age);
            return platform == null || !platform.HasSnapshot || platform.solid == null || !platform.solid.enabled ||
                !session.side.SupportCollider.transform.IsChildOf(platform.transform);
        }
        public void RemoveBlock(CarryableBlock block)
        {
            if(block==null || !CanRemoveBlock(block)) return;
            ClearBlockProjection(block);
        }
        private void ClearBlockProjection(CarryableBlock block)
        {
            foreach(var age in gravityMotions.Values)
                foreach(var entry in age.ToArray())
                    if(entry.Value==null || entry.Value.SourceBlock==block)
                    {
                        if(entry.Value!=null) entry.Value.Stop();
                        age.Remove(entry.Key);
                    }
            candidates.RemoveAll(item=>item.block==block);
            candidateHull=candidates.Count==0 ? null : (Vector2[])candidates[0].hull.Clone();
        }
        private void CleanupGravity()
        {
            foreach(var age in gravityMotions.Values)
                foreach(var entry in age.ToArray())
                    if(entry.Value==null || entry.Value.SourceBlock==null ||
                        !entry.Value.SourceBlock.isActiveAndEnabled || !entry.Value.SourceBlock.IsSuspended)
                    {
                        if(entry.Value!=null) entry.Value.Stop();
                        age.Remove(entry.Key);
                    }
        }
        public void TickGravity(float dt)
        {
            CleanupGravity();
            if(!GravityRunning || dt<=0f) return;
            float remaining=Mathf.Min(dt,1f);
            while(remaining>.000001f)
            {
                float step=Mathf.Min(.02f,remaining);
                Dictionary<string,ProjectedBlockGravity> age;
                if(gravityMotions.TryGetValue((int)session.State.Age,out age))
                    foreach(var motion in age.Values.Where(m=>m!=null && m.Platform!=null &&
                        m.Platform.HasSnapshot && !m.IsExpired && m.gameObject.activeInHierarchy)
                        .OrderBy(m=>m.Platform.solid.bounds.min.y).ToArray())
                        motion.Tick(step);
                remaining-=step;
            }
        }
        private void EnsureConfirmedGravity()
        {
            if(!confirmedPlatformsUseGravity) return;
            foreach(var prop in ConfirmedSources())
            {
                var block=prop.GetComponent<CarryableBlock>();
                if(block==null || GetGravity(block.blockId,session.State.Age)!=null) continue;
                Vector2[] hull;
                if(TryProject(prop,out hull))
                    RegisterGravity(block,hull,session.side.transform.position.z,(int)session.State.Age);
            }
        }
        private bool TrySnapshot(LabInteractable prop,out Snapshot snapshot)
        {
            snapshot=null;
            var block=prop.GetComponent<CarryableBlock>();
            var motion=GetGravity(Id(prop),session.State.Age);
            Vector2[] hull;float z=session.side.transform.position.z;
            if(motion!=null && motion.SourceBlock==block && block!=null && block.IsSuspended)
            {
                if(motion.IsExpired || !motion.Platform.HasSnapshot) return false;
                hull=motion.WorldHull;z=motion.PlaneZ;
            }
            else { motion=null;if(!TryProject(prop,out hull)) return false; }
            snapshot=new Snapshot { id=Id(prop),prop=prop,block=block,hull=hull,z=z,motion=motion };
            return true;
        }
        private bool GravityPlatformOverlapsCharacter(ProjectedBlockGravity motion,CharacterController actor)
        {
            // CharacterController penetration queries miss shallow contacts, especially under
            // nonuniform scale. Match the full world capsule used by gravity's clearance cast.
            if(gravityCharacterQuery==null)
            {
                var queryObject=new GameObject("GravityCapsuleQuery_Runtime");
                queryObject.hideFlags=HideFlags.DontSave;queryObject.layer=2;
                queryObject.transform.position=new Vector3(0,-10000,0);
                gravityCharacterQuery=queryObject.AddComponent<CapsuleCollider>();
                gravityCharacterQuery.isTrigger=true;gravityCharacterQuery.enabled=false;
            }
            Bounds bounds=actor.bounds;Vector3 scale=actor.transform.lossyScale;
            gravityCharacterQuery.center=Vector3.zero;gravityCharacterQuery.direction=1;
            gravityCharacterQuery.height=bounds.size.y;
            gravityCharacterQuery.radius=Mathf.Min(bounds.extents.y,
                actor.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
            var solid=motion.Platform.solid;
            // PhysX needs an initialized capsule shape. The trigger lives far from gameplay and
            // is enabled only during this synchronous query; no physics step or callback runs.
            gravityCharacterQuery.enabled=true;
            try
            {
                Physics.SyncTransforms();
                Vector3 direction;float distance;
                if (Physics.ComputePenetration(solid,solid.transform.position,solid.transform.rotation,
                    gravityCharacterQuery,bounds.center,Quaternion.identity,out direction,out distance)) return distance>.003f;
                // Match respawn validation when PhysX cannot return a convex contact direction.
                float half=Mathf.Max(0f,gravityCharacterQuery.height*.5f-gravityCharacterQuery.radius);
                return Physics.OverlapCapsule(bounds.center+Vector3.up*half,bounds.center-Vector3.up*half,
                    Mathf.Max(.001f,gravityCharacterQuery.radius-.003f),Physics.AllLayers,QueryTriggerInteraction.Ignore).Contains(solid);
            }
            finally {gravityCharacterQuery.enabled=false;}
        }

        private void LateUpdate()
        {
            if (session.State.Mode == WorldMode.Room && !session.MenuOpen && !session.IsTransitioning) UpdatePreview();
        }
        private string Id(LabInteractable prop)
        {
            var block = prop == null ? null : prop.GetComponent<CarryableBlock>();
            return block != null ? block.blockId : "legacy_source";
        }
        private List<LabInteractable> ConfirmedSources()
        {
            var selected = new List<LabInteractable>();
            if (blocks != null)
            {
                foreach (var block in blocks.OrderBy(b => b != null && b.gameObject == (source == null ? null : source.gameObject) ? 0 : 1))
                {
                    if (block == null || !block.isActiveAndEnabled || !block.IsSuspended) continue;
                    var prop = block.GetComponent<LabInteractable>();
                    if (prop != null && prop.AgeAllowed && !selected.Contains(prop)) selected.Add(prop);
                }
            }
            return selected;
        }
        private List<LabInteractable> SelectedSources()
        {
            var selected = ConfirmedSources();
            // Only the positioning phase previews the active block; ordinary carrying stays unprojected.
            var held = Interactor.HeldProp;
            if (Interactor.IsPlacing && held != null && held.kind == InteractionKind.Move && held.AgeAllowed && !selected.Contains(held))
                selected.Add(held);
            return selected.OrderBy(p => p == source ? 0 : 1).ToList();
        }
        public ProjectedPlatform[] GetPlatforms(LifeAge age)
        {
            var result = new List<ProjectedPlatform>();
            Dictionary<string, ProjectedPlatform> list;
            if (published.TryGetValue((int)age, out list))
                foreach (var platform in list.Values)
                    if (platform != null && platform.HasSnapshot && !result.Contains(platform)) result.Add(platform);
            var legacy = LegacyPlatform((int)age);
            if (legacy != null && legacy.HasSnapshot && !result.Contains(legacy)) result.Add(legacy);
            return result.ToArray();
        }
        public ProjectedPlatform GetPlatform(string blockId, LifeAge age)
        {
            Dictionary<string, ProjectedPlatform> list; ProjectedPlatform platform;
            if (published.TryGetValue((int)age, out list))
                return list.TryGetValue(blockId, out platform) ? platform : null;
            return source != null && blockId == Id(source) ? LegacyPlatform((int)age) : null;
        }
        public ProjectedPlatform GetPreview(string blockId)
        {
            var motion=GetGravity(blockId,session.State.Age);
            if(motion!=null && !motion.IsExpired && motion.Platform.HasSnapshot) return motion.Platform;
            int index = candidates.FindIndex(item => item.id == blockId);
            if (index < 0) return null;
            if (index == 0 && preview != null) return preview;
            ProjectedPlatform result;
            return previews.TryGetValue(blockId, out result) ? result : null;
        }
        public Vector2[] GetCandidateHull(string blockId)
        {
            var motion=GetGravity(blockId,session.State.Age);
            if(motion!=null) return motion.WorldHull;
            var item = candidates.FirstOrDefault(candidate => candidate.id == blockId);
            return item == null ? new Vector2[0] : (Vector2[])item.hull.Clone();
        }
        private ProjectedPlatform LegacyPlatform(int age)
        {
            return platforms != null && age >= 0 && age < platforms.Length ? platforms[age] : null;
        }
        private Renderer BlockVisual(LabInteractable prop)
        {
            return matchBlockColors && prop != null ? prop.visual : null;
        }
        private void HidePreviews()
        {
            if (preview != null) preview.SetVisible(false);
            foreach (var item in previews.Values) if (item != null) item.SetVisible(false);
        }
        private void SetPublishedVisible(int age, bool visible)
        {
            var legacy = LegacyPlatform(age); if (legacy != null) legacy.SetVisible(visible);
            Dictionary<string, ProjectedPlatform> list;
            if (published.TryGetValue(age, out list))
                foreach (var item in list.Values) if (item != null) item.SetVisible(visible);
        }
        private ProjectedPlatform CreateRuntimePlatform(string name, int age)
        {
            var template = platformPrefab != null ? platformPrefab : preview != null ? preview : LegacyPlatform(age);
            ProjectedPlatform result;
            if (template != null) result = Instantiate(template);
            else
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(ProjectedPlatform));
                result = go.GetComponent<ProjectedPlatform>();
            }
            result.name = name;
            result.gameObject.hideFlags = HideFlags.DontSave;
            var legacy = LegacyPlatform(age);
            result.transform.SetParent(legacy != null ? legacy.transform.parent : preview != null ? preview.transform.parent : transform, false);
            result.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            result.transform.localScale = Vector3.one;
            result.gameObject.SetActive(true);
            result.ClearSnapshot();
            result.GetComponent<MeshFilter>().sharedMesh = null;
            runtimeObjects.Add(result.gameObject);
            return result;
        }
        private ProjectedPlatform PreviewFor(string id, bool first, int age)
        {
            if (first && preview != null) return preview;
            ProjectedPlatform result;
            if (!previews.TryGetValue(id, out result) || result == null)
            {
                result = CreateRuntimePlatform("ProjectionPreview_Runtime_" + id, age);
                previews[id] = result;
            }
            return result;
        }
        private ProjectedPlatform PublishedFor(string id, int age)
        {
            Dictionary<string, ProjectedPlatform> list;
            if (!published.TryGetValue(age, out list)) { list = new Dictionary<string, ProjectedPlatform>(); published[age] = list; }
            ProjectedPlatform result;
            if (list.TryGetValue(id, out result) && result != null) return result;
            var legacy = LegacyPlatform(age);
            if (legacy != null && !list.Values.Contains(legacy)) result = legacy;
            else result = CreateRuntimePlatform("ProjectedPlatform_Runtime_" + ((LifeAge)age) + "_" + id, age);
            list[id] = result;
            return result;
        }
        public bool UpdatePreview()
        {
            if (IsPending) return IsCandidateVisible;
            CleanupGravity();EnsureConfirmedGravity();
            IsCandidateVisible = false; candidateHull = null; candidates.Clear();
            HidePreviews();
            int age = (int)session.State.Age;
            SetPublishedVisible(age, true);
            var selected = SelectedSources();
            if (selected.Count == 0) return false;
            var ids = new HashSet<string>();
            foreach (var prop in selected)
            {
                Snapshot snapshot;
                // Confirmed platforms keep their captured world pose as they fall.
                if (!TrySnapshot(prop,out snapshot)) continue;
                if (string.IsNullOrWhiteSpace(snapshot.id) || !ids.Add(snapshot.id)) continue;
                candidates.Add(snapshot);
            }
            if (candidates.Count == 0) return false;
            // A placement preview remains available even while looking away from the mirror.
            // Facing the mirror is validated only when a real entry is requested.
            for (int i = 0; i < candidates.Count; i++)
            {
                var entry = candidates[i];
                if(entry.motion!=null) entry.motion.Platform.SetVisible(true);
                else PreviewFor(entry.id, i == 0, age).Configure(entry.hull, entry.z, session.tuning.projectionDepth, false, BlockVisual(entry.prop));
            }
            candidateHull = (Vector2[])candidates[0].hull.Clone();
            if(!candidates.Any(item=>item.motion!=null)) SetPublishedVisible(age, false);
            IsCandidateVisible = true;
            return true;
        }
        public bool TryGetProjectedHull(LabInteractable prop, out List<Vector2> hull)
        {
            Vector2[] projected;
            bool valid = TryProject(prop, out projected);
            hull = valid ? new List<Vector2>(projected) : new List<Vector2>();
            return valid;
        }
        public Vector3 BlockProjectionPoint(LabInteractable prop, Vector3 roomPoint)
        {
            if (prop == null || prop.GetComponent<CarryableBlock>() == null) return roomPoint;
            var book = prop.GetComponent<BookProjectionSource>();
            if (book != null && book.isActiveAndEnabled) return roomPoint;
            // Preserve the source centre: placement's inverse mapping still positions the
            // physical block correctly, while grid footprints and published hulls agree.
            Vector3 center = prop.transform.position;
            return center + (roomPoint - center) * Mathf.Max(.01f, blockGeometryScale);
        }
        private bool TryProject(LabInteractable prop, out Vector2[] hull)
        {
            hull = null;
            if (prop == null || mirrorSurface == null || session == null || session.sideCamera == null || session.side == null) return false;
            float distance = -Vector3.Dot(prop.transform.position - mirrorSurface.position, mirrorSurface.forward);
            if (distance <= 0.05f || distance > session.tuning.projectionMaxDistance) return false;
            var book = prop.GetComponent<BookProjectionSource>();
            if (book != null && book.isActiveAndEnabled) return TryProjectBook(prop, book, out hull);
            var points = new List<Vector2>();
            foreach (var filter in prop.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = BlockProjectionPoint(prop, filter.transform.TransformPoint(vertex));
                    Vector3 p = mirrorSurface.InverseTransformPoint(point);
                    points.Add(new Vector2(p.x, p.y));
                }
            }
            var outline = ClipToMirror(ConvexHull(points));
            if (outline.Count < 3) return false;
            var camera = session.sideCamera;
            Rect crop = MirrorTransition.FitView(mirrorSurface.lossyScale.x / mirrorSurface.lossyScale.y, camera.aspect);
            float z = session.side.transform.position.z;
            float cameraDepth = Vector3.Dot(new Vector3(camera.transform.position.x, camera.transform.position.y, z) - camera.transform.position,
                camera.transform.forward);
            hull = outline.Select(p => {
                Vector3 w = camera.ViewportToWorldPoint(new Vector3(crop.x + (p.x + 0.5f) * crop.width,
                    crop.y + (p.y + 0.5f) * crop.height, cameraDepth));
                return new Vector2(w.x, w.y);
            }).ToArray();
            return Mathf.Abs(SignedArea(hull)) >= 0.01f;
        }

        private bool TryProjectBook(LabInteractable prop, BookProjectionSource book, out Vector2[] hull)
        {
            hull = null;
            Vector3 scale = book.projectionScale;
            float units = book.worldUnitsPerSourceUnit;
            if (!Finite(scale.x) || !Finite(scale.y) || !Finite(scale.z) || !Finite(units) ||
                scale.x <= 0 || scale.y <= 0 || scale.z <= 0 || units <= 0) return false;
            Vector3 center = mirrorSurface.InverseTransformPoint(prop.transform.position);
            if (!Finite(center.x) || !Finite(center.y) || center.x < -.5f || center.x > .5f || center.y < -.5f || center.y > .5f) return false;
            var camera = session.sideCamera;
            Rect crop = MirrorTransition.FitView(mirrorSurface.lossyScale.x / mirrorSurface.lossyScale.y, camera.aspect);
            float z = session.side.transform.position.z;
            float cameraDepth = Vector3.Dot(new Vector3(camera.transform.position.x, camera.transform.position.y, z) - camera.transform.position,
                camera.transform.forward);
            Vector3 worldCenter = camera.ViewportToWorldPoint(new Vector3(crop.x + (center.x + .5f) * crop.width,
                crop.y + (center.y + .5f) * crop.height, cameraDepth));
            var points = new List<Vector2>();
            // A dedicated shape avoids projecting decorative cover text and page details.
            var shape = book.projectionShape;
            var filters = shape != null && shape.transform.IsChildOf(prop.transform) &&
                shape.gameObject.activeInHierarchy && shape.sharedMesh != null && shape.sharedMesh.isReadable
                ? new[] { shape } : prop.GetComponentsInChildren<MeshFilter>();
            foreach (var filter in filters)
            {
                if (filter.sharedMesh == null) continue;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    Vector3 local = prop.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    Vector3 offset = prop.transform.TransformVector(Vector3.Scale(local, scale));
                    Vector2 point = new Vector2(worldCenter.x + Vector3.Dot(offset, mirrorSurface.right) * units,
                        worldCenter.y + Vector3.Dot(offset, mirrorSurface.up) * units);
                    if (!Finite(point.x) || !Finite(point.y)) return false;
                    points.Add(point);
                }
            }
            var outline = ConvexHull(points);
            if (outline.Count < 3 || Mathf.Abs(SignedArea(outline.ToArray())) < .01f) return false;
            hull = outline.ToArray();
            return true;
        }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        public bool OverlapsConfirmedProjection(Vector2[] hull,string exceptBlockId)
        {
            if(hull==null || hull.Length<3) return false;
            foreach(var other in ConfirmedSources())
            {
                if(Id(other)==exceptBlockId) continue;
                Snapshot snapshot;
                if(TrySnapshot(other,out snapshot) && ConvexHullsOverlap(hull,snapshot.hull,.003f)) return true;
            }
            return false;
        }
        private static bool ConvexHullsOverlap(Vector2[] a,Vector2[] b,float tolerance)
        {
            for(int shape=0;shape<2;shape++)
            {
                var polygon=shape==0 ? a : b;
                for(int i=0;i<polygon.Length;i++)
                {
                    Vector2 edge=polygon[(i+1)%polygon.Length]-polygon[i];
                    if(edge.sqrMagnitude<.00000001f) continue;
                    Vector2 axis=new Vector2(-edge.y,edge.x).normalized;
                    float minA=float.PositiveInfinity,maxA=float.NegativeInfinity;
                    float minB=float.PositiveInfinity,maxB=float.NegativeInfinity;
                    foreach(var p in a) { float d=Vector2.Dot(p,axis); minA=Mathf.Min(minA,d); maxA=Mathf.Max(maxA,d); }
                    foreach(var p in b) { float d=Vector2.Dot(p,axis); minB=Mathf.Min(minB,d); maxB=Mathf.Max(maxB,d); }
                    // A shared edge or corner is a valid tiled placement.
                    if(Mathf.Min(maxA,maxB)-Mathf.Max(minA,minB)<=tolerance) return false;
                }
            }
            return true;
        }
        public bool PrepareEntry()
        {
            if (IsPending) return true;
            var grid = Interactor.gridPlacement;
            if (Interactor.IsHolding && ((grid != null && grid.isActiveAndEnabled) ||
                Interactor.HeldProp.GetComponent<BookProjectionSource>() != null))
            {
                session.Tell("Confirm placement or press C to return the held block before entering.");
                return false;
            }
            if (Interactor.IsPlacing)
            { session.Tell("Confirm or cancel the current placement before entering."); return false; }
            // Commit selection is independent from the more permissive live preview selection.
            var selected = ConfirmedSources();
            bool legacyHeld = selected.Count == 0 && Interactor.IsHolding && Interactor.HeldProp == source;
            if (legacyHeld) selected.Add(source);
            var commit = new List<Snapshot>();
            var ids = new HashSet<string>();
            foreach (var prop in selected)
            {
                Snapshot snapshot;
                if (!TrySnapshot(prop,out snapshot))
                {
                    if (legacyHeld)
                    { session.Tell("Carry the block in front of the mirror, inside its opening."); return false; }
                    continue;
                }
                if (string.IsNullOrWhiteSpace(snapshot.id) || !ids.Add(snapshot.id))
                { session.Tell("Every projected block needs a unique blockId."); return false; }
                commit.Add(snapshot);
            }
            if (commit.Count > 0 && Vector3.Dot(session.roomCamera.transform.forward, mirrorSurface.forward) < 0.35f)
            { session.Tell("Face the mirror before entering."); return false; }
            // Validate every confirmed candidate before freezing or changing published collision.
            foreach (var item in commit)
            {
                var actor = session.side.GetComponent<CharacterController>();
                if (item.motion!=null ? GravityPlatformOverlapsCharacter(item.motion,actor) : HullOverlapsBounds(item.hull, actor.bounds))
                { session.Tell("A projection overlaps Jay. Move that block to a clear position."); return false; }
                var book = item.prop.GetComponent<BookProjectionSource>();
                string reason;
                if (book != null && book.isActiveAndEnabled &&
                    !ProjectedPlacementValidator.CanEnter(session, item.prop, item.hull, out reason))
                { session.Tell(reason); return false; }
            }
            pendingAge = (int)session.State.Age;
            pending = commit.Select(item => new Snapshot { id = item.id, prop = item.prop, block = item.block,
                hull = (Vector2[])item.hull.Clone(), z = item.z, motion=item.motion }).ToList();
            // The transition image now shows only the frozen batch that will actually be published.
            HidePreviews();
            candidates.Clear(); candidates.AddRange(pending);
            candidateHull = pending.Count == 0 ? null : (Vector2[])pending[0].hull.Clone();
            IsCandidateVisible = pending.Count > 0;
            for (int i = 0; i < pending.Count; i++)
                if(pending[i].motion==null)
                    PreviewFor(pending[i].id, i == 0, pendingAge).Configure(pending[i].hull, pending[i].z, session.tuning.projectionDepth, false, BlockVisual(pending[i].prop));
            SetPublishedVisible(pendingAge, pending.Count == 0 || pending.Any(item=>item.motion!=null));
            foreach (var item in pending) if (item.block != null) item.block.FreezeForEntry();
            return true;
        }
        public void CommitEntry()
        {
            if (pending != null)
            {
                var keep = new HashSet<string>(pending.Select(p => p.id));
                Dictionary<string, ProjectedPlatform> old;
                if (published.TryGetValue(pendingAge, out old))
                    foreach (var entry in old) if (!keep.Contains(entry.Key) && entry.Value != null) entry.Value.ClearSnapshot();
                if (pending.Count == 0)
                {
                    var legacy = LegacyPlatform(pendingAge); if (legacy != null) legacy.ClearSnapshot();
                }
                foreach (var item in pending)
                {
                    var platform = PublishedFor(item.id, pendingAge);
                    platform.puzzleId = item.block != null ? item.block.puzzleId : "bridge_" + pendingAge;
                    if(item.motion!=null && item.motion.Platform==platform && platform.HasSnapshot) continue;
                    if(confirmedPlatformsUseGravity && item.block!=null && item.block.IsSuspended)
                        RegisterGravity(item.block,item.hull,item.z,pendingAge);
                    else platform.Configure(item.hull, item.z, session.tuning.projectionDepth, true, BlockVisual(item.prop));
                }
                pending = null;
            }
            HidePreviews(); IsCandidateVisible = false;
            SetPublishedVisible((int)session.State.Age, true);
        }
        public void CancelEntry()
        {
            if (pending != null)
                foreach (var item in pending) if (item.block != null) item.block.CancelEntryFreeze();
            pending = null; HidePreviews(); IsCandidateVisible = false;
            if (session != null && session.State != null) SetPublishedVisible((int)session.State.Age, true);
        }
        public void ClearOnRoomReturn()
        {
            // Restoring room gravity is separate and happens after the actor adopts the exit view.
            if (session.State.Mode != WorldMode.Room || session.IsTransitioning) return;
            int age = (int)session.State.Age;
            Dictionary<string,ProjectedBlockGravity> motions;
            if(gravityMotions.TryGetValue(age,out motions))
            {
                foreach(var motion in motions.Values) if(motion!=null) motion.Stop();
                motions.Clear();
            }
            Dictionary<string, ProjectedPlatform> list;
            if (published.TryGetValue(age, out list))
                foreach (var item in list.Values) if (item != null) item.ClearSnapshot();
            var legacy = LegacyPlatform(age); if (legacy != null) legacy.ClearSnapshot();
            pending = null; candidates.Clear(); candidateHull = null;
            HidePreviews(); IsCandidateVisible = false;
        }
        public void ResetUnfinished(string puzzleId)
        {
            if (session.State.CompletedPuzzles.Contains(puzzleId)) return;
            CancelEntry(); Interactor.ReturnHeld();
            if (blocks != null)
                foreach (var block in blocks)
                    if (block != null && block.puzzleId == puzzleId)
                    {
                        // The checkpoint service returns Jay to safe ground in this
                        // same reset. Clear the complete source/shadow lifecycle even
                        // when ordinary pickup would preserve his current support.
                        ClearBlockProjection(block); block.ResetHome();
                    }
            if (platforms != null)
                foreach (var platform in platforms)
                    if (platform != null && platform.puzzleId == puzzleId) platform.ClearSnapshot();
            foreach (var age in published.Values)
                foreach (var platform in age.Values)
                    if (platform != null && platform.puzzleId == puzzleId) platform.ClearSnapshot();
            candidates.Clear(); candidateHull = null;
        }
        private void OnDisable() { if (session != null && session.State != null) CancelEntry(); }
        private void OnDestroy()
        {
            if(gravityCharacterQuery!=null) Destroy(gravityCharacterQuery.gameObject);
            foreach (var item in runtimeObjects) if (item != null) Destroy(item);
        }
        public static bool HullOverlapsBounds(Vector2[] hull, Bounds bounds)
        {
            // SAT against the character's conservative XY bounds avoids filling an entire batch's gaps.
            Vector2 center = new Vector2(bounds.center.x, bounds.center.y);
            Vector2 extent = new Vector2(bounds.extents.x + 0.02f, bounds.extents.y + 0.02f);
            var axes = new List<Vector2> { Vector2.right, Vector2.up };
            for (int i = 0; i < hull.Length; i++)
            {
                Vector2 edge = hull[(i + 1) % hull.Length] - hull[i];
                if (edge.sqrMagnitude > 0.000001f) axes.Add(new Vector2(-edge.y, edge.x).normalized);
            }
            foreach (var axis in axes)
            {
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                foreach (var point in hull) { float p = Vector2.Dot(point, axis); min = Mathf.Min(min, p); max = Mathf.Max(max, p); }
                float middle = Vector2.Dot(center, axis);
                float radius = Mathf.Abs(axis.x) * extent.x + Mathf.Abs(axis.y) * extent.y;
                if (max < middle - radius || min > middle + radius) return false;
            }
            return true;
        }
        private static float Cross(Vector2 a, Vector2 b, Vector2 c)
        { return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); }
        private static float SignedArea(Vector2[] p)
        {
            float area = 0;
            for (int i = 0; i < p.Length; i++)
            { var a = p[i]; var b = p[(i + 1) % p.Length]; area += a.x * b.y - b.x * a.y; }
            return area * 0.5f;
        }
        private static List<Vector2> ConvexHull(List<Vector2> points)
        {
            var p = points.Distinct().OrderBy(v => v.x).ThenBy(v => v.y).ToList();
            if (p.Count < 3) return p;
            var lower = new List<Vector2>(); var upper = new List<Vector2>();
            foreach (var v in p)
            {
                while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], v) <= 0) lower.RemoveAt(lower.Count - 1);
                lower.Add(v);
            }
            for (int i = p.Count - 1; i >= 0; i--)
            {
                var v = p[i];
                while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], v) <= 0) upper.RemoveAt(upper.Count - 1);
                upper.Add(v);
            }
            lower.RemoveAt(lower.Count - 1); upper.RemoveAt(upper.Count - 1); lower.AddRange(upper); return lower;
        }
        private static List<Vector2> ClipToMirror(List<Vector2> polygon)
        {
            for (int edge = 0; edge < 4 && polygon.Count > 0; edge++)
            {
                int axis = edge < 2 ? 0 : 1; float border = edge % 2 == 0 ? -0.5f : 0.5f; bool minimum = edge % 2 == 0;
                var output = new List<Vector2>(); Vector2 previous = polygon[polygon.Count - 1];
                bool wasInside = minimum ? previous[axis] >= border : previous[axis] <= border;
                foreach (Vector2 current in polygon)
                {
                    bool inside = minimum ? current[axis] >= border : current[axis] <= border;
                    if (inside != wasInside)
                    {
                        float t = (border - previous[axis]) / (current[axis] - previous[axis]);
                        output.Add(Vector2.Lerp(previous, current, t));
                    }
                    if (inside) output.Add(current);
                    previous = current; wasInside = inside;
                }
                polygon = output;
            }
            return polygon;
        }
    }
}


