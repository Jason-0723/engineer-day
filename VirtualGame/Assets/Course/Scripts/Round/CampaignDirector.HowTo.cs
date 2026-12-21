using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 教玩家怎麼玩：新遊戲的按鍵圖、每關開始前的說明（看圖／簡介／操作）、不計分的試玩、第一次上班的摸魚練習
public partial class CampaignDirector
{
    // ───── 關卡說明：復古琥珀色螢幕終端機的樣子 ─────
    // 看圖頁是 Resources/howto/<遊戲代號>.png（tools/make_howto.py 從測試截圖裁出來的），上面的編號和說明寫在 pictureNotes
    static readonly Color Phosphor = new Color32(0xff, 0xc2, 0x5a, 255), Crt = new Color32(0x1a, 0x12, 0x08, 245);

    // trial：可以先試玩的小遊戲；走路關卡沒有，傳 null
    IEnumerator HowToCard(Level lv, string title, string howTo, string controls, MonitorGame trial)
    {
        Now = Phase.Card;
        bool go = false, trying = false;
        Font f = DayManager.UiFont;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform screen = Frame(ui.transform, Vector2.zero, new Vector2(1480, 820));
        Ui.Label(screen, "系統初始化完成，正在等待測試對象⋯⋯", 24, Phosphor, mid, new Vector2(0, 380), new Vector2(1420, 30), f, TextAnchor.MiddleLeft);
        Ui.Label(screen, $"下次測驗：{title}", 40, Phosphor, mid, new Vector2(0, 335), new Vector2(1420, 56), f, TextAnchor.MiddleLeft);
        Ui.Rect("Line", screen, Phosphor, mid, new Vector2(0, 298), new Vector2(1420, 3));

        RectTransform left = Frame(screen, new Vector2(-230, -55), new Vector2(960, 670));
        Text tab = Ui.Label(left, "", 34, Phosphor, mid, new Vector2(0, 302), new Vector2(900, 50), f, TextAnchor.MiddleLeft);
        Ui.Rect("Line", left, Phosphor, mid, new Vector2(0, 272), new Vector2(954, 3));
        Text body = Ui.Label(left, "", 38, Phosphor, mid, new Vector2(0, -3), new Vector2(880, 520), f, TextAnchor.UpperLeft);
        RectTransform picture = PicturePage(left, lv.game);
        Ui.Rect("Line", left, Phosphor, mid, new Vector2(0, -278), new Vector2(954, 3));
        Text pageNo = Ui.Label(left, "", 24, Phosphor, mid, new Vector2(-270, -305), new Vector2(360, 40), f, TextAnchor.MiddleLeft);

        var tabs = new List<string>();
        if (picture) tabs.Add("看圖");
        tabs.Add("簡介");
        tabs.Add("操作");
        int page = 0, seen = 0;
        Text ready = null;
        void Show(int p)
        {
            page = Mathf.Clamp(p, 0, tabs.Count - 1);
            seen = Mathf.Max(seen, page);
            tab.text = tabs[page];
            if (picture) picture.gameObject.SetActive(tabs[page] == "看圖");
            body.text = tabs[page] == "看圖" ? "" : "＞" + (tabs[page] == "簡介" ? howTo : controls).Replace("\n", "\n\n＞");   // 全形＞後面不留空白：半形空白會被當成換行點，整句被擠到下一行
            pageNo.text = $"頁次：{page + 1} / {tabs.Count}";
            FitText(body, 38, 22);   // 說明太長才縮小，不超出框
            if (ready) ready.text = seen < tabs.Count - 1 ? "下 一 頁" : "準 備 完 成";
        }
        Ui.Button(left, "◀", Crt, Phosphor, new Vector2(330, -305), new Vector2(70, 40), f, () => Show(page - 1));
        Ui.Button(left, "▶", Crt, Phosphor, new Vector2(410, -305), new Vector2(70, 40), f, () => Show(page + 1));

        Ui.Label(screen, $"關卡 {lv.id}", 30, Phosphor, mid, new Vector2(490, 230), new Vector2(430, 40), f, TextAnchor.MiddleLeft);
        Ui.Label(screen, lv.name, 36, Phosphor, mid, new Vector2(490, 180), new Vector2(430, 50), f, TextAnchor.MiddleLeft);
        Ui.Label(screen, $"限時 {lv.seconds:0} 秒", 30, Phosphor, mid, new Vector2(490, 125), new Vector2(430, 40), f, TextAnchor.MiddleLeft);
        if (trial)
        {
            Ui.Rect("Trial Frame", screen, Phosphor, mid, new Vector2(490, -150), new Vector2(430, 80));
            Ui.Button(screen, "先試玩（不計分）", Crt, Phosphor, new Vector2(490, -150), new Vector2(424, 74), f, () => trying = true).GetComponentInChildren<Text>().fontSize = 32;
        }
        Ui.Rect("Ready Frame", screen, Phosphor, mid, new Vector2(490, -290), new Vector2(430, 110));
        // 還沒翻完就先翻頁：規則都在這裡，免得漏看就開始
        ready = Ui.Button(screen, "", Crt, Phosphor, new Vector2(490, -290), new Vector2(420, 100), f, () => { if (seen < tabs.Count - 1) Show(seen + 1); else go = true; }).GetComponentInChildren<Text>();
        ready.fontSize = 40;
        Show(0);
        Reading = howTo + controls;

        WaitingContinue = true;
        while (!go && WaitingContinue)
        {
            if (trying)
            {
                screen.parent.gameObject.SetActive(false);
                yield return Trial(lv, trial);
                screen.parent.gameObject.SetActive(true);
                trying = false;
            }
            yield return null;
        }
        WaitingContinue = false;
        Destroy(screen.parent.gameObject);
    }

