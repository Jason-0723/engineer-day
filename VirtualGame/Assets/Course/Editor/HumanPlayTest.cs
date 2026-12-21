using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

// 模擬「第一次玩的人」從頭玩到結局，邊玩邊錄影，量總時長：sh run-tests.sh HumanPlayTest
// 閱讀：每秒讀 18 個字＋0.5 秒；選項先想 0.7 秒；小遊戲用熟手的手速（影片要緊湊，不能拿來當新手的遊玩時間）
// 畫面直接送進 ffmpeg 存成 ../recording/play.mkv（見 tools/record_demo.sh）
public class HumanPlayTest
{
    const int Fps = 30, W = 1920, H = 1080;
    const float CharsPerSecond = 18f;

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.captureFramerate = 0;
        CampaignDirector.PreviewEnding = 0;
        StopVideo();
        if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
    }

    [UnityTest, Timeout(3600000)]
    public IEnumerator PlaysLikeAHuman()
    {
        string dir = "../recording";
        System.IO.Directory.CreateDirectory(dir);

        EditorSceneManager.OpenScene("Assets/Course/Scenes/Round1.unity");
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        yield return new EnterPlayMode();

        CampaignDirector d = Object.FindFirstObjectByType<CampaignDirector>();
        d.AutoWalk = true;
        d.AutoWalkSeconds = 6f;   // 走到下一位同事大約 6 秒
        Time.timeScale = 1;
        Time.captureFramerate = Fps;   // 遊戲時間固定每幀 1/30 秒：錄影和計時都不受電腦快慢影響
        var rng = new System.Random(2026);
        float readyAt = -1, nextAct = 0;
        int frame = 0, games = 0, cooldown = 0;
        bool inGame = false;
        var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };   // 跟遊戲的畫質設定一樣 4 倍反鋸齒
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        StartVideo($"{dir}/play.mkv");

        bool reported = false;
        float now = 0;   // 用幀數算時間（每幀固定 1/30 秒）：測試裡的 Time.time 不可靠
        float inGames = 0, answerAt = -1, slackAt = 0;
        int memesBefore = 0;
        while (readyAt < 0 || now - readyAt < 15f)
        {
            now = frame / (float)Fps;
            Assert.Less(now, 3000f, "卡住了，最後的階段：" + d.Now);
            if (d.Now == CampaignDirector.Phase.Ending && readyAt < 0) readyAt = now;   // 結局卡看 6 秒，再看成績單 9 秒
            if (readyAt >= 0 && !reported && now - readyAt >= 6f && d.WaitingContinue) { reported = true; d.Continue(); }
            MonitorGame g = d.CurrentGame;
            if (cooldown > 0) cooldown--;   // 按完等兩幀，讓導演換到下一句再讀
            else if (g != null && g.Running)
            {
                inGames += 1f / Fps;
                if (!inGame) { inGame = true; games++; slackAt = now + 4f; memesBefore = d.Memes; nextAct = now + (g is RobotGame ? 6f : 1.5f); }   // 先看懂畫面；寫機器人程式要想比較久
                // 看到訊息想一下就回；每關摸魚看一則梗，主管靠近就放開
                if (!d.Asking) answerAt = -1;
                else if (answerAt < 0) answerAt = now + 1.2f;
                else if (now >= answerAt) d.AnswerAsk();
                d.AutoSlack = d.CanSlack && now >= slackAt && d.Memes == memesBefore && d.BossNear < 0.2f;
                if (now >= nextAct && !d.AutoSlack && !d.Replying)
                {
                    g.AutoPlay();
                    nextAct = now + HandDelay(g, rng);
                }
            }
            else if (d.WaitingChoice || d.WaitingContinue)
            {
                inGame = false;
                if (readyAt < 0 && nextAct < 0) nextAct = now + ReadSeconds(d.Reading, rng) + (d.WaitingChoice ? 0.7f : 0);
                else if (nextAct >= 0 && now >= nextAct)
                {
                    if (d.WaitingChoice) d.Pick(rng.Next(d.ChoiceCount)); else d.Continue();
                    nextAct = -1;
                    cooldown = 2;
                }
            }
            else if (g == null) { inGame = false; nextAct = -1; }
            Capture(rt, tex);
            frame++;
            yield return null;
        }
        StopVideo();
        Assert.GreaterOrEqual(games, 9, $"影片沒錄到最後一關，停在 {d.Ending}");   // 面試沒過就會提早結束，影片不能用
        float minutes = readyAt / 60f;
        Debug.Log($"[HumanPlay] 玩到結局：{minutes:0.0} 分鐘（遊戲時間），其中玩小遊戲 {inGames / 60f:0.0} 分鐘、{games} 個小遊戲、★ {d.TotalStars} / {d.MaxStars}、{d.Ending}、{frame} 幀");
        System.IO.File.WriteAllText($"{dir}/minutes.txt", $"{minutes:0.0}");
        yield return new ExitPlayMode();
    }

    // 六個結局一次看：每個結局直接跳到結尾，走同一段結局程式，一個結局錄一支 ending1～6.mkv
    [UnityTest, Timeout(1800000)]
    public IEnumerator ShowsAllEndings()
    {
        System.IO.Directory.CreateDirectory("../recording");
        EditorSceneManager.OpenScene("Assets/Course/Scenes/Round1.unity");
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        CampaignDirector.PreviewEnding = 1;
        yield return new EnterPlayMode();
        Time.timeScale = 1;
        Time.captureFramerate = Fps;
        var rng = new System.Random(7);
        var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        for (int n = 1; n <= CampaignDirector.Endings.Length; n++)
        {
            CampaignDirector.PreviewEnding = n;
            if (n > 1) { UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name); yield return null; yield return null; }
            CampaignDirector d = Object.FindFirstObjectByType<CampaignDirector>();
            StartVideo($"../recording/ending{n}.mkv");
            int frame = 0, act = -1, end = -1;
            while (end < 0 || frame < end)
            {
                Assert.Less(frame, 120 * Fps, $"結局 {n} 卡住了，最後的階段：{d.Now}");
                if (d.Now == CampaignDirector.Phase.Ending) { if (end < 0) end = frame + 6 * Fps; }
                else if (d.WaitingChoice || d.WaitingContinue)
                {
                    if (act < 0) act = frame + (int)(Fps * Mathf.Max(2f, ReadSeconds(d.Reading, rng)));
                    else if (frame >= act)
                    {
                        if (d.WaitingChoice) d.Pick(d.LastChoices.FindIndex(c => c.Contains("詐騙"))); else d.Continue();   // 海外高薪廣告：認出是詐騙，走本來的結局
                        act = -1;
                        Capture(rt, tex); frame++; yield return null;
                    }
                }
                Capture(rt, tex);
                frame++;
                yield return null;
            }
            StopVideo();
            Assert.AreEqual(CampaignDirector.Endings[n - 1].title, d.Ending);
        }
        yield return new ExitPlayMode();
    }

    static float ReadSeconds(string text, System.Random r) =>
        (0.5f + (text?.Length ?? 0) / CharsPerSecond) * (0.85f + (float)r.NextDouble() * 0.3f);

    // 人的手速：要瞄準時機的遊戲反應快一點，要想的遊戲一步 0.8～1.6 秒
    static float HandDelay(MonitorGame g, System.Random r)
    {
        float x = (float)r.NextDouble();
        if (g is RhythmGame || g is DeployGame) return x < 0.25f ? 0.4f : 0.1f;   // 偶爾漏拍
        if (g is SwarmGame) return 0.3f;
        if (g is BossGame) return 0.5f + x * 0.3f;
        if (g is TowerGame) return 1f + x * 0.5f;
        return 0.8f + x * 0.8f;
    }

    const int RecLayer = 31;   // 錄影時字幕搬到這一層，只讓 uiCam 拍
    static Camera uiCam;
    static RenderTexture scene;
    static System.Diagnostics.Process ffmpeg;

    static void StartVideo(string path)
    {
        ffmpeg = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {W}x{H} -framerate {Fps} -i - -vf vflip -c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p \"{path}\"")
            { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
    }

    static void StopVideo()
    {
        if (ffmpeg == null) return;
        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        int code = ffmpeg.ExitCode;
        ffmpeg = null;
        Assert.AreEqual(0, code, "ffmpeg 錄影失敗");
    }

    // 主相機先拍 3D 畫面（有景深等後製），當成底圖墊在字幕後面，再由「不加後製」的 uiCam 一起拍：
    // 跟真的玩一樣，字幕不會被景深糊掉
    static void Capture(RenderTexture rt, Texture2D tex)
    {
        if (!uiCam)
        {
            uiCam = new GameObject("Recording UI Cam").AddComponent<Camera>();
            uiCam.enabled = false;
            uiCam.cullingMask = 1 << RecLayer;
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.targetTexture = rt;
            uiCam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            scene = new RenderTexture(rt.descriptor);
            var back = new GameObject("Recording Backdrop", typeof(Canvas)) { layer = RecLayer }.GetComponent<Canvas>();
            back.renderMode = RenderMode.ScreenSpaceCamera; back.worldCamera = uiCam; back.planeDistance = 2; back.sortingOrder = short.MinValue;
            var img = new GameObject("Scene", typeof(UnityEngine.UI.RawImage)) { layer = RecLayer }.GetComponent<UnityEngine.UI.RawImage>();
            img.transform.SetParent(back.transform, false);
            img.texture = scene; img.raycastTarget = false;
            img.rectTransform.anchorMin = Vector2.zero; img.rectTransform.anchorMax = Vector2.one; img.rectTransform.sizeDelta = Vector2.zero;
        }
        Camera cam = Camera.main;
        cam.targetTexture = scene;
        cam.Render();
        cam.targetTexture = null;
        // 字幕一直掛在 uiCam 上：背景執行時螢幕很小，留在 Overlay 模式字會用小螢幕的解析度畫，放大就糊
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = uiCam; c.planeDistance = 1; }
            if (c.renderMode == RenderMode.ScreenSpaceCamera) foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = RecLayer;
        }
        Canvas.ForceUpdateCanvases();
        uiCam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        byte[] raw = tex.GetRawTextureData();
        ffmpeg.StandardInput.BaseStream.Write(raw, 0, raw.Length);
    }
}
