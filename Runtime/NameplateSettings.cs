#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class NameplateSettings : ScriptableObject
{
    public enum Visibility { Standard, Icon }
    public enum Scale { Tiny, Small, Normal, Medium, Large }
    public enum OnlineStatus { Online, JoinMe, AskMe, DoNotDisturb, Offline }
    public enum TrustRank { Visitor, NewUser, User, KnownUser, TrustedUser }
    public enum PerformanceRank { Excellent, Good, Medium, Poor, VeryPoor }

    public string displayName = "Your Name";
    public string pronouns = "";
    public string status = "";
    public string picturePath = "";
    public bool isFriend;
    public bool isTalking;
    public OnlineStatus onlineStatus = OnlineStatus.Online;

    public Visibility visibility = Visibility.Standard;
    public Scale scale = Scale.Normal;
    [Range(0, 1)] public float opacity = 1;
    public bool showGroupBanner;
    public bool expanded;

    public string groupName = "Group Name";
    public string bannerPath = "";
    public Color groupColor = new Color(0.2f, 0.33f, 0.5f);
    public TrustRank trustRank = TrustRank.User;
    public PerformanceRank performanceRank = PerformanceRank.Good;
    [Min(0)] public int mutuals = 5;

    public bool sizeFollowsCamera = true;
    [Range(1.5f, 30)] public float viewingDistance = 3;

    const string PrefsKey = "TohruTheDragon.NameplatePreview";
    static NameplateSettings instance;

    public static int Version { get; private set; }

    public static NameplateSettings Current
    {
        get
        {
            if (instance) return instance;
            instance = Resources.FindObjectsOfTypeAll<NameplateSettings>().FirstOrDefault();
            if (!instance)
            {
                instance = CreateInstance<NameplateSettings>();
                instance.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
            }
            Load();
            Undo.undoRedoPerformed += Save;
            return instance;
        }
    }

    public static void Load()
    {
        string saved = EditorPrefs.GetString(PrefsKey, "");
        if (saved != "" && saved != EditorJsonUtility.ToJson(Current)) EditorJsonUtility.FromJsonOverwrite(saved, Current);
        Changed();
    }

    public static void Save()
    {
        if (!instance) return;
        string now = EditorJsonUtility.ToJson(instance);
        if (now == EditorPrefs.GetString(PrefsKey, "")) return;
        EditorPrefs.SetString(PrefsKey, now);
        Changed();
    }

    public static void ResetToDefaults()
    {
        var defaults = CreateInstance<NameplateSettings>();
        Undo.RecordObject(Current, "Reset Nameplate Settings");
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(defaults), Current);
        DestroyImmediate(defaults);
        Save();
    }

    static void Changed()
    {
        Version++;
        SceneView.RepaintAll();
    }

    static readonly ImageFile picture = new ImageFile(), banner = new ImageFile();

    public Texture2D Picture => picture.Get(picturePath);
    public Texture2D Banner => banner.Get(bannerPath);

    class ImageFile
    {
        Texture2D texture;
        string loadedPath = "";
        DateTime loadedTime;
        double nextCheck;

        public ImageFile() => AssemblyReloadEvents.beforeAssemblyReload += Clear;

        void Clear() { if (texture) DestroyImmediate(texture); }

        public Texture2D Get(string path)
        {
            path = (path ?? "").Trim().Trim('"');
            if (path == loadedPath && EditorApplication.timeSinceStartup < nextCheck) return texture;
            nextCheck = EditorApplication.timeSinceStartup + 1;

            DateTime time = path != "" && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
            if (path == loadedPath && time == loadedTime) return texture;
            loadedPath = path;
            loadedTime = time;
            Clear();
            texture = null;
            if (time != default)
            {
                var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
                try { if (loaded.LoadImage(File.ReadAllBytes(path))) texture = loaded; }
                catch (IOException) { loadedTime = default; }
                catch (UnauthorizedAccessException) { }
                if (texture) { texture.wrapMode = TextureWrapMode.Clamp; texture.filterMode = FilterMode.Trilinear; }
                else DestroyImmediate(loaded);
            }
            Changed();
            return texture;
        }
    }
}
#endif
