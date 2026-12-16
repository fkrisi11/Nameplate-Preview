using System.IO;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NameplatePreview))]
public class NameplatePreviewEditor : Editor
{
    SerializedObject settings;

    public override bool RequiresConstantRepaint() => true;

    void OnEnable()
    {
        NameplateSettings.Load();
        settings = new SerializedObject(NameplateSettings.Current);
    }

    void Field(string name, string label, string tooltip = "") => EditorGUILayout.PropertyField(settings.FindProperty(name), new GUIContent(label, tooltip));

    static void Header(string text)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
    }

    void ImageField(string name, string label, Texture2D loaded)
    {
        var path = settings.FindProperty(name);
        bool browse;
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PropertyField(path, new GUIContent(label, "Full path to a PNG or JPG file on this computer"));
            browse = GUILayout.Button("Browse", GUILayout.Width(60));
            using (new EditorGUI.DisabledScope(path.stringValue == ""))
                if (GUILayout.Button("Clear", GUILayout.Width(45))) { path.stringValue = ""; GUI.FocusControl(null); }
        }
        if (path.stringValue != "" && !loaded) EditorGUILayout.HelpBox("This image can't be opened. Check that the file exists and is a PNG or JPG.", MessageType.Warning);
        if (!browse) return;

        string current = path.stringValue.Trim().Trim('"');
        string chosen = EditorUtility.OpenFilePanelWithFilters("Choose " + label, File.Exists(current) ? Path.GetDirectoryName(current) : "", new[] { "Images", "png,jpg,jpeg" });
        if (chosen != "")
        {
            GUI.FocusControl(null);
            path.stringValue = Path.GetFullPath(chosen);
            Apply();
        }
        GUIUtility.ExitGUI();
    }

    void Apply()
    {
        if (settings.ApplyModifiedProperties()) NameplateSettings.Save();
    }

    public override void OnInspectorGUI()
    {
        var preview = (NameplatePreview)target;
        var current = NameplateSettings.Current;
        if (settings.targetObject != current) settings = new SerializedObject(current);
        bool hasAvatar = preview.Avatar;
        bool hasDescriptor = hasAvatar && !float.IsNaN(NameplateHeight.DescriptorEyeHeight(preview.Avatar.gameObject));

        settings.Update();
        Header("User");
        Field("displayName", "Name");
        Field("pronouns", "Pronouns");
        Field("status", "Status Text");
        Field("onlineStatus", "Online Status", "The dot on the profile picture");
        ImageField("picturePath", "Profile Picture", current.Picture);
        Field("isFriend", "Friend", "Friends have a yellow name, and their border is gold instead of blue");
        Field("isTalking", "Talking", "Lights up the border and adds the voice glow. In VRChat the glow moves with the voice; this shows a loud moment");

        Header("VRChat Nameplate Settings");
        Field("visibility", "Nameplate Visibility");
        Field("scale", "Nameplate Scale");
        Field("opacity", "Nameplate Opacity");
        Field("showGroupBanner", "Show Group Banners");
        Field("expanded", "Expanded", "The extra information shown while the Quick Menu is open, when Show Additional Info on Nameplates is on");
        using (new EditorGUI.IndentLevelScope())
        {
            if (current.expanded) Field("groupName", "Group Name");
            if (current.showGroupBanner) ImageField("bannerPath", "Group Banner", current.Banner);
            if (current.showGroupBanner) Field("groupColor", "Banner Color", "Used when the banner has no image");
            if (current.expanded)
            {
                Field("trustRank", "Trust Rank");
                Field("performanceRank", "Performance Rank");
                Field("mutuals", "Mutuals");
            }
        }

        Header("Preview");
        Field("sizeFollowsCamera", "Size Follows Camera", "VRChat draws nameplates larger the further away you are. Turn off to see the size from a set distance.");
        if (!current.sizeFollowsCamera) Field("viewingDistance", "Viewing Distance (m)");
        Apply();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("These settings are saved on this computer and shared by all your projects.", MessageType.None);
        if (GUILayout.Button("Reset to Defaults")) { NameplateSettings.ResetToDefaults(); GUI.FocusControl(null); }

        Header("This Avatar");
        if (!hasDescriptor)
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("eyeHeight"), new GUIContent("Eye Height (m)", "Used because no VRChat avatar descriptor was found"));
            serializedObject.ApplyModifiedProperties();
        }
        if (!preview.CompareTag("EditorOnly"))
        {
            EditorGUILayout.HelpBox("This object should be tagged EditorOnly, so it isn't uploaded with the avatar.", MessageType.Warning);
            if (GUILayout.Button("Tag as EditorOnly"))
            {
                Undo.RecordObject(preview.gameObject, "Tag as EditorOnly");
                preview.gameObject.tag = "EditorOnly";
                EditorUtility.SetDirty(preview.gameObject);
            }
        }
        if (!hasAvatar) { EditorGUILayout.HelpBox("Drop this onto an avatar.", MessageType.Info); return; }

        EditorGUILayout.LabelField("Avatar", preview.Avatar.name);
        EditorGUILayout.LabelField("Nameplate height", $"{preview.Height:0.00} m");
        float distance = current.sizeFollowsCamera ? 3 : current.viewingDistance;
        var size = preview.Size(distance);
        EditorGUILayout.LabelField("Plate size", $"{size.x:0.00} x {size.y:0.00} m, seen from {distance:0.#} m");
        if (GUILayout.Button("See what affects the height")) EditorApplication.ExecuteMenuItem("Tools/Nameplate Height");
    }
}
