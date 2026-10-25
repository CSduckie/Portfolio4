using UnityEngine;
using UnityEngine.InputSystem;
namespace MirrorOfLife
{
    // Uses a private instance of the project's existing Input System asset.
    [DefaultExecutionOrder(-200)]
    public sealed class GameInput : MonoBehaviour
    {
        public InputActionAsset source;
        private InputActionAsset actions;
        private InputAction move, look, jump, interact;
        public Vector2 Move { get { return move == null ? Vector2.zero : move.ReadValue<Vector2>(); } }
        public Vector2 Look { get { return look == null ? Vector2.zero : look.ReadValue<Vector2>(); } }
        public bool JumpPressed { get { return jump != null && jump.WasPressedThisFrame(); } }
        public bool InteractPressed { get { return interact != null && interact.WasPressedThisFrame(); } }
        private Keyboard Keys { get { return Keyboard.current; } }
        public bool ReturnPressed { get { return Keys != null && Keys.tabKey.wasPressedThisFrame; } }
        public bool ResetPressed { get { return Keys != null && Keys.rKey.wasPressedThisFrame; } }
        public bool RestartPressed { get { return Keys != null && Keys.backspaceKey.wasPressedThisFrame; } }
        public bool MenuPressed { get { return Keys != null && Keys.escapeKey.wasPressedThisFrame; } }
        public bool RotatePressed { get { return Keys != null && Keys.qKey.wasPressedThisFrame; } }
        public Vector3 HeldRotation
        {
            get
            {
                if(Keys==null) return Vector3.zero;
                Vector3 axis=new Vector3((Keys.tKey.isPressed?1:0)-(Keys.gKey.isPressed?1:0),
                    (Keys.fKey.isPressed?1:0)-(Keys.hKey.isPressed?1:0),
                    (Keys.qKey.isPressed?1:0)-(Keys.zKey.isPressed?1:0));
                return Vector3.ClampMagnitude(axis,1);
            }
        }
        public Vector2Int GridMoveHeld
        {
            get
            {
                if(Keys==null) return Vector2Int.zero;
                return new Vector2Int((Keys.dKey.isPressed?1:0)-(Keys.aKey.isPressed?1:0),
                    (Keys.wKey.isPressed?1:0)-(Keys.sKey.isPressed?1:0));
            }
        }
        public Vector2Int GridMovePressed
        {
            get
            {
                if(Keys==null) return Vector2Int.zero;
                return new Vector2Int((Keys.dKey.wasPressedThisFrame?1:0)-(Keys.aKey.wasPressedThisFrame?1:0),
                    (Keys.wKey.wasPressedThisFrame?1:0)-(Keys.sKey.wasPressedThisFrame?1:0));
            }
        }
        public int GridQuarterTurn { get { return Keys==null ? 0 :
            (Keys.qKey.wasPressedThisFrame?1:0)-(Keys.zKey.wasPressedThisFrame?1:0); } }
        public bool UsePressed { get { return Keys != null && Keys.fKey.wasPressedThisFrame; } }
        public bool PlacementPressed { get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; } }
        public float PlacementScroll { get { return Mouse.current == null ? 0f : Mouse.current.scroll.ReadValue().y/120f; } }
        public bool CancelPressed { get { return Keys != null && Keys.cKey.wasPressedThisFrame; } }
        public bool DropHeldPressed { get { return Keys != null && Keys.xKey.wasPressedThisFrame; } }
        private void Awake()
        {
            actions = Instantiate(source);
            move = actions.FindAction("Player/Move", true);
            look = actions.FindAction("Player/Look", true);
            jump = actions.FindAction("Player/Jump", true);
            interact = actions.FindAction("Player/Interact", true);
            // WasPressedThisFrame intentionally gives E a press action despite the template's Hold interaction.
            actions.FindActionMap("Player", true).Enable();
        }
        private void OnDestroy() { if (actions != null) { actions.Disable(); Destroy(actions); } }
    }
}