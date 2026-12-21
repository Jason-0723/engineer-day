using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 用程式做的家具形狀（不用下載模型）：倒圓角方塊、軟墊、旋轉體、葉子。同樣形狀只做一次，全部存在一個檔案裡
static class Furniture
{
    const string MeshPath = "Assets/Course/Materials/FurnitureMeshes.asset";
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    public static void Reset()
    {
        cache.Clear();
        AssetDatabase.DeleteAsset(MeshPath);
    }

    static Mesh Cached(string key, Func<Mesh> make)
    {
        if (cache.TryGetValue(key, out Mesh m) && m) return m;
        m = make();
        m.name = key;
        if (AssetDatabase.LoadMainAssetAtPath(MeshPath)) AssetDatabase.AddObjectToAsset(m, MeshPath);
        else AssetDatabase.CreateAsset(m, MeshPath);
        return cache[key] = m;
    }

    static Mesh Build(List<Vector3> v, List<int> t, List<Vector3> n = null, List<Vector2> uv = null)
    {
        Mesh m = new Mesh();
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        if (uv != null) m.SetUVs(0, uv); else m.SetUVs(0, v.Select(p => new Vector2(p.x + p.z, p.y + p.z)).ToList());
        if (n != null) m.SetNormals(n); else m.RecalculateNormals();
        m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }

