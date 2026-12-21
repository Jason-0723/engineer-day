using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 直向射擊（抓蟲）：你是除錯戰機，固定在畫面下方左右移動；蟲一波一波從上面飛下來，有的會左右閃、有的會丟「錯誤訊息」砸你
// 蟲飛到底線＝漏進正式版，扣一顆心（2026-12-21 試玩：改成上方下來的戰機射擊）
public class SwarmGame : MonitorGame
{
    public override string Title => "除錯大逃殺";
    public override string HowTo => "上線前一刻，程式裡的蟲全部飛下來了！\n你是除錯戰機，會一直往上開火，左右移動去瞄準。\n蟲飛到最下面＝漏進正式版；被紅色的錯誤訊息打到也會扣心。";
    public override string Controls => "A D 或 ← →　左右移動\n自動開火，不用按";

    class Bug { public RectTransform rt; public float hp, x0, phase, speed, nextShot; public bool zig, shooter; }
    readonly List<Bug> bugs = new List<Bug>();
    readonly List<RectTransform> shots = new List<RectTransform>();
    readonly List<RectTransform> errors = new List<RectTransform>();   // 蟲丟下來的錯誤訊息
    RectTransform hero;
    Text hpText;
    float auto;
    static Sprite bugSprite;
    public static Sprite BugSprite => bugSprite ? bugSprite : bugSprite = MakeBugSprite();   // 魔王關也用這隻蟲
    int need, killed, hp, wave;
    float nextSpawn, nextShot, hurtUntil, startAt;
    const float W = 420, Top = 200, HeroY = -160, Bottom = -190, HeroSpeed = 380;

