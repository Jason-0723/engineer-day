using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// 要離開座位走動的兩關：週一「飲料小弟」（看線索猜同事要喝什麼）、週三「零食大作戰」（躲開主管的視線拿零食）
// 跟螢幕小遊戲一樣交出（星星, 摘要），所以地圖、成績、重玩都不用另外寫
public partial class CampaignDirector
{
    const string DrinksHowTo = "同事請你去茶水間拿飲料。大家都不直說要什麼，只給線索。\n看左邊的線索，猜出每個人要哪一杯，再走過去拿給他。\n一次最多拿 2 杯。拿錯人會被唸，少 1 顆星。";
    const string DrinksControls = "WASD 走路，按住滑鼠右鍵左右拖（或 Q／E）轉視角。\n走到茶水間，用滑鼠點要拿的飲料；再點手上的杯子可以放回去。\n走到同事旁邊，點要給他的那一杯。";
    const string SnacksHowTo = "上班上到肚子餓了。辦公室裡藏了 5 包零食，全部拿到再回座位。\n主管在巡邏，地上紅色的區域是他看得到的地方，踩進去就被抓。\n隔板、櫃子可以擋住他的視線。被抓一次少 1 顆星，零食不會被沒收。";
    const string SnacksControls = "WASD 走路，按住滑鼠右鍵左右拖（或 Q／E）轉視角。\n地上的箭頭會指向最近的零食，走過去就會自動拿起來。\n先停下來看主管往哪邊走，等他轉過去再出發。";

    public string Errand { get; private set; }   // 給自動測試看：現在是哪一個走動關卡，沒有就是 null
    public int ErrandDone { get; private set; }   // 送到幾杯／拿到幾包

    static bool IsErrand(string game) => game == "drinks" || game == "snacks";
    float LegSeconds => Mathf.Max(AutoWalkSeconds, 1.5f);   // 自動試玩每一段至少走一下，截圖才拍得到

    IEnumerator PlayErrand(Level lv, Action<int, string> done)
    {
        bool drinks = lv.game == "drinks";
        yield return HowToCard(lv, lv.name, drinks ? DrinksHowTo : SnacksHowTo, drinks ? DrinksControls : SnacksControls, null);
        Now = Phase.Game;
        ErrandDone = 0;
        CharacterController cc = StandUp();
        walking = true;
        Errand = lv.game;
        hud.gameObject.SetActive(true);
        RectTransform back = Ui.Rect("Walk Hint Back", hud.transform.parent, new Color(0, 0, 0, 0.6f), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(760, 56));
        back.GetComponent<Image>().raycastTarget = false;
        back.SetSiblingIndex(hud.transform.GetSiblingIndex());

        int stars = 0;
        string summary = "";
        void Report(int s, string msg) { stars = s; summary = msg; }
        office.ErrandMusic = true;
        yield return drinks ? Drinks(lv, cc, Report) : Snacks(lv, cc, Report);
        office.ErrandMusic = false;

        Halt(cc);
        autoGoal = null;
        HideGuide();
        yield return new WaitForSeconds(1);   // 最後一句話看得到再收
        hud.gameObject.SetActive(false);
        Destroy(back.gameObject);
        walking = false;
        Errand = null;
        cc.enabled = false;
        SitAtDesk();
        done(stars, summary);
    }

    // ───── 飲料小弟 ─────
    class Drink { public string name; public Color color; public Drink(string n, byte r, byte g, byte b) { name = n; color = new Color32(r, g, b, 255); } }
    class Order { public string who, clue, drink, thanks; public Order(string w, string c, string d, string t) { who = w; clue = c; drink = d; thanks = t; } }

    static readonly Drink[] Menu = {
        new Drink("黑咖啡", 0x3a, 0x24, 0x18), new Drink("珍珠奶茶", 0xc9, 0x9a, 0x6b), new Drink("無糖綠茶", 0x9c, 0xb8, 0x4a), new Drink("熱牛奶", 0xf2, 0xee, 0xe2),
        new Drink("可樂", 0x8a, 0x1c, 0x1c), new Drink("能量飲料", 0x2f, 0x9f, 0xd6), new Drink("熱檸檬水", 0xf0, 0xd0, 0x3a) };

