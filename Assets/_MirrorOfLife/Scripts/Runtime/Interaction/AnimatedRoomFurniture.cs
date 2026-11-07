using UnityEngine;

namespace MirrorOfLife
{
    public enum ChildhoodCabinetDoor { None, WardrobeLeft, WardrobeRight, ToyCabinetLeft, ToyCabinetRight }

    /// <summary>One raycast target controls one imported moving part, without writing its pose.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LabInteractable))]
    [AddComponentMenu("Mirror Of Life/Childhood/Animated Room Furniture")]
    public sealed class AnimatedRoomFurniture : MonoBehaviour
    {
        public Animator animator;
        public string openParameter = "IsOpen";
        public string displayName = "柜门";
        [Tooltip("Optional HUD action for closing this fixture, without the E key prefix.")]
        public string closeAction;
        [Tooltip("Allowed life stages: Child=1, Student=2, Adult=4, Elder=8. Existing furniture stays Child-only by default.")]
        public int interactionAgeMask = 1;
        [Tooltip("Only the two explicitly paired doors of the same cabinet share an E toggle. Drawers and box flaps stay None.")]
        public ChildhoodCabinetDoor doorRole;
        public AnimatedRoomFurniture pairedDoor;
        public Transform cabinetRoot;
        private Animator cachedAnimator;
        private RuntimeAnimatorController cachedController;
        private string cachedParameter;
        private int parameterId;
        private bool hasParameter;
        private bool desiredOpen;

        public bool IsConfigured
        {
            get
            {
                RefreshParameter();
                return animator != null && animator.isActiveAndEnabled &&
                    animator.runtimeAnimatorController != null && hasParameter;
            }
        }
        public bool IsOpen
        {
            get { return IsConfigured && animator.isInitialized ? animator.GetBool(parameterId) : desiredOpen; }
        }
        public string Prompt
        {
            get
            {
                if (!IsOpen) return "E / 打开" + displayName;
                var prop = GetComponent<LabInteractable>();
                if (prop.inspectSubtitle != null) return "E / 查看" + prop.displayName;
                return "E / " + (string.IsNullOrEmpty(closeAction) ? "关闭" + displayName : closeAction);
            }
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInParent<Animator>();
            RefreshParameter();
        }
        private void RefreshParameter()
        {
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            if (cachedAnimator == animator && cachedController == controller && cachedParameter == openParameter) return;
            cachedAnimator = animator; cachedController = controller; cachedParameter = openParameter;
            hasParameter = false;
            if (animator == null || controller == null || string.IsNullOrEmpty(openParameter)) return;
            parameterId = Animator.StringToHash(openParameter);
            foreach (var parameter in animator.parameters)
                if (parameter.nameHash == parameterId && parameter.type == AnimatorControllerParameterType.Bool)
                { hasParameter = true; break; }
        }
        public bool TryInteract(RoomInteractor user)
        {
            var prop = GetComponent<LabInteractable>();
            var session = user != null ? user.session : null;
            if (!isActiveAndEnabled || session == null || session.State == null || prop.session != session ||
                !session.RoomInputActive || (interactionAgeMask & (1 << (int)session.State.Age)) == 0 || !prop.AgeAllowed || user.IsPlacing)
                return false;
            if (!IsConfigured)
            { session.Tell("这个部件的开合动画尚未配置。"); return false; }

            if (IsOpen && prop.inspectSubtitle != null)
            {
                prop.inspectSubtitle.Show(prop.description, fadeOut: true);
                return true;
            }

            bool hasPair = pairedDoor != null || doorRole != ChildhoodCabinetDoor.None;
            if (hasPair && !ValidPair(session))
            { session.Tell("这组柜门的联动尚未配置完整。"); return false; }

            // The imported controller owns motion, endpoint holds and mid-action reversal.
            // Read both desired states once and apply one target. Either door can reverse the pair.
            // If an external edit desynchronized them, the next E closes both consistently.
            bool nextOpen = !(IsOpen || (hasPair && pairedDoor.IsOpen));
            SetOpen(nextOpen);
            if (hasPair) pairedDoor.SetOpen(nextOpen);
            session.Notify();
            return true;
        }

        private bool ValidPair(GameSession session)
        {
            if (pairedDoor == null || pairedDoor == this || pairedDoor.pairedDoor != this ||
                cabinetRoot == null || pairedDoor.cabinetRoot != cabinetRoot ||
                !transform.IsChildOf(cabinetRoot) || !pairedDoor.transform.IsChildOf(cabinetRoot) ||
                !pairedDoor.isActiveAndEnabled || !pairedDoor.IsConfigured || pairedDoor.animator == animator)
                return false;
            var other = pairedDoor.GetComponent<LabInteractable>();
            if (other == null || other.session != session || !other.AgeAllowed) return false;
            return (doorRole == ChildhoodCabinetDoor.WardrobeLeft && pairedDoor.doorRole == ChildhoodCabinetDoor.WardrobeRight) ||
                (doorRole == ChildhoodCabinetDoor.WardrobeRight && pairedDoor.doorRole == ChildhoodCabinetDoor.WardrobeLeft) ||
                (doorRole == ChildhoodCabinetDoor.ToyCabinetLeft && pairedDoor.doorRole == ChildhoodCabinetDoor.ToyCabinetRight) ||
                (doorRole == ChildhoodCabinetDoor.ToyCabinetRight && pairedDoor.doorRole == ChildhoodCabinetDoor.ToyCabinetLeft);
        }

        private void SetOpen(bool value)
        {
            desiredOpen = value;
            animator.applyRootMotion = false;
            animator.SetBool(parameterId, value);
        }
    }
}
