#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class NameplateHeight
{
    public const float Gap = 0.17f;
    const int SkippedLayers = 1 << 5 | 1 << 12 | 1 << 19;

    public class Entry
    {
        public Renderer renderer;
        public float top;
        public Bounds local;
        public Matrix4x4 matrix;
        public bool inactive;
        public readonly List<string> notes = new List<string>();
    }

    public static float Height(float eye, float top) => eye + Mathf.Clamp(top - eye, 0, eye) + Gap;

    public static List<Entry> Measure(Transform root, bool includeInactive)
    {
        var entries = new List<Entry>();
        float floor = root.position.y;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (IsEditorOnly(r.transform, root)) continue;
            bool off = !r.enabled || !ActiveUnder(r.transform, root);
            if (off && !includeInactive) continue;

            var e = new Entry { renderer = r, inactive = off };
            float meshTop;
            if (r is SkinnedMeshRenderer s)
            {
                if (!s.sharedMesh) continue;
                var baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                s.BakeMesh(baked);
                baked.RecalculateBounds();
                e.local = baked.bounds;
                var t = s.transform;
                bool skinned = s.rootBone && s.bones.Length > 0;
                e.matrix = skinned ? Matrix4x4.TRS(t.position, t.rotation, Vector3.one) : t.localToWorldMatrix;
                if (!skinned && s.bones.Length > 0 && (t.lossyScale - Vector3.one).magnitude > 0.01f)
                    e.notes.Add("no Root Bone set, so VRChat applies its scale twice");
                meshTop = Top(baked.vertices, e.matrix);
                Object.DestroyImmediate(baked);
            }
            else if (r is MeshRenderer)
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || (SkippedLayers >> r.gameObject.layer & 1) != 0) continue;
                var mesh = f.sharedMesh;
                e.matrix = r.transform.localToWorldMatrix;
                var verts = mesh.isReadable ? mesh.vertices : new Vector3[0];
                e.local = verts.Length > 0 ? GeometryUtility.CalculateBounds(verts, Matrix4x4.identity) : mesh.bounds;
                meshTop = Top(verts, e.matrix);
            }
            else continue;

            e.top = Top(Corners(e.local), e.matrix) - floor;
            if (!float.IsInfinity(meshTop) && e.top - (meshTop - floor) > 0.05f)
                e.notes.Add($"tilted: its box reaches {e.top - (meshTop - floor):0.00} m above the visible mesh");
            if (r.GetComponent("Cloth")) e.notes.Add("has Cloth");
            if (UpTo(r.transform, root).Any(x => x.GetComponents<Component>().Any(IsConstraint))) e.notes.Add("moved by a constraint");
            if (off) e.notes.Add("off by default");
            entries.Add(e);
        }
        entries.Sort((a, b) => b.top.CompareTo(a.top));
        return entries;
    }

    public static float DescriptorEyeHeight(GameObject avatar)
    {
        foreach (var c in avatar.GetComponents<Component>())
        {
            if (c == null || !c.GetType().Name.Contains("AvatarDescriptor")) continue;
            var field = c.GetType().GetField("ViewPosition");
            if (field != null && field.GetValue(c) is Vector3 v) return v.y;
        }
        return float.NaN;
    }

    public static Vector3[] Corners(Bounds b) => Enumerable.Range(0, 8).Select(i =>
        b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))).ToArray();

    static float Top(Vector3[] points, Matrix4x4 m)
    {
        float top = float.NegativeInfinity;
        foreach (var p in points) top = Mathf.Max(top, m.MultiplyPoint3x4(p).y);
        return top;
    }

    static IEnumerable<Transform> UpTo(Transform t, Transform root)
    {
        for (; t != null && t != root; t = t.parent) yield return t;
    }

    static bool ActiveUnder(Transform t, Transform root) => UpTo(t, root).All(x => x.gameObject.activeSelf);
    static bool IsEditorOnly(Transform t, Transform root) => UpTo(t, root).Any(x => x.CompareTag("EditorOnly"));
    static bool IsConstraint(Component c) => c != null && c.GetType().Name.EndsWith("Constraint");
}
#endif
