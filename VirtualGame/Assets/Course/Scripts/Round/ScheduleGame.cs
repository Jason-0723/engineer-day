using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 排程拼圖（排工作）：一天只有 9 個小時，中間還卡著開會和午餐；把工作方塊塞進時間軸，塞進去的「重要度」越高越好
// 2026-12-21 試玩：太簡單、太快結束 → 改成連排三天（一天比一天滿），可以用拖的；第二天起主管會臨時塞緊急工作進來
public class ScheduleGame : MonitorGame
{
    public override string Title => "行事曆拼圖";
    public override string HowTo => "要排三天的行程，一天只有 9 個小時，還卡著開會和午餐，一天比一天滿。\n把下面的工作方塊拖進時間軸（或先點方塊、再點格子）。\n星星越多越重要，放不完就要取捨！第二天開始，主管會臨時丟緊急工作進來。";
    public override string Controls => "滑鼠拖曳　把工作方塊拖到時間軸上\n也可以：點方塊 → 再點格子；點已經放好的方塊可以拿回來\n排完按「排好了！」換下一天";

    const int Hours = 9, Start = 9, Days = 3;
    const float CellW = 88, RowY = 80, TrayW = 58;
    static readonly string[] Names = { "修登入 bug", "回客服信", "寫測試", "改按鈕顏色", "看程式碼", "更新文件", "修付款 bug", "整理桌面", "研究新框架", "回老闆訊息", "開週會", "寫週報" };
    static readonly string[] DayNames = { "週三", "週四", "週五" };

    class Task { public string name; public int len, value; public RectTransform card; public int at = -1; public Vector2 tray; }
    readonly List<Task> tasks = new List<Task>();
    readonly bool[] blocked = new bool[Hours];
    readonly Task[] slotOf = new Task[Hours];
    readonly List<GameObject> dayStuff = new List<GameObject>();   // 這一天的格子和方塊：換天時整批刪掉
    Task holding;
    int best, day;
    float ratioSum, urgentAt;
    int[] plan;   // 自動試玩：每個工作要放的起點（-1 = 不放）
    Text dayText;

    public int DaysDone => day;   // 給測試

