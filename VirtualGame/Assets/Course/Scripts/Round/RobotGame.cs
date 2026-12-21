using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 什麼是程式：先排好一串指令（↑↓←→），按「執行」後外送機器人照著走，要剛好停在客人那格
// 電腦只會照指令做，撞牆、走過頭都不會自己修正
// 【怎麼讀這個檔】Setup 隨機出題 → 按方向鍵 Add 把指令存進 program → 按執行 Run → Tick 每 0.28 秒走一步 → Finish 給星星
// 重點資料：program 是一串數字（0↑ 1↓ 2← 3→）；step 是走到第幾個指令，-1 代表現在沒在走
public class RobotGame : MonitorGame
{
    public override string Title => "寫程式給外送機器人";
    public override string HowTo => "先用 ↑ ↓ ← → 排好一串指令，再按「執行」。\n外送機器人會照著指令走，要剛好停在客人那一格。\n機器人只會照指令做，撞牆、走過頭都不會自己修正。";
    public override string Controls => "↑ ↓ ← →　點按鈕排一串指令\n「清除」　　排錯了清掉重排\n「執行 ▶」　讓機器人照指令走";

    const int W = 7, H = 4;
    static readonly Vector2Int[] Dirs = { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right };   // 畫面上的 ↑ 是 y-1
    static readonly string[] Arrows = { "↑", "↓", "←", "→" };

    // HashSet：只問「這格是不是牆」，查得快，也不會重複；List：指令有先後順序，所以用 List
    readonly HashSet<Vector2Int> walls = new HashSet<Vector2Int>();
    readonly List<int> program = new List<int>();
    readonly Dictionary<Vector2Int, Image> cells = new Dictionary<Vector2Int, Image>();
    Vector2Int robot, goal;
    int tries, shortest, step = -1;
    float nextStep;
    Text code, hint;
    RectTransform robotIcon;

    protected override void Setup()
    {
        program.Clear(); cells.Clear();
        tries = 0; step = -1;
        // 隨機放牆和客人，再用 Path 算最短路；走不到（-1）或太近（小於 4 步）就整張重出，所以題目一定有解
        do
        {
            walls.Clear();
            for (int i = 0; i < 4 + difficulty * 2; i++) walls.Add(new Vector2Int(Random.Range(1, W), Random.Range(0, H)));
            goal = new Vector2Int(Random.Range(4, W), Random.Range(0, H));
            walls.Remove(goal);
            shortest = Path(Vector2Int.zero)?.Count ?? -1;
        } while (shortest < 4);
        Label("排好指令，再按「執行」：讓機器人走到客人那格", 22, Ink, new Vector2(0, 175), new Vector2(880, 34));
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
            {
                var c = new Vector2Int(x, y);
                RectTransform r = Box(Paper, CellPos(c), new Vector2(66, 66));
                if (c == goal) Label("客人", 20, Ink, Vector2.zero, new Vector2(66, 66), r);
                if (walls.Contains(c)) Label("牆", 20, Color.white, Vector2.zero, new Vector2(66, 66), r);
                cells[c] = r.GetComponent<Image>();
            }
        robotIcon = Box(Orange, CellPos(Vector2Int.zero), new Vector2(44, 44));
        Label("車", 22, Color.white, Vector2.zero, new Vector2(44, 44), robotIcon);
        for (int i = 0; i < 4; i++)
        {
            // 先把 i 複製一份：按鈕是之後才按的，直接用 i 的話，四顆按鈕拿到的都會是迴圈跑完的 4
            int k = i;
            Btn(Arrows[i], Paper, Ink, new Vector2(250 + (i % 2) * 90, 95 - (i / 2) * 75), new Vector2(80, 64), () => Add(k)).GetComponentInChildren<Text>().fontSize = 34;
        }
        Btn("清除", Paper, Ink, new Vector2(250, -55), new Vector2(80, 56), () => { if (step < 0) { program.Clear(); Show(); } });
        Btn("執行 ▶", Green, Color.white, new Vector2(358, -55), new Vector2(124, 56), Run);
        code = Label("", 22, Ink, new Vector2(-130, -165), new Vector2(620, 34), null, TextAnchor.MiddleLeft);
        hint = Label("", 20, Red, new Vector2(295, -120), new Vector2(240, 30));
        robot = Vector2Int.zero;
        Paint();
        Show();
    }

