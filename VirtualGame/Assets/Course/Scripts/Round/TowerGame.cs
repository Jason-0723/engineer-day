using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 塔防（防火牆）：假流量（紅）和真客人（綠）沿著網路線跑向伺服器；在路邊的空位蓋防火牆，它只會打紅色的
public class TowerGame : MonitorGame
{
    public override string Title => "防火牆守城戰";
    public override string HowTo => "駭客派了一波一波的假流量來塞爆我們的伺服器！\n在網路線旁邊的空位蓋防火牆，它會自動打紅色的假流量；你也可以直接點紅色的假流量。\n防火牆一座比一座貴，大顆的假流量要打好幾下。綠色的真客人不要點！";
    public override string Controls => "滑鼠左鍵　點路邊的空位蓋防火牆\n　　　　　直接點紅色的「假」也能打它一下（點到綠色的客人會扣分）";

    class Packet { public RectTransform rt; public bool bad; public int seg; public float hp; }
    readonly List<Packet> packets = new List<Packet>();
    readonly List<(RectTransform rt, float next)> towers = new List<(RectTransform, float)>();
    readonly List<Button> slots = new List<Button>();
    readonly List<(RectTransform rt, float until)> zaps = new List<(RectTransform, float)>();
    static readonly Vector2[] Path = { new Vector2(-470, 120), new Vector2(-180, 120), new Vector2(-180, -110), new Vector2(150, -110), new Vector2(150, 120), new Vector2(380, 120) };
    static readonly Vector2[] Slots = { new Vector2(-320, 40), new Vector2(-260, 190), new Vector2(-90, 10), new Vector2(-20, -40), new Vector2(60, 40), new Vector2(240, 10), new Vector2(240, 190), new Vector2(-260, -60) };
    Text coinText;
    int coins, leaked, blocked, spawned, total;
    float nextSpawn, speed;
    int Cost => 2 + towers.Count;   // 一座比一座貴（2026-12-21 試玩：蓋兩座就結束了，太簡單）
    const float Range = 130, Rate = 0.6f;
    int wave;

