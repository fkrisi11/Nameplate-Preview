using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class NameplateHeightWindow : EditorWindow
{
    [SerializeField] GameObject avatar;
    [SerializeField] bool includeInactive;
    [SerializeField] float manualEye = 1.6f;
    List<NameplateHeight.Entry> entries;
    float descriptorEye = float.NaN;
    Vector2 scroll;
    double nextRefresh;

    float Eye => float.IsNaN(descriptorEye) ? manualEye : descriptorEye;
    float HighestTop => entries.Count > 0 ? entries[0].top : 0;

    [MenuItem("Tools/Nameplate Height")]
    static void Open()
    {
        var window = GetWindow<NameplateHeightWindow>("Nameplate Height");
        window.UseSelection();
        window.Refresh();
    }

    void OnEnable() { SceneView.duringSceneGui += DrawScene; Refresh(); }
    void OnDisable() { SceneView.duringSceneGui -= DrawScene; }
    void OnHierarchyChange() => Refresh();
    void OnInspectorUpdate() { if (avatar && EditorApplication.timeSinceStartup > nextRefresh) Refresh(); }

    void UseSelection()
    {
        if (!Selection.activeTransform) return;
        var animator = Selection.activeTransform.GetComponentInParent<Animator>(true);
        if (animator) avatar = animator.gameObject;
        else if (!avatar) avatar = Selection.activeTransform.root.gameObject;
    }

    void Refresh()
    {
        double start = EditorApplication.timeSinceStartup;
        bool usable = avatar && avatar.scene.IsValid();
        entries = usable ? NameplateHeight.Measure(avatar.transform, includeInactive) : null;
        descriptorEye = usable ? NameplateHeight.DescriptorEyeHeight(avatar) : float.NaN;
        double took = EditorApplication.timeSinceStartup - start;
        nextRefresh = EditorApplication.timeSinceStartup + System.Math.Max(2, took * 20);
        Repaint();
        SceneView.RepaintAll();
    }

    void OnGUI()
    {
        EditorGUI.BeginChangeCheck();
        avatar = (GameObject)EditorGUILayout.ObjectField("Avatar", avatar, typeof(GameObject), true);
        includeInactive = EditorGUILayout.ToggleLeft(new GUIContent("Count objects that are off by default", "Turn on to see the effect of toggles that are already on when the avatar loads"), includeInactive);
        if (EditorGUI.EndChangeCheck()) Refresh();

        if (entries == null) { EditorGUILayout.HelpBox("Choose an avatar that is in the open scene.", MessageType.Info); return; }

        if (float.IsNaN(descriptorEye))
            manualEye = Mathf.Max(0.01f, EditorGUILayout.FloatField(new GUIContent("Eye height (m)", "No avatar descriptor found, so enter the height of its view position"), manualEye));
        else
            EditorGUILayout.LabelField("Eye height", $"{descriptorEye:0.00} m (from the avatar's view position)");

        float eye = Eye, top = HighestTop, height = NameplateHeight.Height(eye, top);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Nameplate height: {height:0.00} m", EditorStyles.boldLabel);
        if (top <= eye) EditorGUILayout.LabelField("Nothing reaches above the eyes, so this is the lowest it can be.");
        else
        {
            float next = NameplateHeight.Height(eye, entries.Count > 1 ? entries[1].top : 0);
            EditorGUILayout.LabelField($"Set by {entries[0].renderer.name}, which reaches {top:0.00} m. Without it: {next:0.00} m");
            if (top > eye * 2) EditorGUILayout.HelpBox($"At the maximum. Objects above {eye * 2:0.00} m (twice the eye height) can't push it any higher.", MessageType.Warning);
        }

        if (top > eye) DrawList(eye);
        EditorGUILayout.HelpBox("Measured in the pose shown in the scene. VRChat measures the first animation frame, then the nameplate moves with the head.", MessageType.None);
    }

    void DrawList(float eye)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Objects above eye height, highest first", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var e in entries)
        {
            if (!e.renderer || e.top <= eye) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button($"{e.top:0.00} m", EditorStyles.miniButton, GUILayout.Width(60))) { Selection.activeObject = e.renderer.gameObject; EditorGUIUtility.PingObject(e.renderer); }
                GUILayout.Label(e.renderer.name, GUILayout.Width(170));
                GUILayout.Label(string.Join(", ", e.notes), EditorStyles.wordWrappedMiniLabel);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    void DrawScene(SceneView view)
    {
        if (entries == null || !avatar) return;
        for (int i = 0; i < Mathf.Min(5, entries.Count); i++)
        {
            var e = entries[i];
            if (!e.renderer || e.top <= Eye) continue;
            using (new Handles.DrawingScope(i == 0 ? new Color(1, .35f, .2f) : new Color(1, 1, 1, .25f), e.matrix))
                Handles.DrawWireCube(e.local.center, e.local.size);
        }
        Vector3 feet = avatar.transform.position, right = view.camera.transform.right;
        float height = NameplateHeight.Height(Eye, HighestTop);
        Vector3 plate = feet + Vector3.up * height;
        Handles.color = new Color(.2f, .7f, 1);
        Handles.DrawAAPolyLine(6, plate - right * .35f, plate + right * .35f);
        Handles.DrawDottedLine(feet + Vector3.up * Eye, plate, 3);
        Handles.Label(plate, $"Nameplate {height:0.00} m");
    }
}
