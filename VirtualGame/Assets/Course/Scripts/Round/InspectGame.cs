using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 審查文件（釣魚信）：信一封一封送到你桌上，對照開始前看過的「公司規定」，蓋章放行或退回；忘記了可以按「看規定」
public class InspectGame : MonitorGame
{
    public override string Title => "收信審查站";
    public override string HowTo => "全部符合下面的公司規定就「放行」，有一點不對就「退回」：\n" + Rules + "\n語氣很急不一定是詐騙，看規定就好。慢慢看，時間很夠。";
    public override string Controls => "滑鼠左鍵　按「放行」或「退回」蓋章\n忘記規定　按「看規定」，隨時可以再看";

    const string Rules = "① 寄件人是 @rocket.com.tw（一個字都不能差）\n② 連結是 rocket.com.tw/ 開頭\n③ 公司不會跟你要密碼\n④ 公司不會叫你匯款、買點數卡\n⑤ 附件不會是 .exe";

    struct Mail { public string from, subject, body, link, file; public bool fake; public string why; }
    Mail cur;
    RectTransform paper, rules;
    int need, done, right;
    bool stamped;
    public int Stamps => done;     // 給測試：蓋了幾次章
    public int Mails { get; private set; }   // 給測試：出現過幾封信（一封只能蓋一次章）   // 這一封已經蓋過章了：等下一封出現才能再蓋（2026-12-21 試玩：判對卻被判錯）

    static readonly string[] Senders = { "人資部 hr", "財務部 finance", "老闆 joe", "IT 部門 it", "福委會 fun", "行銷部 mkt" };
    static readonly (string subject, string body, string path)[] Topics =
    {
        ("年終獎金發放通知", "今年年終獎金已入帳，請點連結查看明細。", "bonus"),
        ("尾牙抽獎名單出爐", "恭喜你抽中 iPhone！請在下週前點連結登記。", "party"),
        ("系統維護公告", "本週六凌晨系統維護，請先把檔案存好。", "notice"),
        ("新版請假規定", "請假改用新系統，請點連結看說明。", "leave"),
        ("團購雞排開團", "福委會團購雞排，今天下午三點前登記。", "food"),
        ("資安教育訓練", "本月資安課程已開放報名。", "class"),
        // 看起來很可疑、其實是真的：語氣急不代表是詐騙
        ("【緊急】今天一定要看！！", "冷氣今天下午送修，辦公室會很熱，請大家多喝水。", "aircon"),
        ("你被選中了", "你被選中擔任本週倒垃圾小組長，恭喜。", "trash"),
        ("會議室改名", "三樓會議室改名叫「沒有人想開會」，預約方式不變。", "room"),
        ("加薪通知", "本次調薪 0.3%，詳情請看公告。", "salary"),
    };
    // 每一種詐騙手法：改寄件人、改連結、要密碼、要匯款、夾帶程式
    static readonly (string kind, string why)[] Tricks =
    {
        ("from", "寄件人的網域不是 rocket.com.tw"),
        ("link", "連結不是公司的網址"),
        ("pwd", "公司不會寫信要你的密碼"),
        ("pay", "公司不會寫信叫你匯款或買點數卡"),
        ("exe", "附件是 .exe，點下去電腦就中毒了"),
    };
    static readonly string[] FakeDomains = { "r0cket.com.tw", "rocket-com.tw", "rocket.com.tw.xyz", "rockett.com.tw", "rocket.co", "rocket.com.tvv", "rocket.corn.tw", "rocet.com.tw" };

