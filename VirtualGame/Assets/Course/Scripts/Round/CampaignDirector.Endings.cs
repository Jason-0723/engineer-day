using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 六個結局各自的一小段戲：黑幕換場 → 一個固定鏡頭 → 兩句話 → 結局卡片
public partial class CampaignDirector
{
    public const string FailInterview = "結局：面試沒過", Scapegoat = "結局：通過試用期，但⋯⋯", Promoted = "結局：轉正加薪", OnTime = "結局：準時下班的人", Survived = "結局：撐過第一週", Rescued = "結局：被救回來的人", Accomplice = "結局：共犯";
    static readonly Vector3 Hall = new Vector3(1.7f, 0, -1.2f);   // 辦公室中間的空地
    const float ShakeGap = 0.41f;   // 主管手臂短，兩人各離中間超過 0.41 公尺就握不到

    IEnumerator EndScene(string title)
    {
        Now = Phase.Card;   // 不是聊天也不是群組：名牌收起來
        bar.SetActive(false);
        yield return Fade(1);
        PhoneClose();
        switch (title)
        {
            case FailInterview:
            {
                Vector3 j = interviewSpot.position;
                Stand(boss, j, Vector3.back);
                Stand(lewis, j + new Vector3(1.5f, 0, -0.7f), Vector3.left);
                Stand(suzie, j + new Vector3(2.3f, 0, -0.7f), Vector3.left);
                Stand(martha, j + new Vector3(3.1f, 0, -0.7f), Vector3.left);
                Stand(player, j + new Vector3(0.2f, 0, -0.9f), Vector3.left);
                Shot(j + new Vector3(0.4f, 1.75f, -5.2f), j + new Vector3(0.4f, 1.0f, 0), 50);
                yield return Fade(0);
                StartCoroutine(Stroll(Vector3.left, 2.6f));
                boss.CrossFadeInFixedTime("Talk", 0.25f);
                yield return Line("面試官 Joe", "下一位！");
                Emote(lewis, Mood.Sweat); Emote(suzie, Mood.Silent); Emote(player, Mood.Silent);
                yield return Line("你", "（後面還排了 47 個人，每份履歷都寫著「精通 Office」。）");
                break;
            }
            case Scapegoat:
                Stand(boss, Hall + Vector3.right * ShakeGap, Vector3.left);
                Stand(player, Hall + Vector3.left * ShakeGap, Vector3.right);
                Shot(Hall + new Vector3(0, 1.5f, -2.3f), Hall + Vector3.up * 1.25f, 42);
                yield return Fade(0);
                Handshake.Begin(player, boss).Hold = 4.8f;
                Emote(boss, Mood.Happy);
                yield return Line("主管 Joe", "恭喜通過！你的簽名真好看，以後出事都找你簽。");
                Emote(player, Mood.Sweat);
                yield return Line("你", "（第一次有人握手握這麼緊，像怕我跑掉。）");
                break;
            case Promoted:
                Stand(boss, Hall + Vector3.right * ShakeGap, Vector3.left);
                Stand(player, Hall + Vector3.left * ShakeGap, Vector3.right);
                Stand(lewis, Hall + new Vector3(-1.3f, 0, 1.0f), Vector3.back);
                Stand(suzie, Hall + new Vector3(0, 0, 1.2f), Vector3.back);
                Stand(martha, Hall + new Vector3(1.3f, 0, 1.0f), Vector3.back);
                Shot(Hall + new Vector3(0, 1.6f, -3.1f), Hall + Vector3.up * 1.2f, 46);
                office.Confetti(Hall);
                yield return Fade(0);
                Handshake.Begin(player, boss).Hold = 4.8f;
                foreach (Animator a in new[] { boss, lewis, suzie, martha }) Emote(a, Mood.Happy);
                yield return Line("主管 Joe", "恭喜轉正！這個月開始，加薪 500 元！");
                Emote(player, Mood.Surprise);
                yield return Line("設計師 小美", "哇，可以多喝 8 杯珍奶耶！");
                break;
            case OnTime:
                office.RainStopped = true;
                boss.gameObject.SetActive(false);
                Stand(lewis, new Vector3(-2.6f, 0, -4.0f), Vector3.right);
                Stand(suzie, new Vector3(-1.4f, 0, -4.9f), Vector3.right);
                Stand(martha, new Vector3(-2.5f, 0, -2.9f), Vector3.right);
                Stand(player, new Vector3(-0.8f, 0, -3.3f), Vector3.right);
                Shot(new Vector3(4.6f, 1.6f, -5.0f), new Vector3(0, 1.1f, -3.0f), 46);
                yield return Fade(0);
                StartCoroutine(Stroll(Vector3.right, 2.4f, 0.8f));
                Emote(player, Mood.Happy); Emote(lewis, Mood.Surprise); Emote(martha, Mood.Surprise);
                yield return Line("設計師 小美", "等等，現在才 18:00 欸⋯⋯就這樣走了？");
                Emote(suzie, Mood.Question); Emote(lewis, Mood.Silent);
                yield return Line("學長 阿傑", "我進公司三年，第一次看到有人準時下班。");
                break;
            case Survived:
                SitAtDesk();
                boss.gameObject.SetActive(false);
                foreach (Animator a in new[] { lewis, suzie, martha }) a.gameObject.SetActive(false);
                office.Night(true);
                Cut(deskFace, player.GetBoneTransform(HumanBodyBones.Head));
                SnapCamera();
                yield return Fade(0);
                Emote(player, Mood.Silent);
                yield return Line("你", "（全公司只剩我的檯燈還亮著。不過，我撐過來了！）");
                PhoneOpen("主管 Joe", "23:47");
                SnapCamera();
                yield return PhoneSay("主管 Joe", "在嗎？下週一早上 8 點開會。");
                break;
            default:   // 試用期沒過：抱著紙箱離開
                Stand(player, Hall + Vector3.left * 0.3f, Vector3.back);
                Stand(boss, Hall + new Vector3(0.9f, 0, 0.5f), new Vector3(-1, 0, -0.8f));
                Stand(lewis, Hall + new Vector3(-1.9f, 0, 1.1f), new Vector3(1, 0, -1.2f));
                Stand(suzie, Hall + new Vector3(-1.1f, 0, 1.4f), Vector3.back);
                Stand(martha, Hall + new Vector3(1.8f, 0, 1.3f), new Vector3(-1, 0, -1.2f));
                office.MovingBox(Hall + new Vector3(-0.3f, 0, -0.55f));
                Shot(Hall + new Vector3(0, 1.9f, -3.9f), Hall + Vector3.up * 0.55f, 50);   // 鏡頭低一點：腳邊的紙箱要在字幕列上面
                yield return Fade(0);
                boss.CrossFadeInFixedTime("Shake", 0.25f);
                Emote(suzie, Mood.Sweat); Emote(player, Mood.Silent);
                yield return Line("主管 Joe", "識別證留下，馬克杯可以帶走。");
                Emote(player, Mood.Sweat);
                yield return Line("你", "（三天的上班生活，剛好裝滿一個紙箱。）");
                break;
        }
        bar.SetActive(false);
    }

