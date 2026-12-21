using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 詐騙園區支線（闖關版，反詐教育）：試用期沒過 → 回家路上手機跳出「海外高薪」廣告 → 點進去就被帶到園區
// 同一間辦公室變成慘綠色、窗戶加鐵欄，主管的模型變成「幹部」；你在螢幕上寫的「客服系統」一段一段露出真相
// 最後選擇偷偷求救或照做，警察攻堅，結尾放 165 反詐騙專線
// 程式碼內容沿用舊版 ScamRoute（只寫到「顯示假數字」「擋住提領」這種概念，不寫任何真的能用的詐騙流程）
public partial class CampaignDirector
{
    bool scamMode;   // 詐騙支線中：主管的名字變成「幹部」、名牌藏起來

    // ───── 廣告：在字幕列選要不要應徵 ─────
    IEnumerator JobAd(Action<bool> applied)
    {
        yield return Fade(1);
        foreach (Animator a in new[] { boss, lewis, suzie, martha }) a.gameObject.SetActive(false);   // 大家都走了，只剩你和紙箱
        yield return Fade(0);
        Now = Phase.Talk;
        sfx.PlayOneShot(ProceduralAudio.Ding());
        // 廣告放在畫面中間偏左上，右下角的選項才點得到
        RectTransform ad = Ui.Rect("Job Ad", ui.transform, new Color32(0xff, 0xd2, 0x3f, 250), new Vector2(0.5f, 0.5f), new Vector2(-200, 180), new Vector2(980, 500));
        ad.GetComponent<Image>().raycastTarget = false;
        Font f = DayManager.UiFont;
        Color navy = new Color32(0x0f, 0x3d, 0x6e, 255), red = new Color32(0xc2, 0x1f, 0x1f, 255);
        Vector2 mid = new Vector2(0.5f, 0.5f);
        Ui.Label(ad, "廣告", 20, new Color32(0x55, 0x55, 0x55, 255), new Vector2(0, 1), new Vector2(18, -12), new Vector2(200, 30), f, TextAnchor.UpperLeft);
        Ui.Label(ad, "海外頂尖科技園區・急徵工程師", 38, navy, mid, new Vector2(0, 170), new Vector2(940, 56), DayManager.TitleFont, TextAnchor.MiddleCenter);
        Ui.Label(ad, "年薪 300 萬", 96, red, mid, new Vector2(0, 55), new Vector2(940, 130), f, TextAnchor.MiddleCenter);
        Ui.Label(ad, "免經驗　不加班　包機票　包住宿\n被開除也沒關係，我們只看潛力！", 30, new Color32(0x1f, 0x20, 0x1d, 255), mid, new Vector2(0, -95), new Vector2(940, 100), f, TextAnchor.MiddleCenter);
        Ui.Label(ad, "名額只剩 3 位", 26, red, mid, new Vector2(0, -200), new Vector2(940, 40), f, TextAnchor.MiddleCenter);

        yield return Line("你", "（下班回家的路上，手機跳出一則廣告。）");
        if (flags.Contains("scam_aware")) yield return Line("你", "（你想起週三主管說過：高薪、免經驗、要你出國的工作，十個有九個是詐騙。）");
        Choice c = null;
        yield return Choose(new[]
        {
            new Choice { text = "立即應徵！反正我也被開除了。", flag = "applied_scam" },
            new Choice { text = "免經驗、年薪 300 萬？這一定是詐騙。" },
        }, x => c = x);
        Destroy(ad.gameObject);
        bar.SetActive(false);
        applied(c.flag == "applied_scam");
    }

