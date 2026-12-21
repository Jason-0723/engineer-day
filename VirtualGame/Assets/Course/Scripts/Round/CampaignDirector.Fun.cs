using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 三個搞笑的東西：前幾天的選擇在電腦螢幕上「現場直播」後果、隨機壞掉的印表機、結局後的成績單
public partial class CampaignDirector
{
    // steps：一頁一頁按下去；每頁第一行是大字，第二行是旁白
    [Serializable] public class Gag { public string ifFlag, notFlag, title; public Step[] steps; }
    [Serializable] public class Step { public string big, small; }

    int printerStars = -1;       // -1：還沒遇到印表機
    int printerDay, printerAfter;
    public int PrinterStars => printerStars;
    public bool Gagging { get; private set; }

    // ───── 選擇的後果：在你的螢幕上播 ─────
    IEnumerator Gags(Gag[] gags)
    {
        if (gags == null) yield break;
        foreach (Gag g in gags)
        {
            if (!Allowed(g.ifFlag, g.notFlag)) continue;
            Gagging = true;
            Now = Phase.Card;
            Cut(gameCam, null);
            if (!cover) BuildCover();
            cover.gameObject.SetActive(true);
            for (int i = 0; i < g.steps.Length; i++)
            {
                Cover(g.title, g.steps[i].big, new Color32(0xc8, 0x35, 0x35, 255));
                coverBar.localScale = new Vector3((i + 1f) / g.steps.Length, 1, 1);
                if (i > 0) { sfx.PlayOneShot(buzz); Emote(player, Mood.Caught); }
                yield return Line("", g.steps[i].small);
            }
            cover.gameObject.SetActive(false);
            bar.SetActive(false);
            Gagging = false;
        }
    }

    // ───── 印表機：整個遊戲隨機壞一次（上班的某一天、某一關之後） ─────
    void PlanPrinter(int day, int level)
    {
        printerDay = -1;
        if (printerStars >= 0) return;   // 存檔前已經修過了
        if (data.days[day].interview) { day++; level = 0; }
        printerDay = rng.Next(day, data.days.Length);
        printerAfter = rng.Next(printerDay == day ? level : 0, data.days[printerDay].levels.Length);
    }

    IEnumerator Printer()
    {
        Now = Phase.Talk;
        yield return Says("martha", "印表機又壞了！你是資工的，你會修吧？", "Talk");
        yield return PlayerSays("資工系沒有教修印表機⋯⋯", true);
        yield return Says("martha", "那你會修囉！太好了！", "Talk");
        PhoneClose();
        bar.SetActive(false);
        int got = 0; string msg = "";
        yield return Play(new Level { id = "突發", name = "修印表機", game = "printer", seconds = 35, diff = 0 }, (s, m) => { got = s; msg = m; });
        printerStars = got;
        int n = got > 0 ? 3 : -2;
        trust = Mathf.Clamp(trust + n, 0, 100);
        Now = Phase.Result;
        yield return Card(got > 0 ? "印表機復活了！" : "印表機贏了", $"{msg}\n\n主管信任 {n:+0;-0}\n\n【刻板印象 vs 真相】資工系學的是演算法、作業系統和網路，真的沒有「印表機概論」。", "回去上班");
    }

    // ───── 結局後的成績單：可以截圖傳給朋友 ─────
    (string title, string why) Rank()
    {
        if (caught >= 3) return ("薪水小偷（現行犯）", $"被主管當場抓到 {caught} 次");
        if (memes >= 8 && caught == 0) return ("隱形摸魚大師", $"看了 {memes} 則梗，沒有人發現");
        if (flags.Contains("scapegoat")) return ("人體背鍋架", "別人的鍋，你背得很穩");
        if (flags.Contains("whistle")) return ("不沾鍋", "誰的鍋都黏不到你身上");
        if (flags.Contains("lied")) return ("「今天一定好」代言人", "結果那天沒有好");
        if (printerStars == 3) return ("印表機驅魔師", "它看到你就自動變好");
        if (debt >= 5) return ("技術債大戶", $"欠了 {debt} 點，利息是明天的你付");
        if (ignored >= 3) return ("已讀不回冠軍", $"{ignored} 則訊息還在等你");
        if (flags.Contains("overtime")) return ("公司的室內植物", "一直都在，偶爾澆水");
        if (life >= 3) return ("準時下班的傳說", "工作和生活，你都沒弄丟");
        if (TotalStars >= MaxStars * 0.9f) return ("人體防火牆", "什麼都擋得下來");
        return ("會走路的 Stack Overflow", "大家有問題都先問你");
    }

