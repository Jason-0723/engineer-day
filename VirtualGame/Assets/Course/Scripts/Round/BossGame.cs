using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// 魔王關（週五 17:30）：蟲、假流量、釣魚信同時來，撐到 18:00 下班
// 這週幫過誰，誰就會來救你；沒幫過的人也會出聲，只是幫不上忙
public class BossGame : MonitorGame
{
    public override string Title => "週五魔王關";
    public override string HowTo => "離下班剩半小時，蟲、假流量、釣魚信全部一起來！\n點掉蟲和紅色的「假」，綠色的「客」是真客人，不要點。\n跳出來的信要看寄件人：怪怪的刪掉，正常的打開。\n這週你幫過的同事，會來救你。";
    public override string Controls => "滑鼠左鍵　點掉蟲和假流量、處理信件";

    public Func<string, bool> Has = f => false;   // 導演給的：這週發生過什麼事
    public int Rescues { get; private set; }      // 給測試看：來了幾個人

    public bool Mailing => mail;

    enum Kind { Bug, Fake, Client }
    class Foe { public RectTransform rt; public Kind kind; public float y, phase; }
    readonly List<Foe> foes = new List<Foe>();
    RectTransform bar, mail, banner;
    Text clock, bannerText;
    bool mailBad;
    int hp, allyStep;
    float total, nextFoe, nextMail, mailUntil, bannerUntil, bugsUntil, fakesUntil;
    const float ServerX = 385, Help = 6;

    static readonly (string from, string subject, bool bad)[] Mails =
    {
        ("IT 部門 <it@g00gle-help.ru>", "您的密碼將在 3 分鐘後爆炸", true),
        ("執行長 <ceo.real.真的@gmail.com>", "我在開會，先幫我買 10 張點數卡", true),
        ("銀行客服 <safe@bank-taiwann.xyz>", "帳戶異常，請點此輸入密碼", true),
        ("人資 <hr@salary-up.click>", "恭喜加薪 300%，下載附件領取", true),
        ("媽媽", "晚餐煮了你愛吃的，幾點到家？", false),
        ("PM 瑪莎 <martha@company.com>", "客戶說這版很棒！", false),
        ("總務 <office@company.com>", "冰箱裡的布丁是誰的？", false),
    };

