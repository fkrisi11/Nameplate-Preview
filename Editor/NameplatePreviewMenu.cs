using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

static class NameplatePreviewMenu
{
    const string MenuPath = "TohruTheDragon/Add Nameplate Preview";
    const string PrefabGuid = "6ec974b31fb1975489a93dadbb8aefdf";

    [MenuItem(MenuPath)]
    static void Add()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(PrefabGuid));
        if (!prefab)
        {
            EditorUtility.DisplayDialog("Nameplate Preview", "The Nameplate Preview prefab is missing. Please reinstall Nameplate Preview.", "OK");
            return;
        }

        var avatars = Selection.transforms.Select(AvatarOf).Distinct().ToList();
        if (avatars.Count == 0) avatars.Add(null);

        var result = new List<Object>();
        foreach (var avatar in avatars)
        {
            var existing = avatar ? avatar.GetComponentInChildren<NameplatePreview>(true) : null;
            if (existing) { result.Add(existing.gameObject); continue; }

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var parent = avatar ? avatar : stage ? stage.prefabContentsRoot.transform : null;
            var added = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(added, "Add Nameplate Preview");
            result.Add(added);
        }
        Selection.objects = result.ToArray();
    }

    static Transform AvatarOf(Transform selected)
    {
        Transform found = null;
        for (var t = selected; t != null; t = t.parent)
        {
            if (!float.IsNaN(NameplateHeight.DescriptorEyeHeight(t.gameObject))) return t;
            if (t.GetComponent<Animator>()) found = t;
        }
        return found ? found : selected.root;
    }
}
