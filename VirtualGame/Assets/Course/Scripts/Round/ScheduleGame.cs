using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 排程拼圖（排工作）：一天只有 9 個小時，中間還卡著開會和午餐；把工作方塊塞進時間軸，塞進去的「重要度」越高越好
public class ScheduleGame : MonitorGame
{
    public override string Title => "行事曆拼圖";
    public override string HowTo => "今天有一堆工作，但一天只有 9 個小時，中間還卡著開會和午餐。\n先點下面的工作方塊，再點時間軸上的格子把它放進去。\n星星越多的工作越重要，放不完就要取捨！";
    public override string Controls => "滑鼠左鍵　點工作方塊 → 再點時間軸的格子\n點已經放好的方塊可以拿回來";

    const int Hours = 9, Start = 9;
    const float CellW = 88, RowY = 80;
    static readonly string[] Names = { "修登入 bug", "回客服信", "寫測試", "改按鈕顏色", "看程式碼", "更新文件", "修付款 bug", "整理桌面", "研究新框架", "回老闆訊息" };

    class Task { public string name; public int len, value; public RectTransform card; public int at = -1; public Vector2 tray; }
    readonly List<Task> tasks = new List<Task>();
    readonly bool[] blocked = new bool[Hours];
    readonly Task[] slotOf = new Task[Hours];
    readonly List<Button> cells = new List<Button>();
    Task holding;
    int best, autoStep;
    int[] plan;   // 自動試玩：每個工作要放的起點（-1 = 不放）

    protected override void Setup()
    {
        tasks.Clear(); cells.Clear(); holding = null; autoStep = 0;
        System.Array.Clear(blocked, 0, Hours); System.Array.Clear(slotOf, 0, Hours);
        Box(new Color(0.93f, 0.94f, 0.96f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        int meeting = Random.Range(1, 3), lunch = 3 + Random.Range(0, 2);   // 開會和午餐卡在不同時間
        blocked[meeting] = blocked[lunch] = true;
        if (difficulty >= 4) blocked[Random.Range(lunch + 2, Hours)] = true;   // 後面還多一個臨時會議
        for (int h = 0; h < Hours; h++)
        {
            int hh = h;
            Label($"{Start + h}:00", 16, Ink, new Vector2(X(h), RowY + 60), new Vector2(CellW, 24));
            Button b = Btn(blocked[h] ? (h == lunch ? "午餐" : "開會") : "", blocked[h] ? new Color(0.6f, 0.6f, 0.6f) : Color.white, Ink, new Vector2(X(h), RowY), new Vector2(CellW - 4, 80), () => Place(hh));
            b.interactable = !blocked[h];
            cells.Add(b);
        }
        // 工作總長度比空檔多，一定要取捨
        int n = 6 + difficulty / 2;
        var names = new List<string>(Names);
        for (int i = 0; i < n; i++)
        {
            int k = Random.Range(0, names.Count);
            var t = new Task { name = names[k], len = Random.Range(1, 4), value = Random.Range(1, 4) };
            names.RemoveAt(k);
            tasks.Add(t);
        }
        float x = -440, y = -10;   // 下面的工作區：一排排擺，放不下就換行
        foreach (Task t in tasks)
        {
            float w = t.len * TrayW + 40;
            if (x + w > 220) { x = -440; y -= 76; }
            t.tray = new Vector2(x + w / 2, y);
            x += w + 10;
            MakeCard(t);
        }
        Btn("排好了！", Green, Color.white, new Vector2(370, -165), new Vector2(150, 56), End);
        plan = Solve(out best);
    }

    float X(int h) => -((Hours - 1) * CellW) / 2 + h * CellW;
    const float TrayW = 58;

    void MakeCard(Task t)
    {
        Button b = Btn($"{t.name}\n{new string('★', t.value)}　{t.len} 小時", Orange, Color.white, t.tray, new Vector2(t.len * TrayW + 40, 68), () => Pick(t));
        Text label = b.GetComponentInChildren<Text>();
        label.fontSize = 16; label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = 16;
        t.card = (RectTransform)b.transform;
    }

    int Score() { int s = 0; foreach (Task t in tasks) if (t.at >= 0) s += t.value; return s; }
    protected override string Goal() => $"重要度 {Score()}（最多可以拿 {best}）";
    protected override void Tick() { }

    void Pick(Task t)
    {
        if (!Running) return;
        if (t.at >= 0)   // 拿回來
        {
            for (int h = t.at; h < t.at + t.len; h++) slotOf[h] = null;
            t.at = -1;
            t.card.anchoredPosition = t.tray;
            t.card.sizeDelta = new Vector2(t.len * TrayW + 40, 68);
        }
        if (holding != null) holding.card.GetComponent<Image>().color = Orange;
        holding = t;
        t.card.GetComponent<Image>().color = Gold;
    }

    bool Fits(Task t, int h)
    {
        if (h + t.len > Hours) return false;
        for (int i = h; i < h + t.len; i++) if (blocked[i] || slotOf[i] != null) return false;
        return true;
    }

    void Place(int h)
    {
        if (!Running || holding == null) return;
        if (!Fits(holding, h)) { Oops(); return; }
        holding.at = h;
        for (int i = h; i < h + holding.len; i++) slotOf[i] = holding;
        holding.card.anchoredPosition = new Vector2((X(h) + X(h + holding.len - 1)) / 2, RowY);
        holding.card.sizeDelta = new Vector2(holding.len * CellW - 6, 76);
        holding.card.GetComponent<Image>().color = Blue;
        holding.card.SetAsLastSibling();
        holding = null;
    }

    void End()
    {
        if (!Running) return;
        int s = Score();
        float r = best > 0 ? (float)s / best : 1;
        Finish(r >= 1 ? 3 : r >= 0.75f ? 2 : r >= 0.5f ? 1 : 0, s >= best ? $"完美排程！重要度 {s}，今天準時下班" : $"排進了重要度 {s}，最好可以排到 {best}");
    }

    protected override void TimeUp() => End();

    // 算出最好的排法：每個工作要嘛不放、要嘛放在某個起點；工作最多 8 個、時間 9 格，直接全部試
    int[] Solve(out int bestValue)
    {
        var occ = new bool[Hours];
        var cur = new int[tasks.Count];
        var bestPlan = new int[tasks.Count];
        int bv = -1;
        void Go(int i, int v)
        {
            if (i == tasks.Count) { if (v > bv) { bv = v; System.Array.Copy(cur, bestPlan, cur.Length); } return; }
            Task t = tasks[i];
            cur[i] = -1; Go(i + 1, v);
            for (int h = 0; h + t.len <= Hours; h++)
            {
                bool ok = true;
                for (int k = h; k < h + t.len; k++) if (blocked[k] || occ[k]) { ok = false; break; }
                if (!ok) continue;
                for (int k = h; k < h + t.len; k++) occ[k] = true;
                cur[i] = h; Go(i + 1, v + t.value);
                for (int k = h; k < h + t.len; k++) occ[k] = false;
            }
            cur[i] = -1;
        }
        Go(0, 0);
        bestValue = bv;
        return bestPlan;
    }

    // 自動試玩：照算好的排法一個一個放，放完按「排好了」
    public override void AutoPlay()
    {
        while (autoStep < tasks.Count && plan[autoStep] < 0) autoStep++;
        if (autoStep >= tasks.Count) { End(); return; }
        Pick(tasks[autoStep]);
        Place(plan[autoStep]);
        autoStep++;
    }
}
