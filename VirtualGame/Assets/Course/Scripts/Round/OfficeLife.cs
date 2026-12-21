using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 讓辦公室活起來（闖關版）：導演在開始時 AddComponent，不用重建場景
// 1. 時間會流動：每一關往後推一段時間，太陽從晨光轉成夕陽；下雨天（gloom）光變灰、有雨聲和閃電；加班的夜晚只剩你桌上的檯燈
// 2. 玩小遊戲時會被打擾：左上角跳出同事的訊息（每天的內容在 levels.json 的 pings）
// 3. 主管會從你背後走過：皮鞋聲由遠而近；信任高會拍拍你，信任低會停在你背後盯著螢幕（心跳聲）
// 4. 壓力畫面：技術債高、信任低、最後 10 秒，畫面四角變暗
// 5. 選擇看得見：技術債越高，螢幕邊的便利貼越多；咖啡杯一天比一天多；有人送你的東西會擺在桌上
public class OfficeLife : MonoBehaviour
{
    CampaignDirector director;
    Transform ui;
    Vector3 desk;   // 你的桌子中心（地面高度）

    // ── 光 ──
    Light sun;
    Light deskLamp;
    Color ambSky, ambEquator, ambGround;
    float clock01, clockTarget, gloom, storyGloom;
    readonly LiveWeather weather = new LiveWeather();
    public string WeatherText => weather.Text;
    bool night;
    Light fill;
    readonly List<Renderer> lamps = new List<Renderer>();
    readonly List<Material> windows = new List<Material>();
    Color windowEmission;
    float flash, nextThunder;
    readonly List<RainWindow> rainViews = new List<RainWindow>();
    float TargetGloom => weather.Ok ? Mathf.Max(storyGloom, weather.Gloom) : storyGloom;
    public bool Raining => !compound && !RainStopped && TargetGloom > 0.5f;
    public bool AtWindow { get; set; }   // 鏡頭正在看窗外：雨聲大一點；回到座位就小聲
    bool compound;   // 詐騙園區：慘綠燈光、窗戶鐵欄
    public bool RainStopped { get; set; }   // 「準時下班」結局：雨剛好停了
    public bool PoliceLights { get; set; }   // 警察攻堅：紅藍警燈

    // ── 聲音 ──
    AudioSource sfx, rain, steps, heart, music;
    public bool ErrandMusic { get; set; }   // 走動的關卡沒有螢幕小遊戲，導演自己開關音樂
    AudioClip ding, thud;

    // ── 壓力畫面 ──
    Vignette vignette;
    float baseVignette, stress, heartTarget;

    // ── 小遊戲時的打擾 ──
    MonitorGame game;
    float nextPing;
    string[] pings;
    int day;
    readonly List<(RectTransform card, float until)> toasts = new List<(RectTransform, float)>();
    Coroutine walk;

    // ── 桌上的東西 ──
    GameObject clutter;
    Material baseMat;
    Mesh mugMesh;
    readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

    public string ClockText
    {
        get
        {
            if (night) return "23:47";
            int min = 9 * 60 + Mathf.RoundToInt(clockTarget * 9 * 60 / 5f) * 5;   // 09:00～18:00，五分鐘一格
            return $"{min / 60:00}:{min % 60:00}";
        }
    }

