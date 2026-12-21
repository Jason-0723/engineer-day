using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 落下方塊（搶救備份）：硬碟快壞了，檔案一塊塊掉進備份磁碟；把一整排塞滿，那一排就「備份完成」消掉
// 方塊是 1～4 格的檔案（4 格的就是俄羅斯方塊那幾種），顏色代表檔案類型（文件藍、照片綠、影片紅、程式黃）
// 按住方向鍵或按鈕會連續移動／轉動（2026-12-21 試玩：一下一下點太慢，也太簡單）；每備份一排，掉落就快一點
public class BlockGame : MonitorGame
{
    public override string Title => "硬碟搶救隊";
    public override string HowTo => "資料庫主機快壞了！檔案一塊一塊掉進備份磁碟。\n移動、轉動檔案，把一整排塞滿，那一排就「備份完成」。\n疊到頂就爆了，小心！";
    public override string Controls => "← →　移動　　↑　轉動（按住會連續動）\n↓　加速　　空白鍵　直接放下\n（也可以按住右邊的按鈕）";

    const int W = 8, H = 10;
    const float Cell = 38;
    static readonly Vector2 Origin = new Vector2(-150 - (W - 1) * Cell / 2, -(H - 1) * Cell / 2);
    static readonly Color[] Kinds = { new Color32(0x2f, 0x7f, 0xd6, 255), new Color32(0x2f, 0xae, 0x66, 255), new Color32(0xe2, 0x45, 0x3c, 255), new Color32(0xf2, 0xb3, 0x3d, 255) };
    static readonly string[] KindNames = { "DOC", "JPG", "MP4", ".CS" };
    static readonly Vector2Int[][] Shapes =
    {
        new[] { new Vector2Int(0, 0) },
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) },
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) },
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) },
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) },   // I
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },    // O
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) },   // T
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1) },   // L
        new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },   // S
    };
    const float RepeatDelay = 0.18f, RepeatEvery = 0.06f, RotateEvery = 0.22f;   // 按住多久開始連發、連發多快

    readonly int[,] grid = new int[W, H];
    readonly Image[,] tiles = new Image[W, H];
    readonly Text[,] tags = new Text[W, H];
    Vector2Int[] piece, nextPiece;
    Vector2Int pos;
    public int PieceX => pos.x;   // 給測試：按住按鈕會不會連續移動
    int kind, nextKind, rows, need;
    float nextFall, fallEvery;
    Text nextText, flash;
    float flashUntil;
    int padDir, lastDir; bool padRot, lastRot; float moveAt, rotAt;   // 按鈕按住的狀態、上一格的輸入、下一次連發的時間

    protected override void Setup()
    {
        need = 5 + difficulty / 2;
        rows = 0;
        fallEvery = Mathf.Max(0.5f, 1.0f - difficulty * 0.05f);   // 一開始慢，每放下一塊就快一點（由慢到快）
        padDir = lastDir = 0; padRot = lastRot = false;
        Box(new Color(0.15f, 0.15f, 0.18f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        Box(new Color(0.05f, 0.05f, 0.07f), new Vector2(-150, 0), new Vector2(W * Cell + 8, H * Cell + 8)).GetComponent<Image>().raycastTarget = false;
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
            {
                grid[x, y] = -1;
                RectTransform r = Box(Color.clear, Origin + new Vector2(x * Cell, y * Cell), new Vector2(Cell - 3, Cell - 3));
                tiles[x, y] = r.GetComponent<Image>();
                tiles[x, y].raycastTarget = false;
                tags[x, y] = Label("", 12, new Color(1, 1, 1, 0.85f), Vector2.zero, new Vector2(Cell, Cell), r);
                tags[x, y].raycastTarget = false;
            }
        Label("下一個檔案", 20, Color.white, new Vector2(200, 150), new Vector2(200, 30));
        nextText = Label("", 22, Color.white, new Vector2(200, 105), new Vector2(200, 40));
        Hold(Btn("◀", Blue, Color.white, new Vector2(140, -30), new Vector2(70, 56), () => { }), -1, false);
        Hold(Btn("轉", Blue, Color.white, new Vector2(220, -30), new Vector2(70, 56), () => { }), 0, true);
        Hold(Btn("▶", Blue, Color.white, new Vector2(300, -30), new Vector2(70, 56), () => { }), 1, false);
        Btn("放下", Orange, Color.white, new Vector2(220, -100), new Vector2(230, 56), Drop);
        flash = Label("", 26, Gold, new Vector2(220, 40), new Vector2(300, 40));
        nextKind = Random.Range(0, Kinds.Length);
        nextPiece = Shapes[Random.Range(0, Shapes.Length)];
        Spawn();
    }

    protected override string Goal() => $"備份完成 {rows} / {need} 排";

    void Spawn()
    {
        piece = nextPiece; kind = nextKind;
        nextPiece = Shapes[Random.Range(0, Shapes.Length)];
        nextKind = Random.Range(0, Kinds.Length);
        nextText.text = $"{KindNames[nextKind]} × {nextPiece.Length} 格";
        nextText.color = Kinds[nextKind];
        pos = new Vector2Int(W / 2 - 1, H - 2);
        fallEvery = Mathf.Max(0.18f, fallEvery * 0.96f);   // 每一塊都比上一塊快一點
        nextFall = Now + fallEvery;
        if (!Fits(piece, pos)) End(true);
    }

    bool Fits(Vector2Int[] p, Vector2Int at)
    {
        foreach (Vector2Int c in p)
        {
            Vector2Int q = c + at;
            if (q.x < 0 || q.x >= W || q.y < 0) return false;
            if (q.y < H && grid[q.x, q.y] >= 0) return false;
        }
        return true;
    }

    void Move(int dx) { if (Running && Fits(piece, pos + new Vector2Int(dx, 0))) pos.x += dx; }

    static Vector2Int[] Rot(Vector2Int[] p)
    {
        var r = new Vector2Int[p.Length];
        for (int i = 0; i < p.Length; i++) r[i] = new Vector2Int(-p[i].y, p[i].x);
        return r;
    }

    void Rotate()
    {
        if (!Running) return;
        Vector2Int[] r = Rot(piece);
        foreach (int kick in new[] { 0, 1, -1 })   // 靠牆轉不過去就往旁邊推一格
            if (Fits(r, pos + new Vector2Int(kick, 0))) { piece = r; pos.x += kick; return; }
    }

    void Drop()
    {
        if (!Running) return;
        while (Fits(piece, pos + Vector2Int.down)) pos.y--;
        Lock();
    }

    void Lock()
    {
        foreach (Vector2Int c in piece)
        {
            Vector2Int q = c + pos;
            if (q.y >= H) { End(true); return; }
            grid[q.x, q.y] = kind;
        }
        int cleared = 0;
        for (int y = 0; y < H; y++)
        {
            bool full = true;
            for (int x = 0; x < W; x++) if (grid[x, y] < 0) { full = false; break; }
            if (!full) continue;
            for (int yy = y; yy < H - 1; yy++) for (int x = 0; x < W; x++) grid[x, yy] = grid[x, yy + 1];
            for (int x = 0; x < W; x++) grid[x, H - 1] = -1;
            y--; cleared++;
        }
        if (cleared > 0)
        {
            rows += cleared;
            fallEvery = Mathf.Max(0.18f, fallEvery * Mathf.Pow(0.92f, cleared));   // 越救越快
            flash.text = cleared > 1 ? $"一次備份 {cleared} 排！" : "備份完成一排！";
            flashUntil = Now + 1f;
            if (rows >= need) { End(false); return; }
        }
        Spawn();
    }

    protected override void Tick()
    {
        Keyboard k = Keyboard.current;
        // 鍵盤和按鈕合在一起：剛按下動一次，按住超過 RepeatDelay 秒就連續動
        int dir = padDir;
        bool rot = padRot;
        if (k != null)
        {
            if (k.leftArrowKey.isPressed || k.aKey.isPressed) dir = -1;
            else if (k.rightArrowKey.isPressed || k.dKey.isPressed) dir = 1;
            rot |= k.upArrowKey.isPressed || k.wKey.isPressed;
            if (k.spaceKey.wasPressedThisFrame) Drop();
        }
        if (dir != 0 && (dir != lastDir || Now >= moveAt)) { Move(dir); moveAt = Now + (dir != lastDir ? RepeatDelay : RepeatEvery); }
        if (rot && (!lastRot || Now >= rotAt)) { Rotate(); rotAt = Now + (lastRot ? RotateEvery : RepeatDelay + 0.1f); }
        lastDir = dir; lastRot = rot;
        if (!Running) return;
        bool fast = k != null && (k.downArrowKey.isPressed || k.sKey.isPressed);
        if (Now >= nextFall)
        {
            nextFall = Now + (fast ? 0.05f : fallEvery);
            if (Fits(piece, pos + Vector2Int.down)) pos.y--;
            else { Lock(); if (!Running) return; }
        }
        if (Now > flashUntil) flash.text = "";
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
            {
                int g = grid[x, y];
                tiles[x, y].color = g >= 0 ? Kinds[g] : Color.clear;
                tags[x, y].text = g >= 0 ? KindNames[g] : "";
            }
        foreach (Vector2Int c in piece)
        {
            Vector2Int q = c + pos;
            if (q.y < 0 || q.y >= H) continue;
            tiles[q.x, q.y].color = Kinds[kind];
            tags[q.x, q.y].text = KindNames[kind];
        }
    }

    // 按鈕按住：按下就開始動，放開或滑出按鈕就停
    void Hold(Button b, int dir, bool rot)
    {
        EventTrigger t = b.gameObject.AddComponent<EventTrigger>();
        void On(EventTriggerType type, System.Action act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            t.triggers.Add(e);
        }
        On(EventTriggerType.PointerDown, () => { if (dir != 0) padDir = dir; if (rot) padRot = true; });
        On(EventTriggerType.PointerUp, () => { if (dir != 0 && padDir == dir) padDir = 0; if (rot) padRot = false; });
        On(EventTriggerType.PointerExit, () => { if (dir != 0 && padDir == dir) padDir = 0; if (rot) padRot = false; });
    }

    void End(bool overflow)
    {
        if (!Running) return;
        if (!overflow) { Finish(Left > 10 ? 3 : 2, $"備份完成 {rows} 排，資料救回來了！"); return; }
        Oops();
        Finish(rows >= need - 1 ? 1 : 0, $"磁碟塞爆了⋯⋯只備份了 {rows} / {need} 排");
    }

    protected override void TimeUp()
    {
        float r = (float)rows / need;
        Finish(r >= 1 ? 3 : r >= 0.6f ? 2 : r >= 0.3f ? 1 : 0, $"時間到！備份了 {rows} / {need} 排");
    }

    // 自動試玩：每個轉向、每個位置都試著放下去，挑「消最多排、洞最少、堆最低」的
    public override void AutoPlay()
    {
        if (!Running) return;
        float bestScore = float.MinValue;
        Vector2Int[] bestP = piece; int bestX = pos.x;
        Vector2Int[] p = piece;
        for (int r = 0; r < 4; r++, p = Rot(p))
            for (int x = -1; x <= W; x++)
            {
                var at = new Vector2Int(x, H - 2);
                if (!Fits(p, at)) continue;
                while (Fits(p, at + Vector2Int.down)) at.y--;
                float s = Evaluate(p, at);
                if (s > bestScore) { bestScore = s; bestP = p; bestX = x; }
            }
        piece = bestP; pos.x = bestX;
        Drop();
    }

    float Evaluate(Vector2Int[] p, Vector2Int at)
    {
        var g = (int[,])grid.Clone();
        foreach (Vector2Int c in p) { Vector2Int q = c + at; if (q.y >= H) return -1000; g[q.x, q.y] = 0; }
        int lines = 0, holes = 0, height = 0;
        for (int y = 0; y < H; y++) { bool full = true; for (int x = 0; x < W; x++) if (g[x, y] < 0) full = false; if (full) lines++; }
        for (int x = 0; x < W; x++)
        {
            bool roof = false;
            for (int y = H - 1; y >= 0; y--)
            {
                if (g[x, y] >= 0) { if (!roof) height += y + 1; roof = true; }
                else if (roof) holes++;
            }
        }
        return lines * 10 - holes * 6 - height * 0.5f;
    }
}
