using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    public sealed class ChildCourtyardSwitchVisualTests
    {
        [Test]
        public void MarksFollowSwitchStateBothWaysWithoutChangingGameplay()
        {
            var root = new GameObject("Courtyard switch visual test");
            try
            {
                var switchObject = new GameObject("Original switch");
                switchObject.transform.SetParent(root.transform, false);
                var source = switchObject.AddComponent<LevelSwitch>();
                source.permanent = true;
                source.startOn = false;
                source.interactionRadius = 1.8f;
                source.offColor = new Color(.87f, .43f, .35f);
                source.onColor = new Color(.91f, .72f, .35f);

                var doorObject = new GameObject("Original door", typeof(BoxCollider));
                doorObject.transform.SetParent(root.transform, false);
                var door = doorObject.AddComponent<LockedDoor>();
                door.solidCollider = doorObject.GetComponent<BoxCollider>();
                source.doors = new[] { door };

                var visualObject = new GameObject("Art markers");
                visualObject.transform.SetParent(root.transform, false);
                var offMark = new GameObject("Off symbol");
                offMark.transform.SetParent(visualObject.transform, false);
                var onMark = new GameObject("On symbol");
                onMark.transform.SetParent(visualObject.transform, false);
                var visual = visualObject.AddComponent<ChildCourtyardSwitchVisual>();
                visual.source = source;
                visual.offMark = offMark;
                visual.onMark = onMark;

                string switchConfiguration = JsonUtility.ToJson(source);
                bool doorOpen = door.IsOpen;
                bool colliderEnabled = door.solidCollider.enabled;
                var stateProperty = typeof(LevelSwitch).GetProperty(nameof(LevelSwitch.IsOn));
                Assert.IsNotNull(stateProperty);

                foreach (bool isOn in new[] { false, true, false })
                {
                    // Supply gameplay state directly; visual refresh must never operate the switch.
                    stateProperty.SetValue(source, isOn);
                    visual.RefreshVisual();
                    visual.RefreshVisual();

                    Assert.AreEqual(!isOn, offMark.activeInHierarchy, "Off mark visibility must follow the source state.");
                    Assert.AreEqual(isOn, onMark.activeInHierarchy, "On mark visibility must follow the source state.");
                    Assert.AreEqual(isOn, source.IsOn, "Presentation must not change switch state.");
                    Assert.AreEqual(switchConfiguration, JsonUtility.ToJson(source), "Presentation must preserve switch configuration and bindings.");
                    Assert.AreEqual(doorOpen, door.IsOpen, "Presentation must not open or close a linked door.");
                    Assert.AreEqual(colliderEnabled, door.solidCollider.enabled, "Presentation must not change collision.");
                }

                // EditMode does not guarantee lifecycle dispatch, so invoke the managed callback.
                stateProperty.SetValue(source, true);
                typeof(ChildCourtyardSwitchVisual)
                    .GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(visual, null);
                Assert.IsFalse(offMark.activeInHierarchy);
                Assert.IsTrue(onMark.activeInHierarchy);
                Assert.AreEqual(switchConfiguration, JsonUtility.ToJson(source));
                Assert.AreEqual(doorOpen, door.IsOpen);
                Assert.AreEqual(colliderEnabled, door.solidCollider.enabled);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
