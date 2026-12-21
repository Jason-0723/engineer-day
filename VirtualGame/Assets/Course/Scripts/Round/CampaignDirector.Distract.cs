using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 小遊戲進行中的兩種分心（面試時沒有）
// 打擾：同事、媽媽傳訊息來。按 E 回覆＝打字的時候螢幕被聊天視窗蓋住，遊戲先停下來；不回＝之後有代價（詐騙訊息相反，回了才倒楣）
// 摸魚：按住 F 看梗，遊戲會停下來等你，壓力會降下來；看完一則賺回薪水，每兩則生活 +1；主管會走過來，他的倒影在螢幕上越來越大，太晚放開就被抓
// 壓力（2026-12-21 試玩：摸魚的意義不明 → 改成一定要摸）：上班時一直漲，漲到 75% 螢幕開始晃，爆表時手忙腳亂（小遊戲的時間跑 1.6 倍快）
public partial class CampaignDirector
{
    // kind：trust（回了信任 +2，不回 -3）、debt（回了技術債 -1，不回 +1）、life（回了生活 +1，不回 -1）、scam（回了信任 -4）
    [Serializable] public class Interrupt { public string from, text, reply, good, bad, kind; }
    [Serializable] class SlackBox { public DayManager.SlackItem[] slack; }

    static readonly Color Blue = new Color32(0x2f, 0x7f, 0xd6, 255);
    const float MemeSeconds = 3.5f, AskSeconds = 14f, ReplySeconds = 2f;
    int memes, caught, answered, ignored;

    const int MemePay = 50;        // 看完一則梗＝公司付你 50 元看梗
    const float StressRelief = 0.14f;   // 摸魚時每秒降多少壓力（看完一則 3.5 秒 ≈ 降一半）
    const float BanSeconds = 20f;       // 被抓之後多久不能再摸
    float StressRise => 0.032f + 0.006f * curDay;   // 每秒漲多少：越後面的日子越累（第一天約 26 秒爆表；2026-12-21 試玩：要升快一點，讓玩家手忙腳亂）
    float stress, bannedUntil;
    public float Stress => stress;
    RectTransform stressBar;

    public int Memes => memes;
    public int Caught => caught;
    public int Answered => answered;
    public int Ignored => ignored;
    public bool Asking => ask != null && replyUntil == 0;
    public bool Replying => replyUntil > 0;
    public bool CanSlack => distracting && !Replying && !Banned;
    bool Banned => Time.time < bannedUntil;
    public bool Slacking => cover && cover.gameObject.activeSelf && !Replying;
    public float BossNear => office.BossNear;
    public bool AutoSlack { get; set; }   // 給自動試玩：代替按住 F

    bool distracting;
    Interrupt ask;
    float askAt, askUntil, replyUntil, memeTime;
    // 干擾訊息（2026-12-21 試玩：訊息要多一點，用 Q/E 處理）：群組、廣告、通知一直跳出來蓋住畫面；按 Q 刪掉最上面那一則
    readonly List<RectTransform> spam = new List<RectTransform>();
    float spamAt;
    public int SpamOpen => spam.Count;   // 給測試
    static readonly string[] SpamTexts =
    {
        "【福委會】團購雞排還差 3 份！", "【IT】請勿把飲料放在主機上", "【系統】您的電腦將在 10 分鐘後重新開機",
        "【行銷部】@all 這張圖哪個藍比較藍？", "【總務】冰箱布丁再不領就丟了", "【人資】記得填今年的健康檢查問卷",
        "【群組】小美：哈哈哈哈哈哈哈", "【廣告】恭喜您獲得免費遊輪之旅！", "【群組】阿傑：誰把我的充電線拿走了",
        "【日曆】10 分鐘後：「討論下次開會的時間」會議", "【系統】有 37 個更新等待安裝", "【群組】瑪莎：客戶又改需求了⋯⋯",
        "【主管】在嗎？", "【系統】磁碟空間不足", "【群組】有人要訂下午茶嗎？",
    };
    readonly HashSet<Interrupt> asked = new HashSet<Interrupt>();
    DayManager.SlackItem[] slackItems;
    int slackIndex;
    RectTransform cover, coverBar, askCard, askBar;
    Image coverHead, reflection;
    Text coverTitle, coverBody, slackHint;

