using System;
using UnityEngine;
using UnityEngine.UI;

// 座位電腦螢幕上的小遊戲共用的骨架：每一種小遊戲都繼承它
// 畫面畫在螢幕上的 World Space Canvas 裡（area），螢幕下方一行 status 顯示目標和剩餘時間
// difficulty：0 最簡單；天數越後面、技術債越高就越大
// 【怎麼讀這個檔】一場小遊戲的順序：導演呼叫 Begin → Setup 排畫面 → 每一格 Update 呼叫 Tick → Finish 把星星交回導演
// abstract（抽象）＝這裡只規定「一定要有這個功能」，內容由每個小遊戲自己寫；漏寫就不能編譯
// 好處：倒數、計時、交成績只寫一次，新增小遊戲只要寫它自己的規則
public abstract class MonitorGame : MonoBehaviour
{
    public RectTransform area;
    public Text status;

    // protected：只有自己和子類別（各個小遊戲）能用；private（沒寫就是）連子類別都不能碰
    protected int difficulty;
    protected float until;
    // Action 是「可以存起來、之後再呼叫的函式」：導演先把「玩完要做什麼」交給我，玩完我再呼叫它
    // 所以小遊戲不用認識導演，換一個導演也能用
    Action<int, string> onDone;
    bool running;

    public bool Running => running;
    public abstract string Title { get; }
    public abstract string HowTo { get; }    // 開始前的「怎麼玩」卡片：簡介頁
    public virtual string Controls => "滑鼠左鍵　點選螢幕上的東西";   // 「怎麼玩」卡片：操作頁
    public Action mistake;                   // 點錯時通知導演（跳加油的話）
    protected void Oops() => mistake?.Invoke();
    public Action<int> countdown;            // 剩 10 秒起，每跳一秒通知導演（倒數音效）
    int lastSec;

    // 導演開始一關時呼叫。記的是「結束的時刻」（現在＋秒數），剩幾秒用減的就好
    public void Begin(int difficulty, float seconds, Action<int, string> done)
    {
        Clear();
        if (!homeSet) { home = area.anchoredPosition; homeSet = true; }
        Rush = 1; Shake = 0;
        status.font = F;   // 場景裡烤的是手寫體，換成內文字體並拿掉加粗疊影
        if (status.TryGetComponent(out ThickText thick)) thick.enabled = false;
        this.difficulty = difficulty;
        frozen = 0;
        until = Now + seconds;
        onDone = done;
        running = true;
        lastSec = -1;
        Setup();
    }

    protected abstract void Setup();
    protected abstract string Goal();        // 螢幕下方顯示的目標，例如「抓到 3 / 10」
    protected abstract void Tick();          // 每一格要做的事（移動、生成⋯）
    protected abstract void TimeUp();        // 時間到了怎麼算星星
    public abstract void AutoPlay();         // 給自動試玩：做一個正確的動作

    // 摸魚、回訊息的時候遊戲會停下來：frozen 記「總共停了幾秒」，Now 就是扣掉停頓之後的時間
    // 小遊戲裡全部用 Now 不用 Time.time，停下來的時候怪物、倒數才會一起停
    float frozen;
    public bool Frozen { get; set; }
    protected float Now => Time.time - frozen;
    public virtual void AddTime(float seconds) => until += seconds;

    // 壓力（導演設定）：Rush > 1 時 Now 跑得比真實時間快，怪物、掉落、倒數全部一起變快；Shake 是螢幕晃動的像素
    public float Rush { get; set; } = 1;
    public float Shake { get; set; }
    Vector2 home; bool homeSet;

    protected float Left => until - Now;
    public float TimeLeft => Mathf.Max(0, Left);   // 給 OfficeLife：最後 10 秒畫面變緊張

    // Unity 每一格畫面自動呼叫一次（大約一秒 60 次以上）
    void Update()
    {
        if (!running) return;
        if (Frozen)
        {
            frozen += Time.deltaTime;
            status.text = $"{Goal()}　　暫停中（還有 {Mathf.CeilToInt(Mathf.Max(0, Left))} 秒）";
            return;
        }
        frozen -= Time.deltaTime * (Rush - 1);   // frozen 變負的＝Now 多走了
        area.anchoredPosition = home + UnityEngine.Random.insideUnitCircle * Shake;
        int sec = Mathf.CeilToInt(Mathf.Max(0, Left));
        status.text = $"{Goal()}　　剩 {sec} 秒";
        // Update 一秒跑很多次，所以記住上一次的秒數，數字真的變了才響一聲
        if (sec <= 10 && sec > 0 && sec != lastSec) countdown?.Invoke(sec);
        lastSec = sec;
        Tick();
        // 再檢查一次 running：玩家可能剛好在這一格的 Tick 裡過關，就不能再算時間到
        if (running && Left <= 0) TimeUp();
    }

    // stars：0～3；summary：結果卡上的一句話
    protected void Finish(int stars, string summary)
    {
        // 已經結束就不理，避免同一關交兩次成績
        if (!running) return;
        running = false;
        Clear();
        status.text = summary;
        onDone?.Invoke(stars, summary);
    }

    // 試玩中途離開：不算成績
    public void Quit()
    {
        running = false;
        Clear();
        status.text = "";
    }

    void Clear()
    {
        if (homeSet) area.anchoredPosition = home;
        foreach (Transform c in area) Destroy(c.gameObject);
    }

    // ───── 畫面小工具（座標是螢幕上的像素，中心為 0,0；螢幕可用範圍約 900 × 400）─────
    protected Font F => DayManager.UiFont;

    protected RectTransform Box(Color c, Vector2 pos, Vector2 size, Transform parent = null) =>
        Ui.Rect("Box", parent ? parent : area, c, new Vector2(0.5f, 0.5f), pos, size);

    // 字放大 1.2 倍；框塞不下時自動縮回，最小到原本的大小
    protected Text Label(string text, int size, Color c, Vector2 pos, Vector2 box, Transform parent = null, TextAnchor align = TextAnchor.MiddleCenter)
    {
        Text t = Ui.Label(parent ? parent : area, text, Mathf.RoundToInt(size * 1.2f), c, new Vector2(0.5f, 0.5f), pos, box, F, align);
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = size;
        t.resizeTextMaxSize = t.fontSize;
        return t;
    }

    protected Button Btn(string text, Color bg, Color fg, Vector2 pos, Vector2 size, Action click, Transform parent = null)
    {
        Button b = Ui.Button(parent ? parent : area, text, bg, fg, pos, size, F, () => click());
        b.GetComponentInChildren<Text>().fontSize = 28;
        return b;
    }

    protected static readonly Color Ink = new Color32(0x23, 0x21, 0x1d, 255), Paper = new Color32(0xf0, 0xed, 0xe6, 255),
        Orange = new Color32(0xef, 0x6c, 0x33, 255), Green = new Color32(0x2f, 0xae, 0x66, 255), Red = new Color32(0xe2, 0x45, 0x3c, 255),
        Blue = new Color32(0x2f, 0x7f, 0xd6, 255), Gold = new Color32(0xf2, 0xb3, 0x3d, 255);
}
