using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 銘傳資工電腦教室：照使用者拍的實景照片重建（只照格局和特徵，照片本身有同學的臉，不放進專案）
// 蓋在辦公室旁邊 60 公尺，面試整天都在這裡；你坐的 PC23 和辦公室座位的相對位置一模一樣，所以螢幕、鏡頭平移過去就能用
public static class ClassroomBuilder
{
    static readonly Vector3 C = new Vector3(60, 0, 0);
    static readonly Vector3 MyPC = new Vector3(-1.9f, 0, -0.8f);   // PC23（相對教室中心）
    const float Front = 6, Back = -9.4f, Half = 8, Height = 3.6f;
    const float Pitch = 1.25f;

    public static Vector3 Desk23 => C + MyPC;
    public static Vector3 BoardFront => C + new Vector3(0, 1.6f, Front - 0.15f);

    static Material white, black, plastic, sticker, screenOn, screenOff, chair, label;

    public static void Build()
    {
        Material wall = OfficeBuilder.Mat("Class_Wall", Hex("#ece8dc"), 0.1f);
        Material ceiling = OfficeBuilder.Mat("Class_Ceiling", Hex("#f1efe8"), 0.05f, Hex("#f1efe8") * 0.45f);   // 燈往上打亮天花板
        Material floor = OfficeBuilder.Mat("Class_Floor", Hex("#a9a79f"), 0.35f);
        Material curtain = OfficeBuilder.Mat("Class_Curtain", Hex("#8b94a8"), 0.05f);
        Material board = OfficeBuilder.Mat("Class_Board", Hex("#dfeee6"), 0.6f);
        Material tube = OfficeBuilder.Mat("Class_Tube", Color.white, 0.5f, Hex("#f4f9ff") * 2.2f);
        white = OfficeBuilder.Mat("Class_Desk", Hex("#e9e7df"), 0.4f);
        black = OfficeBuilder.Mat("Class_Black", Hex("#1b1c1f"), 0.4f);
        chair = OfficeBuilder.Mat("Class_Chair", Hex("#26272b"), 0.15f);
        plastic = OfficeBuilder.Mat("Class_Plastic", Hex("#cfcabb"), 0.3f);
        sticker = OfficeBuilder.Mat("Class_Sticker", Hex("#c6e02c"), 0.2f, Hex("#c6e02c") * 0.25f);
        screenOff = OfficeBuilder.Mat("Class_ScreenOff", Hex("#101114"), 0.85f);
        screenOn = Textured("Class_ScreenOn", "Classroom_Screen", 0.9f);
        label = Textured("Class_PC23", "Classroom_PC23", 0.1f);

        // ── 房間 ──
        float depth = Front - Back, midZ = (Front + Back) / 2;
        Box("Floor", new Vector3(0, -0.05f, midZ), new Vector3(Half * 2, 0.1f, depth), floor);
        NoShadow(Box("Ceiling", new Vector3(0, Height + 0.05f, midZ), new Vector3(Half * 2, 0.1f, depth), ceiling));
        NoShadow(Box("Wall Front", new Vector3(0, Height / 2, Front), new Vector3(Half * 2, Height, 0.2f), wall));
        NoShadow(Box("Wall Back", new Vector3(0, Height / 2, Back), new Vector3(Half * 2, Height, 0.2f), wall));
        NoShadow(Box("Wall Left", new Vector3(-Half, Height / 2, midZ), new Vector3(0.2f, Height, depth), wall));
        NoShadow(Box("Wall Right", new Vector3(Half, Height / 2, midZ), new Vector3(0.2f, Height, depth), wall));
        foreach (float z in new[] { -6f, -2.4f, 1.2f }) NoShadow(Box("Beam", new Vector3(0, Height - 0.18f, z), new Vector3(Half * 2, 0.36f, 0.4f), ceiling));

        // ── 左邊：灰藍色落地窗簾（一摺一摺），中間的柱子上有喇叭和壁扇 ──
        foreach ((float from, float to) in new[] { (-9f, -4.6f), (-3.8f, 0.8f), (1.6f, 5.6f) })
            for (float z = from; z < to; z += 0.17f)
                NoShadow(Box("Curtain", new Vector3(-Half + 0.2f, 1.45f, z), new Vector3(0.13f, 2.8f, 0.13f), curtain)).transform.rotation = Quaternion.Euler(0, 45, 0);
        foreach (float z in new[] { -4.2f, 1.2f })
        {
            Box("Pillar", new Vector3(-Half + 0.2f, Height / 2, z), new Vector3(0.3f, Height, 0.6f), wall);
            Box("Speaker", new Vector3(-Half + 0.45f, 2.75f, z), new Vector3(0.2f, 0.32f, 0.22f), black);
            WallFan(new Vector3(-Half + 0.4f, 2.15f, z));
        }

        // ── 前面：長白板、上方收著的投影幕、喇叭、吊桿投影機 ──
        Box("Whiteboard", new Vector3(1, 1.6f, Front - 0.12f), new Vector3(11, 1.3f, 0.04f), board);
        Box("Board Tray", new Vector3(1, 0.93f, Front - 0.16f), new Vector3(11, 0.03f, 0.1f), plastic);
        Box("Projector Screen", new Vector3(2.6f, 2.5f, Front - 0.2f), new Vector3(2.4f, 0.42f, 0.03f), white);
        Box("Projector Screen Bar", new Vector3(2.6f, 2.28f, Front - 0.2f), new Vector3(2.4f, 0.04f, 0.05f), black);
        Box("Speaker", new Vector3(-5.4f, 2.6f, Front - 0.22f), new Vector3(0.22f, 0.32f, 0.2f), black);
        Box("Speaker", new Vector3(7.2f, 2.6f, Front - 0.22f), new Vector3(0.22f, 0.32f, 0.2f), black);
        Box("Projector Pole", new Vector3(2.6f, 3.15f, 2.4f), new Vector3(0.05f, 0.9f, 0.05f), plastic);
        Box("Projector", new Vector3(2.6f, 2.65f, 2.4f), new Vector3(0.36f, 0.14f, 0.3f), white);

        // ── 吊掛日光燈：兩根燈管一組，一排一排往講台延伸（名字不叫 Lamp，辦公室關燈時不會一起關）──
        foreach (float x in new[] { -5f, 0f, 5f })
            foreach (float z in new[] { -7.5f, -4.2f, -0.8f, 2.6f, 4.6f })
            {
                Vector3 p = new Vector3(x, 2.95f, z);
                GameObject lamp = NoShadow(Box("Class Light", p, new Vector3(1.5f, 0.07f, 0.26f), white));
                if (z == -4.2f || z == 2.6f) OfficeBuilder.CeilingLight(lamp.transform, C + p + Vector3.down * 0.75f, 1);
                foreach (float s in new[] { -1f, 1f })
                {
                    NoShadow(Box("Class Tube", p + new Vector3(0, -0.05f, s * 0.065f), new Vector3(1.4f, 0.05f, 0.06f), tube));
                    NoShadow(Box("Class Light Rod", p + new Vector3(s * 0.55f, 0.33f, 0), new Vector3(0.015f, 0.62f, 0.015f), plastic));
                }
            }

        // ── 面對面的長桌：3 排 × 左右兩區 × 4 台 × 兩側 ──
        int n = 0;
        foreach (float z in new[] { -7.6f, -4.2f, -0.8f })
            foreach (float x0 in new[] { MyPC.x - 3 * Pitch, 1.9f })
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 near = new Vector3(x0 + i * Pitch, 0, z);
                    Station(near, 0, near == MyPC, n++ % 3 == 0);
                    Station(near + new Vector3(0, 0, 0.82f), 180, false, n % 4 == 0);
                }
                foreach (float e in new[] { -0.6f, 1.25f, 3.1f, 4.35f })
                    Box("Desk Leg", new Vector3(x0 + e, 0.36f, z + 0.41f), new Vector3(0.04f, 0.72f, 1.3f), plastic);
            }

        ReflectionProbe probe = new GameObject("Classroom Reflection Probe").AddComponent<ReflectionProbe>();
        probe.transform.position = C + new Vector3(0, 1.8f, midZ);
        probe.size = new Vector3(Half * 2, Height, depth);
        probe.boxProjection = true;
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        AssetDatabase.SaveAssets();
    }

    // 一個座位（桌子中心 p）；PC23 的螢幕比較大，位置和辦公室座位那台一樣（RoundBuilder 的 screenCenter）
    static void Station(Vector3 p, float yaw, bool mine, bool on)
    {
        Transform root = new GameObject(mine ? "PC23" : "PC").transform;
        root.position = C + p;
        void Part(string name, Vector3 pos, Vector3 size, Material m) => Box(name, p + pos, size, m).transform.SetParent(root, true);
        void Face(string name, Vector3 pos, Vector3 size, Quaternion rot, Material m)
        {
            GameObject q = OfficeBuilder.Prim(PrimitiveType.Quad, name, C + p + pos, size, m);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.rotation = rot;
            q.isStatic = true;
            q.transform.SetParent(root, true);
        }
        Vector3 size = mine ? new Vector3(1.0f, 0.6f, 0.03f) : new Vector3(0.58f, 0.36f, 0.03f);
        float y = mine ? 1.16f : 1.07f;
        Part("Desk Top", new Vector3(0, 0.74f, 0), new Vector3(Pitch - 0.01f, 0.05f, 0.8f), white);
        Part("Monitor", new Vector3(0, y, 0.22f), size, black);
        Part("Monitor Stand", new Vector3(0, 0.86f, 0.24f), new Vector3(0.07f, 0.18f, 0.05f), black);
        Part("PC Lock", new Vector3(0, 0.79f, 0.24f), new Vector3(0.34f, 0.05f, 0.2f), plastic);
        Furniture.Keyboard(C + p + new Vector3(0, 0.775f, -0.12f), black).transform.SetParent(root, true);
        Part("Mouse Pad", new Vector3(0.4f, 0.768f, -0.14f), new Vector3(0.22f, 0.006f, 0.2f), chair);
        Furniture.Mouse(C + p + new Vector3(0.4f, 0.78f, -0.14f), black).transform.SetParent(root, true);
        Face("Class Screen", new Vector3(0, y, 0.2f), new Vector3(size.x - 0.04f, size.y - 0.04f, 1), Quaternion.identity, on ? screenOn : screenOff);
        Face("Asset Sticker", new Vector3(0.1f, y + 0.02f, 0.24f), new Vector3(0.1f, 0.05f, 1), Quaternion.Euler(0, 180, 0), sticker);   // 財產標籤貼在螢幕背面
        if (mine) Face("PC23 Label", new Vector3(-0.45f, 0.768f, -0.12f), new Vector3(0.16f, 0.08f, 1), Quaternion.Euler(90, 0, 0), label);
        GameObject seat = OfficeBuilder.Chair(C + p + new Vector3(0, 0, -0.75f), chair, 0);
        seat.transform.SetParent(root, true);
        root.rotation = Quaternion.Euler(0, yaw, 0);
    }

    static void WallFan(Vector3 p)
    {
        GameObject Disc(string name, float offset, float d, float thick, Material m)
        {
            GameObject g = OfficeBuilder.Prim(PrimitiveType.Cylinder, name, C + p + new Vector3(offset, 0, 0), new Vector3(d, thick, d), m);
            g.transform.rotation = Quaternion.Euler(0, 0, 90);
            g.isStatic = true;
            return g;
        }
        Disc("Fan Cage", 0.1f, 0.46f, 0.02f, plastic);
        Disc("Fan Face", 0.125f, 0.4f, 0.005f, white);
        Disc("Fan Hub", 0.14f, 0.12f, 0.02f, plastic);
        Box("Fan Arm", p, new Vector3(0.2f, 0.06f, 0.06f), plastic);
    }

    static GameObject Box(string name, Vector3 pos, Vector3 size, Material m) => OfficeBuilder.Box(name, C + pos, size, m);
    static GameObject NoShadow(GameObject g) { g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; return g; }
    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }

    static Material Textured(string name, string texture, float glow)
    {
        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Course/Textures/" + texture + ".png");
        Material m = OfficeBuilder.Mat(name, Color.white, 0.4f, Color.white * glow);
        m.SetTexture("_BaseMap", t);
        m.SetTexture("_EmissionMap", t);
        EditorUtility.SetDirty(m);
        return m;
    }
}
