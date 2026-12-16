#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Nameplate Preview")]
public class NameplatePreview : MonoBehaviour
#if NAMEPLATE_PREVIEW_VRCSDK
    , VRC.SDKBase.IEditorOnly
#endif
{
    [Min(0.01f)] public float eyeHeight = 1.6f;
    [HideInInspector] public Font font;

    const float UnitScale = 0.45f * 0.004f, PlateHeight = 224, IconSize = 177, TextLeft = 227, Padding = 203 + 80, RowGap = 16;
    const float PlateMiddle = -6.8f / 0.45f + PlateHeight / 2;
    const float NameSize = 64, PronounSize = 30, StatusSize = 34, InfoSize = 40, InfoHeight = 88;
    const int FontPixels = 64;

    static readonly Color Plate = Hex(0x17181b), Border = Hex(0x6ae3f9), FriendBorder = Hex(0xf5bd32), FriendName = Hex(0xffcc00), Grey = Hex(0xdadada);
    static readonly Color PillIcon = new Color(1, 1, 1, 0.49f);
    static readonly Color[] TrustColors = { Hex(0xffffff), Hex(0x599fff), Hex(0x59ff8b), Hex(0xff8b59), Hex(0x9859ff) };
    static readonly Color[] StatusColors = { Hex(0x2ed319), Hex(0x00b8ff), Hex(0xe97c03), Hex(0xc80928), Hex(0x737f8d) };
    static readonly Color[] PerformanceColors = { Hex(0x43db26), Hex(0x1d8100), Hex(0xdba531), Hex(0xe55a42), Hex(0xd82800) };

    static readonly float[] Advance = {
        .26f,.269f,.408f,.646f,.572f,.831f,.732f,.225f,.3f,.3f,.551f,.572f,.268f,.322f,.268f,.372f,.572f,.572f,.572f,.572f,.572f,.572f,.572f,.572f,
        .572f,.572f,.268f,.268f,.572f,.572f,.572f,.434f,.899f,.639f,.65f,.632f,.73f,.556f,.519f,.728f,.741f,.339f,.273f,.619f,.524f,.907f,.76f,.781f,
        .605f,.781f,.622f,.549f,.556f,.731f,.6f,.93f,.586f,.566f,.572f,.329f,.372f,.329f,.572f,.444f,.281f,.561f,.615f,.48f,.615f,.564f,.344f,.615f,
        .618f,.258f,.258f,.534f,.258f,.935f,.618f,.605f,.615f,.615f,.413f,.479f,.361f,.618f,.508f,.786f,.529f,.51f,.47f,.38f,.551f,.38f,.572f };

    double nextMeasure;
    float highestTop;
    Mesh mesh;
    Material material;
    int builtFor = -1;

    public Transform Avatar
    {
        get
        {
            Transform found = null;
            for (var t = transform.parent; t != null; t = t.parent)
            {
                if (!float.IsNaN(NameplateHeight.DescriptorEyeHeight(t.gameObject))) return t;
                if (t.GetComponent<Animator>()) found = t;
            }
            return found ? found : transform.parent ? transform.root : null;
        }
    }

    public float Eye
    {
        get
        {
            var avatar = Avatar;
            float eye = avatar ? NameplateHeight.DescriptorEyeHeight(avatar.gameObject) : float.NaN;
            return float.IsNaN(eye) ? eyeHeight : eye;
        }
    }

    public float Height => NameplateHeight.Height(Eye, highestTop);

    static NameplateSettings Settings => NameplateSettings.Current;

    public static float SizeMultiplier(NameplateSettings.Scale setting) => 0.5f + 0.25f * (int)setting;

    public static float DistanceFactor(float metres)
    {
        if (metres > 30) return metres / 15;
        return metres <= 3 ? Mathf.Lerp(0.25f, 0.6f, (metres - 1.5f) / 1.5f) : Mathf.Lerp(0.6f, 2, (metres - 3) / 27);
    }

    bool HasSecondRow => !string.IsNullOrEmpty(Settings.pronouns) || !string.IsNullOrEmpty(Settings.status);

    void Layout(out float plate, out float nameSize, out float pronouns, out float status)
    {
        float name = TextWidth(Settings.displayName, NameSize);
        nameSize = name > 800 ? Mathf.Max(44, 800 * NameSize / name) : NameSize;
        float top = TextWidth(Settings.displayName, nameSize) + 16;
        float room = Mathf.Max(550, top), before = 0;
        pronouns = 0;
        status = TextWidth(Settings.status, StatusSize);
        if (!string.IsNullOrEmpty(Settings.pronouns))
        {
            float share = (room - RowGap) * 0.4f, free = Mathf.Max(0, room - RowGap - share - status);
            string shortest = Settings.pronouns.Length > 10 ? Settings.pronouns.Substring(0, 10) + "\u2026" : Settings.pronouns;
            pronouns = Mathf.Min(TextWidth(Settings.pronouns, PronounSize), Mathf.Max(share + free, TextWidth(shortest, PronounSize)));
            before = pronouns + RowGap;
        }
        status = Mathf.Min(status, Mathf.Max(0, room - before));
        plate = Settings.visibility == NameplateSettings.Visibility.Icon ? PlateHeight
            : Mathf.Max(Settings.expanded ? 915 : 460, Padding + Mathf.Max(top, before + status));
    }

    public Vector2 Size(float metres)
    {
        Layout(out float width, out _, out _, out _);
        return new Vector2(width, PlateHeight) * (UnitScale * SizeMultiplier(Settings.scale) * DistanceFactor(metres));
    }

    public void Measure()
    {
        double start = EditorApplication.timeSinceStartup;
        var avatar = Avatar;
        var entries = avatar ? NameplateHeight.Measure(avatar, false) : null;
        float top = entries != null && entries.Count > 0 ? entries[0].top : 0;
        if (!Mathf.Approximately(top, highestTop)) { highestTop = top; SceneView.RepaintAll(); }
        double now = EditorApplication.timeSinceStartup;
        nextMeasure = now + System.Math.Max(1, (now - start) * 20);
    }

    void OnEnable()
    {
        EditorApplication.update += Tick;
        Camera.onPreCull += Draw;
        Font.textureRebuilt += OnFontRebuilt;
        nextMeasure = 0;
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        Camera.onPreCull -= Draw;
        Font.textureRebuilt -= OnFontRebuilt;
        if (mesh) DestroyImmediate(mesh);
        if (material) DestroyImmediate(material);
        builtFor = -1;
    }

    void OnValidate() => SceneView.RepaintAll();
    void OnFontRebuilt(Font font) => builtFor = -1;
    void Tick()
    {
        if (!this) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.timeSinceStartup > nextMeasure) Measure();
    }

    void Draw(Camera cam)
    {
        if (!this) { Camera.onPreCull -= Draw; return; }
        if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
        if (cam.scene.IsValid() ? cam.scene != gameObject.scene : UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)) return;

        if (!material)
        {
            var shader = Shader.Find("Nameplate Preview/Nameplate");
            if (!shader) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        var picture = Settings.Picture;
        var banner = Settings.Banner;
        for (int i = 0; i < 4 && (!mesh || builtFor != NameplateSettings.Version); i++) Build();
        material.SetTexture("_FontTex", PlateFont.material.mainTexture);
        material.SetTexture("_IconTex", picture ? picture : Texture2D.whiteTexture);
        material.SetTexture("_BannerTex", banner ? banner : Texture2D.whiteTexture);
        material.SetFloat("_SizeSetting", SizeMultiplier(Settings.scale));
        material.SetFloat("_FixedDistance", Settings.sizeFollowsCamera ? 0 : Settings.viewingDistance);

        var avatar = Avatar;
        Vector3 anchor = (avatar ? avatar.position : transform.position) + Vector3.up * Height;
        Graphics.DrawMesh(mesh, Matrix4x4.Translate(anchor), material, 0, cam, 0, null, false, false);
    }

    Font PlateFont => font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Vector4> shapes = new List<Vector4>(), styles = new List<Vector4>();
    readonly List<int> tris = new List<int>();

    void Build()
    {
        if (!mesh) mesh = new Mesh { name = "Nameplate Preview", hideFlags = HideFlags.HideAndDontSave };
        verts.Clear(); colors.Clear(); uvs.Clear(); shapes.Clear(); styles.Clear(); tris.Clear();
        builtFor = NameplateSettings.Version;

        Layout(out float width, out float nameSize, out float pronouns, out float status);
        float left = -width / 2, top = PlateMiddle + PlateHeight / 2, bottom = PlateMiddle - PlateHeight / 2;
        Color accent = Settings.isFriend ? FriendBorder : Border;
        Color plate = Plate, pictureTint = new Color(1, 1, 1, 0.5f + Settings.opacity / 2);
        plate.a = Settings.opacity;
        var picture = Settings.Picture;
        bool full = Settings.visibility == NameplateSettings.Visibility.Standard;

        if (full && Settings.showGroupBanner)
        {
            float height = Settings.expanded ? 250 : 196;
            var image = Settings.Banner;
            Box(0, PlateMiddle + 4 + height / 2, width - 14, height, Settings.expanded ? 24 : 85, (image ? Color.white : Settings.groupColor) * pictureTint, 0, image ? 3 : 0, image);
        }

        if (Settings.isTalking)
        {
            Glow(width, 24 + 14, 4, accent * pictureTint);
            Glow(width, 24 + 14 + 10, 5, accent * new Color(1, 1, 1, 0.5f));
        }
        Box(0, PlateMiddle, width, PlateHeight, PlateHeight / 2, plate);
        if (Settings.isTalking || Settings.isFriend && !full) Box(0, PlateMiddle, width - 10, PlateHeight - 10, PlateHeight / 2 - 5, accent, 7);
        float iconX = left + PlateHeight / 2;
        Box(iconX, PlateMiddle, IconSize, IconSize, IconSize / 2, (picture ? Color.white : Hex(0x3a3f4a)) * pictureTint, 0, picture ? 2 : 0, picture);

        if (full)
        {
            float dotX = left + 171.4f, dotY = PlateMiddle - 58.7f;
            Box(dotX, dotY, 52, 52, 26, plate * pictureTint);
            Box(dotX, dotY, 32, 32, 16, StatusColors[(int)Settings.onlineStatus] * pictureTint);

            float x = left + TextLeft;
            Text(Settings.displayName, x, PlateMiddle + (HasSecondRow ? 29 : 4), nameSize, Settings.isFriend ? FriendName : Color.white);
            if (HasSecondRow)
            {
                float y = PlateMiddle - 36;
                Text(Settings.pronouns, x, y, PronounSize, Grey, pronouns);
                if (!string.IsNullOrEmpty(Settings.pronouns)) x += pronouns + RowGap;
                float natural = TextWidth(Settings.status, StatusSize);
                Text(Settings.status, x, y, natural > 0 ? Mathf.Clamp(StatusSize * status / natural, 32, StatusSize) : StatusSize, Grey, status);
            }
        }

        if (full && Settings.expanded)
        {
            float y = top + 10 + InfoHeight / 2, right = left + width - 90;
            Box(right - 24, y, 48, 48, 24, PerformanceColors[(int)Settings.performanceRank]);
            Box(right - 24 - 64, y, 40, 48, 14, TrustColors[(int)Settings.trustRank]);
            if (!string.IsNullOrEmpty(Settings.groupName)) Pill(Settings.groupName, left + 32, y, right - 48 - 40 - 40 - (left + 32));
            Pill(Settings.mutuals + (Settings.mutuals == 1 ? " Mutual" : " Mutuals"), left + 32, bottom - 10 - InfoHeight / 2, width);
        }

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, shapes);
        mesh.SetUVs(2, styles);
        mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 20);
    }

    void Glow(float width, float reach, float kind, Color color) =>
        Box(0, PlateMiddle, width + reach * 2, PlateHeight + reach * 2, PlateHeight / 2 + reach, color, 0, kind);

    void Pill(string text, float x, float y, float maxWidth)
    {
        text = maxWidth < 180 ? "" : Shorten(text, InfoSize, maxWidth - 118);
        float width = text == "" ? 78.5f : 26 + 40 + 20 + TextWidth(text, InfoSize) + 32;
        Box(x + width / 2, y, width, 78.5f, 39, new Color(Plate.r, Plate.g, Plate.b, Settings.opacity));
        Box(x + (text == "" ? 39 : 46), y, 40, 40, 20, PillIcon);
        Text(text, x + 86, y, InfoSize, Grey);
    }

    void Box(float x, float y, float width, float height, float radius, Color color, float outline = 0, float kind = 0, Texture2D image = null)
    {
        const float margin = 4;
        Vector2 half = new Vector2(width, height) / 2, outer = half + Vector2.one * margin, imageSize = new Vector2(width, height);
        float middle = 0.5f;
        if (image)
        {
            float aspect = (float)image.width / image.height;
            if (kind == 3)
            {
                imageSize.x = Mathf.Max(width, height * aspect, Settings.expanded ? 1329 : 850.35f);
                imageSize.y = imageSize.x / aspect;
                float shown = height / imageSize.y;
                middle = 1 - shown / 2 - Mathf.Clamp(0.51f - shown * (Settings.expanded ? 100.2f : 99.9f) / height, 0, 1 - shown);
            }
            else if (imageSize.x < imageSize.y * aspect) imageSize.x = imageSize.y * aspect;
            else imageSize.y = imageSize.x / aspect;
        }
        for (int i = 0; i < 4; i++)
        {
            var corner = new Vector2(i == 0 || i == 3 ? -outer.x : outer.x, i < 2 ? outer.y : -outer.y);
            Vertex(new Vector2(x, y) + corner, color, new Vector2(corner.x / imageSize.x + 0.5f, corner.y / imageSize.y + middle), new Vector4(corner.x, corner.y, half.x, half.y), new Vector4(radius, outline, kind, 0));
        }
        Quad();
    }

    void Text(string text, float x, float y, float fontSize, Color color, float maxWidth = float.MaxValue)
    {
        text = Shorten(text, fontSize, maxWidth);
        if (text == "") return;
        var generator = new TextGenerator();
        var settings = new TextGenerationSettings
        {
            font = PlateFont, fontSize = FontPixels, scaleFactor = 1, color = Color.white, lineSpacing = 1, textAnchor = TextAnchor.MiddleLeft,
            horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow, generateOutOfBounds = true, pivot = new Vector2(0, 0.5f)
        };
        generator.Populate(text, settings);
        float made = generator.GetPreferredWidth(text, settings);
        if (made <= 0) return;
        var scale = new Vector2(TextWidth(text, fontSize) / made, fontSize / FontPixels);
        var source = generator.verts;
        for (int i = 0; i + 3 < source.Count; i += 4)
        {
            if (source[i].position == source[i + 2].position) continue;
            Vector2 a = source[i].uv0, b = source[i + 2].uv0, min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            for (int k = 0; k < 4; k++)
                Vertex(new Vector2(x, y) + Vector2.Scale(source[i + k].position, scale), color, source[i + k].uv0, new Vector4(min.x, min.y, max.x, max.y), new Vector4(0, 0, 1, 0));
            Quad();
        }
    }

    void Vertex(Vector2 position, Color color, Vector2 uv, Vector4 shape, Vector4 style)
    {
        verts.Add(position);
        colors.Add(QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color);
        uvs.Add(uv);
        shapes.Add(shape);
        styles.Add(style);
    }

    void Quad()
    {
        int n = verts.Count - 4;
        tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
    }

    float TextWidth(string text, float fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        PlateFont.RequestCharactersInTexture(text, FontPixels);
        float width = 0;
        foreach (char c in text)
        {
            if (c >= 32 && c < 127) width += Advance[c - 32];
            else if (PlateFont.GetCharacterInfo(c, out var info, FontPixels)) width += info.advance / (float)FontPixels;
        }
        return width * fontSize;
    }

    string Shorten(string text, float fontSize, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || TextWidth(text, fontSize) <= maxWidth + 0.01f) return text ?? "";
        while (text.Length > 1 && TextWidth(text + "\u2026", fontSize) > maxWidth) text = text.Substring(0, text.Length - 1);
        return text.TrimEnd() + "\u2026";
    }

    static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
}
#endif
