using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 量執行檔的流暢度：加參數啟動才會作用，自動玩到結局，把每種畫面的 FPS 寫進 Player.log 後關閉
// 工程師的一天.exe -bench [-scale 0.8] [-msaa 2] [-seconds 120]
public class Bench : MonoBehaviour
{
    readonly Dictionary<string, List<float>> frames = new();
    CampaignDirector d;
    float nextAct, stop = 1200, endAt = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!System.Environment.GetCommandLineArgs().Contains("-bench")) return;
        Application.runInBackground = true;
        var b = new GameObject("Bench").AddComponent<Bench>();
        DontDestroyOnLoad(b.gameObject);
    }

    static float Arg(string name, float fallback)
    {
        string[] a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture) : fallback;
    }

    void Start()
    {
        QualitySettings.vSyncCount = 0;   // 不鎖 60，才看得出還有多少餘裕
        Application.targetFrameRate = -1;
        var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        rp.renderScale = Arg("-scale", rp.renderScale);
        rp.msaaSampleCount = (int)Arg("-msaa", rp.msaaSampleCount);
        stop = Arg("-seconds", stop);
        d = FindFirstObjectByType<CampaignDirector>();
        d.AutoWalk = true;
        d.AutoWalkSeconds = 4f;
        Debug.Log($"[Bench] {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height} scale {rp.renderScale} msaa {rp.msaaSampleCount} quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
    }

    void Update()
    {
        float t = Time.realtimeSinceStartup;
        if (t > 8)   // 前幾秒在載入，不算
        {
            string key = d.CurrentGame ? d.CurrentGame.GetType().Name : d.Now.ToString();
            if (!frames.TryGetValue(key, out var l)) frames[key] = l = new List<float>();
            l.Add(Time.unscaledDeltaTime);
        }
        if (d.Now == CampaignDirector.Phase.Ending && endAt < 0) endAt = t + 8;
        if (t > stop || endAt > 0 && t > endAt) { Report(); Application.Quit(); enabled = false; return; }
        if (t < nextAct) return;
        nextAct = t + 0.8f;
        if (d.Asking) d.AnswerAsk();
        else if (d.CurrentGame && d.CurrentGame.Running) { if (!d.Replying) d.CurrentGame.AutoPlay(); }
        else if (d.WaitingChoice) d.Pick(0);
        else if (d.WaitingContinue) d.Continue();
    }

    void Report()
    {
        foreach (var (k, l) in frames.Append(new KeyValuePair<string, List<float>>("全部", frames.Values.SelectMany(x => x).ToList())))
        {
            var s = l.OrderByDescending(x => x).ToList();
            Debug.Log($"[Bench] {k}: 平均 {l.Count / l.Sum():0} FPS, 最慢 1% {1 / s.Take(Mathf.Max(1, s.Count / 100)).Average():0} FPS, 最長一幀 {s[0] * 1000:0} ms, {l.Sum():0} 秒");
        }
        Debug.Log($"[Bench] 結束在 {d.Now} {d.Ending}，★ {d.TotalStars} / {d.MaxStars}");
    }
}