    Vector2 CellPos(Vector2Int c) => new Vector2(-370 + c.x * 72, 110 - c.y * 72);
    void Show() => code.text = "程式：" + (program.Count == 0 ? "（還沒有指令）" : string.Join(" ", program.ConvertAll(i => Arrows[i])));

    void Paint()
    {
        foreach (var kv in cells) kv.Value.color = walls.Contains(kv.Key) ? (Color)Ink : kv.Key == goal ? Gold : Paper;
        robotIcon.anchoredPosition = CellPos(robot);
    }

    void Add(int dir)
    {
        if (!Running || step >= 0 || program.Count >= 16) return;
        program.Add(dir);
        hint.text = "";
        Show();
    }

    void Run()
    {
        if (!Running || step >= 0 || program.Count == 0) return;
        tries++;
        robot = Vector2Int.zero;
        step = 0;
        nextStep = Time.time + 0.25f;
        Paint();
    }

    // override＝把骨架規定的 Tick 寫成這一關的內容。還沒到下一步的時間就先離開，所以看起來是一步一步走
    protected override void Tick()
    {
        if (step < 0 || Time.time < nextStep) return;
        nextStep = Time.time + 0.28f;
        // 指令全部走完：停在客人那格才算送到
        if (step >= program.Count)
        {
            step = -1;
            if (robot == goal)
            {
                // 一次成功而且是最短路線 3 星；一次成功但繞路、或三次以內 2 星；更多次 1 星
                bool best = program.Count == shortest;
                Finish(tries == 1 ? (best ? 3 : 2) : tries <= 3 ? 2 : 1, $"送到了！用了 {program.Count} 個指令（最少 {shortest} 個），試了 {tries} 次");
            }
            else { hint.text = "沒停在客人那格"; Oops(); robot = Vector2Int.zero; Paint(); }
            return;
        }
        // 先算下一格在哪，出界或是牆就撞到，從頭再來
        Vector2Int n = robot + Dirs[program[step]];
        if (n.x < 0 || n.y < 0 || n.x >= W || n.y >= H || walls.Contains(n))
        {
            hint.text = $"第 {step + 1} 個指令撞到了！"; Oops();
            step = -1; robot = Vector2Int.zero; Paint();
            return;
        }
        robot = n;
        Paint();
        step++;
    }

    // 最短路線（方向編號），走不到回傳 null
    // 這是 BFS（廣度優先搜尋）：從起點開始，先看走 1 步到得了的格子，再看 2 步的，一圈一圈往外
    // 所以第一次碰到客人那格時，走的步數一定最少。Queue 是先進先出，剛好讓近的格子先處理
    // prev 記「這一格是從哪一格、往哪個方向來的」；它也用來判斷這格走過沒有
    List<int> Path(Vector2Int from)
    {
        var prev = new Dictionary<Vector2Int, (Vector2Int, int)> { [from] = (from, -1) };
        var q = new Queue<Vector2Int>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            Vector2Int p = q.Dequeue();
            if (p == goal)
            {
                var route = new List<int>();
                // 從客人那格沿著 prev 倒著走回起點；因為是倒著走，每一步都插在最前面，順序才會對
                for (; p != from; p = prev[p].Item1) route.Insert(0, prev[p].Item2);
                return route;
            }
            for (int d = 0; d < 4; d++)
            {
                Vector2Int n = p + Dirs[d];
                if (n.x < 0 || n.y < 0 || n.x >= W || n.y >= H || walls.Contains(n) || prev.ContainsKey(n)) continue;
                prev[n] = (p, d);
                q.Enqueue(n);
            }
        }
        return null;
    }

    protected override string Goal() => $"指令 {program.Count} 個　試了 {tries} 次";
    protected override void TimeUp() => Finish(0, "時間到，機器人還沒送到");

    public override void AutoPlay()
    {
        if (step >= 0) return;
        if (program.Count == 0) program.AddRange(Path(Vector2Int.zero));
        Run();
    }
}