    // 站到定點、面向某個方向；同事平常是坐著打字，要借主管的站姿
    void Stand(Animator a, Vector3 pos, Vector3 face)
    {
        a.gameObject.SetActive(true);
        if (a != player) a.runtimeAnimatorController = boss.runtimeAnimatorController;
        a.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(face));
        a.CrossFadeInFixedTime("Idle", 0f);
    }

    void Shot(Vector3 pos, Vector3 look, float fov)
    {
        twoShot.transform.position = pos;
        twoShot.transform.LookAt(look);
        twoShot.Lens.FieldOfView = fov;
        Cut(twoShot, null);
        SnapCamera();
    }

    IEnumerator Stroll(Vector3 dir, float meters, float speed = 0.9f)
    {
        player.transform.rotation = Quaternion.LookRotation(dir);
        player.CrossFadeInFixedTime("Walk", 0.2f);
        player.speed = speed / WalkSpeed + 0.2f;
        for (float m = 0; m < meters; m += speed * Time.deltaTime)
        {
            player.transform.position += dir * speed * Time.deltaTime;
            yield return null;
        }
        player.speed = 1;
        player.CrossFadeInFixedTime("Idle", 0.3f);
    }

    // ───── 給測試和錄影用：不用玩整場，直接走到第 n 個結局（走的是同一段結局程式） ─────
    public static int PreviewEnding;   // 0 ＝ 正常玩
    public static readonly (string title, string how, int trust, int stars, string flag)[] Endings =
    {
        (FailInterview, "面試拿到的星星沒有超過一半", 50, 1, null),
        (Scapegoat, "週五答應主管，幫他在漏洞報告上簽名", 60, 2, "scapegoat"),
        (Promoted, "主管信任 75 以上，而且拿到七成二以上的星星", 80, 3, null),
        (OnTime, "不替主管背鍋，主管信任 60 以上，但沒達到加薪標準", 65, 2, "whistle"),
        (Survived, "主管信任 45 以上，但還不到加薪的標準", 50, 2, null),
        (FailTitle, "主管信任掉到 45 以下", 30, 1, null),
    };

    // ───── 結局收集：記住解過哪幾個，下次可以往下一個解（2026-12-22 試玩） ─────
    public const string EndingsKey = "endings_seen";   // 跟進度分開存，重新開始也不會消失；第 n 個位元＝第 n 個結局
    static readonly string[] HiddenEndings = { Rescued, Accomplice };   // 隱藏支線，接在六個主結局後面
    static bool galleryShown;   // 剛在結尾看過圖鑑，重新載入後就不再跳一次

    public static bool EndingSeen(int i) => (PlayerPrefs.GetInt(EndingsKey) >> i & 1) == 1;
    // 還沒解過的第一個主結局；六個都解完是 -1
    public static int NextEnding(int seen) { for (int i = 0; i < Endings.Length; i++) if ((seen >> i & 1) == 0) return i; return -1; }

    static void Unlock(string title)
    {
        int i = Array.FindIndex(Endings, e => e.title == title);
        if (i < 0) i = Endings.Length + Array.IndexOf(HiddenEndings, title);
        PlayerPrefs.SetInt(EndingsKey, PlayerPrefs.GetInt(EndingsKey) | 1 << i);
        PlayerPrefs.Save();
    }

    IEnumerator Gallery(string button)
    {
        int seen = PlayerPrefs.GetInt(EndingsKey), next = NextEnding(seen), count = 0, hidden = 0;
        for (int i = 0; i < Endings.Length; i++) if (EndingSeen(i)) count++;
        for (int i = 0; i < HiddenEndings.Length; i++) if (EndingSeen(Endings.Length + i)) hidden++;
        Font f = DayManager.UiFont;
        Vector2 top = new Vector2(0, 1);
        Color grey = new Color(0.35f, 0.35f, 0.38f), red = new Color32(0xc8, 0x35, 0x35, 255);
        RectTransform page = Ui.Rect("Gallery", ui.transform, new Color32(0xfb, 0xf8, 0xef, 255), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1180, 760));
        Ui.Label(page, $"結局收集　{count} / {Endings.Length}", 50, Ink, top, new Vector2(60, -30), new Vector2(1060, 76), DayManager.TitleFont, TextAnchor.MiddleLeft);
        for (int i = 0; i < Endings.Length; i++)
        {
            float y = -120 - i * 80;
            bool got = EndingSeen(i), target = i == next, now = Endings[i].title == Ending;
            if (target) Ui.Rect("Target", page, new Color(1f, 0.85f, 0.35f, 0.45f), top, new Vector2(40, y), new Vector2(1100, 78));
            Ui.Rect("Rule", page, new Color(0, 0, 0, 0.15f), top, new Vector2(60, y), new Vector2(1060, 2));
            Ui.Label(page, $"{i + 1}　{(got ? Endings[i].title.Substring(3) : "？？？")}", 30, got ? Ink : grey, top, new Vector2(60, y - 14), new Vector2(370, 50), f, TextAnchor.MiddleLeft);
            Ui.Label(page, got || target ? Endings[i].how : "還沒解到", 24, grey, top, new Vector2(430, y - 14), new Vector2(570, 50), f, TextAnchor.MiddleLeft);
            Ui.Label(page, now ? "這次" : got ? "已解" : target ? "下一個" : "", 26, target || now ? red : grey, top, new Vector2(1010, y - 14), new Vector2(110, 50), f, TextAnchor.MiddleRight);
        }
        Ui.Label(page, $"隱藏支線　{hidden} / {HiddenEndings.Length}" + (hidden < HiddenEndings.Length && EndingSeen(Endings.Length - 1) ? "　提示：試用期沒過的那晚，留意手機跳出的廣告" : ""), 24, grey, top, new Vector2(60, -612), new Vector2(1060, 40), f, TextAnchor.MiddleLeft);
        if (next < 0) Ui.Label(page, "六個結局全部解完了！", 30, red, top, new Vector2(60, -672), new Vector2(600, 50), f, TextAnchor.MiddleLeft);
        bool go = false;
        Ui.Button(page, button, Gold, Ink, new Vector2(410, -318), new Vector2(300, 70), f, () => go = true);
        Reading = "結局收集";
        WaitingContinue = true;
        while (!go && WaitingContinue) yield return null;
        WaitingContinue = false;
        Destroy(page.gameObject);
    }

    IEnumerator GalleryThenRestart()
    {
        yield return Gallery("再玩一次");
        galleryShown = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    IEnumerator Preview(int n)
    {
        var e = Endings[n - 1];
        foreach (Day d in data.days) foreach (Level lv in d.levels) stars[lv.id] = e.stars;
        trust = e.trust;
        if (e.flag != null) flags.Add(e.flag);
        if (n == 1) { SetInterview(true); boss.transform.SetPositionAndRotation(interviewSpot.position, interviewSpot.rotation); StandForInterview(); TalkShot(boss); SnapCamera(); }
        else office.Evening();
        yield return Card($"結局 {n} / {Endings.Length}", $"{e.title.Substring(3)}\n\n怎麼走到這裡：\n{e.how}", "看結局");
        if (n == 1) yield return InterviewEnd(data.days[0], _ => { });
        else yield return ShowEnding();
    }
}