    protected override void Setup()
    {
        packets.Clear(); towers.Clear(); slots.Clear(); zaps.Clear();
        coins = 4; leaked = blocked = spawned = 0; wave = 0;
        total = 44 + difficulty * 5;
        speed = 115 + difficulty * 9;   // 2026-12-22 試玩：怪跑快一點
        Box(new Color(0.12f, 0.16f, 0.14f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i + 1 < Path.Length; i++)   // 網路線
        {
            Vector2 a = Path[i], b = Path[i + 1];
            Box(new Color(0.35f, 0.4f, 0.45f), (a + b) / 2, new Vector2(Mathf.Abs(b.x - a.x) + 30, Mathf.Abs(b.y - a.y) + 30)).GetComponent<Image>().raycastTarget = false;
        }
        RectTransform server = Box(Blue, new Vector2(410, 120), new Vector2(70, 110));
        Label("伺服器", 18, Color.white, Vector2.zero, new Vector2(70, 40), server);
        Label("駭客→", 18, Red, new Vector2(-420, 165), new Vector2(100, 30));
        foreach (Vector2 s in Slots)
        {
            Button b = null;
            b = Btn("＋", new Color(1, 1, 1, 0.18f), Color.white, s, new Vector2(62, 62), () => Build(b));
            slots.Add(b);
        }
        coinText = Label("", 22, Gold, new Vector2(-280, -178), new Vector2(320, 36), null, TextAnchor.MiddleLeft);
        nextSpawn = Now + 4f;
    }

    protected override string Goal() => $"擋下假流量 {blocked}　漏掉 {leaked}";

    void Build(Button slot)
    {
        if (!Running || !slot.interactable) return;
        if (coins < Cost) { Oops(); return; }
        coins -= Cost;
        slot.interactable = false;
        slot.GetComponent<Image>().color = Orange;
        slot.GetComponentInChildren<Text>().text = "牆";
        towers.Add(((RectTransform)slot.transform, 0f));
    }

    protected override void Tick()
    {
        coinText.text = $"點數 {coins}　（蓋一座 {Cost} 點）";
        if (spawned < total && Now >= nextSpawn)
        {
            // 一波 8 個，波跟波之間喘 2 秒；越後面的波越密、越多大顆的
            float progress = (float)spawned / total;
            nextSpawn = Now + Mathf.Lerp(0.95f, 0.4f, progress) * Random.Range(0.8f, 1.2f);
            if (++wave % 8 == 0) nextSpawn += 2f;
            bool bad = Random.value < 0.78f;
            float hp = bad ? (Random.value < 0.2f + progress * 0.4f ? 3 : Random.value < 0.4f ? 2 : 1) : 1;
            float size = hp >= 3 ? 40 : 30;
            RectTransform rt = Box(bad ? Red : Green, Path[0], new Vector2(size, size));
            Label(bad ? (hp >= 3 ? "大假" : "假") : "客", 16, Color.white, Vector2.zero, new Vector2(size, size), rt).raycastTarget = false;
            var p = new Packet { rt = rt, bad = bad, hp = hp };
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => Zap(p));   // 直接點：打一下
            packets.Add(p);
            spawned++;
        }
        float run = speed * Mathf.Lerp(1f, 1.3f, (float)spawned / total);   // 越後面跑越快
        for (int i = packets.Count - 1; i >= 0; i--)
        {
            Packet p = packets[i];
            Vector2 to = Path[p.seg + 1];
            p.rt.anchoredPosition = Vector2.MoveTowards(p.rt.anchoredPosition, to, run * Time.deltaTime);
            if (p.rt.anchoredPosition == to && ++p.seg >= Path.Length - 1)
            {
                if (p.bad) { leaked++; Oops(); }
                Remove(p);
            }
        }
        for (int i = 0; i < towers.Count; i++)
        {
            var (rt, next) = towers[i];
            if (Now < next) continue;
            Packet target = packets.Find(p => p.bad && (p.rt.anchoredPosition - rt.anchoredPosition).magnitude < Range);
            if (target == null) continue;
            towers[i] = (rt, Now + Rate);
            Vector2 a = rt.anchoredPosition, b = target.rt.anchoredPosition;   // 一道閃電
            RectTransform z = Box(new Color(1f, 0.9f, 0.3f), (a + b) / 2, new Vector2((b - a).magnitude, 5));
            z.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            z.GetComponent<Image>().raycastTarget = false;
            zaps.Add((z, Now + 0.1f));
            if (--target.hp <= 0) { blocked++; coins++; Remove(target); }
        }
        for (int i = zaps.Count - 1; i >= 0; i--) if (Now > zaps[i].until) { Destroy(zaps[i].rt.gameObject); zaps.RemoveAt(i); }
        if (spawned >= total && packets.Count == 0) End();
    }

    void Remove(Packet p) { packets.Remove(p); Destroy(p.rt.gameObject); }

    void Zap(Packet p)
    {
        if (!Running || !packets.Contains(p)) return;
        if (!p.bad) { Remove(p); leaked++; Oops(); return; }   // 擋到真客人：跟漏掉一樣扣
        if (--p.hp <= 0) { blocked++; coins++; Remove(p); }
    }

    void End() => Finish(leaked == 0 ? 3 : leaked <= 2 ? 2 : leaked <= 5 ? 1 : 0,
        leaked == 0 ? $"一個假流量都沒放進來！擋下 {blocked} 個" : $"擋下 {blocked} 個假流量，漏掉 {leaked} 個");

    protected override void TimeUp() => End();

    // 自動試玩：有錢就照順序蓋
    public override void AutoPlay()
    {
        Packet first = null;   // 先點最靠近伺服器的紅色
        foreach (Packet p in packets) if (p.bad && (first == null || p.seg > first.seg || p.seg == first.seg && p.rt.anchoredPosition.x > first.rt.anchoredPosition.x)) first = p;
        if (coins >= Cost && slots.Find(s => s.interactable) is Button b && b) { Build(b); return; }
        if (first != null) Zap(first);
    }
}