    void DistractStart(float seconds)
    {
        if (interviewing) return;
        if (!cover) BuildCover();
        distracting = true;
        bannedUntil = 0;
        memeTime = 0;
        askAt = Time.time + Mathf.Min(seconds, 60) * UnityEngine.Random.Range(0.3f, 0.5f);   // 先讓玩家上手，訊息才來
        spamAt = Time.time + UnityEngine.Random.Range(4f, 7f);
        slackHint = Ui.Label(ui.transform, "", 26, Color.white, Vector2.zero, new Vector2(28, 22), new Vector2(1100, 40), DayManager.UiFont, TextAnchor.MiddleLeft);
        // 壓力條：在提示字上面，綠 → 黃 → 紅
        stressBar = Ui.Rect("Stress", ui.transform, new Color(0, 0, 0, 0.55f), Vector2.zero, new Vector2(28, 70), new Vector2(360, 18));
        Ui.Rect("Fill", stressBar, Color.green, Vector2.zero, Vector2.zero, new Vector2(360, 18)).pivot = Vector2.zero;
        SlackHint();
    }

    void DistractEnd()
    {
        if (!distracting) return;
        distracting = false;
        if (CurrentGame) CurrentGame.Frozen = false;
        AutoSlack = false;
        replyUntil = 0;
        CloseAsk();
        foreach (RectTransform s in spam) if (s) Destroy(s.gameObject);
        spam.Clear();
        cover.gameObject.SetActive(false);
        SetReflection(0);
        Destroy(slackHint.gameObject);
        Destroy(stressBar.gameObject);
        stress *= 0.6f;   // 一關結束喘口氣，壓力退一點，但不會歸零
        if (CurrentGame) { CurrentGame.Rush = 1; CurrentGame.Shake = 0; }
    }

    void DistractTick()
    {
        if (!distracting || pausePanel) return;
        DistractStep();
        // 聊天視窗或梗蓋住螢幕的時候，工作就先停著：摸魚不用邊摸邊緊張
        if (CurrentGame) CurrentGame.Frozen = cover.gameObject.activeSelf;
        StressStep();
    }

    // 壓力：工作時漲、摸魚時降；回訊息的時候不漲也不降
    void StressStep()
    {
        if (practising) { }   // 練習時壓力不動
        else if (Slacking) stress -= StressRelief * Time.deltaTime;
        else if (!Replying && CurrentGame && !CurrentGame.Frozen) stress += StressRise * Time.deltaTime;
        stress = Mathf.Clamp01(stress);
        bool full = stress >= 1;
        if (CurrentGame)
        {
            CurrentGame.Rush = full ? 1.6f : 1;
            CurrentGame.Shake = full ? 9 : stress > 0.75f ? (stress - 0.75f) * 16 : 0;
        }
        RectTransform fill = (RectTransform)stressBar.GetChild(0);
        fill.localScale = new Vector3(stress, 1, 1);
        fill.GetComponent<Image>().color = stress < 0.5f ? Color.Lerp(new Color32(0x2f, 0xae, 0x66, 255), new Color32(0xf2, 0xb3, 0x3d, 255), stress * 2) : Color.Lerp(new Color32(0xf2, 0xb3, 0x3d, 255), new Color32(0xe2, 0x45, 0x3c, 255), (stress - 0.5f) * 2);
        if (full != wasFull) { wasFull = full; if (full) { sfx.PlayOneShot(buzz); office.Toast("壓力爆表！手忙腳亂，時間跑得特別快（按住 F 摸魚喘口氣）", new Color(0.45f, 0.08f, 0.08f, 0.95f)); } }
        SlackHint();
    }
    bool wasFull;

