using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 割草生存（抓蟲）：你是一個除錯小游標，蟲從四面八方湧過來；你會自動朝最近的蟲發射「除錯光束」，只要負責走位別被咬
public class SwarmGame : MonitorGame
{
    public override string Title => "除錯大逃殺";
    public override string HowTo => "上線前一刻，程式裡的蟲全部爬出來了！\n你是除錯游標，會自動朝最近的蟲開火。\n你只要負責走位、別被蟲咬到，打倒足夠的蟲就過關。";
    public override string Controls => "WASD 或方向鍵　移動\n自動開火，不用按";

    class Bug { public RectTransform rt; public float hp; }
    readonly List<Bug> bugs = new List<Bug>();
    readonly List<(RectTransform rt, Vector2 v)> shots = new List<(RectTransform, Vector2)>();
    RectTransform hero;
    Text hpText;
    Vector2 auto;
    static Sprite bugSprite;
    public static Sprite BugSprite => bugSprite ? bugSprite : bugSprite = MakeBugSprite();   // 魔王關也用這隻蟲
    int need, killed, hp;
    float nextSpawn, nextShot, hurtUntil, bugSpeed;
    const float W = 430, H = 185, HeroSpeed = 260;

    protected override void Setup()
    {
        bugs.Clear(); shots.Clear();
        need = 18 + difficulty * 4;
        bugSpeed = 70 + difficulty * 12;
        killed = 0; hp = 3; auto = Vector2.zero;
        Box(new Color(0.1f, 0.12f, 0.16f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i < 7; i++)   // 背景：淡淡的程式碼行
            Label("if (bug) { panic(); } // TODO: 明天再修", 16, new Color(1, 1, 1, 0.08f), new Vector2(-100 + i % 2 * 60, 160 - i * 54), new Vector2(620, 30), null, TextAnchor.MiddleLeft).raycastTarget = false;
        hero = Box(Gold, Vector2.zero, new Vector2(34, 34));
        hero.localRotation = Quaternion.Euler(0, 0, 45);
        hpText = Label("", 22, Red, new Vector2(-370, 175), new Vector2(160, 40), null, TextAnchor.MiddleLeft);
        nextSpawn = nextShot = Time.time;
        hurtUntil = 0;
    }

    protected override string Goal() => $"打倒的蟲：{killed} / {need}";

    protected override void Tick()
    {
        hpText.text = new string('♥', hp) + new string('♡', 3 - hp);
        // 移動：鍵盤；自動試玩時用 auto
        Vector2 dir = auto;
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) dir.x -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) dir.x += 1;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) dir.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) dir.y -= 1;
        }
        Vector2 p = hero.anchoredPosition + Vector2.ClampMagnitude(dir, 1) * HeroSpeed * Time.deltaTime;
        hero.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -W, W), Mathf.Clamp(p.y, -H, H));
        hero.GetComponent<Image>().color = Time.time < hurtUntil && (int)(Time.time * 12) % 2 == 0 ? Red : Gold;

        // 蟲越來越多：每隔一段時間從畫面邊緣冒出來
        if (Time.time >= nextSpawn)
        {
            nextSpawn = Time.time + Mathf.Max(0.25f, 0.8f - killed * 0.015f - difficulty * 0.06f);
            Spawn();
        }
        foreach (Bug b in bugs)
        {
            Vector2 d = hero.anchoredPosition - b.rt.anchoredPosition;
            b.rt.anchoredPosition += d.normalized * bugSpeed * Time.deltaTime;
            b.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90);
            if (d.magnitude < 30 && Time.time > hurtUntil) Hurt();
        }
        if (!Running) return;

        // 自動開火：朝最近的蟲
        if (Time.time >= nextShot && Nearest() is Bug t)
        {
            nextShot = Time.time + 0.28f;
            RectTransform s = Box(new Color(0.5f, 1f, 0.9f), hero.anchoredPosition, new Vector2(12, 12));
            shots.Add((s, (t.rt.anchoredPosition - hero.anchoredPosition).normalized * 620));
        }
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var (s, v) = shots[i];
            s.anchoredPosition += v * Time.deltaTime;
            Bug hit = bugs.Find(b => (b.rt.anchoredPosition - s.anchoredPosition).sqrMagnitude < 26 * 26);
            if (hit != null || Mathf.Abs(s.anchoredPosition.x) > 460 || Mathf.Abs(s.anchoredPosition.y) > 210)
            {
                Destroy(s.gameObject); shots.RemoveAt(i);
                if (hit != null && --hit.hp <= 0) Kill(hit);
                if (!Running) return;
            }
        }
    }

    void Hurt()
    {
        hp--; hurtUntil = Time.time + 1.2f;
        Oops();
        foreach (Bug b in bugs)   // 被咬一口：把附近的蟲彈開
        {
            Vector2 d = b.rt.anchoredPosition - hero.anchoredPosition;
            if (d.magnitude < 140) b.rt.anchoredPosition += d.normalized * 120;
        }
        if (hp <= 0) Finish(killed >= need * 0.6f ? 1 : 0, $"被蟲淹沒了⋯⋯打倒 {killed} / {need} 隻");
    }

    void Kill(Bug b)
    {
        bugs.Remove(b); Destroy(b.rt.gameObject);
        killed++;
        if (killed >= need) Finish(hp == 3 ? 3 : 2, $"蟲全部清光了！打倒 {killed} 隻，剩 {hp} 顆心");
    }

    Bug Nearest()
    {
        Bug best = null; float bd = float.MaxValue;
        foreach (Bug b in bugs) { float d = (b.rt.anchoredPosition - hero.anchoredPosition).sqrMagnitude; if (d < bd) { bd = d; best = b; } }
        return best;
    }

    void Spawn()
    {
        var g = new GameObject("Bug", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)g.transform;
        rt.SetParent(area, false);
        rt.sizeDelta = new Vector2(44, 44);
        g.GetComponent<Image>().sprite = BugSprite;
        g.GetComponent<Image>().raycastTarget = false;
        float a = Random.value * Mathf.PI * 2;   // 從畫面外圍一圈的隨機位置進來
        rt.anchoredPosition = new Vector2(Mathf.Clamp(Mathf.Cos(a) * 600, -450, 450), Mathf.Clamp(Mathf.Sin(a) * 600, -200, 200));
        bugs.Add(new Bug { rt = rt, hp = 1 + (Random.value < difficulty * 0.08f ? 1 : 0) });
    }

    protected override void TimeUp()
    {
        float r = (float)killed / need;
        Finish(r >= 1 ? 3 : r >= 0.7f ? 2 : r >= 0.4f ? 1 : 0, $"時間到！打倒 {killed} / {need} 隻蟲");
    }

    // 自動試玩：遠離附近的蟲，同時往中間靠（不要被逼到角落）
    public override void AutoPlay()
    {
        Vector2 away = -hero.anchoredPosition / 200f;
        foreach (Bug b in bugs)
        {
            Vector2 d = hero.anchoredPosition - b.rt.anchoredPosition;
            if (d.magnitude < 160) away += d.normalized * (160 - d.magnitude) / 40f;
        }
        auto = away.sqrMagnitude > 0.04f ? away.normalized : Vector2.zero;
    }

    // 用程式畫一隻蟲：深紅身體＋六隻腳＋觸角
    static Sprite MakeBugSprite()
    {
        const int n = 64;
        var t = new Texture2D(n, n);
        var clear = new Color(0, 0, 0, 0);
        var body = new Color32(0xb8, 0x2b, 0x1e, 255);
        var dark = new Color32(0x30, 0x14, 0x10, 255);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - 32) / 13f, dy = (y - 30) / 20f;
                bool inBody = dx * dx + dy * dy <= 1;
                bool head = (x - 32) * (x - 32) + (y - 52) * (y - 52) <= 64;
                bool spot = inBody && ((x - 27) * (x - 27) + (y - 26) * (y - 26) < 10 || (x - 37) * (x - 37) + (y - 34) * (y - 34) < 10);
                bool leg = !inBody && (Mathf.Abs(y - 20) < 2 || Mathf.Abs(y - 30) < 2 || Mathf.Abs(y - 40) < 2) && Mathf.Abs(x - 32) < 24;
                bool antenna = y > 56 && (Mathf.Abs((x - 32) - (y - 56)) < 2 || Mathf.Abs((32 - x) - (y - 56)) < 2);
                t.SetPixel(x, y, spot || head || leg || antenna ? (Color)dark : inBody ? (Color)body : clear);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
