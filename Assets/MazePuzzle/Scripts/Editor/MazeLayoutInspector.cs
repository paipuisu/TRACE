using MazePuzzle;
using UnityEditor;
using UnityEngine;

// Unity固有: MazeLayout の Inspector に「外周壁を整える」ボタンを追加するカスタムエディタ
[CustomEditor(typeof(MazeLayout))]
public sealed class MazeLayoutInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var layout = (MazeLayout)target;
        using (new EditorGUI.DisabledScope(!layout.gameObject.scene.IsValid() || !layout.brush))
        {
            if (GUILayout.Button("外周壁を整える"))
            {
                // Ctrl+Z で戻せるよう Undo 登録し、変更を保存対象としてマークする
                Undo.RegisterCompleteObjectUndo(new Object[] { layout.horizontalWalls, layout.verticalWalls }, "外周壁を整える");
                layout.CompletePerimeter();
                EditorUtility.SetDirty(layout.horizontalWalls);
                EditorUtility.SetDirty(layout.verticalWalls);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);
            }
        }
    }
}