    void DistractStep()
    {
        Keyboard k = Keyboard.current;
        SetReflection(office.BossNear);

        // ── 打擾 ──
        if (askAt > 0 && Time.time >= askAt) { askAt = 0; OpenAsk(); }
        // 同事的訊息處理完，過一陣子會再來一則（以前一關只有一則）
        if (askAt == 0 && ask == null && !practising) askAt = Time.time + UnityEngine.Random.Range(12f, 20f);
        if (!practising && Time.time >= spamAt && !Replying)
        {
            spamAt = Time.time + UnityEngine.Random.Range(4f, 8f) / (1 + 0.25f * curDay);   // 越後面的日子越吵
            if (spam.Count < 5) Spam();
        }
        spam.RemoveAll(s => !s);
        stress += 0.012f * spam.Count * Time.deltaTime;   // 畫面上一堆沒處理的通知，壓力會漲
        if (k != null && k.qKey.wasPressedThisFrame) DeleteTop();
        if (Asking)
        {
            askBar.localScale = new Vector3(Mathf.Clamp01((askUntil - Time.time) / AskSeconds), 1, 1);
            if (k != null && k.eKey.wasPressedThisFrame) AnswerAsk();
            else if (Time.time >= askUntil) Resolve(false);
        }
        if (Replying)
        {
            float done = 1 - (replyUntil - Time.time) / ReplySeconds;
            coverBody.text = ask.reply.Substring(0, Mathf.Clamp(Mathf.CeilToInt(ask.reply.Length * done * 1.2f), 0, ask.reply.Length)) + "｜";
            coverBar.localScale = new Vector3(Mathf.Clamp01(done), 1, 1);
            if (Time.time >= replyUntil) { replyUntil = 0; cover.gameObject.SetActive(false); Resolve(true); }
            return;
        }

        // ── 摸魚 ──
        bool hold = CanSlack && (AutoSlack || (k != null && k.fKey.isPressed));
        if (hold != cover.gameObject.activeSelf)
        {
            if (hold) ShowMeme();
            cover.gameObject.SetActive(hold);
        }
        if (!hold) return;
        if (office.BossNear > 0.9f) { GetCaught(); return; }
        memeTime += Time.deltaTime;
        coverBar.localScale = new Vector3(Mathf.Clamp01(memeTime / MemeSeconds), 1, 1);
        if (memeTime < MemeSeconds) return;
        memes++;
        sfx.PlayOneShot(tickHigh);
        Emote(player, Mood.Happy);
        if (memes % 2 == 0) life++;
        office.Toast(SlackJoke(), new Color(0.12f, 0.35f, 0.2f, 0.95f));
        slackIndex++;
        ShowMeme();
        SlackHint();
        if (!practising && UnityEngine.Random.value < 0.5f) office.CallBoss(UnityEngine.Random.Range(0f, 1.5f));   // 摸越久，越容易把主管引來
    }

    string SlackJoke()
    {
        string s = slackJokes[(memes - 1) % slackJokes.Length];
        return $"{s}　壓力降下來了、薪水 +${MemePay}" + (memes % 2 == 0 ? "、生活 +1" : "");
    }

    static readonly string[] slackJokes =
    {
        "公司付我錢看梗，這才叫工作。",
        "薪水沒漲，那我就少做一點，也算加薪。",
        "眼睛休息一下，手速都回來了。",
        "主管開會兩小時，我摸魚三秒，很公平。",
        "事情做越快，新的事情來得越快，不急。",
        "這叫做「等程式編譯」。",
    };

    void ShowMeme()
    {
        memeTime = 0;
        DayManager.SlackItem it = slackItems[slackIndex % slackItems.Length];
        Cover(it.app, it.text, new Color32(0x7a, 0x4f, 0xc9, 255));
    }

    void GetCaught()
    {
        caught++;
        bannedUntil = Time.time + BanSeconds;
        trust = Mathf.Max(0, trust - 5);
        stress = Mathf.Clamp01(stress + 0.2f);   // 被抓到，壓力更大
        cover.gameObject.SetActive(false);
        Emote(player, Mood.Caught);
        sfx.PlayOneShot(buzz);
        office.Toast($"主管 Joe：「⋯⋯這個是今天的進度嗎？」（信任 -5，{BanSeconds:0} 秒內不能再摸魚）", new Color(0.45f, 0.08f, 0.08f, 0.95f));
        SlackHint();
    }

    void SlackHint() => slackHint.text = $"壓力 {Mathf.RoundToInt(stress * 100)}%　　" + (Banned ? $"主管在盯你，{Mathf.CeilToInt(bannedUntil - Time.time)} 秒內先別摸魚" : "按住 F 摸魚：工作暫停、壓力下降（聽到皮鞋聲快放開）");