    protected override void Setup()
    {
        day = 0; ratioSum = 0;
        Box(new Color(0.93f, 0.94f, 0.96f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        dayText = Label("", 22, Ink, new Vector2(-330, 172), new Vector2(240, 30), null, TextAnchor.MiddleLeft);
        Btn("排好了！", Green, Color.white, new Vector2(370, -165), new Vector2(150, 56), DayDone);
        NewDay();
    }

    void NewDay()
    {
        foreach (GameObject g in dayStuff) if (g) Destroy(g);
        dayStuff.Clear(); tasks.Clear(); holding = null;
        System.Array.Clear(blocked, 0, Hours); System.Array.Clear(slotOf, 0, Hours);
        dayText.text = $"{DayNames[day]}（第 {day + 1} / {Days} 天）";
        int meeting = Random.Range(1, 3), lunch = 3 + Random.Range(0, 2);   // 開會和午餐卡在不同時間
        blocked[meeting] = blocked[lunch] = true;
        for (int extra = 0; extra < day; extra++) blocked[Random.Range(0, Hours)] = true;   // 一天比一天多臨時會議
        for (int h = 0; h < Hours; h++)
        {
            int hh = h;
            dayStuff.Add(Label($"{Start + h}:00", 16, Ink, new Vector2(X(h), RowY + 60), new Vector2(CellW, 24)).gameObject);
            Button b = Btn(blocked[h] ? (h == lunch ? "午餐" : "開會") : "", blocked[h] ? new Color(0.6f, 0.6f, 0.6f) : Color.white, Ink, new Vector2(X(h), RowY), new Vector2(CellW - 4, 80), () => Place(hh));
            b.interactable = !blocked[h];
            dayStuff.Add(b.gameObject);
        }
        // 工作總長度比空檔多，一定要取捨
        int n = 7 + day + difficulty / 3;
        var names = new List<string>(Names);
        float x = -440, y = -10;   // 下面的工作區：一排排擺，放不下就換行
        for (int i = 0; i < n; i++)
        {
            int k = Random.Range(0, names.Count);
            var t = new Task { name = names[k], len = Random.Range(1, 4), value = Random.Range(1, 4) };
            names.RemoveAt(k);
            float w = t.len * TrayW + 40;
            if (x + w > 220) { x = -440; y -= 76; }
            t.tray = new Vector2(x + w / 2, y);
            x += w + 10;
            Add(t);
        }
        urgentAt = day > 0 ? Now + Random.Range(5f, 9f) : float.MaxValue;
        plan = Solve(out best);
    }

    void Add(Task t)
    {
        tasks.Add(t);
        Button b = Btn($"{t.name}\n{new string('★', t.value)}　{t.len} 小時", Idle(t), Color.white, t.tray, new Vector2(t.len * TrayW + 40, 68), () => Pick(t));
        Text label = b.GetComponentInChildren<Text>();
        label.fontSize = 16; label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = 16;
        t.card = (RectTransform)b.transform;
        dayStuff.Add(b.gameObject);
        // 拖曳：拿起來跟著滑鼠走，放開時落在哪一格就放哪
        EventTrigger trig = b.gameObject.AddComponent<EventTrigger>();
        void On(EventTriggerType type, System.Action<PointerEventData> act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(d => act((PointerEventData)d));
            trig.triggers.Add(e);
        }
        On(EventTriggerType.BeginDrag, d => { if (holding != t) Pick(t); t.card.SetAsLastSibling(); });
        On(EventTriggerType.Drag, d => { if (Running && holding == t && Local(d, out Vector2 p)) t.card.anchoredPosition = p; });
        On(EventTriggerType.EndDrag, d =>
        {
            if (!Running || holding != t) return;
            if (Local(d, out Vector2 p) && Mathf.Abs(p.y - RowY) < 70)
            {
                int h = Mathf.RoundToInt((p.x - X(0)) / CellW - (t.len - 1) / 2f);
                if (Fits(t, h)) { Place(h); return; }
            }
            Back(t);
        });
    }

    static Color Idle(Task t) => t.value >= 4 ? Red : Orange;
    bool Local(PointerEventData d, out Vector2 p) => RectTransformUtility.ScreenPointToLocalPointInRectangle(area, d.position, d.pressEventCamera, out p);

    float X(int h) => -((Hours - 1) * CellW) / 2 + h * CellW;

    int Score() { int s = 0; foreach (Task t in tasks) if (t.at >= 0) s += t.value; return s; }
    protected override string Goal() => $"{DayNames[day]}：重要度 {Score()}（最多 {best}）";

    protected override void Tick()
    {
        // 第二天起：主管臨時塞一件緊急工作（4 顆星），要重新排
        if (Now >= urgentAt)
        {
            urgentAt = float.MaxValue;
            Add(new Task { name = "主管：緊急！", len = 2, value = 4, tray = new Vector2(330, -60) });
            Oops();
            plan = Solve(out best);
        }
    }

    void Back(Task t)
    {
        t.card.anchoredPosition = t.tray;
        t.card.sizeDelta = new Vector2(t.len * TrayW + 40, 68);
        t.card.GetComponent<Image>().color = Idle(t);
        if (holding == t) holding = null;
    }

    void Pick(Task t)
    {
        if (!Running) return;
        if (t.at >= 0)   // 拿回來
        {
            for (int h = t.at; h < t.at + t.len; h++) slotOf[h] = null;
            t.at = -1;
            Back(t);
        }
        if (holding != null && holding != t) holding.card.GetComponent<Image>().color = Idle(holding);
        holding = t;
        t.card.GetComponent<Image>().color = Gold;
    }

    bool Fits(Task t, int h)
    {
        if (h < 0 || h + t.len > Hours) return false;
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

    void DayDone()
    {
        if (!Running) return;
        ratioSum += best > 0 ? Mathf.Min(1, (float)Score() / best) : 1;
        if (++day < Days) { NewDay(); return; }
        float r = ratioSum / Days;
        Finish(r >= 0.97f ? 3 : r >= 0.8f ? 2 : r >= 0.55f ? 1 : 0, $"三天都排好了！平均排到最佳的 {r * 100:0}%");
    }

    protected override void TimeUp()
    {
        float r = (ratioSum + (best > 0 ? Mathf.Min(1, (float)Score() / best) : 0)) / Days;   // 沒排到的天數算 0
        Finish(r >= 0.97f ? 3 : r >= 0.8f ? 2 : r >= 0.55f ? 1 : 0, $"時間到！排到第 {day + 1} / {Days} 天，平均排到最佳的 {r * 100:0}%");
    }

    // 算出最好的排法：每個工作要嘛不放、要嘛放在某個起點；剩下的工作全放也追不上目前最好的就不往下試
    int[] Solve(out int bestValue)
    {
        var occ = new bool[Hours];
        var cur = new int[tasks.Count];
        var bestPlan = new int[tasks.Count];
        var rest = new int[tasks.Count + 1];
        for (int i = tasks.Count - 1; i >= 0; i--) rest[i] = rest[i + 1] + tasks[i].value;
        int bv = -1;
        void Go(int i, int v)
        {
            if (v + rest[i] <= bv) return;
            if (i == tasks.Count) { bv = v; System.Array.Copy(cur, bestPlan, cur.Length); return; }
            Task t = tasks[i];
            for (int h = 0; h + t.len <= Hours; h++)
            {
                bool ok = true;
                for (int k = h; k < h + t.len; k++) if (blocked[k] || occ[k]) { ok = false; break; }
                if (!ok) continue;
                for (int k = h; k < h + t.len; k++) occ[k] = true;
                cur[i] = h; Go(i + 1, v + t.value);
                for (int k = h; k < h + t.len; k++) occ[k] = false;
            }
            cur[i] = -1; Go(i + 1, v);
        }
        Go(0, 0);
        bestValue = bv;
        return bestPlan;
    }

    // 自動試玩：一次一個動作；先把放錯位置的拿回來，再照最佳排法放，都對了就按「排好了」
    public override void AutoPlay()
    {
        for (int i = 0; i < tasks.Count; i++) if (tasks[i].at >= 0 && tasks[i].at != plan[i]) { Pick(tasks[i]); Back(tasks[i]); return; }
        for (int i = 0; i < tasks.Count; i++) if (plan[i] >= 0 && tasks[i].at < 0) { Pick(tasks[i]); Place(plan[i]); return; }
        DayDone();
    }
}
