using UnityEditor;
using UnityEngine;

namespace MirrorOfLife.Editor
{
    [CustomEditor(typeof(AdultDraggableBlock)), CanEditMultipleObjects]
    public sealed class AdultDraggableBlockEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (targets.Length != 1) return;
            var block = (AdultDraggableBlock)target;
            if (block.movementBounds == null)
            {
                EditorGUILayout.HelpBox("Movement Bounds 留空：可拖放到任意无障碍位置。指定独立的 BoxCollider 可限制拖放范围。", MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox("选择 MovementBounds，用 BoxCollider 的 Center / Size 或 Edit Collider 调整范围。整个方块都必须在框内。范围只限制鼠标拖放；松手后的重力照常。", MessageType.Info);
            if (block.movementBounds.transform.IsChildOf(block.transform))
                EditorGUILayout.HelpBox("范围框不能放在 Block 自身或其子节点下，否则会随方块移动。请放在与 Block 同级的位置。", MessageType.Error);
            else if (!block.movementBounds.isTrigger)
                EditorGUILayout.HelpBox("范围框建议勾选 Is Trigger，避免成为实体障碍。预制体已配置好。", MessageType.Warning);
            if (GUILayout.Button("选择范围框 / Edit Movement Bounds"))
            {
                Selection.activeGameObject = block.movementBounds.gameObject;
                EditorGUIUtility.PingObject(block.movementBounds);
            }
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.InSelectionHierarchy)]
        private static void DrawBounds(AdultDraggableBlock block, GizmoType kind)
        {
            var area = block.movementBounds;
            if (area == null) return;
            var previousMatrix = Gizmos.matrix; var previousColor = Gizmos.color;
            Gizmos.matrix = area.transform.localToWorldMatrix;
            Gizmos.color = new Color(.25f, 1f, .5f, .8f);
            Gizmos.DrawWireCube(area.center, area.size);
            Gizmos.matrix = previousMatrix; Gizmos.color = previousColor;
            Handles.Label(area.transform.TransformPoint(area.center + Vector3.up * area.size.y * .5f),
                "Mouse drag area / 鼠标拖放范围");
        }
    }
}
