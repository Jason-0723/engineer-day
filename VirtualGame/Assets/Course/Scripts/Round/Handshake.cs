using UnityEngine;

// 握手：沒有現成動作檔，動畫算完後用兩段式 IK 把兩人的右手帶到中間同一點，身高、臂長不同也握得到
[DefaultExecutionOrder(100)]
public class Handshake : MonoBehaviour
{
    const float Reach = 0.5f, Release = 0.5f, Shakes = 1.6f;
    public float Hold = Shakes;   // 結局會握久一點（設成 1.6 的倍數，搖手的動作才會剛好收尾）
    float Seconds => Reach + Hold + Release;
    Animator a, b;
    float t;

    public bool Holding => t > Reach && t < Reach + Hold;
    public float ReleaseWeight => Mathf.SmoothStep(0, 1, (t - Reach - Hold) / Release);
    public bool Done => t >= Seconds;
    public float PalmGap => Vector3.Distance(Palm(a), Palm(b));

    public static Handshake Begin(Animator a, Animator b)
    {
        Handshake h = a.gameObject.AddComponent<Handshake>();
        h.a = a; h.b = b;
        a.cullingMode = b.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // 動畫停更時，LateUpdate 的旋轉會一幀一幀疊上去
        return h;
    }

    void LateUpdate()
    {
        t += Time.deltaTime;
        if (Done) return;
        float w = Mathf.SmoothStep(0, 1, t / Reach) - ReleaseWeight;
        Lean(a, w); Lean(b, w);
        Vector3 sa = Bone(a, HumanBodyBones.RightUpperArm).position, sb = Bone(b, HumanBodyBones.RightUpperArm).position;
        Vector3 meet = (a.transform.position + b.transform.position) / 2;
        meet.y = (sa.y + sb.y) / 2 - 0.32f;
        if (Holding) meet.y += 0.03f * Mathf.Sin((t - Reach) / Shakes * Mathf.PI * 6);   // 上下搖三下
        Arm(a, meet, w); Arm(b, meet, w);
    }

    static Transform Bone(Animator p, HumanBodyBones b) => p.GetBoneTransform(b);

    static Vector3 Palm(Animator p)
    {
        Transform hand = Bone(p, HumanBodyBones.RightHand), finger = Bone(p, HumanBodyBones.RightMiddleProximal);
        return finger ? (hand.position + finger.position) / 2 : hand.position;
    }

    static void Lean(Animator p, float w) => Bone(p, HumanBodyBones.Spine).Rotate(p.transform.right, 7 * w, Space.World);

    static void Arm(Animator p, Vector3 meet, float w)
    {
        Transform up = Bone(p, HumanBodyBones.RightUpperArm), low = Bone(p, HumanBodyBones.RightLowerArm), hand = Bone(p, HumanBodyBones.RightHand);
        Vector3 fwd = p.transform.forward, right = p.transform.right;
        Quaternion before = hand.rotation;
        Vector3 goal = Vector3.Lerp(hand.position, meet - fwd * 0.06f + right * 0.035f, w);
        Vector3 hint = Vector3.Lerp((low.position - up.position).normalized, Vector3.down + right * 0.35f - fwd * 0.3f, w);
        TwoBone(up, low, hand, goal, hint);

        // 手掌：手指朝前、拇指朝上（各家骨架軸向不同，用手指的位置推算）
        Transform mid = Bone(p, HumanBodyBones.RightMiddleProximal), thumb = Bone(p, HumanBodyBones.RightThumbProximal);
        if (!mid || !thumb) return;
        Quaternion now = Quaternion.LookRotation(mid.position - hand.position, thumb.position - hand.position);
        Quaternion shake = Quaternion.LookRotation(fwd + Vector3.down * 0.15f, Vector3.up) * Quaternion.Inverse(now) * hand.rotation;
        hand.rotation = Quaternion.Slerp(before, shake, w);
        for (HumanBodyBones f = HumanBodyBones.RightIndexProximal; f <= HumanBodyBones.RightLittleDistal; f++)   // 四指往掌心彎，握住對方
            if (Bone(p, f) is Transform j && j) j.Rotate(Vector3.up, (((int)f - (int)HumanBodyBones.RightIndexProximal) % 3 == 0 ? -4 : -18) * w, Space.World);   // 指根幾乎不彎，不然指尖會刺穿對方的手
    }

    // 兩段式 IK：轉上臂和前臂，讓手腕到 goal；手肘往 hint 那邊彎（拿杯子也用這個）
    public static void TwoBone(Transform up, Transform low, Transform hand, Vector3 goal, Vector3 hint)
    {
        float l1 = Vector3.Distance(up.position, low.position), l2 = Vector3.Distance(low.position, hand.position);
        Vector3 dir = (goal - up.position).normalized;
        float d = Mathf.Clamp(Vector3.Distance(goal, up.position), Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.995f);
        float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2 * l1 * d), -1, 1);
        Vector3 bend = Vector3.ProjectOnPlane(hint, dir).normalized;
        Vector3 elbow = up.position + dir * (l1 * cos) + bend * (l1 * Mathf.Sqrt(1 - cos * cos));
        Vector3 wrist = up.position + dir * d;
        up.rotation = Quaternion.FromToRotation(low.position - up.position, elbow - up.position) * up.rotation;
        low.rotation = Quaternion.FromToRotation(hand.position - low.position, wrist - low.position) * low.rotation;
    }
}
