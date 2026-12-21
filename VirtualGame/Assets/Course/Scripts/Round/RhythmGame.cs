using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 節奏遊戲（工程師術語）：術語跟著節拍從上面掉下來，掉到線上時按對應的鍵；打中會跳出它的白話翻譯
public class RhythmGame : MonitorGame
{
    public override string Title => "術語節奏大師";
    public override string HowTo => "工程師講話像在饒舌？那就跟著節拍來！\n術語會從三條軌道掉下來，掉到黃線的那一刻按下對應的鍵。\n打中了會跳出它的白話翻譯。";
    public override string Controls => "A　S　D（或 ←　↓　→）對應三條軌道\n（也可以用滑鼠點軌道下面的按鈕）";

    static readonly (string word, string plain)[] Words =
    {
        ("API", "讓兩個程式互相講話的窗口"), ("Bug", "程式的錯誤"), ("Deploy", "把新版本放上線"), ("Server", "24 小時開著的電腦"),
        ("Debug", "找出錯誤並修好"), ("Cache", "先存一份，下次比較快"), ("Commit", "存一個進度點"), ("Merge", "把兩個人的改動合在一起"),
        ("Backup", "多存一份，壞了還有"), ("Login", "登入"), ("Database", "存資料的大表格"), ("Frontend", "你看得到的畫面"),
        ("Backend", "你看不到、在後面算的部分"), ("Crash", "程式當掉"), ("Refactor", "改寫得比較整齊，功能不變"), ("Timeout", "等太久就放棄"),
    };
    static readonly string[] Keys = { "A  ←", "S  ↓", "D  →" };
    static readonly float[] LaneX = { -290, -110, 70 };
    const float LaneW = 160;
    const float LineY = -130, Window = 42;
    // 由慢到快（2026-12-21 試玩）：一開始 1 秒一拍、慢慢掉，最後 0.45 秒一拍、掉得很快
    float Ramp => total > 0 ? (float)spawned / total : 0;
    float Speed => Mathf.Lerp(120f, 290f, Ramp);
    float Beat => Mathf.Lerp(1.0f, 0.45f, Ramp);

    class Note { public RectTransform rt; public int lane; public int word; }
    readonly List<Note> notes = new List<Note>();
    readonly Text[] plain = new Text[3];   // 白話翻譯固定放三格，輪流換：不會疊在一起
    readonly float[] plainUntil = new float[3];
    AudioSource beep;
    AudioClip tick, tickHigh;
    Text combo;
    int total, spawned, hit, missed, streak, beat;
    float nextBeat;

    protected override void Setup()
    {
        notes.Clear();
        total = 34 + difficulty * 6;
        spawned = hit = missed = streak = beat = 0;
        if (!beep) { beep = gameObject.AddComponent<AudioSource>(); beep.volume = 0.5f; tick = ProceduralAudio.Tick(false); tickHigh = ProceduralAudio.Tick(true); }
        Box(new Color(0.13f, 0.1f, 0.2f), Vector2.zero, new Vector2(900, 400)).GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i < LaneX.Length; i++)
        {
            Box(new Color(1, 1, 1, 0.06f), new Vector2(LaneX[i], 20), new Vector2(LaneW + 10, 360)).GetComponent<Image>().raycastTarget = false;
            int lane = i;
            Btn(Keys[i], new Color(1, 1, 1, 0.2f), Color.white, new Vector2(LaneX[i], -175), new Vector2(LaneW, 44), () => Press(lane));
        }
        Box(Gold, new Vector2(-110, LineY), new Vector2(560, 6)).GetComponent<Image>().raycastTarget = false;
        combo = Label("", 30, Gold, new Vector2(310, 70), new Vector2(280, 50));
        for (int i = 0; i < plain.Length; i++)
        {
            plain[i] = Label("", 22, Color.white, new Vector2(310, 10 - i * 66), new Vector2(280, 62), null, TextAnchor.MiddleLeft);
            plain[i].raycastTarget = false;
        }
        nextBeat = Now + 2.5f;
    }

    protected override string Goal() => $"打中 {hit} / {total}";

    protected override void Tick()
    {
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) Press(0);
            if (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame) Press(1);
            if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) Press(2);
        }
        if (!Running) return;
        // 節拍器：每一拍響一聲，四拍一個重音；拍子上丟一個術語（難度高時偶爾兩個）
        if (Now >= nextBeat)
        {
            nextBeat += Beat;
            beep.PlayOneShot(beat++ % 4 == 0 ? tickHigh : tick);
            if (spawned < total) Spawn();
            if (spawned < total && difficulty >= 2 && Random.value < 0.15f * difficulty) Spawn();
        }
        for (int i = notes.Count - 1; i >= 0; i--)
        {
            Note n = notes[i];
            n.rt.anchoredPosition += Vector2.down * Speed * Time.deltaTime;
            if (n.rt.anchoredPosition.y < LineY - Window)
            {
                notes.RemoveAt(i); Destroy(n.rt.gameObject);
                missed++; streak = 0;
            }
        }
        for (int i = 0; i < plain.Length; i++) if (Now > plainUntil[i]) plain[i].text = "";
        combo.text = streak >= 3 ? $"{streak} 連擊！" : "";
        if (spawned >= total && notes.Count == 0) End();
    }

    void Spawn()
    {
        int lane = Random.Range(0, LaneX.Length);
        if (notes.Exists(n => n.lane == lane && n.rt.anchoredPosition.y > 150)) lane = (lane + 1) % LaneX.Length;
        int w = Random.Range(0, Words.Length);
        RectTransform rt = Box(Orange, new Vector2(LaneX[lane], 175), new Vector2(LaneW - 10, 44));
        rt.GetComponent<Image>().raycastTarget = false;
        Label(Words[w].word, 22, Color.white, Vector2.zero, new Vector2(LaneW - 14, 40), rt).raycastTarget = false;
        notes.Add(new Note { rt = rt, lane = lane, word = w });
        spawned++;
    }

    void Press(int lane)
    {
        if (!Running) return;
        Note n = notes.Find(x => x.lane == lane && Mathf.Abs(x.rt.anchoredPosition.y - LineY) <= Window);
        if (n == null) { streak = 0; Oops(); return; }
        notes.Remove(n); Destroy(n.rt.gameObject);
        hit++; streak++;
        int slot = hit % plain.Length;
        plain[slot].text = $"<b>{Words[n.word].word}</b>\n{Words[n.word].plain}";
        plainUntil[slot] = Now + 1.8f;
    }

    void End()
    {
        float r = (float)hit / total;
        Finish(r >= 0.9f ? 3 : r >= 0.7f ? 2 : r >= 0.45f ? 1 : 0, $"打中 {hit} / {total} 個術語");
    }

    protected override void TimeUp() => End();

    public override void AutoPlay()
    {
        Note n = notes.Find(x => Mathf.Abs(x.rt.anchoredPosition.y - LineY) <= Window * 0.8f);
        if (n != null) Press(n.lane);
    }
}