    protected override void Setup()
    {
        need = 5 + difficulty / 2;   // 一封至少留 15 秒看
        done = right = 0; Mails = 0;
        stamped = false;
        CancelInvoke();
        Box(new Color(0.24f, 0.2f, 0.17f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        Btn("看規定", Gold, Ink, new Vector2(-330, -165), new Vector2(170, 56), ToggleRules);
        Btn("放行", Green, Color.white, new Vector2(140, -165), new Vector2(180, 56), () => Stamp(false));
        Btn("退回", Red, Color.white, new Vector2(340, -165), new Vector2(180, 56), () => Stamp(true));
        Next();
    }

    protected override string Goal() => $"審查 {done} / {need} 封　判對 {right} 封";

    void ToggleRules()
    {
        if (rules) { Destroy(rules.gameObject); rules = null; return; }
        rules = Box(new Color(0.98f, 0.93f, 0.7f), new Vector2(0, 30), new Vector2(840, 310));
        Label("公司規定（再按一次「看規定」關掉）", 24, Ink, new Vector2(0, 125), new Vector2(800, 40), rules);
        Label(Rules, 24, Ink, new Vector2(0, -25), new Vector2(780, 240), rules, TextAnchor.UpperLeft);
    }

    void Next()
    {
        if (!Running) return;
        var t = Topics[Random.Range(0, Topics.Length)];
        cur = new Mail
        {
            from = $"{Senders[Random.Range(0, Senders.Length)]}@rocket.com.tw",
            subject = t.subject, body = t.body,
            link = $"https://rocket.com.tw/{t.path}",
            file = Random.value < 0.4f ? "說明.pdf" : null,
            fake = Random.value < 0.55f,
        };
        if (cur.fake)
        {
            var (kind, why) = Tricks[Random.Range(0, Mathf.Min(Tricks.Length, 2 + difficulty))];
            cur.why = why;
            string fd = FakeDomains[Random.Range(0, FakeDomains.Length)];
            if (kind == "from") cur.from = cur.from.Replace("rocket.com.tw", fd);
            if (kind == "link") cur.link = $"https://{fd}/{t.path}";
            if (kind == "pwd") cur.body += "\n為了確認身分，請直接回信告訴我們你的密碼。";
            if (kind == "exe") cur.file = "獎金明細.pdf.exe";
            if (kind == "pay") cur.body += "\n請先匯 500 元手續費，或去超商買點數卡拍照給我。";
        }
        stamped = false;
        Mails++;
        if (paper) Destroy(paper.gameObject);
        paper = Box(Paper, new Vector2(0, 32), new Vector2(800, 310));
        if (rules) rules.SetAsLastSibling();
        paper.localRotation = Quaternion.Euler(0, 0, Random.Range(-1f, 1f));
        Label($"寄件人：{cur.from}\n主旨：{cur.subject}", 24, Ink, new Vector2(0, 105), new Vector2(750, 80), paper, TextAnchor.UpperLeft);
        Box(new Color(0, 0, 0, 0.2f), new Vector2(0, 60), new Vector2(750, 2), paper);
        Label(cur.body + (cur.file == null ? "" : $"\n附件：{cur.file}"), 24, Ink, new Vector2(0, -28), new Vector2(750, 160), paper, TextAnchor.UpperLeft);
        Label(cur.link, 23, Blue, new Vector2(0, -128), new Vector2(750, 40), paper, TextAnchor.MiddleLeft);
    }

    protected override void Tick() { }

    void Stamp(bool reject)
    {
        if (!Running || stamped) return;
        stamped = true;
        bool ok = reject == cur.fake;
        done++;
        if (ok) right++; else Oops();
        RectTransform s = Box(new Color(0, 0, 0, 0), new Vector2(260, -40), new Vector2(200, 80), paper);
        s.localRotation = Quaternion.Euler(0, 0, -15);
        Label(reject ? "退 回" : "放 行", 40, reject ? Red : Green, Vector2.zero, new Vector2(200, 80), s);
        if (!ok) Label(cur.fake ? $"這封是詐騙：{cur.why}！" : "這封是真的，被你退回了⋯⋯", 22, Red, new Vector2(0, -78), new Vector2(750, 36), paper);
        if (done >= need) { Invoke(nameof(End), ok ? 0.7f : 3f); return; }
        Invoke(nameof(Next), ok ? 0.7f : 3f);
    }

    void End()
    {
        if (!Running) return;
        float r = (float)right / need;
        Finish(r >= 0.95f ? 3 : r >= 0.75f ? 2 : r >= 0.5f ? 1 : 0, $"審查了 {done} 封，判對 {right} 封");
    }

    protected override void TimeUp()
    {
        float r = (float)right / need;
        Finish(r >= 0.95f ? 3 : r >= 0.75f ? 2 : r >= 0.5f ? 1 : 0, $"時間到！審查了 {done} / {need} 封，判對 {right} 封");
    }

    public override void AutoPlay() => Stamp(cur.fake);
}
