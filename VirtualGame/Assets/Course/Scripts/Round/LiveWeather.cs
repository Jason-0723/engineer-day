using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// 真實天氣：遊戲開始時向 Open-Meteo（免金鑰）問桃園龜山現在的天氣，換成辦公室的陰雨程度
// 連不上網路、逾時、回傳格式不對：Ok 維持 false，遊戲照 levels.json 的劇本天氣走
// 【怎麼讀這個檔】Fetch 上網問 → Read 把回來的文字變成資料 → Describe 把天氣代碼翻成中文和陰暗程度
public class LiveWeather
{
    const string Url = "https://api.open-meteo.com/v1/forecast?latitude=24.99&longitude=121.34&current=temperature_2m,weather_code&timezone=Asia%2FTaipei";

    // 這兩個類別的欄位名稱要和網站回傳的 JSON 一樣，JsonUtility 才對得起來
    [Serializable] class Reply { public Current current; }
    [Serializable] class Current { public string time; public float temperature_2m; public int weather_code; }

    public bool Ok { get; private set; }
    public float Gloom { get; private set; }   // 0 晴、0.45 陰、0.75 雨、1 雷雨
    public string Text { get; private set; } = "真實天氣：讀取中⋯⋯";

    // IEnumerator 是協程：yield return 會先讓遊戲繼續跑，等網路回來再接著做，畫面不會卡住
    // 最多等 6 秒；失敗只換一句文字，遊戲照常玩
    public IEnumerator Fetch()
    {
        using UnityWebRequest r = UnityWebRequest.Get(Url);
        r.timeout = 6;
        yield return r.SendWebRequest();
        if (r.result != UnityWebRequest.Result.Success || !Read(r.downloadHandler.text)) Text = "真實天氣：連不上網路，改用劇本天氣";
        Debug.Log("[Weather] " + Text);
    }

    // 和連網分開寫，測試時直接丟一段文字進來就能檢查，不用真的上網
    public bool Read(string json)
    {
        Reply reply = null;
        try { reply = JsonUtility.FromJson<Reply>(json); } catch (ArgumentException) { }   // 需要登入的 Wi-Fi 會回傳網頁，不是 JSON
        Current c = reply?.current;
        if (c == null || string.IsNullOrEmpty(c.time)) return false;
        (string name, float gloom) = Describe(c.weather_code);
        Gloom = gloom;
        Text = $"真實天氣：桃園龜山 {Mathf.RoundToInt(c.temperature_2m)}°C {name}（{c.time.Replace('T', ' ')}，資料來源 Open-Meteo）";
        return Ok = true;
    }

    // WMO 天氣代碼
    // 由上往下比，第一個符合的就用；所以要從數字大的開始寫
    static (string, float) Describe(int code) =>
        code >= 95 ? ("雷雨", 1f) :
        code >= 85 && code <= 86 || code >= 71 && code <= 77 ? ("下雪", 0.45f) :
        code >= 51 ? ("下雨", 0.75f) :
        code >= 45 ? ("起霧", 0.45f) :
        code == 3 ? ("陰", 0.45f) :
        code == 2 ? ("多雲", 0.2f) : ("晴", 0f);
}