    // 試玩：最簡單的難度、時間很多，不算星星，隨時可以結束
    IEnumerator Trial(Level lv, MonitorGame g)
    {
        bool over = false;
        g.Begin(0, 300, (s, msg) => over = true);
        Button stop = Ui.Button(ui.transform, "結束試玩", Gold, Ink, new Vector2(660, 390), new Vector2(220, 70), DayManager.UiFont, () => over = true);
        hud.gameObject.SetActive(true);
        hud.text = "試玩中，不計分";
        while (!over) yield return null;
        g.Quit();
        hud.gameObject.SetActive(false);
        Destroy(stop.gameObject);
        yield return new WaitForSeconds(0.3f);
    }

    // x, y 是 900×400 遊戲畫面裡的位置（中心 0,0）
    struct Note { public float x, y; public string text; public Note(float x, float y, string text) { this.x = x; this.y = y; this.text = text; } }

    static readonly Dictionary<string, Note[]> pictureNotes = new Dictionary<string, Note[]>
    {
        ["robot"] = new[] { new Note(148, 82, "用箭頭排好要走的路"), new Note(420, -32, "按「執行」，機器人就照著走"), new Note(-25, 45, "走到客人這格就成功，不要撞到牆") },
        ["bug"] = new[] { new Note(0, -150, "黃色是你：左右移動，自動往上開火"), new Note(240, 110, "蟲從上面飛下來，打倒牠"), new Note(-347, 173, "愛心是你的命，蟲飛到底線會扣") },
        ["jargon"] = new[] { new Note(-110, 67, "術語會從三條軌道掉下來"), new Note(-406, -129, "掉到黃線的那一刻按下去"), new Note(199, -169, "三條軌道對應 A、S、D") },
        ["deploy"] = new[] { new Note(-49, -14, "黑色游標走到綠色區域時"), new Note(184, -142, "按「上線！」或空白鍵"), new Note(133, -55, "圈圈全部亮起來就過關") },
        ["phish"] = new[] { new Note(347, 156, "先看寄件人、內容和網址"), new Note(-206, -165, "忘記公司規定就按這裡"), new Note(22, -165, "沒問題就放行，有問題就退回") },
        ["backup"] = new[] { new Note(310, 119, "這裡看下一個檔案"), new Note(369, -32, "左右移動、轉方向"), new Note(369, -103, "位置對了就放下") },
        ["plan"] = new[] { new Note(-1, 79, "把工作拖到白色的時段"), new Note(140, -44, "星星越多越重要"), new Note(261, -166, "排完按「排好了！」換下一天") },
        ["firewall"] = new[] { new Note(-258, 42, "在＋的位置蓋防火牆"), new Note(-118, -181, "一座比一座貴"), new Note(347, 60, "紅色的也可以直接點") },
    };

    RectTransform PicturePage(RectTransform parent, string key)
    {
        Texture2D tex = Resources.Load<Texture2D>("howto/" + key);
        if (!tex) return null;
        Font f = DayManager.UiFont;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform page = Ui.Rect("Picture", parent, Color.clear, mid, Vector2.zero, new Vector2(940, 540));
        page.GetComponent<Image>().raycastTarget = false;
        var raw = new GameObject("Shot", typeof(RawImage)).GetComponent<RawImage>();
        raw.transform.SetParent(page, false);
        raw.texture = tex;
        raw.rectTransform.sizeDelta = new Vector2(900, 400);
        raw.rectTransform.anchoredPosition = new Vector2(0, 66);
        if (!pictureNotes.TryGetValue(key, out Note[] notes)) return page;
        for (int i = 0; i < notes.Length; i++)
        {
            RectTransform badge = Ui.Rect("Badge", raw.transform, Ink, mid, new Vector2(notes[i].x, notes[i].y), new Vector2(46, 46));
            RectTransform inside = Ui.Rect("Inside", badge, Gold, mid, Vector2.zero, new Vector2(40, 40));
            Ui.Label(inside, $"{i + 1}", 30, Ink, mid, Vector2.zero, new Vector2(40, 40), f, TextAnchor.MiddleCenter);
            Ui.Label(page, $"{i + 1}　{notes[i].text}", 28, Phosphor, mid, new Vector2(0, -160 - i * 38), new Vector2(900, 38), f, TextAnchor.MiddleLeft);
        }
        return page;
    }