    // 每個人有幾種點法，每次隨機抽一種；同一種飲料只會有一個人點
    static readonly Order[] Orders = {
        new Order("lewis", "跟我的程式碼一樣，又黑又苦，什麼都不要加。", "黑咖啡", "對，就是這個味道，跟人生一樣。"),
        new Order("lewis", "昨晚上線到三點，給我會發光、喝了會飛的那種。", "能量飲料", "我感覺到了，我可以再上線一次。"),
        new Order("suzie", "要有東西可以嚼，顏色要是溫暖的大地色。", "珍珠奶茶", "這個咖啡色的色號好美，我先拍照。"),
        new Order("suzie", "要會冒泡泡、甜的，打開會「啵」一聲。", "可樂", "氣泡的排列很有節奏感耶。"),
        new Order("martha", "清一點，不要奶也不要糖，我今天已經夠激動了。", "無糖綠茶", "謝謝，你比時程表可靠多了。"),
        new Order("martha", "開會喊到沒聲音了，要熱的、酸酸的，不要茶。", "熱檸檬水", "（用氣音）謝⋯⋯謝⋯⋯"),
        new Order("boss", "胃不好，要熱的，不要咖啡因，也不要酸的。", "熱牛奶", "不錯，你有在聽人說話。這很少見。") };

    static readonly Vector3 PantrySpot = new Vector3(-7.4f, 0, 4.8f);

