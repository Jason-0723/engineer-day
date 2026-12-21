using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 審查文件（釣魚信）：信一封一封送到你桌上，對照右邊的「公司規定」，蓋章放行或退回
public class InspectGame : MonitorGame
{
    public override string Title => "收信審查站";
    public override string HowTo => "你是今天的信件審查員。\n每封信都要對照右邊的「公司規定」：全部符合就蓋「放行」，有任何一點不對就蓋「退回」。\n小心！詐騙信常常只差一個字。";
    public override string Controls => "滑鼠左鍵　按「放行」或「退回」蓋章";

    struct Mail { public string from, subject, body, link; public bool fake; public string why; }
    Mail cur;
    RectTransform paper;
    int need, done, right;
    float stampUntil;

    static readonly string[] Senders = { "人資部 hr", "財務部 finance", "老闆 joe", "IT 部門 it", "福委會 fun", "行銷部 mkt" };
    static readonly (string subject, string body, string path)[] Topics =
    {
        ("年終獎金發放通知", "今年年終獎金已入帳，請點連結查看明細。", "bonus"),
        ("尾牙抽獎名單出爐", "恭喜你抽中 iPhone！請在下週前點連結登記。", "party"),
        ("系統維護公告", "本週六凌晨系統維護，請先把檔案存好。", "notice"),
        ("新版請假規定", "請假改用新系統，請點連結看說明。", "leave"),
        ("團購雞排開團", "福委會團購雞排，今天下午三點前登記。", "food"),
        ("資安教育訓練", "本月資安課程已開放報名。", "class"),
    };
    // 每一種詐騙手法：改寄件人、改連結、要密碼、要匯款
    static readonly (string kind, string why)[] Tricks =
    {
        ("from", "寄件人的網域不是 rocket.com.tw"),
        ("link", "連結不是公司的網址"),
        ("pwd", "公司不會寫信要你的密碼"),
        ("pay", "公司不會寫信叫你匯款或買點數卡"),
    };
    static readonly string[] FakeDomains = { "r0cket.com.tw", "rocket-com.tw", "rocket.com.tw.xyz", "rockett.com.tw", "rocket.co" };

    protected override void Setup()
    {
        need = 8 + difficulty;
        done = right = 0;
        Box(new Color(0.24f, 0.2f, 0.17f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        RectTransform rules = Box(new Color(0.98f, 0.93f, 0.7f), new Vector2(320, 40), new Vector2(240, 300));
        Label("公司規定", 22, Ink, new Vector2(0, 125), new Vector2(220, 36), rules);
        Label("① 寄件人要是\n　 @rocket.com.tw\n② 連結要是\n　 rocket.com.tw/…\n③ 不會跟你要密碼\n④ 不會叫你匯款", 17, Ink, new Vector2(0, -20), new Vector2(220, 240), rules, TextAnchor.UpperLeft);
        Btn("放行", Green, Color.white, new Vector2(220, -160), new Vector2(150, 60), () => Stamp(false));
        Btn("退回", Red, Color.white, new Vector2(400, -160), new Vector2(150, 60), () => Stamp(true));
        Next();
    }

    protected override string Goal() => $"審查 {done} / {need} 封　判對 {right} 封";

    void Next()
    {
        if (!Running) return;
        var t = Topics[Random.Range(0, Topics.Length)];
        cur = new Mail
        {
            from = $"{Senders[Random.Range(0, Senders.Length)]}@rocket.com.tw",
            subject = t.subject, body = t.body,
            link = $"https://rocket.com.tw/{t.path}",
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
            if (kind == "pay") cur.body += "\n請先匯 500 元手續費，或去超商買點數卡拍照給我。";
        }
        if (paper) Destroy(paper.gameObject);
        paper = Box(Paper, new Vector2(-150, 30), new Vector2(560, 300));
        paper.localRotation = Quaternion.Euler(0, 0, Random.Range(-2f, 2f));
        Label($"寄件人：{cur.from}\n主旨：{cur.subject}", 19, Ink, new Vector2(0, 100), new Vector2(520, 70), paper, TextAnchor.UpperLeft);
        Box(new Color(0, 0, 0, 0.2f), new Vector2(0, 60), new Vector2(520, 2), paper);
        Label(cur.body, 19, Ink, new Vector2(0, -25), new Vector2(520, 150), paper, TextAnchor.UpperLeft);
        Label(cur.link, 18, Blue, new Vector2(0, -122), new Vector2(520, 36), paper, TextAnchor.MiddleLeft);
    }

    protected override void Tick() { }

    void Stamp(bool reject)
    {
        if (!Running || Time.time < stampUntil) return;
        bool ok = reject == cur.fake;
        done++;
        if (ok) right++; else Oops();
        RectTransform s = Box(new Color(0, 0, 0, 0), new Vector2(150, -40), new Vector2(200, 80), paper);
        s.localRotation = Quaternion.Euler(0, 0, -15);
        Label(reject ? "退 回" : "放 行", 40, reject ? Red : Green, Vector2.zero, new Vector2(200, 80), s);
        if (!ok) Label(cur.fake ? $"這封是詐騙：{cur.why}！" : "這封是真的，被你退回了⋯⋯", 18, Red, new Vector2(0, 155), new Vector2(540, 30), paper);
        stampUntil = Time.time + (ok ? 0.5f : 1.6f);
        if (done >= need) { Invoke(nameof(End), ok ? 0.5f : 1.6f); return; }
        Invoke(nameof(Next), ok ? 0.5f : 1.6f);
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