    // 框：外面一層亮琥珀當邊線，回傳裡面的深色底（子物件放這裡）
    static RectTransform Frame(Transform parent, Vector2 pos, Vector2 size)
    {
        RectTransform border = Ui.Rect("Frame", parent, Phosphor, new Vector2(0.5f, 0.5f), pos, size);
        return Ui.Rect("Inside", border, Crt, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(6, 6));
    }

    // ───── 新遊戲第一張：按鍵圖 ─────
    IEnumerator ControlsCard()
    {
        Now = Phase.Card;
        bool go = false;
        Font f = DayManager.UiFont;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform card = Ui.Rect("Controls", ui.transform, Paper, mid, Vector2.zero, new Vector2(1300, 760));
        Ui.Label(card, "先認識一下按鍵", 52, Ink, mid, new Vector2(0, 310), new Vector2(1180, 70), DayManager.TitleFont, TextAnchor.MiddleLeft);

        void Key(string s, float x, float y, float w = 72)
        {
            RectTransform k = Ui.Rect("Key", card, Ink, mid, new Vector2(x, y), new Vector2(w, 72));
            RectTransform top = Ui.Rect("Top", k, Color.white, mid, new Vector2(0, 3), new Vector2(w - 6, 60));
            Ui.Label(top, s, 32, Ink, mid, Vector2.zero, new Vector2(w, 60), f, TextAnchor.MiddleCenter);
        }
        void MouseIcon(float x, float y, bool right)
        {
            RectTransform m = Ui.Rect("Mouse", card, Ink, mid, new Vector2(x, y), new Vector2(84, 120));
            Ui.Rect("Left", m, right ? Color.white : Gold, mid, new Vector2(-20, 30), new Vector2(36, 54));
            Ui.Rect("Right", m, right ? Gold : Color.white, mid, new Vector2(20, 30), new Vector2(36, 54));
            Ui.Rect("Body", m, Color.white, mid, new Vector2(0, -28), new Vector2(76, 58));
        }
        void What(string s, float x, float y) => Ui.Label(card, s, 32, Ink, mid, new Vector2(x, y), new Vector2(330, 110), f, TextAnchor.MiddleLeft);

        MouseIcon(-530, 170, false); What("左鍵\n點東西、按按鈕", -290, 170);
        MouseIcon(-530, 0, true); What("右鍵按住左右拖\n走路時轉視角", -290, 0);
        Key("Q", -570, -160); Key("E", -490, -160); What("走路時也能轉視角", -270, -160);

        Key("W", 130, 205); Key("A", 50, 127); Key("S", 130, 127); Key("D", 210, 127); What("走路", 430, 166);
        Key("F", 130, 10); What("按住＝摸魚\n工作會停下來等你", 430, 10);
        Key("E", 130, -95); What("回同事的訊息", 430, -95);
        Key("Esc", 130, -200, 110); What("暫停", 430, -200);

        Ui.Button(card, "知道了", Gold, Ink, new Vector2(0, -315), new Vector2(360, 80), f, () => go = true);
        Reading = "左鍵點東西右鍵拖曳轉視角走路摸魚回訊息暫停";
        WaitingContinue = true;
        while (!go && WaitingContinue) yield return null;
        WaitingContinue = false;
        Destroy(card.gameObject);
    }

    static readonly Color Paper = new Color32(0xf0, 0xed, 0xe6, 255);

    // ───── 第一次上班：練習摸魚和回訊息，不計時、主管不會來、也沒有後果 ─────
    bool practising, practised;

    IEnumerator PracticeSlack()
    {
        practised = practising = true;
        Now = Phase.Game;
        DistractStart(60);
        askAt = 0;   // 練習的訊息自己發，不抽真的
        monitorStatus.text = "練習時間，還沒開始上班";
        hud.gameObject.SetActive(true);
        hud.text = "練習 1／2：上班時左下角的壓力會一直漲，爆表就會手忙腳亂。按住 F 摸魚降壓力，看完一則梗再放開";
        int before = memes;
        while (memes == before) { if (AutoWalk) AutoSlack = true; yield return null; }
        AutoSlack = false;
        while (Slacking) yield return null;
        hud.text = "練習 2／2：同事傳訊息來了，按 E 回覆";
        yield return new WaitForSeconds(0.5f);
        before = answered;
        while (answered == before)
        {
            if (ask == null) ShowAsk(new Interrupt { from = "小美", text = "測試測試，收得到嗎？", reply = "收到，我非常認真在工作。", good = "很好。之後訊息來了記得回，不回會有代價；怪怪的連結就不要回", bad = "沒關係，再傳一次給你", kind = "" });
            if (AutoWalk) AnswerAsk();
            yield return null;
        }
        yield return new WaitForSeconds(1.5f);
        DistractEnd();
        memes = answered = 0;   // 練習的不算進成績
        practising = false;
        hud.gameObject.SetActive(false);
    }
}