    // 倒圓角方塊：六個面往內縮，中間用斜邊和小三角形接起來，法線沿用各面的 → 邊緣會有一條柔和的反光。
    // 大小已經算進網格，再除以 size，所以物件的 localScale 仍然等於公尺（和原本的 Cube 一樣）。UV 是公尺，木紋才不會被拉長
    public static Mesh Bevel(Vector3 size) => Cached($"Bevel {size.x:0.###}x{size.y:0.###}x{size.z:0.###}", () =>
    {
        Vector3 h = size / 2;
        float b = Mathf.Min(0.012f, Mathf.Min(h.x, h.y, h.z) * 0.45f);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        bool longZ = size.z > size.x;
        int Index(int axis, int sx, int sy, int sz)   // 軸向 axis 那一面上的角
        {
            Vector3 s = new Vector3(sx, sy, sz), p = Vector3.Scale(s, h - Vector3.one * b), nn = Vector3.zero;
            p[axis] = s[axis] * h[axis];
            nn[axis] = s[axis];
            v.Add(p); n.Add(nn);
            uv.Add(axis == 0 ? new Vector2(p.z, p.y) : axis == 2 ? new Vector2(p.x, p.y) : longZ ? new Vector2(p.z, p.x) : new Vector2(p.x, p.z));
            return v.Count - 1;
        }
        var id = new int[3, 2, 2, 2];
        for (int a = 0; a < 3; a++) for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
            id[a, x, y, z] = Index(a, x * 2 - 1, y * 2 - 1, z * 2 - 1);
        void Tri(int i, int j, int k)
        {
            bool outward = Vector3.Dot(Vector3.Cross(v[j] - v[i], v[k] - v[i]), v[i] + v[j] + v[k]) > 0;
            t.AddRange(outward ? new[] { i, j, k } : new[] { i, k, j });
        }
        void Quad(int i, int j, int k, int l) { Tri(i, j, k); Tri(i, k, l); }
        int At(int axis, int a1, int s1, int a2, int s2, int a3, int s3)
        {
            var s = new int[3]; s[a1] = s1; s[a2] = s2; s[a3] = s3;
            return id[axis, s[0], s[1], s[2]];
        }
        for (int a = 0; a < 3; a++)
        {
            int p = (a + 1) % 3, q = (a + 2) % 3;
            for (int s = 0; s < 2; s++)
            {
                Quad(At(a, a, s, p, 0, q, 0), At(a, a, s, p, 1, q, 0), At(a, a, s, p, 1, q, 1), At(a, a, s, p, 0, q, 1));
                for (int r = 0; r < 2; r++)   // 沿著 q 軸的邊：a 面和 p 面之間
                    Quad(At(a, a, s, p, r, q, 0), At(a, a, s, p, r, q, 1), At(p, a, s, p, r, q, 1), At(p, a, s, p, r, q, 0));
            }
        }
        for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++) Tri(id[0, x, y, z], id[1, x, y, z], id[2, x, y, z]);
        Vector3 inv = new Vector3(1 / size.x, 1 / size.y, 1 / size.z);
        for (int i = 0; i < v.Count; i++) v[i] = Vector3.Scale(v[i], inv);
        return Build(v, t, n, uv);
    });

    // 旋轉體：一條輪廓線（半徑, 高度）繞一圈；同一點寫兩次就是銳利的邊
    static Mesh Lathe(int sides, params Vector2[] profile)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        foreach (Vector2 p in profile)
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                v.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
            }
        for (int r = 0; r < profile.Length - 1; r++)
            for (int i = 0; i < sides; i++)
            {
                int a = r * sides + i, b = r * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        return Build(v, t);
    }

    // 軟墊：超橢球，e 越小越方；bend 讓它沿著 x 往前彎（椅背包住背）
    static Mesh Cushion(Vector3 half, float e, float bend)
    {
        const int U = 28, V = 14;
        float P(float f) => Mathf.Sign(f) * Mathf.Pow(Mathf.Abs(f), e);
        var v = new List<Vector3>(); var t = new List<int>();
        for (int j = 0; j <= V; j++)
            for (int i = 0; i < U; i++)
            {
                float la = (j / (float)V - 0.5f) * Mathf.PI, lo = i * Mathf.PI * 2 / U;
                Vector3 p = Vector3.Scale(new Vector3(P(Mathf.Cos(la)) * P(Mathf.Cos(lo)), P(Mathf.Sin(la)), P(Mathf.Cos(la)) * P(Mathf.Sin(lo))), half);
                p.z += bend * p.x * p.x;
                v.Add(p);
            }
        for (int j = 0; j < V; j++)
            for (int i = 0; i < U; i++)
            {
                int a = j * U + i, b = j * U + (i + 1) % U, c = a + U, d = b + U;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        return Build(v, t);
    }

    static Mesh Join(params (Mesh mesh, Matrix4x4 at)[] parts)
    {
        Mesh m = new Mesh();
        m.CombineMeshes(parts.Select(p => new CombineInstance { mesh = p.mesh, transform = p.at }).ToArray(), true, true);
        m.RecalculateBounds();
        return m;
    }
    static Matrix4x4 At(float x, float y, float z, float rx = 0, float ry = 0, float rz = 0) => Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);
    static (Mesh, Matrix4x4) BoxPart(Vector3 pos, Vector3 size, Quaternion? rot = null) => (Bevel(size), Matrix4x4.TRS(pos, rot ?? Quaternion.identity, size));

    static GameObject Place(string name, Mesh mesh, Vector3 pos, Material m)
    {
        GameObject g = new GameObject(name) { isStatic = true };
        g.transform.position = pos;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    // 辦公椅：布面坐墊和椅背一個網格，氣壓桿、五爪腳、輪子、扶手一個網格；面向 +z
    public static GameObject Chair(Vector3 p, Material fabric, Material frame)
    {
        GameObject c = new GameObject("Chair");
        c.transform.position = p;
        Mesh soft = Cached("Chair Soft", () => Join(
            (Cushion(new Vector3(0.25f, 0.045f, 0.24f), 0.45f, 0), At(0, 0.45f, 0)),
            (Cushion(new Vector3(0.22f, 0.29f, 0.03f), 0.5f, 0.9f), At(0, 0.83f, -0.24f, -8))));
        Mesh hard = Cached("Chair Frame", () =>
        {
            Mesh caster = Lathe(10, new Vector2(0, -0.03f), new Vector2(0.022f, -0.03f), new Vector2(0.03f, 0), new Vector2(0.022f, 0.03f), new Vector2(0, 0.03f));
            var parts = new List<(Mesh, Matrix4x4)>
            {
                (Lathe(14, new Vector2(0.034f, 0.08f), new Vector2(0.034f, 0.26f), new Vector2(0.02f, 0.265f), new Vector2(0.02f, 0.41f)), Matrix4x4.identity),
                BoxPart(new Vector3(0, 0.5f, -0.255f), new Vector3(0.06f, 0.3f, 0.02f), Quaternion.Euler(-8, 0, 0)),
                BoxPart(new Vector3(0, 0.395f, -0.1f), new Vector3(0.2f, 0.03f, 0.32f)),
            };
            for (int i = 0; i < 5; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 72, 0);
                parts.Add(BoxPart(q * new Vector3(0, 0.085f, 0.15f), new Vector3(0.045f, 0.03f, 0.3f), q * Quaternion.Euler(6, 0, 0)));
                Vector3 w = q * new Vector3(0, 0.03f, 0.29f);
                parts.Add((caster, Matrix4x4.TRS(w, q * Quaternion.Euler(0, 0, 90), Vector3.one)));
            }
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Add(BoxPart(new Vector3(s * 0.27f, 0.54f, -0.04f), new Vector3(0.025f, 0.2f, 0.04f)));
                parts.Add(BoxPart(new Vector3(s * 0.27f, 0.645f, -0.02f), new Vector3(0.05f, 0.025f, 0.22f)));
            }
            return Join(parts.ToArray());
        });
        GameObject seat = Place("Seat", soft, p, fabric), legs = Place("Chair Frame", hard, p, frame);
        seat.transform.SetParent(c.transform, true);
        legs.transform.SetParent(c.transform, true);
        BoxCollider bc = seat.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, 0.55f, -0.02f); bc.size = new Vector3(0.5f, 1.1f, 0.5f);
        return c;
    }

    // 盆栽：上寬下窄的盆＋一叢往外彎的長葉子
    public static void Plant(Vector3 p, Material pot, Material leaf, float h)
    {
        Mesh potMesh = Cached("Pot", () => Lathe(28, new Vector2(0, 0), new Vector2(0.14f, 0), new Vector2(0.14f, 0), new Vector2(0.2f, 0.36f), new Vector2(0.2f, 0.36f),
            new Vector2(0.215f, 0.36f), new Vector2(0.215f, 0.41f), new Vector2(0.215f, 0.41f), new Vector2(0.185f, 0.41f), new Vector2(0.185f, 0.41f), new Vector2(0.18f, 0.37f), new Vector2(0, 0.38f)));
        Place("Pot", potMesh, p, pot).AddComponent<CapsuleCollider>().radius = 0.2f;
        Mesh leaves = Cached($"Leaves {h:0.##}", () =>
        {
            var rng = new System.Random(Mathf.RoundToInt(h * 100));
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            const int count = 34, steps = 8;
            for (int k = 0; k < count; k++)
            {
                float yaw = k * 137.5f * Mathf.Deg2Rad, lean = Mathf.Lerp(0.08f, 0.5f, k / (float)count) * R(0.8f, 1.2f), len = h * R(0.65f, 1f), width = R(0.035f, 0.055f);
                Vector3 dir = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)), side = new Vector3(-dir.z, 0, dir.x);
                foreach (int face in new[] { 0, 1 })   // 兩面各一份，從背後看才不會消失
                {
                    int start = v.Count;
                    for (int s = 0; s <= steps; s++)
                    {
                        float f = s / (float)steps;
                        Vector3 mid = dir * (0.05f + lean * f * f * 1.1f) + Vector3.up * (0.37f + len * (f - 0.28f * f * f * (lean + 0.5f)));
                        float w = width * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 1f, f));
                        v.Add(mid - side * w); v.Add(mid - dir * w * 0.35f); v.Add(mid + side * w);   // 中間一條凹下去的葉脈
                        for (int c = 0; c < 3; c++) uv.Add(new Vector2(c / 2f, f));
                    }
                    for (int s = 0; s < steps; s++)
                        for (int c = 0; c < 2; c++)
                        {
                            int a = start + s * 3 + c;
                            t.AddRange(face == 0 ? new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4 } : new[] { a, a + 1, a + 3, a + 1, a + 4, a + 3 });
                        }
                }
            }
            return Build(v, t, null, uv);
        });
        Place("Leaves", leaves, p, leaf);
    }

    // 鍵盤：底板＋五排鍵帽，一個網格
    public static GameObject Keyboard(Vector3 pos, Material m) => Place("Keyboard", Cached("Keyboard", () =>
    {
        var parts = new List<(Mesh, Matrix4x4)> { BoxPart(Vector3.zero, new Vector3(0.43f, 0.014f, 0.15f)) };
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 15; c++)
            {
                bool space = r == 0 && c > 3 && c < 10;
                if (space && c != 4) continue;
                float w = space ? 0.163f : 0.023f;
                parts.Add(BoxPart(new Vector3(-0.196f + c * 0.028f + (space ? 0.07f : 0), 0.011f, -0.056f + r * 0.028f), new Vector3(w, 0.011f, 0.023f)));
            }
        return Join(parts.ToArray());
    }), pos, m);

    public static GameObject Mouse(Vector3 pos, Material m) => Place("Mouse", Cached("Mouse", () => Cushion(new Vector3(0.031f, 0.018f, 0.052f), 0.8f, 0)), pos, m);

    public static GameObject Mug(Vector3 pos, Material m) => Place("Mug", Cached("Mug", () => Join(
        (Lathe(24, new Vector2(0, 0), new Vector2(0.036f, 0), new Vector2(0.036f, 0), new Vector2(0.042f, 0.01f), new Vector2(0.042f, 0.1f), new Vector2(0.042f, 0.1f), new Vector2(0.037f, 0.1f), new Vector2(0.037f, 0.1f), new Vector2(0.036f, 0.015f), new Vector2(0, 0.015f)), Matrix4x4.identity),
        BoxPart(new Vector3(0.062f, 0.075f, 0), new Vector3(0.045f, 0.012f, 0.014f)), BoxPart(new Vector3(0.062f, 0.028f, 0), new Vector3(0.045f, 0.012f, 0.014f)),
        BoxPart(new Vector3(0.08f, 0.052f, 0), new Vector3(0.012f, 0.058f, 0.014f)))), pos, m);

    // 螢幕底座：圓盤＋支柱
    public static GameObject MonitorFoot(Vector3 deskTop, Material m) => Place("Monitor Stand", Cached("Monitor Foot", () => Join(
        (Lathe(28, new Vector2(0.115f, 0), new Vector2(0.11f, 0.01f), new Vector2(0.11f, 0.01f), new Vector2(0, 0.013f)), Matrix4x4.identity),
        BoxPart(new Vector3(0, 0.13f, 0.01f), new Vector3(0.05f, 0.25f, 0.02f)))), deskTop, m);

    // ── Poly Haven 的 CC0 模型和貼圖（Assets/Course/PolyHaven）──
    const string PH = "Assets/Course/PolyHaven/";
    static Texture2D Photo(string file, bool normal = false)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(PH + file + ".jpg");
        if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(PH + file + ".jpg");
    }
    public static void Surface(Material m, string diff, string nor, Vector2 tiling, float bump = 1)
    {
        if (diff != null) m.SetTexture("_BaseMap", Photo(diff));
        if (nor != null)
        {
            m.SetTexture("_BumpMap", Photo(nor, true));
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetTextureScale("_BaseMap", tiling);   // URP Lit 的法線貼圖也用這個比例
    }
    // 擺一個模型：底部中心對齊 pos，yaw 0 時正面朝 +Z；靠地板的大件加碰撞，人走路才會繞開；part 只留一整組裡的某一件
    public static GameObject Model(string id, Vector3 pos, float yaw, bool solid = false, string part = null)
    {
        GameObject g = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PH + id + ".fbx"));
        if (part != null)
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                if (r.name != id + "_" + part) UnityEngine.Object.DestroyImmediate(r.gameObject);
        Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Course/Materials/PH_" + id + ".mat");
        if (!m)
        {
            m = OfficeBuilder.Mat("PH_" + id, Color.white, 0.25f);
            Surface(m, id + "_diff", id + "_nor_gl", Vector2.one);
        }
        Material glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Course/Materials/Office_Glass.mat");
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(old => old && old.name.ToLower().Contains("glass") ? glass : m).ToArray();
        Bounds b = Size(g);
        g.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        GameObject root = new GameObject(id) { isStatic = true };
        g.transform.SetParent(root.transform, true);
        foreach (Transform t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        if (solid) { BoxCollider c = root.AddComponent<BoxCollider>(); c.center = Vector3.up * b.size.y / 2; c.size = b.size; }
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return root;
    }
    // 筆筒：原模型的筆是平鋪展示的，這裡一枝一枝插進筆筒
    public static void PenCup(Vector3 pos)
    {
        Vector3 cup = pos + Vector3.up * 0.006f;
        Model("stationery_supplies", pos, 0, false, "pencilcup");
        string[] pens = { "pen_blue", "pen_red", "pencil_new_a", "pencil_used" };
        for (int i = 0; i < pens.Length; i++)
        {
            Transform t = Model("stationery_supplies", cup, 0, false, pens[i]).transform;
            Vector3 c = Size(t.gameObject).center;
            t.RotateAround(c, Vector3.forward, pens[i].StartsWith("pencil") ? 90 : -90);
            Bounds b = Size(t.gameObject);
            Vector3 lean = Quaternion.Euler(0, 40 + i * 90, 0) * Vector3.forward;
            t.position += cup - lean * 0.012f - new Vector3(b.center.x, b.min.y, b.center.z);
            t.RotateAround(cup, Vector3.Cross(Vector3.up, lean), 13);
        }
    }
    public static Bounds Size(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ── 程式畫的貼圖 ──
    static Texture2D Paint(string name, int size, Func<int, int, float> tone)
    {
        string path = "Assets/Course/Materials/" + name + ".png";
        if (!System.IO.File.Exists(path))
        {
            var tex = new Texture2D(size, size);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { float g = tone(x, y); tex.SetPixel(x, y, new Color(g, g, g)); }
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    // 兩端用倒數混合，接縫處才接得起來
    static float Tile(float x, float y, float fx, float fy, int size)
    {
        float a = x / size;
        float N(float px) => Mathf.PerlinNoise(px * fx + 40, y / size * fy + 7);
        return Mathf.Lerp(N(x), N(x - size), a);
    }
    public static void Fabric(Material m, float perMetre)
    {
        var rng = new System.Random(3);
        m.SetTexture("_BaseMap", Paint("Fabric", 256, (x, y) =>
        {
            bool over = (x / 4 + y / 4) % 2 == 0;   // 經緯線一上一下
            float thread = Mathf.Sin(((over ? x : y) % 4 + 0.5f) / 4f * Mathf.PI);
            return 0.66f + 0.26f * thread + 0.08f * (float)rng.NextDouble();
        }));
        m.SetTextureScale("_BaseMap", Vector2.one * perMetre);
    }
}