    // ───── 訊息 ─────
    void OpenAsk()
    {
        Interrupt[] all = data.days[curDay].asks;
        if (all == null) return;
        List<Interrupt> left = new List<Interrupt>(all);
        left.RemoveAll(asked.Contains);
        if (left.Count == 0) return;
        ShowAsk(left[rng.Next(left.Count)]);
        asked.Add(ask);
    }

    void ShowAsk(Interrupt a)
    {
        ask = a;
        askUntil = Time.time + AskSeconds;
        Font f = DayManager.UiFont;
        Vector2 top = new Vector2(0, 1);
        askCard = Ui.Rect("Ask", ui.transform, Color.white, top, new Vector2(24, -300), new Vector2(440, 190));
        Ui.Label(askCard, ask.from, 24, Blue, top, new Vector2(18, -10), new Vector2(270, 32), f, TextAnchor.MiddleLeft);
        Ui.Label(askCard, ask.text, 26, Ink, top, new Vector2(18, -46), new Vector2(404, 80), f, TextAnchor.UpperLeft);
        Button b = Ui.Button(askCard, "E　回覆", Blue, Color.white, new Vector2(-130, -62), new Vector2(150, 46), f, AnswerAsk);
        b.GetComponentInChildren<Text>().fontSize = 24;
        Button q = Ui.Button(askCard, "Q　刪除", new Color(0.55f, 0.55f, 0.58f), Color.white, new Vector2(40, -62), new Vector2(150, 46), f, () => { if (Asking) Resolve(false); });
        q.GetComponentInChildren<Text>().fontSize = 24;
        Ui.Label(askCard, "刪除＝已讀不回", 18, new Color(0, 0, 0, 0.5f), top, new Vector2(290, -12), new Vector2(140, 30), f, TextAnchor.MiddleRight);   // 放右上角，不要被按鈕蓋住
        askBar = Ui.Rect("Time", askCard, Blue, Vector2.zero, Vector2.zero, new Vector2(440, 6));
        sfx.PlayOneShot(buzz);
    }

    public void AnswerAsk()
    {
        if (!Asking) return;
        replyUntil = Time.time + ReplySeconds;
        Destroy(askCard.gameObject);
        Cover("回覆 " + ask.from, "", Blue);
        cover.gameObject.SetActive(true);
    }

    void Resolve(bool reply)
    {
        if (reply) answered++; else ignored++;
        bool scam = ask.kind == "scam", good = reply != scam;
        string effect = "";
        if (ask.kind == "trust") { int n = reply ? 2 : -3; trust = Mathf.Clamp(trust + n, 0, 100); effect = $"信任 {n:+0;-0}"; }
        else if (scam && reply) { trust = Mathf.Max(0, trust - 4); effect = "信任 -4"; }
        else if (ask.kind == "debt") { int n = reply ? -1 : 1; debt = Mathf.Max(0, debt + n); effect = $"技術債 {n:+0;-0}"; }
        else if (ask.kind == "life") { int n = reply ? 1 : -1; life += n; effect = $"生活 {n:+0;-0}"; }
        office.Toast((reply ? ask.good : ask.bad) + (effect == "" ? "" : $"（{effect}）"), good ? new Color(0.12f, 0.35f, 0.2f, 0.95f) : new Color(0.45f, 0.08f, 0.08f, 0.95f));
        CloseAsk();
    }

    // 一則干擾通知：蓋在畫面中間某處（會擋住小遊戲），按 Q 或點 ✕ 刪掉，15 秒後自己消失
    void Spam()
    {
        Font f = DayManager.UiFont;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform card = Ui.Rect("Spam", ui.transform, new Color(0.98f, 0.98f, 0.96f, 0.97f), mid, new Vector2(UnityEngine.Random.Range(-150f, 380f), UnityEngine.Random.Range(-160f, 200f)), new Vector2(460, 112));   // 不擋左邊同事的訊息卡
        Ui.Label(card, SpamTexts[rng.Next(SpamTexts.Length)], 22, Ink, mid, new Vector2(-24, 12), new Vector2(390, 64), f, TextAnchor.MiddleLeft);
        Ui.Label(card, "Q 刪除", 18, new Color(0, 0, 0, 0.45f), mid, new Vector2(-170, -40), new Vector2(100, 26), f, TextAnchor.MiddleLeft);
        Ui.Button(card, "✕", new Color(0.85f, 0.3f, 0.3f), Color.white, new Vector2(205, 32), new Vector2(40, 40), f, () => { spam.Remove(card); Destroy(card.gameObject); });
        spam.Add(card);
        if (askCard) askCard.SetAsLastSibling();
        Destroy(card.gameObject, 15f);
        sfx.PlayOneShot(buzz, 0.4f);
    }

