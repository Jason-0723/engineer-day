using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 地板指示線：一排往目的地流動的箭頭，終點有一個圈
// 路線用 NavMesh 算（Unity 事先掃好哪裡能走），所以會繞過桌子和隔板；算不出來就畫直線
public partial class CampaignDirector
{
    const float ArrowGap = 0.55f;
    readonly List<GameObject> arrows = new List<GameObject>();
    readonly List<Vector3> route = new List<Vector3>();
    GameObject goalRing;
    float nextRoute;
    Vector3 routeGoal;

    void Guide()
    {
        if (!(autoGoal is Vector3 goal)) { HideGuide(); return; }
        // 找路比較花時間，每 0.2 秒算一次就好；換了目的地就馬上重算
        if (Time.time >= nextRoute || goal != routeGoal)
        {
            nextRoute = Time.time + 0.2f;
            routeGoal = goal;
            FindRoute(player.transform.position, goal, route);
        }
        if (goalRing == null) goalRing = Flatlay("Goal Ring", RingMesh(0.32f, 0.42f, 0, 360), new Color(1f, 0.75f, 0.2f, 0.9f));
        goalRing.SetActive(true);
        goalRing.transform.position = Flat(goal) + Vector3.up * 0.03f;
        goalRing.transform.localScale = Vector3.one * (1 + 0.15f * Mathf.Sin(Time.time * 4));

        // 沿著路線每隔一段放一個箭頭；起點一直往前移，看起來就在流動
        int used = 0;
        float skip = 0.5f + Time.time * 0.9f % ArrowGap;
        for (int i = 1; i < route.Count; i++)
        {
            Vector3 leg = Flat(route[i] - route[i - 1]);
            float len = leg.magnitude;
            for (; skip < len; skip += ArrowGap)
            {
                if (used == arrows.Count) arrows.Add(Flatlay("Arrow", ArrowMesh(), new Color(1f, 0.75f, 0.2f, 0.85f)));
                GameObject a = arrows[used++];
                a.SetActive(true);
                a.transform.SetPositionAndRotation(Flat(route[i - 1]) + leg / len * skip + Vector3.up * 0.03f, Quaternion.LookRotation(leg));
            }
            skip -= len;
        }
        for (; used < arrows.Count; used++) arrows[used].SetActive(false);
    }

    void HideGuide()
    {
        foreach (GameObject a in arrows) a.SetActive(false);
        if (goalRing != null) goalRing.SetActive(false);
    }

    // 自動試玩照著路線走：下一個還沒走到的轉角
    Vector3 NextCorner()
    {
        for (int i = 1; i < route.Count; i++)
            if (Flat(route[i] - player.transform.position).magnitude > 0.15f) return route[i];
        return autoGoal.Value;
    }

    static bool FindRoute(Vector3 from, Vector3 to, List<Vector3> result)
    {
        result.Clear();
        var path = new NavMeshPath();
        if (NavMesh.SamplePosition(from, out NavMeshHit a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out NavMeshHit b, 1.5f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
        {
            result.AddRange(path.corners);
            return true;
        }
        result.Add(from);
        result.Add(to);
        return false;
    }

    // ───── 貼在地板上的圖形（箭頭、圈、主管的視線），走路關卡也會用 ─────
    static GameObject Flatlay(string name, Mesh mesh, Color color)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default")) { color = color };
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static Mesh arrowMesh;
    static Mesh ArrowMesh()
    {
        if (arrowMesh != null) return arrowMesh;
        arrowMesh = Shape(new[] { new Vector3(0, 0, 0.16f), new Vector3(0.17f, 0, -0.06f), new Vector3(0.17f, 0, -0.18f), new Vector3(0, 0, 0.04f), new Vector3(-0.17f, 0, -0.18f), new Vector3(-0.17f, 0, -0.06f) },
            new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5 });
        return arrowMesh;
    }

    // 圓環或扇形（inner = 0 就是實心）；角度 0 是正前方
    static Mesh RingMesh(float inner, float outer, float fromDeg, float toDeg)
    {
        const int n = 32;
        var v = new Vector3[(n + 1) * 2];
        var t = new List<int>();
        for (int i = 0; i <= n; i++)
        {
            Vector3 d = Quaternion.Euler(0, Mathf.Lerp(fromDeg, toDeg, i / (float)n), 0) * Vector3.forward;
            v[i * 2] = d * inner;
            v[i * 2 + 1] = d * outer;
            if (i < n) t.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2 });
        }
        return Shape(v, t.ToArray());
    }

    static Mesh Shape(Vector3[] v, int[] t)
    {
        var white = new Color[v.Length];
        for (int i = 0; i < v.Length; i++) white[i] = Color.white;   // Sprites/Default 會乘上頂點顏色，沒給就是透明
        var m = new Mesh { vertices = v, triangles = t, colors = white };
        m.RecalculateBounds();
        return m;
    }
}
