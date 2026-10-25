using UnityEngine;
using UnityEngine.InputSystem;
namespace MirrorOfLife
{
    public sealed class LabDiagnostics : MonoBehaviour
    {
        public GameSession session;
        private void Update()
        {
            if (!session.tuning.showDiagnostics || session.MenuOpen || session.IsTransitioning || Keyboard.current == null) return;
            if (Keyboard.current.f6Key.wasPressedThisFrame) DropTest();
            if (Keyboard.current.f7Key.wasPressedThisFrame) VoidTest();
        }
        public void DropTest()
        {
            if (session.IsTransitioning) return;
            session.EnterSide();
            session.side.Teleport(session.checkpoints.CurrentPosition + Vector3.up * 5f);
            session.Tell("Fall test: 5m above the current checkpoint. Child/elder reset; student/adult can land.");
        }
        public void VoidTest()
        {
            if (session.IsTransitioning) return;
            session.EnterSide();
            session.side.Teleport(session.checkpoints.CurrentPosition + Vector3.down * 12f);
            session.Tell("Void test: all ages use the independent out-of-bounds reset.");
        }
    }
}