    static string Grade(float x) => x >= 0.9f ? "A+" : x >= 0.75f ? "A" : x >= 0.6f ? "B" : x >= 0.4f ? "C" : "F";

    IEnumerator Report()
    {
        var (rank, why) = Rank();
        (string name, string grade, string note)[] rows =
        {
            ("寫程式", Grade((float)TotalStars / MaxStars), $"{TotalStars} / {MaxStars} 顆星"),
            ("做人", Grade(trust / 85f), $"主管信任 {trust}"),
            ("不欠債", Grade(1 - debt / 8f), $"技術債 {debt}"),
            ("摸魚學", Grade((memes - caught * 2) / 6f), $"看了 {memes} 則梗，被抓 {caught} 次"),
            ("回訊息", Grade(answered + ignored == 0 ? 0.5f : (float)answered / (answered + ignored)), $"回了 {answered} 則，已讀不回 {ignored} 則"),
            ("修印表機", printerStars < 0 ? "缺考" : Grade(printerStars / 3f), printerStars < 0 ? "印表機今天請假" : printerStars == 0 ? "印表機獲勝" : "必修，雖然系上沒開"),
        };
        Font f = DayManager.UiFont;
        Vector2 top = new Vector2(0, 1);
        Color grey = new Color(0.35f, 0.35f, 0.38f), red = new Color32(0xc8, 0x35, 0x35, 255);
        RectTransform page = Ui.Rect("Report", ui.transform, new Color32(0xfb, 0xf8, 0xef, 255), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1180, 760));
        Ui.Label(page, "工程師的一天　試用期成績單", 30, grey, top, new Vector2(60, -34), new Vector2(700, 44), f, TextAnchor.MiddleLeft);
        Text big = Ui.Label(page, rank, 76, Ink, top, new Vector2(60, -84), new Vector2(1060, 100), DayManager.TitleFont, TextAnchor.MiddleLeft);
        FitText(big, 76, 40);
        Ui.Label(page, why, 30, red, top, new Vector2(60, -188), new Vector2(1060, 44), f, TextAnchor.MiddleLeft);
        for (int i = 0; i < rows.Length; i++)
        {
            float y = -256 - i * 64;
            Ui.Rect("Rule", page, new Color(0, 0, 0, 0.15f), top, new Vector2(60, y), new Vector2(1060, 2));
            Ui.Label(page, rows[i].name, 30, Ink, top, new Vector2(60, y - 8), new Vector2(220, 50), f, TextAnchor.MiddleLeft);
            Ui.Label(page, rows[i].grade, 38, rows[i].grade == "F" ? red : Ink, top, new Vector2(290, y - 8), new Vector2(120, 50), DayManager.TitleFont, TextAnchor.MiddleLeft);
            Ui.Label(page, rows[i].note, 26, grey, top, new Vector2(430, y - 8), new Vector2(690, 50), f, TextAnchor.MiddleLeft);
        }
        Ui.Label(page, PlayTime, 24, grey, top, new Vector2(60, -672), new Vector2(560, 50), f, TextAnchor.MiddleLeft);
        bool go = false;
        Ui.Button(page, "結局收集", Gold, Ink, new Vector2(410, -318), new Vector2(300, 70), f, () => go = true);
        Reading = rank + why;
        WaitingContinue = true;
        while (!go && WaitingContinue) yield return null;
        WaitingContinue = false;
        Destroy(page.gameObject);
        yield return GalleryThenRestart();
    }
}