    protected override void Setup()
    {
        foes.Clear();
        hp = 100; allyStep = Rescues = 0; mail = null;
        total = Left;
        bugsUntil = fakesUntil = bannerUntil = 0;
        nextFoe = Time.time + 1; nextMail = Time.time + 5;
        Box(new Color(0.1f, 0.1f, 0.15f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        Label("公司伺服器", 18, Color.white, new Vector2(-365, 178), new Vector2(140, 34)).raycastTarget = false;
        Box(new Color(1, 1, 1, 0.15f), new Vector2(0, 178), new Vector2(560, 20)).GetComponent<Image>().raycastTarget = false;
        bar = Box(Green, new Vector2(0, 178), new Vector2(560, 20));
        bar.GetComponent<Image>().raycastTarget = false;
        clock = Label("", 26, Gold, new Vector2(370, 178), new Vector2(130, 40));
        RectTransform server = Box(Blue, new Vector2(ServerX + 35, -20), new Vector2(60, 320));
        server.GetComponent<Image>().raycastTarget = false;
        Label("伺\n服\n器", 22, Color.white, Vector2.zero, new Vector2(60, 200), server).raycastTarget = false;
        banner = Box(Ink, new Vector2(0, -178), new Vector2(860, 40));
        banner.GetComponent<Image>().raycastTarget = false;
        bannerText = Label("", 25, Color.white, Vector2.zero, new Vector2(840, 38), banner);
        banner.gameObject.SetActive(false);
    }

    protected override string Goal() => $"撐到 18:00　伺服器 {hp}%";

    protected override void Tick()
    {
        float done = 1 - Mathf.Clamp01(Left / total);
        clock.text = $"17:{30 + Mathf.Min(29, (int)(done * 30)):00}";
        bar.sizeDelta = new Vector2(5.6f * hp, 20);
        bar.anchoredPosition = new Vector2(-280 + 2.8f * hp, 178);
        bar.GetComponent<Image>().color = hp > 50 ? Green : hp > 25 ? Gold : Red;
        if (Time.time > bannerUntil) banner.gameObject.SetActive(false);

        if (done > 0.25f * (allyStep + 1) && allyStep < 3) Ally(allyStep++);

        if (Time.time >= nextFoe)
        {
            nextFoe = Time.time + Mathf.Lerp(1.0f, 0.6f, done);   // 越接近下班越亂
            Spawn();
        }
        if (!mail && Time.time >= nextMail) OpenMail();
        if (mail && Time.time > mailUntil) { if (mailBad) Hit(5); CloseMail(); }

        float speed = 85 + difficulty * 5 + done * 25;
        for (int i = foes.Count - 1; i >= 0 && Running; i--)
        {
            Foe f = foes[i];
            Vector2 p = f.rt.anchoredPosition;
            p.x += speed * Time.deltaTime;
            p.y = f.y + (f.kind == Kind.Bug ? Mathf.Sin(Time.time * 4 + f.phase) * 22 : 0);
            f.rt.anchoredPosition = p;
            bool helped = p.x > -250 && (f.kind == Kind.Bug && Time.time < bugsUntil || f.kind == Kind.Fake && Time.time < fakesUntil);
            if (helped) Remove(f);
            else if (p.x >= ServerX) { Remove(f); if (f.kind != Kind.Client) Hit(8); }
        }
    }

    void Spawn()
    {
        float r = Random.value;
        Kind kind = r < 0.4f ? Kind.Bug : r < 0.75f ? Kind.Fake : Kind.Client;
        var f = new Foe { kind = kind, y = Random.Range(-125f, 120f), phase = Random.value * 6 };
        f.rt = Box(kind == Kind.Bug ? Color.white : kind == Kind.Fake ? Red : Green, new Vector2(-430, f.y), Vector2.one * (kind == Kind.Bug ? 58 : 48));
        if (kind == Kind.Bug)
        {
            f.rt.GetComponent<Image>().sprite = SwarmGame.BugSprite;
            f.rt.localRotation = Quaternion.Euler(0, 0, -90);
        }
        else Label(kind == Kind.Fake ? "假" : "客", 22, Color.white, Vector2.zero, new Vector2(48, 48), f.rt).raycastTarget = false;
        f.rt.gameObject.AddComponent<Button>().onClick.AddListener(() => Click(f));
        f.rt.SetSiblingIndex(1);   // 信件和橫幅要蓋在上面
        foes.Add(f);
    }

    void Click(Foe f)
    {
        if (!Running || !foes.Contains(f)) return;
        Remove(f);
        if (f.kind == Kind.Client) { Say("客戶：「我只是想買東西⋯⋯為什麼封鎖我？」", Red); Hit(8); }
    }

    void Remove(Foe f) { foes.Remove(f); Destroy(f.rt.gameObject); }

    void Hit(int damage)
    {
        Oops();
        hp = Mathf.Max(0, hp - damage);
        if (hp == 0) Finish(Left < total / 2 ? 1 : 0, $"伺服器在 {clock.text} 倒下了⋯⋯大家週末見");
    }

    void OpenMail()
    {
        var m = Mails[Random.Range(0, Mails.Length)];
        mailBad = m.bad;
        mailUntil = Time.time + 6;
        mail = Box(Paper, new Vector2(Random.Range(-200f, 120f), Random.Range(-60f, 60f)), new Vector2(440, 160));
        Label(m.from, 22, new Color32(0x6a, 0x64, 0x58, 255), new Vector2(0, 56), new Vector2(416, 34), mail, TextAnchor.MiddleLeft);
        Label(m.subject, 25, Ink, new Vector2(0, 16), new Vector2(416, 42), mail, TextAnchor.MiddleLeft);
        Btn("刪掉", Red, Color.white, new Vector2(-105, -46), new Vector2(170, 46), () => Answer(true), mail);
        Btn("打開", Blue, Color.white, new Vector2(105, -46), new Vector2(170, 46), () => Answer(false), mail);
    }

    void Answer(bool delete)
    {
        if (!Running || !mail) return;
        bool right = delete == mailBad;
        CloseMail();
        if (right) return;
        Say(mailBad ? "中獎了！你剛剛把公司密碼送給陌生人" : "你把正常的信刪了，對方傳來一個「？」", Red);
        Hit(mailBad ? 15 : 5);
    }

    void CloseMail()
    {
        Destroy(mail.gameObject);
        mail = null;
        nextMail = Time.time + Random.Range(4f, 6f);
    }

    // 這週種的因，現在結果
    void Ally(int who)
    {
        bool comes = who == 0 ? Has("taught_suzie") : who == 1 ? Has("mentor") : !Has("lied");
        if (who == 0)
        {
            if (comes) fakesUntil = Time.time + Help;
            Say(comes ? "小美：「你教過我 API！假的請求我來擋！」" : "小美：「API⋯⋯是一種啤酒嗎？」（幫不上忙）", comes ? Green : Ink);
        }
        else if (who == 1)
        {
            if (comes) bugsUntil = Time.time + Help;
            Say(comes ? "阿傑：「徒弟別怕，蟲交給學長！」" : "阿傑：「你沒說要幫忙，我就先去買飲料了。」", comes ? Green : Ink);
        }
        else
        {
            if (comes) hp = Mathf.Min(100, hp + 25);
            Say(comes ? "瑪莎：「你說話算話，客戶我先安撫！」（伺服器 +25%）" : "瑪莎：「你上次也說『今天一定好』。」（已讀）", comes ? Green : Ink);
        }
        if (comes) Rescues++;
    }

    void Say(string text, Color c)
    {
        banner.GetComponent<Image>().color = c;
        bannerText.text = text;
        banner.gameObject.SetActive(true);
        bannerUntil = Time.time + 3.5f;
    }

    protected override void TimeUp()
    {
        string help = Rescues > 0 ? $"，{Rescues} 個同事來幫你" : "，全靠自己";
        Finish(hp >= 65 ? 3 : hp >= 30 ? 2 : 1, $"18:00！伺服器還剩 {hp}%{help}");
    }

    // 自動試玩：先處理信，再點最靠近伺服器的壞東西
    public override void AutoPlay()
    {
        if (mail) { Answer(mailBad); return; }
        Foe worst = null;
        foreach (Foe f in foes) if (f.kind != Kind.Client && (worst == null || f.rt.anchoredPosition.x > worst.rt.anchoredPosition.x)) worst = f;
        if (worst != null) Click(worst);
    }
}