    public void Init(CampaignDirector d, Transform seat, Transform uiRoot)
    {
        director = d;
        ui = uiRoot;
        desk = seat.position + new Vector3(0, 0, 0.78f);   // 座位在桌子前面 0.78 公尺（RoundBuilder）

        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                if (l.name == "Camera Fill") fill = l; else sun = l;
            }
        ambSky = RenderSettings.ambientSkyColor; ambEquator = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.name == "Lamp") lamps.Add(r);
            if (r.name == "Window") rainViews.Add(RainWindow.Create(r.transform));
            if (r.name == "Window") windows.Add(r.material);   // .material 是執行時的複本，不會改到專案裡的材質檔
            if (r.name == "Mug" && r.TryGetComponent(out MeshFilter mug)) mugMesh = mug.sharedMesh;
            if (r.name == "My Desk")
            {
                baseMat = new Material(r.sharedMaterial);
                baseMat.SetTexture("_BaseMap", null);   // 便條紙、咖啡杯不要有桌子的木紋
            }
        }
        if (windows.Count > 0) windowEmission = windows[0].GetColor("_EmissionColor");

        deskLamp = new GameObject("Desk Lamp").AddComponent<Light>();
        deskLamp.type = LightType.Point;
        deskLamp.color = new Color(1f, 0.78f, 0.5f);
        deskLamp.range = 3.5f;
        deskLamp.intensity = 2.2f;
        deskLamp.transform.position = desk + new Vector3(0.55f, 1.25f, -0.25f);
        deskLamp.enabled = false;

        Volume v = FindFirstObjectByType<Volume>();
        if (v && v.profile.TryGet(out vignette)) baseVignette = vignette.intensity.value;

        sfx = gameObject.AddComponent<AudioSource>();
        ding = ProceduralAudio.Ding(); thud = ProceduralAudio.Thud();
        rain = Loop(ProceduralAudio.Rain(), 0);
        heart = Loop(ProceduralAudio.Heartbeat(), 0);
        music = Loop(ProceduralAudio.Bgm(), 0);
        GameObject s = new GameObject("Boss Footsteps");
        steps = s.AddComponent<AudioSource>();
        steps.clip = ProceduralAudio.Footsteps();
        steps.loop = true;
        steps.spatialBlend = 1;   // 3D 音效：AudioListener 在你身上，主管越近越大聲
        steps.minDistance = 1; steps.maxDistance = 9;
        steps.rolloffMode = AudioRolloffMode.Linear;
        StartCoroutine(weather.Fetch());
    }

    AudioSource Loop(AudioClip clip, float volume)
    {
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.clip = clip; a.loop = true; a.volume = volume;
        a.Play();
        return a;
    }

    // ───── 導演呼叫 ─────
    public void BeginDay(int dayIndex, float dayGloom)
    {
        day = dayIndex;
        storyGloom = dayGloom;
        clock01 = clockTarget = 0;
        gloom = TargetGloom;   // 換日在黑幕裡，直接變成今天的天氣
        nextThunder = Time.time + Random.Range(8f, 20f);
    }

    // 第 i 關（共 n 關）：時間往後推；最後一關大約 17:00，下班談話是 18:00
    public void SetLevel(int i, int n) => clockTarget = Mathf.Clamp01((i + 0.5f) / (n + 0.6f));
    public void Evening() => clockTarget = 1;

    public void Night(bool on)
    {
        night = on;
        deskLamp.enabled = on;
        foreach (Renderer r in lamps)
        {
            r.enabled = !on;
            foreach (Light l in r.GetComponentsInChildren<Light>()) l.enabled = !on;
        }
        if (fill) fill.intensity = on ? 0.12f : 0.5f;
        foreach (Material m in windows) m.SetColor("_EmissionColor", on ? new Color(0.02f, 0.03f, 0.08f) : windowEmission);
    }

    public void GameStart(MonitorGame g, float seconds, string[] dayPings, bool interviewing)
    {
        seconds = Mathf.Min(seconds, 70);   // 關卡時間變長了，但訊息和主管還是要在前一分鐘左右出現
        game = g;
        pings = interviewing ? null : dayPings;
        nextPing = Time.time + seconds * Random.Range(0.45f, 0.6f);   // 先讓玩家專心玩一半，訊息「叮」才來（太早來會打斷剛上手的時候）
        // 主管巡視：整關一直來回走（2026-12-21 試玩：一關最多來一次，沒有緊張感）；面試時不會（他是面試官），魔王關也不會（已經夠亂）
        patrol = !interviewing;
        nextWalk = Time.time + Random.Range(8f, 14f);
    }

    bool patrol;
    float nextWalk;
    float WalkGap => Mathf.Lerp(24f, 12f, day / 3f) * Random.Range(0.8f, 1.25f);   // 走完到下一趟隔幾秒：越後面的日子越常巡

    public void GameEnd()
    {
        game = null;
        patrol = false;
        if (walk != null) { StopCoroutine(walk); walk = null; }
        bossHere = false;
        steps.Stop();
        heartTarget = 0;
        foreach (var t in toasts) Destroy(t.card.gameObject);
        toasts.Clear();
    }

    // ───── 每一格 ─────
    void Update()
    {
        clock01 = Mathf.MoveTowards(clock01, clockTarget, Time.deltaTime * 0.15f);   // 慢慢轉，不要一下跳過去
        // 真實天氣和劇本取比較陰的：外面下雨遊戲就下雨；劇本寫「下著大雨」的週五不會被好天氣蓋掉
        gloom = compound ? 0 : RainStopped ? Mathf.MoveTowards(gloom, 0, Time.deltaTime) : Mathf.MoveTowards(gloom, TargetGloom, Time.deltaTime);
        UpdateLight();
        Thunder();
        // 只有下雨天才有雨聲；面試（第 0 天）在教室裡，看不到窗外，不放
        rain.volume = Mathf.MoveTowards(rain.volume, !Raining || day == 0 ? 0 : AtWindow ? 0.35f : 0.1f, Time.deltaTime * 0.3f);
        foreach (RainWindow w in rainViews) w.Show(Mathf.InverseLerp(0.5f, 0.75f, gloom), (night ? 0.2f : 1) + flash);

        // 壓力：技術債、主管信任低、小遊戲最後 10 秒
        float s = Mathf.Clamp01(director.Debt / 8f) * 0.5f + (director.Trust < CampaignDirector.TrustSurvive ? 0.3f : 0) + director.Stress * 0.4f;
        if (game != null && game.Running && game.TimeLeft < 10) s += 0.4f;
        stress = Mathf.Lerp(stress, Mathf.Clamp01(s), Time.deltaTime * 2);
        if (vignette) vignette.intensity.value = baseVignette + 0.3f * stress;
        heart.volume = Mathf.MoveTowards(heart.volume, heartTarget, Time.deltaTime * 0.5f);
        // 背景音樂：關卡進行中才有；摸魚、回訊息時壓小聲；最後 15 秒或壓力爆表時加快
        bool playing = ErrandMusic || game != null && game.Running;
        music.volume = Mathf.MoveTowards(music.volume, !playing ? 0 : game != null && game.Frozen ? 0.05f : 0.2f, Time.deltaTime * 0.4f);
        music.pitch = Mathf.MoveTowards(music.pitch, game != null && game.Running && (game.TimeLeft < 15 || game.Rush > 1) ? 1.12f : 1, Time.deltaTime * 0.2f);

        if (patrol && walk == null && game != null && game.Running && Time.time >= nextWalk)
        {
            walk = StartCoroutine(BossWalksBy(0));
            nextWalk = Time.time + 6.5f + WalkGap;   // 一趟大約走 6 秒
        }
        if (game != null && game.Running && pings != null && pings.Length > 0 && Time.time >= nextPing)
        {
            // 越後面的日子、技術債越高，訊息來得越頻繁
            float gap = Mathf.Lerp(15f, 7f, day / 3f) * (1 - Mathf.Min(0.4f, director.Debt * 0.05f));
            nextPing = Time.time + gap * Random.Range(0.8f, 1.2f);
            Toast(pings[Random.Range(0, pings.Length)], new Color(0.12f, 0.13f, 0.18f, 0.9f));
            sfx.PlayOneShot(ding, 0.35f);
        }
        for (int i = toasts.Count - 1; i >= 0; i--)
            if (Time.time > toasts[i].until) { Destroy(toasts[i].card.gameObject); toasts.RemoveAt(i); }
        float y = -70;
        foreach (var t in toasts)
        {
            t.card.anchoredPosition = Vector2.Lerp(t.card.anchoredPosition, new Vector2(24, y), Time.deltaTime * 10);
            y -= t.card.sizeDelta.y + 10;
        }
    }

    void UpdateLight()
    {
        if (!sun) return;
        if (compound)
        {
            sun.enabled = true;
            sun.transform.rotation = Quaternion.Euler(50, -35, 0);
            bool redPhase = (int)(Time.time * 4) % 2 == 0;
            sun.color = PoliceLights ? (redPhase ? new Color(1, 0.15f, 0.15f) : new Color(0.2f, 0.35f, 1f)) : new Color32(0x9c, 0xd6, 0x9a, 255);
            sun.intensity = PoliceLights ? 2f : 0.7f;
            Color green = new Color(0.55f, 0.75f, 0.58f);
            RenderSettings.ambientSkyColor = ambSky * green;
            RenderSettings.ambientEquatorColor = ambEquator * green;
            RenderSettings.ambientGroundColor = ambGround * green;
            return;
        }
        sun.enabled = !night;
        float t = clock01;
        // 太陽：09:00 東邊斜射 → 中午高 → 18:00 西邊低角度（窗戶在西牆）
        float height = t < 0.4f ? Mathf.Lerp(22, 58, t / 0.4f) : Mathf.Lerp(58, 12, (t - 0.4f) / 0.6f);
        sun.transform.rotation = Quaternion.Euler(height, Mathf.Lerp(-70, 60, t), 0);
        Color morning = new Color(1f, 0.86f, 0.68f), noon = new Color(1f, 0.96f, 0.88f), dusk = new Color(1f, 0.6f, 0.34f);
        Color c = t < 0.4f ? Color.Lerp(morning, noon, t / 0.4f) : Color.Lerp(noon, dusk, Mathf.InverseLerp(0.6f, 1f, t));
        sun.color = Color.Lerp(c, new Color(0.62f, 0.66f, 0.72f), gloom * 0.7f);   // 雨天偏灰
        sun.intensity = Mathf.Lerp(1.1f, 1.4f, Mathf.Sin(t * Mathf.PI)) * (1 - 0.45f * gloom) + flash * 3;
        flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 4);

        // 環境光：夜晚剩一點點藍；雨天暗一點；傍晚偏暖
        float k = night ? 0.22f : 1 - 0.25f * gloom - 0.15f * Mathf.InverseLerp(0.7f, 1f, t);
        Color tint = night ? new Color(0.6f, 0.7f, 1f) : Color.Lerp(Color.white, new Color(1f, 0.85f, 0.7f), Mathf.InverseLerp(0.7f, 1f, t) * (1 - gloom));
        RenderSettings.ambientSkyColor = ambSky * tint * k;
        RenderSettings.ambientEquatorColor = ambEquator * tint * k;
        RenderSettings.ambientGroundColor = ambGround * tint * k;
    }

    // 雷雨（劇本的週五、真實的雷雨）偶爾打雷；一般下雨不打：先閃一下，隔一點點才聽到雷聲
    void Thunder()
    {
        if (gloom < 0.9f || night || Time.time < nextThunder) return;
        nextThunder = Time.time + Random.Range(15f, 35f);
        flash = 1;
        StartCoroutine(Delayed(Random.Range(0.4f, 1.2f), () => sfx.PlayOneShot(thud, 0.6f)));
    }

    static IEnumerator Delayed(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }

    // ───── 主管從背後走過 ─────
    // 主管離你背後多近：0＝還遠、1＝就在背後
    public float BossNear => walk != null && bossHere ? Mathf.Clamp01(1 - (Vector3.Distance(steps.transform.position, desk) - 1.5f) / 3f) : 0;
    bool bossHere;
    public int Walks { get; private set; }   // 給測試：主管總共巡了幾趟

    public void CallBoss(float after) { if (walk == null) { walk = StartCoroutine(BossWalksBy(after)); nextWalk = Time.time + after + 6.5f + WalkGap; } }

    IEnumerator BossWalksBy(float after)
    {
        yield return new WaitForSeconds(after);
        Vector3 from = desk + new Vector3(3.2f, 0, -3.2f), behind = desk + new Vector3(0.35f, 0, -1.45f), to = desk + new Vector3(-2.6f, 0, -2.8f);
        steps.transform.position = from;
        bossHere = true;
        Walks++;
        steps.Play();
        yield return Move(from, behind, 3f);
        int trust = director.Trust;
        if (trust < CampaignDirector.TrustSurvive)
        {
            steps.Pause();
            heartTarget = 0.7f;
            director.Emote(director.player, CampaignDirector.Mood.Caught);   // 被抓到：猛抬頭、驚嘆號、冒汗
            Toast("主管 Joe 停在你背後，盯著你的螢幕⋯⋯", new Color(0.45f, 0.08f, 0.08f, 0.9f));
            yield return new WaitForSeconds(3.5f);
            heartTarget = 0;
            steps.UnPause();
        }
        else if (trust >= CampaignDirector.TrustPromote - 5)
        {
            steps.Pause();
            director.Emote(director.player, CampaignDirector.Mood.Happy);
            Toast("主管 Joe 經過，拍了拍你的肩膀：「加油。」", new Color(0.12f, 0.35f, 0.2f, 0.9f));
            yield return new WaitForSeconds(1.2f);
            steps.UnPause();
        }
        else Toast("（背後傳來皮鞋聲⋯⋯）", new Color(0.12f, 0.13f, 0.18f, 0.9f));
        yield return Move(behind, to, 3f);
        bossHere = false;
        steps.Stop();
        walk = null;
    }

    IEnumerator Move(Vector3 a, Vector3 b, float seconds)
    {
        for (float t = 0; t < 1; t += Time.deltaTime / seconds)
        {
            steps.transform.position = Vector3.Lerp(a, b, t);
            yield return null;
        }
    }

    // 左上角的小通知（遊戲時間下面）：不擋滑鼠，幾秒後自己消失，最多 3 張
    public void Toast(string text, Color bg)
    {
        RectTransform card = Ui.Rect("Toast", ui, bg, new Vector2(0, 1), new Vector2(-460, -70), new Vector2(440, 62));
        card.GetComponent<Image>().raycastTarget = false;
        Text t = Ui.Label(card, text.Replace(' ', '\u00a0'), 22, Color.white, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(416, 58), DayManager.UiFont, TextAnchor.MiddleLeft);   // 不斷行空格：中文句子不會在空格提早換行
        float h = Mathf.Max(62, t.preferredHeight + 16);   // 字多就長高
        card.sizeDelta = new Vector2(440, h);
        t.rectTransform.sizeDelta = new Vector2(416, h);
        toasts.Insert(0, (card, Time.time + 4.5f));
        if (toasts.Count > 3) { Destroy(toasts[3].card.gameObject); toasts.RemoveAt(3); }
    }

    // ───── 詐騙園區：同一間辦公室重新上色 ─────
    public void Compound()
    {
        compound = true;
        night = false;
        Night(false);
        if (clutter) Destroy(clutter);
        clutter = new GameObject("Compound Props");
        Volume v = FindFirstObjectByType<Volume>();
        if (v && v.profile.TryGet(out ColorAdjustments ca))
        {
            ca.saturation.value = -45;
            ca.colorFilter.Override(new Color32(0xc8, 0xe6, 0xc0, 255));
        }
        // 每扇窗戶加五根鐵欄（窗戶在西牆，鐵欄往室內移一點）
        if (!baseMat) return;
        foreach (Transform w in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (w.name != "Window") continue;
            for (int i = -2; i <= 2; i++)
                Piece("Window Bar", w.position + new Vector3(0.08f, 0, i * 0.4f), new Vector3(0.05f, 1.5f, 0.05f), new Color(0.1f, 0.1f, 0.1f));
        }
    }

    // ───── 桌上的東西：選擇看得見 ─────
    public void RefreshDesk()
    {
        if (compound) return;
        if (clutter) Destroy(clutter);
        clutter = new GameObject("Desk Clutter");
        if (!baseMat) return;
        int debt = director.Debt;
        bool working = day > 0;

        // 便利貼：貼在螢幕外框外側，不會蓋到螢幕上的小遊戲（螢幕可點範圍約 0.94 × 0.54 公尺）
        Vector3 screen = desk + new Vector3(0, 1.16f, 0.2f - 0.012f);
        Vector2[] slots =
        {
            new Vector2(0.535f, 0.2f), new Vector2(-0.535f, 0.2f), new Vector2(0.25f, 0.335f), new Vector2(0.535f, 0.07f),
            new Vector2(-0.3f, 0.335f), new Vector2(-0.535f, 0.07f), new Vector2(0.535f, -0.06f), new Vector2(0.02f, 0.335f),
            new Vector2(-0.535f, -0.06f), new Vector2(0.535f, -0.19f), new Vector2(-0.535f, -0.19f), new Vector2(0.42f, 0.335f),
        };
        Color[] noteColors = { new Color(1f, 0.86f, 0.35f), new Color(1f, 0.62f, 0.7f), new Color(0.55f, 0.85f, 1f), new Color(0.7f, 0.95f, 0.55f) };
        int notes = working ? Mathf.Min(slots.Length, 1 + debt * 2) : 0;
        var rng = new System.Random(7);   // 固定亂數：同樣的技術債，便利貼的位置和角度都一樣，不會每關亂跳
        for (int i = 0; i < notes; i++)
        {
            Transform n = Piece("Sticky Note", screen + new Vector3(slots[i].x, slots[i].y, 0), new Vector3(0.085f, 0.085f, 0.002f), noteColors[i % noteColors.Length]);
            n.rotation = Quaternion.Euler(0, 0, rng.Next(-12, 13));
        }

        // 咖啡杯：一天比一天多，加過班、技術債高也會多
        float top = desk.y + 0.765f;
        int cups = working ? Mathf.Min(6, day + (director.HasFlag("overtime") && day >= 3 ? 2 : 0) + debt / 4) : 0;
        for (int i = 0; i < cups; i++)
            Cup(Piece("Coffee Cup", desk + new Vector3(0.58f + (i % 2) * 0.12f, 0.765f + 0.06f, 0.18f - (i / 2) * 0.13f), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.95f, 0.93f, 0.88f)));

        // 文件堆：技術債 4 以上開始堆
        for (int i = 0; i < Mathf.Min(8, Mathf.Max(0, debt - 3)); i++)
            Piece("Paper", new Vector3(desk.x - 0.6f, top + 0.006f + i * 0.012f, desk.z + 0.05f), new Vector3(0.21f, 0.01f, 0.29f), Color.white).rotation = Quaternion.Euler(0, rng.Next(-8, 9), 0);

        // 別人送的東西
        if (director.HasFlag("taught_suzie") && day >= 3)
            Piece("Thank You Card", new Vector3(desk.x - 0.35f, top + 0.06f, desk.z + 0.15f), new Vector3(0.12f, 0.12f, 0.01f), new Color(1f, 0.6f, 0.72f)).rotation = Quaternion.Euler(-12, 15, 0);
        if (director.HasFlag("mentor") && day >= 2)
            Piece("Mentor Book", new Vector3(desk.x - 0.62f, top + 0.02f + Mathf.Min(8, Mathf.Max(0, debt - 3)) * 0.012f, desk.z + 0.05f), new Vector3(0.17f, 0.04f, 0.24f), new Color(0.2f, 0.35f, 0.65f));
    }

    // ───── 結局的道具 ─────
    // 彩帶：很多小方塊從天花板慢慢飄下來
    public void Confetti(Vector3 center)
    {
        Color[] colors = { new Color(1f, 0.8f, 0.2f), new Color(1f, 0.35f, 0.45f), new Color(0.3f, 0.75f, 1f), new Color(0.45f, 0.9f, 0.45f) };
        for (int i = 0; i < 260; i++)
        {
            Transform p = Piece("Confetti", center + new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(1.5f, 14f), Random.Range(-1.8f, 2f)), new Vector3(0.05f, 0.03f, 0.004f), colors[i % colors.Length]);
            p.rotation = Random.rotation;
            Rigidbody b = p.gameObject.AddComponent<Rigidbody>();
            b.linearDamping = 8; b.angularDamping = 0;
            b.angularVelocity = Random.insideUnitSphere * 6;
        }
    }

    // 離職紙箱：馬克杯、泡麵、資料夾露出一截
    public void MovingBox(Vector3 at)
    {
        Color card = new Color(0.72f, 0.53f, 0.33f);
        Piece("Box", at + Vector3.up * 0.15f, new Vector3(0.46f, 0.3f, 0.34f), card);
        Piece("Box Flap", at + new Vector3(0, 0.3f, -0.21f), new Vector3(0.46f, 0.01f, 0.12f), card * 0.9f).rotation = Quaternion.Euler(25, 0, 0);
        Cup(Piece("Mug", at + new Vector3(-0.13f, 0.35f, 0), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.95f, 0.93f, 0.88f)));
        Piece("Noodles", at + new Vector3(0.02f, 0.34f, 0.02f), new Vector3(0.12f, 0.14f, 0.12f), new Color(0.85f, 0.2f, 0.15f));
        Piece("Folder", at + new Vector3(0.15f, 0.37f, 0), new Vector3(0.03f, 0.24f, 0.26f), new Color(0.2f, 0.45f, 0.8f)).rotation = Quaternion.Euler(0, 0, -8);
    }

    // 方塊換成場景裡那個馬克杯的形狀（原點在杯底）
    void Cup(Transform piece)
    {
        if (!mugMesh) return;
        piece.GetComponent<MeshFilter>().sharedMesh = mugMesh;
        piece.position += Vector3.down * 0.06f;
        piece.localScale = Vector3.one;
    }

    Transform Piece(string name, Vector3 pos, Vector3 size, Color c)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.name = name;
        if (!clutter) clutter = new GameObject("Desk Clutter");
        g.transform.SetParent(clutter.transform, false);
        g.transform.position = pos;
        g.transform.localScale = size;
        Renderer r = g.GetComponent<Renderer>();
        if (!mats.TryGetValue(c, out Material m))
        {
            m = new Material(baseMat);   // 用你桌子的材質（URP Lit）當底，打包後一定找得到 shader
            m.SetColor("_BaseColor", c);
            mats[c] = m;
        }
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return g.transform;
    }
}
