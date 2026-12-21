using System.Collections.Generic;
using UnityEngine;

// 拿飲料：沒有現成的端杯子動作，走路動畫算完後用 IK 把手彎到胸前，杯子黏在手掌上
// 一杯用右手；兩杯就左右手各一杯。放下杯子時手慢慢放回去，不會瞬間彈開
[DefaultExecutionOrder(100)]
public class CarryCups : MonoBehaviour
{
    public readonly List<Transform> cups = new List<Transform>();
    Animator a;
    float w;

    public float Weight => w;   // 給測試：手有沒有真的抬起來

    void Awake()
    {
        a = GetComponent<Animator>();
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    void LateUpdate()
    {
        cups.RemoveAll(c => !c);
        w = Mathf.MoveTowards(w, cups.Count > 0 ? 1 : 0, Time.deltaTime * 4);
        if (w <= 0) return;
        Vector3 fwd = transform.forward, right = transform.right;
        float chest = a.GetBoneTransform(HumanBodyBones.RightUpperArm).position.y - 0.33f;
        // 右手拿第 1 杯；第 2 杯在左手（只有一杯時左手照走路動畫擺）
        for (int i = 0; i < 2; i++)
        {
            bool left = i == 1;
            float side = left ? -1 : 1;
            Transform up = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform low = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            float wi = left && cups.Count < 2 ? 0 : w;
            Vector3 goal = Vector3.Lerp(hand.position, new Vector3(transform.position.x, chest, transform.position.z) + fwd * 0.3f + right * side * 0.13f, wi);
            Vector3 hint = Vector3.Lerp((low.position - up.position).normalized, Vector3.down + right * side * 0.6f - fwd * 0.2f, wi);
            Handshake.TwoBone(up, low, hand, goal, hint);
            if (i < cups.Count)
            {
                // 杯子貼在掌心內側（往身體中線偏一個杯身），手是從旁邊握住；放在手腕上會像插在手裡（2026-12-21 試玩）
                Transform c = cups[i];
                Transform finger = Bone(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                Vector3 palm = finger ? (hand.position + finger.position) / 2 : hand.position;
                c.position = palm - right * side * 0.065f + fwd * 0.01f;
                c.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
        }
    }

    Transform Bone(HumanBodyBones b) => a.GetBoneTransform(b);
}
