using UnityEngine;
using UnityEngine.UI;

// 下雨天的窗外：每扇窗戶前面貼一張畫布，最底下是灰灰的城市（含玻璃上的水珠），上面兩層雨絲往下捲
// 圖都是程式畫的；雨停了就整張淡出，露出原本亮亮的窗戶
// 【怎麼讀這個檔】Create 在每扇窗戶蓋一張 → Paint／Streaks 畫圖 → Show 每一格由 OfficeLife 呼叫，讓雨往下掉
public class RainWindow : MonoBehaviour
{
    const float W = 2.2f, H = 1.4f;   // 窗戶的大小（公尺，和 OfficeBuilder 的 Window 一樣）
    static Texture2D city, rain;

    CanvasGroup group;
    RawImage view, far, near;

    public static RainWindow Create(Transform window)
    {
        if (!city) { city = Paint(1024, 652); rain = Streaks(256); }
        var c = new GameObject("Rain View").AddComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)c.transform;
        rt.sizeDelta = new Vector2(W, H);
        // 窗戶在西牆：往室內移一點貼在玻璃前面，正面朝東（室內）
        rt.SetPositionAndRotation(window.position + new Vector3(0.03f, 0, 0), Quaternion.LookRotation(Vector3.left));
        var r = c.gameObject.AddComponent<RainWindow>();
        r.group = c.gameObject.AddComponent<CanvasGroup>();
        r.view = r.Layer(city, Color.white);
        r.far = r.Layer(rain, new Color(0.85f, 0.9f, 1f, 0.35f));
        r.near = r.Layer(rain, new Color(0.9f, 0.95f, 1f, 0.6f));
        return r;
    }

    RawImage Layer(Texture t, Color c)
    {
        var img = new GameObject(t.name).AddComponent<RawImage>();
        img.transform.SetParent(transform, false);
        img.rectTransform.anchorMin = Vector2.zero; img.rectTransform.anchorMax = Vector2.one;
        img.rectTransform.sizeDelta = Vector2.zero;
        img.texture = t; img.color = c; img.raycastTarget = false;
        return img;
    }

    // amount：雨多大（0 就關掉）；light：外面多亮（晚上暗、閃電亮）
    public void Show(float amount, float light)
    {
        gameObject.SetActive(amount > 0);
        if (amount <= 0) return;
        group.alpha = amount;
        view.color = new Color(light, light, light);
        far.uvRect = new Rect(0, Time.time * 2.2f % 1, 2.4f * W / H, 2.4f);   // 遠的雨：細、慢
        near.uvRect = new Rect(0.37f, Time.time * 1.9f % 1, 1.1f * W / H, 1.1f);   // 近的雨：粗、快
    }

    static Texture2D Paint(int w, int h)
    {
        var px = new Color[w * h];
        var r = new System.Random(5);
        float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
        for (int y = 0; y < h; y++)
        {
            Color sky = Color.Lerp(new Color(0.60f, 0.65f, 0.70f), new Color(0.34f, 0.39f, 0.46f), y / (float)h);
            for (int x = 0; x < w; x++) px[y * w + x] = sky;
        }
        // 三排大樓：越遠越淡、越高；有些窗戶亮著燈
        for (int row = 0; row < 3; row++)
        {
            Color wall = Color.Lerp(new Color(0.50f, 0.55f, 0.61f), new Color(0.19f, 0.23f, 0.29f), row / 2f);
            for (int x0 = -20; x0 < w;)
            {
                int bw = (int)R(60, 130), top = (int)(h * (R(0.42f, 0.74f) - row * 0.13f));
                for (int y = 0; y < top; y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x0 + bw); x++) px[y * w + x] = wall;
                for (int y = top - 22; y > 0; y -= 22)
                    for (int x = x0 + 10; x < x0 + bw - 14; x += 18)
                    {
                        Color lit = R(0, 1) < 0.28f ? Color.Lerp(wall, new Color(1f, 0.82f, 0.5f), 0.35f + row * 0.25f) : wall * 0.86f;
                        for (int j = 0; j < 11; j++) for (int i = 0; i < 9; i++)
                            if (x + i >= 0 && x + i < w) px[Mathf.Max(0, y - j) * w + x + i] = lit;
                    }
                x0 += bw + (int)R(0, 14);
            }
        }
        // 玻璃上的水珠：上面暗、下面亮（水珠裡的影像是倒的）
        for (int n = 0; n < 260; n++)
        {
            float cx = R(0, w), cy = R(0, h), rad = R(1.5f, 7f);
            for (int y = Mathf.Max(0, (int)(cy - rad)); y < Mathf.Min(h, cy + rad); y++)
                for (int x = Mathf.Max(0, (int)(cx - rad)); x < Mathf.Min(w, cx + rad); x++)
                {
                    float dx = (x - cx) / rad, dy = (y - cy) / rad;
                    if (dx * dx + dy * dy > 1) continue;
                    px[y * w + x] = Color.Lerp(px[y * w + x], dy < 0 ? new Color(0.82f, 0.87f, 0.92f) : new Color(0.2f, 0.24f, 0.3f), 0.45f * Mathf.Abs(dy) + 0.1f);
                }
        }
        return Make("City", w, h, px);
    }

    // 雨絲：一條條有點斜的白線，頭尾淡掉；上下左右都接得起來，才能一直往下捲
    static Texture2D Streaks(int s)
    {
        var px = new Color[s * s];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, 0);
        var r = new System.Random(9);
        for (int n = 0; n < 70; n++)
        {
            int x0 = r.Next(s), y0 = r.Next(s), len = r.Next(22, 60);
            float a = 0.35f + 0.65f * (float)r.NextDouble();
            for (int j = 0; j < len; j++)
            {
                // 斜線落在兩個像素中間時，兩格各分一點，邊緣才不會一階一階的
                float x = j / 12f, right = x % 1, v = a * Mathf.Sin(Mathf.PI * j / len);
                int row = (y0 + j) % s * s, l = row + (x0 + (int)x) % s, k = row + (x0 + (int)x + 1) % s;
                px[l].a = Mathf.Max(px[l].a, v * (1 - right));
                px[k].a = Mathf.Max(px[k].a, v * right);
            }
        }
        Texture2D t = Make("Rain Streaks", s, s, px);
        t.wrapMode = TextureWrapMode.Repeat;
        return t;
    }

    static Texture2D Make(string name, int w, int h, Color[] px)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}
