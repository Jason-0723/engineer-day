using UnityEngine;

// 用程式產生的音效：不用下載音效檔
// 皮鞋聲、Slack 的「叮」、點錯的「嗶嗶」、倒數的「滴」
public static class ProceduralAudio
{
    const int Rate = 44100;

    static AudioClip Make(string name, float seconds, System.Func<float, System.Random, float> wave)
    {
        int n = (int)(Rate * seconds);
        var data = new float[n];
        var rng = new System.Random(name.GetHashCode());
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, rng), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 皮鞋走路：每 0.55 秒一聲「喀」（短促的低頻敲擊＋一點雜音），整段可以循環
    public static AudioClip Footsteps() => Make("BossSteps", 1.1f, (t, r) =>
    {
        float local = t % 0.55f;
        float env = Mathf.Exp(-local * 60f);
        return env * (0.6f * Mathf.Sin(2 * Mathf.PI * 140f * local) + 0.4f * ((float)r.NextDouble() * 2 - 1));
    });

    // 點錯：低沉的方波「噗」，0.3 秒內淡掉
    public static AudioClip Buzz() => Make("Buzz", 0.3f, (t, r) =>
        0.3f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 140f * t)) * Mathf.Exp(-t * 9f));

    // 倒數：短促的「滴」；最後 3 秒用高一點的音
    public static AudioClip Tick(bool high) => Make(high ? "TickHigh" : "Tick", 0.12f, (t, r) =>
        0.5f * Mathf.Sin(2 * Mathf.PI * (high ? 1500f : 1000f) * t) * Mathf.Exp(-t * 40f));

    // 按鈕／按鍵：很短的「喀」
    public static AudioClip Click() => Make("Click", 0.05f, (t, r) =>
        0.4f * Mathf.Sin(2 * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 120f));

    // Slack 通知：兩個上升的短音
    public static AudioClip Ding() => Make("Ding", 0.4f, (t, r) =>
    {
        float f = t < 0.12f ? 880f : 1320f;
        float local = t < 0.12f ? t : t - 0.12f;
        return 0.5f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-local * 12f);
    });

    // 心跳：「咚—咚」一拍 0.8 秒，主管靠近時越來越大聲
    public static AudioClip Heartbeat() => Make("Heartbeat", 0.8f, (t, r) =>
    {
        float a = Mathf.Exp(-t * 30f) * Mathf.Sin(2 * Mathf.PI * 55f * t);
        float b = t > 0.22f ? Mathf.Exp(-(t - 0.22f) * 30f) * Mathf.Sin(2 * Mathf.PI * 50f * t) * 0.7f : 0f;
        return 0.9f * (a + b);
    });

    // 警笛：高低兩個音來回切換
    public static AudioClip Siren() => Make("Siren", 3f, (t, r) =>
    {
        float f = (int)(t * 2) % 2 == 0 ? 700f : 950f;
        return 0.35f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.5f;
    });

    // 飛機起飛的低沉轟隆聲：雜音越來越大
    public static AudioClip Rumble() => Make("Rumble", 4.5f, (t, r) =>
    {
        float n = (float)r.NextDouble() * 2 - 1;
        return n * 0.25f * Mathf.Clamp01(t / 3f) * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 35f * t));
    });

    // 雨聲：把雜音磨平（每一點都偏向前一點），變成沙沙的低頻雨聲，2 秒循環
    public static AudioClip Rain()
    {
        float y = 0;
        return Make("Rain", 2f, (t, r) =>
        {
            y = y * 0.85f + ((float)r.NextDouble() * 2 - 1) * 0.15f;
            return 0.6f * y + 0.04f * ((float)r.NextDouble() * 2 - 1);
        });
    }

    // 鐵門關上：很低的一聲重擊
    public static AudioClip Thud() => Make("Thud", 1.2f, (t, r) =>
        Mathf.Exp(-t * 6f) * (0.8f * Mathf.Sin(2 * Mathf.PI * 45f * t) + 0.3f * ((float)r.NextDouble() * 2 - 1)));

    // 挑戰關卡的背景音樂（2026-12-21 試玩：加 BGM 比較緊張）：A 小調、120 BPM、Am Am F G 四小節＝8 秒循環
    // 大鼓每拍一下、反拍開鈸、八分音符的貝斯、十六分音符的琶音
    static readonly float[] BgmRoot = { 55f, 55f, 43.65f, 49f };                 // A1 A1 F1 G1
    static readonly int[][] BgmChord = { new[] { 0, 3, 7 }, new[] { 0, 3, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 } };
    static readonly int[] BgmBassOct = { 1, 1, 2, 1, 1, 2, 1, 2 };
    public static AudioClip Bgm() => Make("Bgm", 8f, (t, r) =>
    {
        float beat = t * 2f;                                  // 一拍 0.5 秒
        int bar = (int)(beat / 4) % 4;
        float tb = (beat % 1f) * 0.5f;                        // 這一拍開始後幾秒
        float kick = Mathf.Exp(-tb * 12f) * Mathf.Sin(2 * Mathf.PI * (45f * tb + 75f * (1 - Mathf.Exp(-tb * 25f)) / 25f));
        int eighth = (int)(beat * 2);
        float te = (beat * 2 % 1f) * 0.25f;
        float hat = eighth % 2 == 1 ? ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-te * 60f) * 0.35f : 0;
        float fb = BgmRoot[bar] * 2 * BgmBassOct[eighth % 8], pb = 2 * Mathf.PI * fb * te;
        float bass = Mathf.Exp(-te * 6f) * (Mathf.Sin(pb) + 0.5f * Mathf.Sin(2 * pb) + 0.33f * Mathf.Sin(3 * pb)) * 0.5f;
        int step = (int)(beat * 4) % 4;
        float ts = (beat * 4 % 1f) * 0.125f;
        float fa = BgmRoot[bar] * 8 * Mathf.Pow(2, (BgmChord[bar][step % 3] + (step == 3 ? 12 : 0)) / 12f), pa = 2 * Mathf.PI * fa * ts;
        float arp = Mathf.Exp(-ts * 18f) * (Mathf.Sin(pa) + 0.3f * Mathf.Sin(3 * pa)) * 0.22f;
        return 0.55f * (0.9f * kick + hat + bass + arp);
    });
}
