using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    public sealed class MirrorCalibrationTests
    {
        private GameObject root;
        private GameSession session;
        private MirrorProjection projection;
        private Transform surface;
        private LabInteractable block;
        private MirrorGridPlacement grid;
        private readonly List<Object> extraObjects = new List<Object>();

        private GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform);
            return go;
        }

        [SetUp] public void SetUp()
        {
            root = new GameObject("MirrorCalibrationFixture");
            root.SetActive(false);
            session = root.AddComponent<GameSession>();
            session.tuning = ScriptableObject.CreateInstance<GameTuning>();
            extraObjects.Add(session.tuning);
            projection = root.AddComponent<MirrorProjection>();
            session.projection = projection;
            projection.session = session;
            surface = Child("Mirror").transform;
            surface.localScale = new Vector3(3.36f, 1.85f, .02f);
            projection.mirrorSurface = surface;
            session.sideCamera = Child("SideCamera").AddComponent<Camera>();
            session.sideCamera.orthographic = true;
            session.sideCamera.orthographicSize = 5.6f;
            session.sideCamera.aspect = 16f / 9f;
            session.sideCamera.transform.position = new Vector3(0, 0, -20);
            session.side = Child("SideActor").AddComponent<SideMotor>();
            grid = Child("Placement").AddComponent<MirrorGridPlacement>();
            grid.session = session;
            var toy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            toy.transform.SetParent(root.transform);
            toy.transform.localScale = Vector3.one * .16875f;
            toy.AddComponent<CarryableBlock>();
            block = toy.GetComponent<LabInteractable>();
            typeof(MirrorGridPlacement).GetField("prop", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(grid, block);
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(root);
            foreach (var item in extraObjects) if (item != null) Object.DestroyImmediate(item);
            extraObjects.Clear();
        }

        private void PlaceAtNormalizedCenter(float rotation)
        {
            block.transform.SetPositionAndRotation(surface.TransformPoint(new Vector3(.18f, .12f, 0)) - surface.forward,
                surface.rotation * Quaternion.Euler(0, 0, rotation));
        }

        private Vector2[] Footprint()
        {
            var args = new object[] { Vector2.zero, Vector2.zero };
            bool valid = (bool)typeof(MirrorGridPlacement).GetMethod("Footprint", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(grid, args);
            Assert.IsTrue(valid);
            return new[] { (Vector2)args[0], (Vector2)args[1] };
        }

        [TestCase(0f)]
        [TestCase(25f)]
        [TestCase(90f)]
        public void DoubledApertureKeepsTheSameProjectedHullAndGridFootprintWithoutEnlargingToy(float rotation)
        {
            PlaceAtNormalizedCenter(rotation);
            Assert.IsTrue(projection.TryGetProjectedHull(block, out var before));
            var footprint = Footprint();
            var toyScale = block.transform.localScale;
            var worldRect = grid.WorldRect;
            surface.localScale = new Vector3(6.72f, 3.70f, .02f);
            projection.blockGeometryScale = 2f;
            PlaceAtNormalizedCenter(rotation);
            Assert.IsTrue(projection.TryGetProjectedHull(block, out var after));
            Assert.AreEqual(before.Count, after.Count);
            for (int i = 0; i < before.Count; i++) Assert.Less(Vector2.Distance(before[i], after[i]), .0001f);
            var calibrated = Footprint();
            Assert.Less(Vector2.Distance(footprint[0], calibrated[0]), .0001f);
            Assert.Less(Vector2.Distance(footprint[1], calibrated[1]), .0001f);
            Assert.AreEqual(worldRect, grid.WorldRect);
            Assert.AreEqual(toyScale, block.transform.localScale);
        }

        [Test] public void CalibrationLeavesNonBlockPropsAndExplicitBookProjectionAlone()
        {
            projection.blockGeometryScale = 2f;
            var other = Child("BubbleWand").AddComponent<LabInteractable>();
            Vector3 point = new Vector3(2, 3, 4);
            Assert.AreEqual(point, projection.BlockProjectionPoint(other, point));
            var bookObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            extraObjects.Add(bookObject);
            bookObject.AddComponent<CarryableBlock>();
            var book = bookObject.AddComponent<BookProjectionSource>();
            Assert.IsTrue(book.isActiveAndEnabled);
            Assert.AreEqual(point, projection.BlockProjectionPoint(bookObject.GetComponent<LabInteractable>(), point));
        }

        [TestCase(60f)]
        [TestCase(70f)]
        public void TallMirrorFitsAtGroundedEyeHeightWithoutCameraTilt(float fieldOfView)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            extraObjects.Add(floor);
            floor.transform.position = new Vector3(0, -.085f, 0);
            floor.transform.localScale = new Vector3(30, .2f, 30);
            var motor = Child("RoomActor").AddComponent<RoomMotor>();
            session.room = motor;
            motor.session = session;
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            controller.height = 1.4f;
            controller.center = new Vector3(0, .7f, 0);
            controller.radius = .3f;
            controller.skinWidth = .03f;
            controller.stepOffset = .15f;
            motor.transform.position = new Vector3(0, .045f, -3);
            var eye = Child("Eye").transform;
            eye.SetParent(motor.transform, false);
            eye.localPosition = new Vector3(0, 1.26f, 0);
            motor.view = eye;
            session.roomCamera = Child("RoomCamera").AddComponent<Camera>();
            session.roomCamera.fieldOfView = fieldOfView;
            session.roomCamera.aspect = 16f / 9f;
            session.tuning.mirrorStandOff = 3.8f;
            surface.SetPositionAndRotation(new Vector3(4.4295f, 2.23f, -.45f), Quaternion.Euler(0, 90, 0));
            surface.localScale = new Vector3(6.72f, 3.70f, .02f);
            var transition = Child("Transition").AddComponent<MirrorTransition>();
            transition.session = session;
            transition.mirrorSurface = surface;
            transition.groundAlignedView = true;
            transition.transitCamera = Child("TransitCamera").AddComponent<Camera>();
            transition.transitCamera.fieldOfView = fieldOfView;
            transition.transitCamera.aspect = 16f / 9f;
            Physics.SyncTransforms();
            Quaternion facing = Quaternion.LookRotation(surface.forward, Vector3.up);
            Vector3 aligned = (Vector3)typeof(MirrorTransition).GetMethod("AlignedPosition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(transition, new object[] { facing });
            Assert.AreEqual(1.305f, aligned.y, .006f);
            Assert.Greater(aligned.x, -4.675f + controller.radius);
            Assert.Less(aligned.x, 4.675f - controller.radius);
            Assert.AreEqual(1.4f, controller.height);
            Assert.AreEqual(1.26f, eye.localPosition.y);
            transition.transitCamera.transform.SetPositionAndRotation(aligned, facing);
            Rect viewport = transition.ProjectMirror();
            Assert.GreaterOrEqual(viewport.xMin, .10f);
            Assert.LessOrEqual(viewport.xMax, .90f);
            Assert.GreaterOrEqual(viewport.yMin, .10f);
            Assert.LessOrEqual(viewport.yMax, .90f);
            Assert.AreEqual(0, Vector3.Dot(transition.transitCamera.transform.forward, Vector3.up), .0001f);
        }
    }
}