    protected override void Setup()
    {
        bugs.Clear(); shots.Clear(); errors.Clear();
        need = 24 + difficulty * 6;
        killed = 0; hp = 3; auto = 0; wave = 0;
        Box(new Color(0.08f, 0.09f, 0.14f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i < 7; i++)   // 背景：淡淡的程式碼行
            Label("if (bug) { panic(); } // TODO: 明天再修", 16, new Color(1, 1, 1, 0.07f), new Vector2(-100 + i % 2 * 60, 160 - i * 54), new Vector2(620, 30), null, TextAnchor.MiddleLeft).raycastTarget = false;
        Box(new Color(1, 0.3f, 0.3f, 0.35f), new Vector2(0, Bottom), new Vector2(900, 3)).GetComponent<Image>().raycastTarget = false;   // 底線：正式版
        hero = Box(Gold, new Vector2(0, HeroY), new Vector2(30, 30));
        hero.localRotation = Quaternion.Euler(0, 0, 45);
        hpText = Label("", 22, Red, new Vector2(-370, 175), new Vector2(160, 40), null, TextAnchor.MiddleLeft);
        nextSpawn = nextShot = startAt = Now;
        hurtUntil = 0;
    }

    protected override string Goal() => $"打倒的蟲：{killed} / {need}";

    float Progress => Mathf.Clamp01((Now - startAt) / 40f);   // 一開始慢，越打越快

    protected override void Tick()
    {
        hpText.text = new string('♥', Mathf.Max(0, hp)) + new string('♡', 3 - Mathf.Max(0, hp));
        float dir = auto;
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) dir -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) dir += 1;
        }
        float x = Mathf.Clamp(hero.anchoredPosition.x + Mathf.Clamp(dir, -1, 1) * HeroSpeed * Time.deltaTime, -W, W);
        hero.anchoredPosition = new Vector2(x, HeroY);
        hero.GetComponent<Image>().color = Now < hurtUntil && (int)(Now * 12) % 2 == 0 ? Red : Gold;

        // 一波一波：每波 3～6 隻排成一排或 V 字，波跟波之間越來越短
        if (Now >= nextSpawn) { Wave(); nextSpawn = Now + Mathf.Lerp(3.2f, 1.6f, Progress) - difficulty * 0.1f; }
        for (int i = bugs.Count - 1; i >= 0; i--)
        {
            Bug b = bugs[i];
            Vector2 p = b.rt.anchoredPosition;
            p.y -= b.speed * Time.deltaTime;
            if (b.zig) p.x = b.x0 + Mathf.Sin(Now * 2.5f + b.phase) * 90;
            b.rt.anchoredPosition = p;
            if (b.shooter && Now >= b.nextShot && p.y < Top - 20)
            {
                b.nextShot = Now + Random.Range(1.6f, 2.6f);
                RectTransform e = Box(Red, p, new Vector2(10, 18));
                e.GetComponent<Image>().raycastTarget = false;
                errors.Add(e);
            }
            if (p.y <= Bottom) { bugs.RemoveAt(i); Destroy(b.rt.gameObject); Leak(); if (!Running) return; }
            else if ((p - hero.anchoredPosition).sqrMagnitude < 30 * 30 && Now > hurtUntil) { Hurt("被蟲撞到了"); if (!Running) return; }
        }
        for (int i = errors.Count - 1; i >= 0; i--)
        {
            RectTransform e = errors[i];
            e.anchoredPosition += Vector2.down * 230 * Time.deltaTime;
            if ((e.anchoredPosition - hero.anchoredPosition).sqrMagnitude < 22 * 22 && Now > hurtUntil) { Destroy(e.gameObject); errors.RemoveAt(i); Hurt("被錯誤訊息打到"); if (!Running) return; }
            else if (e.anchoredPosition.y < Bottom - 20) { Destroy(e.gameObject); errors.RemoveAt(i); }
        }
        if (!Running) return;

        // 自動往上開火
        if (Now >= nextShot)
        {
            nextShot = Now + 0.16f;
            RectTransform s = Box(new Color(0.5f, 1f, 0.9f), hero.anchoredPosition + Vector2.up * 20, new Vector2(6, 18));
            s.GetComponent<Image>().raycastTarget = false;
            shots.Add(s);
        }
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            RectTransform s = shots[i];
            s.anchoredPosition += Vector2.up * 700 * Time.deltaTime;
            Bug hit = bugs.Find(b => Mathf.Abs(b.rt.anchoredPosition.x - s.anchoredPosition.x) < 24 && Mathf.Abs(b.rt.anchoredPosition.y - s.anchoredPosition.y) < 24);
            if (hit != null || s.anchoredPosition.y > Top + 20)
            {
                Destroy(s.gameObject); shots.RemoveAt(i);
                if (hit != null && --hit.hp <= 0) Kill(hit);
                if (!Running) return;
            }
        }
    }

    void Wave()
    {
        wave++;
        int n = Random.Range(3, 5) + Mathf.Min(3, wave / 4);
        int shape = Random.Range(0, 3);   // 0 一排、1 V 字、2 左右閃
        float speed = Mathf.Lerp(45f, 95f, Progress) + difficulty * 6;
        float cx = Random.Range(-250f, 250f);
        for (int i = 0; i < n; i++)
        {
            float off = (i - (n - 1) / 2f) * 64;
            float y = Top + 30 + (shape == 1 ? Mathf.Abs(off) * 0.6f : 0);
            float bx = Mathf.Clamp(cx + off, -W, W);
            var g = new GameObject("Bug", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)g.transform;
            rt.SetParent(area, false);
            rt.sizeDelta = new Vector2(42, 42);
            rt.anchoredPosition = new Vector2(bx, y);
            rt.localRotation = Quaternion.Euler(0, 0, 180);   // 頭朝下
            g.GetComponent<Image>().sprite = BugSprite;
            g.GetComponent<Image>().raycastTarget = false;
            bool tough = Random.value < 0.12f + difficulty * 0.05f;
            if (tough) { rt.sizeDelta = new Vector2(54, 54); g.GetComponent<Image>().color = new Color(1f, 0.75f, 0.75f); }
            bugs.Add(new Bug
            {
                rt = rt, hp = tough ? 3 : 1, x0 = bx, phase = i * 0.6f, speed = speed,
                zig = shape == 2, shooter = Random.value < 0.15f + Progress * 0.25f, nextShot = Now + Random.Range(0.8f, 2f),
            });
        }
    }

    void Leak() { Hurt("有蟲漏進正式版了"); }

    void Hurt(string why)
    {
        hp--; hurtUntil = Now + 1.0f;
        Oops();
        if (hp <= 0) Finish(killed >= need * 0.6f ? 1 : 0, $"{why}，網站掛了⋯⋯打倒 {killed} / {need} 隻");
    }

    void Kill(Bug b)
    {
        bugs.Remove(b); Destroy(b.rt.gameObject);
        killed++;
        if (killed >= need) Finish(hp == 3 ? 3 : hp == 2 ? 2 : 1, $"蟲全部清光了！打倒 {killed} 隻，剩 {hp} 顆心");
    }

    protected override void TimeUp()
    {
        float r = (float)killed / need;
        Finish(r >= 1 ? 3 : r >= 0.7f ? 2 : r >= 0.4f ? 1 : 0, $"時間到！打倒 {killed} / {need} 隻蟲");
    }

    // 自動試玩：躲開正上方掉下來的錯誤訊息，其餘時間對準最低的那隻蟲
    public override void AutoPlay()
    {
        float hx = hero.anchoredPosition.x;
        RectTransform danger = errors.Find(e => Mathf.Abs(e.anchoredPosition.x - hx) < 30 && e.anchoredPosition.y < HeroY + 140);
        if (danger != null) { auto = danger.anchoredPosition.x > hx ? -1 : 1; return; }
        Bug low = null;
        foreach (Bug b in bugs) if (low == null || b.rt.anchoredPosition.y < low.rt.anchoredPosition.y) low = b;
        auto = low == null ? 0 : Mathf.Clamp((low.rt.anchoredPosition.x - hx) / 30f, -1, 1);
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