    IEnumerator Drinks(Level lv, CharacterController cc, Action<int, string> report)
    {
        Font f = DayManager.UiFont;
        Order[] left = Orders.GroupBy(o => o.who).Select(g => g.ElementAt(rng.Next(g.Count()))).ToArray();
        int total = left.Length, mistakes = 0;
        var open = new List<Order>(left);
        var held = new List<Drink>();
        var cups = new List<GameObject>();

        RectTransform list = Ui.Rect("Orders", ui.transform, new Color(0.07f, 0.07f, 0.09f, 0.85f), new Vector2(0, 0.5f), new Vector2(20, 20), new Vector2(430, 500));
        list.GetComponent<Image>().raycastTarget = false;
        Text listText = Ui.Label(list, "", 25, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(394, 470), f, TextAnchor.UpperLeft);
        RectTransform tray = null;
        string trayKey = "";

        void Refresh()
        {
            listText.text = string.Join("\n\n", left.Select(o => open.Contains(o) ? $"<color=#ffc25a>{Name(o.who)}</color>\n{o.clue}" : $"<color=#7fd18a>{Name(o.who)}　送到了</color>"));
            foreach (GameObject c in cups) Destroy(c);
            cups.Clear();
            // 杯子拿在手上：CarryCups 把手彎到胸前，每一格把杯子放到手掌上
            if (!player.TryGetComponent(out CarryCups carry)) carry = player.gameObject.AddComponent<CarryCups>();   // 不用 ??：Unity 編輯器裡找不到元件會回傳假的 null
            carry.cups.Clear();
            for (int i = 0; i < held.Count; i++)
            {
                GameObject cup = Prop(PrimitiveType.Cylinder, held[i].color, null, player.transform.position, new Vector3(0.08f, 0.075f, 0.08f));
                Prop(PrimitiveType.Cylinder, new Color(0.95f, 0.95f, 0.93f), cup.transform, new Vector3(0, 1.02f, 0), new Vector3(1.08f, 0.06f, 1.08f));   // 白色杯蓋
                cups.Add(cup);
                carry.cups.Add(cup.transform);
            }
            trayKey = "";   // 下一格重排按鈕
        }

        void Give(Order o, Drink d)
        {
            Animator a = Who(o.who);
            if (o.drink == d.name)
            {
                open.Remove(o);
                held.Remove(d);
                ErrandDone++;
                office.Toast($"{Name(o.who)}：{o.thanks}", new Color32(0x2f, 0x8f, 0x56, 255));
                Emote(a, Mood.Happy);
                sfx.PlayOneShot(tickHigh);
            }
            else
            {
                mistakes++;
                office.Toast($"{Name(o.who)}：{d.name}？這不是我點的。", new Color32(0xc4, 0x3a, 0x32, 255));
                Emote(a, Mood.Question);
                sfx.PlayOneShot(buzz);
            }
            Refresh();
        }

        // 下面那一排按鈕：在茶水間是菜單，在同事旁邊是手上的杯子
        void Tray(string key, string title, List<(string text, Color color, Action click)> items)
        {
            if (key == trayKey) return;
            trayKey = key;
            if (tray) Destroy(tray.gameObject);
            tray = null;
            if (items.Count == 0) return;
            float w = Mathf.Max(520, items.Count * 172 + 20);
            tray = Ui.Rect("Tray", ui.transform, new Color(0.07f, 0.07f, 0.09f, 0.9f), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(w, 170));
            Ui.Label(tray, title, 26, Gold, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(w - 20, 36), f, TextAnchor.MiddleCenter);
            for (int i = 0; i < items.Count; i++)
            {
                (string text, Color color, Action click) = items[i];
                Vector2 pos = new Vector2((i - (items.Count - 1) / 2f) * 172, -18);
                Button b = Ui.Button(tray, text, Paper, Ink, pos, new Vector2(162, 90), f, () => click());
                b.GetComponentInChildren<Text>().fontSize = 28;
                Ui.Rect("Color", b.transform, color, new Vector2(0.5f, 0), Vector2.zero, new Vector2(162, 10));
            }
        }

        Refresh();
        float left0 = lv.seconds, leg = 0;
        Vector3? lastGoal = null;
        while (open.Count > 0 && left0 > 0)
        {
            left0 -= Time.deltaTime;
            Vector3 me = player.transform.position;
            bool pantry = Flat(PantrySpot - me).magnitude < 1.7f;
            Order near = open.OrderBy(o => Flat(Who(o.who).transform.position - me).magnitude).First();
            if (Flat(Who(near.who).transform.position - me).magnitude > MeetRange) near = null;

            if (pantry)
                Tray("menu" + held.Count, held.Count < 2 ? $"要拿哪一杯？（手上 {held.Count} 杯，最多 2 杯）" : "手拿滿了，先送過去；點手上的可以放回去",
                    held.Count < 2
                    ? Menu.Select(d => (d.name, d.color, (Action)(() => { held.Add(d); sfx.PlayOneShot(tick); Refresh(); }))).ToList()
                    : held.Select(d => ("放回\n" + d.name, d.color, (Action)(() => { held.Remove(d); Refresh(); }))).ToList());
            else if (near != null && held.Count > 0)
                Tray("give" + near.who + held.Count, $"要給{Name(near.who)}哪一杯？", held.Select(d => (d.name, d.color, (Action)(() => Give(near, d)))).ToList());
            else Tray("none", "", new List<(string, Color, Action)>());

            // 箭頭：手上沒東西就去茶水間；有東西就指最近的同事（不會洩漏答案）。自動試玩才直接走去對的人那裡
            Order target = held.Count == 0 ? null
                : AutoWalk ? open.FirstOrDefault(o => held.Any(d => d.name == o.drink))
                : open.Where(o => o != near).OrderBy(o => Flat(Who(o.who).transform.position - me).magnitude).FirstOrDefault();
            autoGoal = target == null ? PantrySpot : target.who == "boss" ? boss.transform.position + new Vector3(-0.9f, 0, -0.3f) : Who(target.who).transform.position + new Vector3(0.9f, 0, -0.3f);
            if (autoGoal != lastGoal) { lastGoal = autoGoal; leg = Time.time; }
            if (AutoWalk && Time.time - leg >= LegSeconds)
            {
                if (Flat(autoGoal.Value - me).magnitude > 0.3f) Teleport(cc, autoGoal.Value);
                else if (target != null) Give(target, held.First(d => d.name == target.drink));
                else held.AddRange(open.Take(2).Select(o => Menu.First(d => d.name == o.drink)));
                if (target == null) Refresh();
            }

            hud.text = held.Count == 0 ? $"跟著箭頭去茶水間拿飲料　還有 {open.Count} 位　{left0:0} 秒" : $"看左邊的線索，拿給對的人　還有 {open.Count} 位　{left0:0} 秒";
            WalkStep(cc);
            yield return null;
        }
        if (tray) Destroy(tray.gameObject);
        foreach (GameObject c in cups) Destroy(c);
        Destroy(list.gameObject);
        int sent = total - open.Count;
        if (open.Count == 0) report(Mathf.Max(1, 3 - mistakes), mistakes == 0 ? $"{total} 杯全部送對，而且沒有送錯過！" : $"{total} 杯都送到了，中間送錯 {mistakes} 次");
        else report(sent * 2 >= total ? 1 : 0, $"時間到！送到 {sent} / {total} 杯");
    }