    // Q：先刪最新跳出來的通知；沒有通知時，Q 是對同事的訊息已讀不回
    void DeleteTop()
    {
        if (spam.Count > 0) { RectTransform s = spam[spam.Count - 1]; spam.RemoveAt(spam.Count - 1); Destroy(s.gameObject); return; }
        if (Asking) Resolve(false);
    }

    void CloseAsk()
    {
        ask = null;
        if (askCard) Destroy(askCard.gameObject);
    }

    // ───── 蓋在電腦螢幕上的視窗、主管的倒影 ─────
    void BuildCover()
    {
        slackItems = JsonUtility.FromJson<SlackBox>(Resources.Load<TextAsset>("events").text).slack;
        Shuffle(slackItems, rng);
        Font f = DayManager.UiFont;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        cover = OverMonitor("Cover", Color.white);   // 會擋滑鼠：摸魚的時候點不到後面的遊戲
        Vector2 size = cover.rect.size;
        coverHead = Ui.Rect("Head", cover, Blue, new Vector2(0.5f, 1), Vector2.zero, new Vector2(size.x, 64)).GetComponent<Image>();
        coverTitle = Ui.Label(coverHead.transform, "", 34, Color.white, mid, Vector2.zero, new Vector2(size.x - 48, 60), f, TextAnchor.MiddleLeft);
        coverBody = Ui.Label(cover, "", 36, Ink, mid, new Vector2(0, -26), new Vector2(size.x - 80, size.y - 110), f, TextAnchor.MiddleCenter);
        coverBody.resizeTextForBestFit = true; coverBody.resizeTextMinSize = 24; coverBody.resizeTextMaxSize = 36;
        coverBody.verticalOverflow = VerticalWrapMode.Truncate;
        coverBar = Ui.Rect("Progress", cover, Gold, Vector2.zero, Vector2.zero, new Vector2(size.x, 10));
        cover.gameObject.SetActive(false);

        RectTransform r = OverMonitor("Boss Reflection", Color.clear);
        r.sizeDelta = new Vector2(r.rect.height, r.rect.height) - Vector2.Scale(r.anchorMax - r.anchorMin, ((RectTransform)r.parent).rect.size);
        reflection = r.GetComponent<Image>();
        reflection.raycastTarget = false;
        reflection.sprite = Silhouette();
    }

    RectTransform OverMonitor(string name, Color c)
    {
        RectTransform r = Ui.Rect(name, monitorArea.parent, c, Vector2.zero, Vector2.zero, Vector2.zero);
        r.anchorMin = monitorArea.anchorMin; r.anchorMax = monitorArea.anchorMax; r.pivot = monitorArea.pivot;
        r.anchoredPosition = monitorArea.anchoredPosition; r.sizeDelta = monitorArea.sizeDelta;
        r.SetAsLastSibling();
        return r;
    }

    void Cover(string title, string body, Color head)
    {
        coverHead.color = head;
        coverTitle.text = title;
        coverBody.text = body.Replace(' ', '\u00a0');   // 中文句子不要在空格提早換行
        coverBar.localScale = new Vector3(0, 1, 1);
    }

    void SetReflection(float near)
    {
        reflection.color = new Color(0.05f, 0.05f, 0.1f, near * 0.5f);
        reflection.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, near);
    }

    // 頭和肩膀的剪影
    static Sprite Silhouette()
    {
        const int N = 128;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N - 0.5f, v = (y + 0.5f) / N;
                float head = new Vector2(u / 0.15f, (v - 0.72f) / 0.2f).magnitude, body = new Vector2(u / 0.4f, v / 0.5f).magnitude;
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1 - Mathf.Min(head, body)) * 10)));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
    }
}
