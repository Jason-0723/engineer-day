using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 修印表機：每個資工系學生都逃不掉。印表機顯示一句錯誤訊息，選一招對付它
// 連錯三次它就罷工；修好 5 個毛病就過關。每次抽到的毛病都不一樣
public class PrinterGame : MonitorGame
{
    public override string Title => "修印表機";
    public override string HowTo => "你是資工的，所以你會修印表機（大家都這樣想）。\n看螢幕上的錯誤訊息，對照右邊貼的「維修小抄」選一招。\n修好 5 個毛病就過關；選錯 3 次印表機就罷工。";
    public override string Controls => "滑鼠左鍵　選一招（看右上角的維修小抄）";

    const int Need = 5;
    static readonly string[] Tools = { "重開機", "拔插頭再插", "拍它一下", "換紙", "好好跟它講" };
    // 維修小抄：每一招治哪一類毛病。以前只能亂猜（2026-12-21 試玩：讓玩家摸不著頭緒）
    static readonly string[] Hints = { "卡住不動、等很久、說它離線", "連電源鍵都沒反應", "卡紙、有東西卡住、關不緊", "跟紙有關的怪事", "它在鬧脾氣、故意刁難你" };
    // 訊息、正確的招（Tools 的編號）、修好之後印出來的東西
    static readonly (string text, int tool, string done)[] Faults =
    {
        ("錯誤 0x000：已經開機 847 天", 0, "重開機治百病。這句話可以裱起來。"),
        ("請稍候⋯⋯（從上週三開始）", 0, "它終於不用稍候了。"),
        ("印表機離線。可是它明明在你面前", 0, "它回來上線了，還裝作沒事。"),
        ("按什麼都沒反應，連電源鍵都不理你", 1, "沒有電，再聰明也沒用。"),
        ("電源鍵按了沒用，燈還一直亮著", 1, "插頭：最原始的重新啟動。"),
        ("發出喀喀喀的聲音，紙卡在一半", 2, "力道剛好。這是專業。"),
        ("齒輪空轉，好像有東西卡住了", 2, "掉出一支迴紋針，和 2019 年的公文。"),
        ("蓋子關不緊，燈號說它開著", 2, "啪！關起來了。"),
        ("紙匣是空的，但它說「墨水不足」", 3, "原來它分不清紙和墨水。"),
        ("PC LOAD LETTER（誰看得懂？）", 3, "翻譯：請放紙。"),
        ("印出來全是便當訂購單的背面", 3, "誰把回收紙放進來的？"),
        ("青色墨水不足，所以拒印黑白文件", 4, "你稱讚它的黑色很有深度，它就印了。"),
        ("偵測到你在趕時間，自動變慢", 4, "你假裝不急，它就快了。"),
        ("只要主管站旁邊就正常", 4, "你說「主管等等會來」，它馬上好了。"),
    };

    readonly List<int> order = new List<int>();
    int at, fixedCount, anger;
    Text screen, paper, mood;
    RectTransform body;
    float shake;

    RectTransform note;
    // 給測試：印表機（含搖晃）右緣不能蓋到維修小抄（2026-12-21 試玩：小抄蓋住印表機的字）
    public bool NoteClear => body.anchoredPosition.x + body.sizeDelta.x / 2 < note.anchoredPosition.x - note.sizeDelta.x / 2;

    protected override void Setup()
    {
        order.Clear();
        for (int i = 0; i < Faults.Length; i++) order.Add(i);
        for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        at = fixedCount = anger = 0;
        shake = 0;

        // 印表機：機身、出紙口、紙、面板
        body = Box(new Color32(0xd9, 0xd6, 0xcc, 255), new Vector2(-150, 55), new Vector2(560, 190));
        Box(new Color32(0x3a, 0x3d, 0x44, 255), new Vector2(0, -78), new Vector2(620, 16), body);
        RectTransform lcd = Box(new Color32(0x1d, 0x33, 0x2b, 255), new Vector2(0, 30), new Vector2(520, 90), body);
        screen = Label("", 24, new Color32(0x9c, 0xf2, 0xb4, 255), Vector2.zero, new Vector2(500, 84), lcd);
        mood = Label("", 22, Ink, new Vector2(0, -42), new Vector2(520, 40), body);
        RectTransform sheet = Box(Color.white, new Vector2(-150, -78), new Vector2(540, 56));
        paper = Label("（出紙口空空的）", 20, Ink, Vector2.zero, new Vector2(530, 52), sheet);
        // 便利貼小抄
        note = Box(new Color32(0xff, 0xec, 0x8a, 255), new Vector2(300, 40), new Vector2(290, 250));
        note.localRotation = Quaternion.Euler(0, 0, 2);
        Label("維修小抄（前輩留的）", 19, Ink, new Vector2(0, 105), new Vector2(270, 28), note);
        for (int i = 0; i < Tools.Length; i++)
            Label($"<b>{Tools[i]}</b>：{Hints[i]}", 16, Ink, new Vector2(0, 66 - i * 42), new Vector2(272, 40), note, TextAnchor.MiddleLeft);
        for (int i = 0; i < Tools.Length; i++)
        {
            int k = i;
            Btn(Tools[i], Blue, Color.white, new Vector2((i - 2) * 176, -155), new Vector2(166, 62), () => Use(k)).GetComponentInChildren<Text>().fontSize = 26;
        }
        Show();
    }

    void Show()
    {
        screen.text = Faults[order[at % order.Count]].text;
        mood.text = "印表機的心情：" + (anger == 0 ? "還可以" : anger == 1 ? "不太爽" : "快爆炸了");
        mood.color = anger == 0 ? Ink : Red;
    }

    void Use(int tool)
    {
        if (!Running) return;
        var f = Faults[order[at % order.Count]];
        if (tool == f.tool)
        {
            fixedCount++;
            at++;
            paper.text = f.done;
            if (fixedCount >= Need) { Finish(anger == 0 ? 3 : anger == 1 ? 2 : 1, "修好了！從今天起，全公司的印表機都歸你管。"); return; }
        }
        else
        {
            anger++;
            shake = 0.5f;
            paper.text = $"「{Tools[tool]}」沒用！這種毛病要「{Tools[f.tool]}」";
            at++;   // 換下一個毛病，不用一直猜同一題
            Oops();
            if (anger >= 3) { Finish(0, "印表機罷工了。大家決定用手抄。"); return; }
        }
        Show();
    }

    protected override string Goal() => $"修好 {fixedCount} / {Need}";

    protected override void Tick()
    {
        shake = Mathf.Max(0, shake - Time.deltaTime);
        body.anchoredPosition = new Vector2(-150 + Mathf.Sin(Now * 70) * shake * 24, 55);   // 印表機在左半邊，右邊留給小抄
    }

    protected override void TimeUp() => Finish(fixedCount >= 4 ? 1 : 0, $"時間到，修好 {fixedCount} 個毛病。剩下的用踹的。");

    public override void AutoPlay() => Use(Faults[order[at % order.Count]].tool);
}
