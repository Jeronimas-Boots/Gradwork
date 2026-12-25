using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NeighbourGridTest))]
public sealed class NeighbourGridTestEditor : Editor
{
    //public override void OnInspectorGUI()
    //{
    //    DrawDefaultInspector();

    //    var test = (NeighbourGridTest)target;

    //    EditorGUILayout.Space();

    //    using (new EditorGUI.DisabledScope(!Application.isPlaying))
    //    {
    //        if (GUILayout.Button("Build and Validate Now"))
    //            test.BuildAndValidate();
    //    }

    //    MessageType messageType = test.ResultState switch
    //    {
    //        NeighbourGridValidationState.Passed => MessageType.Info,
    //        NeighbourGridValidationState.Failed => MessageType.Error,
    //        NeighbourGridValidationState.Error => MessageType.Warning,
    //        _ => MessageType.None
    //    };

    //    EditorGUILayout.HelpBox(
    //        $"{test.ResultMessage}\nSelected particle: GPU {test.SelectedGpuCount}, CPU {test.SelectedCpuCount}",
    //        messageType);
    //}
}