    // ───── 零食大作戰 ─────
    const float SightRange = 4.5f, SightAngle = 35f, BossSpeed = 1.2f;

    class Snack { public string name, joke; public Color color; public Snack(string n, string j, byte r, byte g, byte b) { name = n; joke = j; color = new Color32(r, g, b, 255); } }
    static readonly Snack[] Snacks_ = {
        new Snack("洋芋片", "打開之後，一半是空氣。跟我們的時程表一樣。", 0xf2, 0xc0, 0x2e),
        new Snack("機房的綠色乖乖", "你拿走的那一秒，伺服器的燈閃了一下。", 0x2f, 0xae, 0x66),
        new Snack("巧克力", "包裝上寫「小美的，不要動」。你沒看到。", 0x6b, 0x3a, 0x22),
        new Snack("泡麵", "加班三大神器之一。另外兩個是咖啡跟眼淚。", 0xe2, 0x45, 0x3c),
        new Snack("布丁", "有效期限是昨天。工程師的胃沒有例外處理。", 0xf6, 0xdc, 0x7a),
        new Snack("軟糖", "公司福利一年的預算，都在這一包裡了。", 0xd9, 0x5c, 0xa8) };
    static readonly Vector3[] SnackSpots = { new Vector3(5.6f, 0, -4.5f), new Vector3(8.2f, 0, -0.7f), new Vector3(-1.6f, 0, 5.2f), new Vector3(-6.9f, 0, 4.9f), new Vector3(4.2f, 0, 3), new Vector3(0.6f, 0, -5.6f), new Vector3(8, 0, -5.6f), new Vector3(-8.8f, 0, 2.6f) };
    static readonly Vector3[] Patrol = { new Vector3(2.4f, 0, 0.6f), new Vector3(6.8f, 0, 0.6f), new Vector3(6.8f, 0, -2.6f), new Vector3(1.4f, 0, -3.4f), new Vector3(1, 0, 3.6f), new Vector3(-6.5f, 0, 3.2f), new Vector3(-1, 0, 3.2f) };

