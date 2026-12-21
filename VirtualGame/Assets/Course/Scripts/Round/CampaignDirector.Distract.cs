using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 小遊戲進行中的兩種分心（面試時沒有）
// 打擾：同事、媽媽傳訊息來。按 E 回覆＝打字的時候螢幕被聊天視窗蓋住，遊戲照跑；不回＝之後有代價（詐騙訊息相反，回了才倒楣）
// 摸魚：按住 F 看梗，看完一則 +100 摸魚點數；主管會走過來，他的倒影在螢幕上越來越大，太晚放開就被抓
public partial class CampaignDirector
{
    // kind：trust（回了信任 +2，不回 -3）、debt（回了技術債 -1，不回 +1）、life（回了生活 +1，不回 -1）、scam（回了信任 -4）
    [Serializable] public class Interrupt { public string from, text, reply, good, bad, kind; }
    [Serializable] class SlackBox { public DayManager.SlackItem[] slack; }

    static readonly Color Blue = new Color32(0x2f, 0x7f, 0xd6, 255);
    const float MemeSeconds = 3f, AskSeconds = 8f, ReplySeconds = 2f;
    int memes, caught, answered, ignored;

    public int Memes => memes;
    public int Caught => caught;
    public int Answered => answered;
    public int Ignored => ignored;
    public bool Asking => ask != null && replyUntil == 0;
    public bool Replying => replyUntil > 0;
    public bool CanSlack => distracting && !Replying && !banned;
    public bool Slacking => cover && cover.gameObject.activeSelf && !Replying;
    public float BossNear => office.BossNear;
    public bool AutoSlack { get; set; }   // 給自動試玩：代替按住 F

    bool distracting, banned;   // banned：這一關已經被抓過，不能再摸
    Interrupt ask;
    float askAt, askUntil, replyUntil, memeTime;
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
        banned = false;
        memeTime = 0;
        askAt = Time.time + seconds * UnityEngine.Random.Range(0.3f, 0.5f);   // 先讓玩家上手，訊息才來
        slackHint = Ui.Label(ui.transform, "", 26, Color.white, Vector2.zero, new Vector2(28, 22), new Vector2(760, 40), DayManager.UiFont, TextAnchor.MiddleLeft);
        SlackHint();
    }

    void DistractEnd()
    {
        if (!distracting) return;
        distracting = false;
        AutoSlack = false;
        replyUntil = 0;
        CloseAsk();
        cover.gameObject.SetActive(false);
        SetReflection(0);
        Destroy(slackHint.gameObject);
    }

    void DistractTick()
    {
        if (!distracting || pausePanel) return;
        Keyboard k = Keyboard.current;
        SetReflection(office.BossNear);

        // ── 打擾 ──
        if (askAt > 0 && Time.time >= askAt) { askAt = 0; OpenAsk(); }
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
        slackIndex++;
        ShowMeme();
        SlackHint();
        if (UnityEngine.Random.value < 0.5f) office.CallBoss(UnityEngine.Random.Range(0f, 1.5f));   // 摸越久，越容易把主管引來
    }

    void ShowMeme()
    {
        memeTime = 0;
        DayManager.SlackItem it = slackItems[slackIndex % slackItems.Length];
        Cover(it.app, it.text, new Color32(0x7a, 0x4f, 0xc9, 255));
    }

    void GetCaught()
    {
        caught++;
        banned = true;
        trust = Mathf.Max(0, trust - 5);
        cover.gameObject.SetActive(false);
        Emote(player, Mood.Caught);
        sfx.PlayOneShot(buzz);
        office.Toast("主管 Joe：「⋯⋯這個是今天的進度嗎？」（信任 -5）", new Color(0.45f, 0.08f, 0.08f, 0.95f));
        SlackHint();
    }

    void SlackHint() => slackHint.text = banned ? "主管在盯你，這一關先別摸魚了" : $"按住 F 摸魚（聽到皮鞋聲快放開）　摸魚點數 {memes * 100}";

    // ───── 訊息 ─────
    void OpenAsk()
    {
        Interrupt[] all = data.days[curDay].asks;
        if (all == null) return;
        List<Interrupt> left = new List<Interrupt>(all);
        left.RemoveAll(asked.Contains);
        if (left.Count == 0) return;
        ask = left[rng.Next(left.Count)];
        asked.Add(ask);
        askUntil = Time.time + AskSeconds;
        Font f = DayManager.UiFont;
        Vector2 top = new Vector2(0, 1);
        askCard = Ui.Rect("Ask", ui.transform, Color.white, top, new Vector2(24, -300), new Vector2(440, 190));
        Ui.Label(askCard, ask.from, 24, Blue, top, new Vector2(18, -10), new Vector2(404, 32), f, TextAnchor.MiddleLeft);
        Ui.Label(askCard, ask.text, 26, Ink, top, new Vector2(18, -46), new Vector2(404, 80), f, TextAnchor.UpperLeft);
        Button b = Ui.Button(askCard, "E　回覆", Blue, Color.white, new Vector2(-130, -62), new Vector2(150, 46), f, AnswerAsk);
        b.GetComponentInChildren<Text>().fontSize = 24;
        Ui.Label(askCard, "不理他＝已讀不回", 22, new Color(0, 0, 0, 0.55f), top, new Vector2(184, -134), new Vector2(240, 46), f, TextAnchor.MiddleLeft);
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