    // ───── 被帶到園區 ─────
    IEnumerator ScamBranch()
    {
        // 黑幕：飛機、護照、鐵門
        RectTransform black = Ui.Rect("Black", ui.transform, Color.black, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 3000));
        Text t = Ui.Label(black, "", 40, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 300), DayManager.UiFont, TextAnchor.MiddleCenter);
        sfx.PlayOneShot(ProceduralAudio.Rumble());
        foreach (string line in new[] { "飛機起飛了。", "落地後，接你的人收走了你的護照。", "鐵門在你身後關上。" })
        {
            t.text = line;
            yield return new WaitForSeconds(1.8f);
        }
        sfx.PlayOneShot(ProceduralAudio.Thud());

        // 同一間辦公室：同事都不見了，主管的模型當「幹部」
        scamMode = true;
        SitAtDesk();
        foreach (Animator a in new[] { lewis, suzie, martha }) a.gameObject.SetActive(false);
        office.Compound();
        Destroy(black.gameObject);
        Now = Phase.Talk;

        yield return Line("你", "（辦公室跟以前很像，只是窗戶多了鐵欄，門口有人拿著電擊棒。你的編號是 9527。）");
        yield return Says("boss", "歡迎加入！你的工作是寫「客服系統」。業績好，就能早點回家。", "Talk");
        yield return ShowCode("BalancePage.cs", ScamRoute.Stage1);
        yield return Line("你", "（等一下⋯⋯畫面上的「餘額」，是把真正存進來的錢乘以 8.5 倍？這是假數字。）");

        yield return Says("boss", "不錯嘛。客人一直按「提領」，你去把那個按鈕「修好」。", "Talk");
        yield return ShowCode("WithdrawButton.cs", ScamRoute.Stage2);
        yield return Line("你", "（不管誰按提領，錢都出不去，還要人家再匯保證金⋯⋯這根本不是客服系統。）");

        yield return Line("後台", "一個新帳號：台灣的大學生，正準備把下學期的學費匯進來。");
        yield return Line("你", "（他的大頭照，跟你學弟長得有點像。幹部在你身後走來走去。）");
        Choice c = null;
        yield return Choose(new[]
        {
            new Choice { text = "趁幹部轉身，偷偷跳出警告，再把園區位置藏進記錄檔送出去。", flag = "helped" },
            new Choice { text = "照幹部說的，繼續改。" },
        }, x => c = x);
        bool helped = c.flag == "helped";
        if (helped)
        {
            yield return Line("你", "（手在發抖，但你知道要寫什麼。）");
            yield return ShowCode("（幹部看不到的地方）", ScamRoute.Stage3);
        }

        // 警察攻堅：紅藍警燈
        bar.SetActive(false);
        Cut(deskCam, null);
        sfx.PlayOneShot(ProceduralAudio.Siren());
        office.PoliceLights = true;
        yield return new WaitForSeconds(1.5f);
        yield return Line("警察", "警察！全部趴下！不准動！");
        office.PoliceLights = false;
        bar.SetActive(false);

        string title = helped ? "結局：被救回來的人" : "結局：共犯";
        string body = helped
            ? "你留下的警告，讓那位大學生沒有匯款；你送出去的位置，讓警方找到了這裡。\n你以人口販運受害者的身分，被送回台灣。"
            : "你以詐欺共犯的身分被上銬帶走。\n你寫的每一行程式，都成了起訴書上的證據。技術無罪，但寫黑心程式會坐牢。";
        body += "\n\n世界上沒有「免經驗、高薪、包機票」的海外工程師職缺。\n看到可疑的海外徵才或投資網站，請撥 165 反詐騙諮詢專線。";
        EndWith(title, body);
    }

    // 螢幕上自動打出一段程式：不用玩家打字，看著它一行一行出現
    IEnumerator ShowCode(string file, string code)
    {
        Now = Phase.Game;
        bar.SetActive(false);
        Cut(gameCam, null);
        player.CrossFadeInFixedTime("Typing", 0.2f);
        RectTransform panel = Ui.Rect("Code", monitorArea, new Color(0.05f, 0.06f, 0.05f, 0.96f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 400));
        panel.GetComponent<Image>().raycastTarget = false;
        Text text = Ui.Label(panel, "", 18, new Color(0.6f, 1f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(870, 380), DayManager.UiFont, TextAnchor.UpperLeft);
        text.resizeTextForBestFit = true; text.resizeTextMinSize = 12; text.resizeTextMaxSize = 18;
        monitorStatus.text = file;
        for (int n = 0; n <= code.Length; n += 3)
        {
            text.text = code.Substring(0, n);
            yield return new WaitForSeconds(0.03f);
        }
        text.text = code;
        yield return new WaitForSeconds(0.8f);
        Now = Phase.Talk;
        yield return Line("你", "（你看著螢幕上剛打完的程式。）");
        Destroy(panel.gameObject);
        monitorStatus.text = "";
    }
}