    IEnumerator Snacks(Level lv, CharacterController cc, Action<int, string> report)
    {
        // 零食放在走得到的地方（家具之後搬動也不會卡關）
        var path = new List<Vector3>();
        var spots = SnackSpots.Where(p => FindRoute(StandSpot, p, path)).OrderBy(_ => rng.Next()).Take(5).ToList();
        var kinds = Snacks_.OrderBy(_ => rng.Next()).ToArray();
        var snacks = new List<(GameObject go, Snack kind)>();
        var beams = new Dictionary<GameObject, GameObject>();
        for (int i = 0; i < spots.Count; i++)
        {
            GameObject bag = Prop(PrimitiveType.Cube, kinds[i].color, null, spots[i] + Vector3.up * 0.5f, new Vector3(0.3f, 0.4f, 0.12f));
            // 一道光柱：隔著隔板也看得到零食在哪（2026-12-21 試玩：搞不懂怎麼玩）
            beams[bag] = Prop(PrimitiveType.Cylinder, new Color(1f, 0.85f, 0.3f), null, spots[i] + Vector3.up * 1.95f, new Vector3(0.05f, 1.1f, 0.05f));
            snacks.Add((bag, kinds[i]));
        }
        int total = snacks.Count, caughtHere = 0;
        // 左邊的任務清單：一直看得到現在要做什麼
        RectTransform goals = Ui.Rect("Snack Goals", ui.transform, new Color(0.07f, 0.07f, 0.09f, 0.85f), new Vector2(0, 0.5f), new Vector2(20, 20), new Vector2(430, 330));
        goals.GetComponent<Image>().raycastTarget = false;
        Text goalText = Ui.Label(goals, "", 25, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(394, 300), DayManager.UiFont, TextAnchor.UpperLeft);

        // 主管借玩家的走路動作來巡邏，結束再還給他
        RuntimeAnimatorController bossCtrl = boss.runtimeAnimatorController;
        boss.runtimeAnimatorController = player.runtimeAnimatorController;
        boss.Play("Walk");
        GameObject sight = Flatlay("Boss Sight", RingMesh(0, SightRange, -SightAngle, SightAngle), new Color(0.9f, 0.15f, 0.1f, 0.35f));
        var bossRoute = new List<Vector3>();
        int stop = 0, corner = 0;
        float bossWait = 0, safeUntil = Time.time + 2, leg = Time.time, left = lv.seconds;
        Vector3? lastGoal = null;
        bool home = false;

        while (left > 0 && !home)
        {
            left -= Time.deltaTime;
            Vector3 me = player.transform.position;

            // 主管：走到下一個巡邏點
            if (Time.time >= bossWait)
            {
                if (corner >= bossRoute.Count)
                {
                    stop = (stop + 1) % Patrol.Length;
                    corner = FindRoute(boss.transform.position, Patrol[stop], bossRoute) ? 1 : bossRoute.Count;   // 走不到就換下一點，不要穿牆
                }
                else
                {
                    Vector3 to = Flat(bossRoute[corner] - boss.transform.position);
                    if (to.magnitude < 0.08f) corner++;
                    else
                    {
                        boss.transform.position += Vector3.ClampMagnitude(to.normalized * BossSpeed * Time.deltaTime, to.magnitude);
                        boss.transform.rotation = Quaternion.RotateTowards(boss.transform.rotation, Quaternion.LookRotation(to), 160 * Time.deltaTime);
                    }
                }
            }
            sight.transform.SetPositionAndRotation(Flat(boss.transform.position) + Vector3.up * 0.04f, Quaternion.Euler(0, boss.transform.eulerAngles.y, 0));

            if (Time.time > safeUntil && Sees(boss.transform, me))
            {
                caughtHere++;
                sfx.PlayOneShot(buzz);
                Emote(boss, Mood.Angry);
                office.Toast(CaughtLines[(caughtHere - 1) % CaughtLines.Length] + "（被抓：送回座位、少 1 顆星，零食不會被沒收）", new Color32(0xc4, 0x3a, 0x32, 255));
                hud.text = "被主管看到了！";
                Halt(cc);
                HideGuide();
                boss.CrossFadeInFixedTime("Idle", 0.15f);
                yield return new WaitForSeconds(1.5f);
                boss.CrossFadeInFixedTime("Walk", 0.15f);
                Teleport(cc, StandSpot);
                safeUntil = Time.time + 3;   // 剛回座位先給一點時間，免得連續被抓
                leg = Time.time;
                continue;
            }

            for (int i = snacks.Count - 1; i >= 0; i--)
            {
                (GameObject go, Snack kind) = snacks[i];
                go.transform.SetPositionAndRotation(new Vector3(go.transform.position.x, 0.55f + 0.08f * Mathf.Sin(Time.time * 3 + i), go.transform.position.z), Quaternion.Euler(0, Time.time * 90, 0));
                if (Flat(go.transform.position - me).magnitude > 0.9f) continue;
                office.Toast($"拿到{kind.name}！{kind.joke}", new Color32(0x2f, 0x8f, 0x56, 255));
                sfx.PlayOneShot(tickHigh);
                Emote(player, Mood.Happy);
                Destroy(go);
                Destroy(beams[go]);
                snacks.RemoveAt(i);
                ErrandDone++;
            }

            autoGoal = snacks.Count == 0 ? StandSpot : Flat(snacks.OrderBy(s => Flat(s.go.transform.position - me).magnitude).First().go.transform.position);
            if (snacks.Count == 0 && Flat(StandSpot - me).magnitude < 0.8f) home = true;
            if (autoGoal != lastGoal) { lastGoal = autoGoal; leg = Time.time; }
            if (AutoWalk && Time.time - leg >= LegSeconds) { Teleport(cc, autoGoal.Value); leg = Time.time; }

            hud.text = snacks.Count == 0 ? $"都拿到了！快回座位　{left:0} 秒" : $"零食 {total - snacks.Count} / {total}　別踩到紅色區域　{left:0} 秒";
            string Done(bool ok) => ok ? "<color=#7fd18a>✔</color>" : "<color=#ffc25a>▶</color>";
            goalText.text = $"{Done(snacks.Count == 0)} 撿零食 {total - snacks.Count} / {total}\n　跟著地上的黃色箭頭，找發光的柱子\n\n"
                + $"<color=#ff7a6a>✖</color> 別走進主管前面的紅色扇形\n　隔板、櫃子擋得住他的視線\n\n"
                + $"{(snacks.Count == 0 ? "<color=#ffc25a>▶</color>" : "　")} 全部拿到後，走回自己的座位\n\n被抓 {caughtHere} 次（每次少 1 顆星）";
            WalkStep(cc);
            yield return null;
        }

        foreach ((GameObject go, Snack _) in snacks) { Destroy(go); Destroy(beams[go]); }
        Destroy(goals.gameObject);
        Destroy(sight);
        boss.runtimeAnimatorController = bossCtrl;
        int got = total - snacks.Count;
        if (home)
        {
            life++;   // 有吃東西、有休息
            report(Mathf.Max(1, 3 - caughtHere), caughtHere == 0 ? $"{total} 包零食全部到手，主管完全沒發現！" : $"{total} 包零食到手，被主管看到 {caughtHere} 次");
        }
        else report(got * 2 >= total ? 1 : 0, $"時間到！拿到 {got} / {total} 包");
    }

    static readonly string[] CaughtLines = { "主管 Joe：你的座位好像不在這裡？", "主管 Joe：在運動嗎？運動完回去工作。", "主管 Joe：我不問你手上那包是誰的。" };

    // 看得到：距離夠近、在前方的角度裡，而且中間沒有東西擋住（從胸口的高度看，隔板擋得住）
    static bool Sees(Transform who, Vector3 target)
    {
        Vector3 to = Flat(target - who.position);
        if (to.magnitude > SightRange || Vector3.Angle(Flat(who.forward), to) > SightAngle) return false;
        Vector3 eye = Flat(who.position) + Vector3.up;
        foreach (RaycastHit h in Physics.RaycastAll(eye, to.normalized, to.magnitude - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.transform.IsChildOf(who)) return false;
        return true;
    }

    // 小道具：用基本形狀做，材質跟人物用同一種（打包時一定會帶進去）
    GameObject Prop(PrimitiveType type, Color color, Transform parent, Vector3 pos, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());   // 不要擋路
        go.GetComponent<Renderer>().material = new Material(player.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.shader) { color = color };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        return go;
    }
}
