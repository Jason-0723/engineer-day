using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 電腦上的聊天視窗：上班時的「工作群組」、下班後主管、家人、朋友傳的訊息，都顯示在你桌上的螢幕裡
// 鏡頭固定看著螢幕（跟玩小遊戲同一個鏡頭），不會在人之間切來切去
// 訊息太多會自動往上捲；對方回覆前會先跳「輸入中⋯」
public partial class CampaignDirector
{
    const float PhoneW = 940, PhoneH = 540, PhoneBodyH = 460, BubbleW = 560;
    RectTransform phone, phoneContent;
    Text phoneHead;
    float phoneY;   // 下一個泡泡要放的位置（從聊天室最上面往下算）
    readonly List<RectTransform> bubbles = new List<RectTransform>();

    // 打開聊天視窗（已經開著就換聊天室：換抬頭、清掉舊訊息）
    void PhoneOpen(string from, string time)
    {
        sfx.PlayOneShot(ProceduralAudio.Ding());
        Cut(gameCam, null);
        if (!phone)
        {
            // 蓋滿整個螢幕（小遊戲區的上一層），聊完就拿掉
            phone = Ui.Rect("Chat", monitorArea.parent, new Color(0.08f, 0.08f, 0.1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PhoneW, PhoneH));
            phone.SetAsLastSibling();
            phone.GetComponent<Image>().raycastTarget = false;
            phoneHead = Ui.Label(phone, "", 30, Gold, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(PhoneW - 30, 36), DayManager.UiFont, TextAnchor.UpperCenter);
            Ui.Rect("Line", phone, new Color(1, 1, 1, 0.2f), new Vector2(0.5f, 1), new Vector2(0, -58), new Vector2(PhoneW - 20, 2)).GetComponent<Image>().raycastTarget = false;
            RectTransform body = Ui.Rect("Body", phone, new Color(0, 0, 0, 0), new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(PhoneW, PhoneBodyH));
            body.GetComponent<Image>().raycastTarget = false;
            body.gameObject.AddComponent<RectMask2D>();   // 捲上去的舊訊息切掉，不會跑出手機
            phoneContent = Ui.Rect("Content", body, new Color(0, 0, 0, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(PhoneW, 0));
            phoneContent.GetComponent<Image>().raycastTarget = false;
        }
        phoneHead.text = $"{from}　　{time}";
        foreach (RectTransform b in bubbles) Destroy(b.gameObject);
        bubbles.Clear();
        phoneY = 10;
        phoneContent.anchoredPosition = Vector2.zero;
    }

    void PhoneClose()
    {
        if (phone) Destroy(phone.gameObject);
        phone = null;
        bubbles.Clear();
    }

    RectTransform Bubble(string text, bool mine, string name = null)
    {
        if (name != null) text = $"<color=#F2B33D><size=22>{name}</size></color>\n{text}";   // 群組裡每則訊息標上是誰傳的
        RectTransform b = Ui.Rect("Bubble", phoneContent, mine ? new Color(0.36f, 0.72f, 0.4f) : new Color(1, 1, 1, 0.16f), new Vector2(mine ? 1 : 0, 1), new Vector2(mine ? -24 : 24, -phoneY), new Vector2(BubbleW, 100));
        b.GetComponent<Image>().raycastTarget = false;
        // 泡泡高度照字實際排出來的行數算，四周留白：字不會擠在框邊
        Text label = Ui.Label(b, text, 28, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BubbleW - 48, 100), DayManager.UiFont, TextAnchor.MiddleLeft);
        label.lineSpacing = 1.15f;
        float h = label.preferredHeight + 32;
        b.sizeDelta = new Vector2(BubbleW, h);
        label.rectTransform.sizeDelta = new Vector2(BubbleW - 48, h - 32);
        phoneY += h + 10;
        bubbles.Add(b);
        phoneContent.anchoredPosition = new Vector2(0, Mathf.Max(0, phoneY - PhoneBodyH));   // 超出手機畫面就往上捲
        return b;
    }

    // 對方傳一則訊息：先「輸入中⋯」，再出現泡泡，字幕列同時顯示這句（點一下繼續）
    IEnumerator PhoneSay(string from, string text, bool group = false)
    {
        RectTransform typing = Bubble("輸入中⋯", false);
        yield return new WaitForSeconds(0.5f);
        phoneY -= typing.sizeDelta.y + 10;
        bubbles.Remove(typing);
        Destroy(typing.gameObject);
        sfx.PlayOneShot(click);
        Bubble(text, false, group ? from : null);
        Emote(player, Guess(text));   // 看到訊息的反應
        yield return Line(from, text);
    }

    // 你回的訊息：選完就直接送出，不用再按繼續
    // 「（已讀不回）」這種括號開頭的不是訊息，是你的動作：只出現在字幕列
    IEnumerator PhoneMine(string text)
    {
        if (text.StartsWith("（")) { yield return Line("你", text); yield break; }
        bar.SetActive(false);
        Bubble(text, true);
        yield return new WaitForSeconds(0.4f);
    }

    // levels.json 裡寫給主管的台詞：主管的話變成訊息，「（⋯⋯）」開頭的是你的內心話，只出現在字幕列
    IEnumerator PhoneLines(string from, Say[] lines)
    {
        if (lines == null) yield break;
        foreach (Say s in lines)
        {
            if (!Allowed(s.ifFlag, s.notFlag)) continue;
            if (s.who == "you") yield return PhoneMine(s.text);
            else if (s.who == "boss") yield return PhoneSay(from, s.text);
            else yield return Line(Name(s.who), s.text);
            trust = Mathf.Clamp(trust + s.trust, 0, 100);
        }
    }

    // ───── 上班時間的對話：都在「工作群組」裡 ─────
    bool InGroupChat => !interviewing && !scamMode && !walking && Now == Phase.Talk;   // 走過去打招呼是當面聊，不是群組

    IEnumerator GroupSay(string name, string text)
    {
        if (text.StartsWith("（")) { yield return Line(name, text); yield break; }   // 「（指著便利貼）」這種是動作，不是訊息
        if (!phone) PhoneOpen("火箭外送・工作群組", office.ClockText);
        yield return PhoneSay(name, text, group: true);
    }

    // ───── 公文：客服接到客訴 → 組長 Joe 用公司信箱寄公文給你（職員不用自己接客訴電話） ─────
    IEnumerator Memo(Level lv)
    {
        PhoneOpen("公司信箱・收件匣（1）", office.ClockText);
        Color paper = new Color32(0xf0, 0xed, 0xe6, 255), ink = new Color32(0x23, 0x21, 0x1d, 255);
        RectTransform doc = Ui.Rect("Memo", phoneContent, paper, new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(PhoneW - 60, PhoneBodyH - 12));
        doc.GetComponent<Image>().raycastTarget = false;
        bubbles.Add(doc);
        Ui.Label(doc, $"寄件人：組長 Joe　　副本：客服部\n主旨：【公文】{lv.name}", 28, new Color(0.45f, 0.2f, 0.1f), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(PhoneW - 100, 80), DayManager.UiFont, TextAnchor.UpperLeft).raycastTarget = false;
        Text body = Ui.Label(doc, lv.memo, 38, ink, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(PhoneW - 100, PhoneBodyH - 120), DayManager.UiFont, TextAnchor.UpperLeft);
        body.raycastTarget = false;
        FitText(body, 38, 22);   // 字放到最大、塞得下就好：白紙不要留一大片空白
        readExtra = lv.memo;
        yield return Line("組長 Joe", $"（寄來一封公文：{lv.name}）");
        PhoneClose();
    }
}
