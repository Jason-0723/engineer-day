using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 上班第一天：站起來，自己走過去跟同事打招呼
// 跟 JohnLemon 一樣：WASD／方向鍵走路、鏡頭跟在你後上方（滑鼠右鍵拖曳或 Q／E 可以轉）；地板有箭頭帶路（畫在 CampaignDirector.Guide.cs）；走到同事旁邊聊天時，換成從兩人側邊拍的鏡頭
public partial class CampaignDirector
{
    public bool AutoWalk;   // 自動試玩：直接站到下一位同事旁邊
    public float AutoWalkSeconds;   // 模擬真人：先朝同事走這麼久，還沒到才瞬移（0 ＝ 立刻瞬移）
    Vector3? autoGoal;
    bool walking, wasMoving;
    const float WalkSpeed = 2.4f, MeetRange = 1.5f;
    float walkYaw;   // 走路鏡頭繞著你轉了幾度
    float camYaw;    // 鏡頭現在的角度：慢慢追上 walkYaw
    static readonly Vector3 WalkCamOffset = new Vector3(0, 2.6f, -3.2f);
    Vector3 StandSpot => seat.position + seat.rotation * new Vector3(0, 0, -0.7f);

    IEnumerator MeetCoworkers(Say[] lines)
    {
        // 台詞依「誰在說」分組，你的回話跟著前一個人
        var order = new List<Animator>();
        var says = new Dictionary<Animator, List<Say>>();
        Animator cur = null;
        foreach (Say s in lines ?? new Say[0])
        {
            if (!Allowed(s.ifFlag, s.notFlag)) continue;
            if (s.who != "you") cur = Who(s.who);
            if (cur == null) continue;
            if (!says.ContainsKey(cur)) { says[cur] = new List<Say>(); order.Add(cur); }
            says[cur].Add(s);
        }

        if (!order.Contains(boss)) boss.gameObject.SetActive(false);   // 主管的位子在學長旁邊，會跟你站在同一點；坐回座位（SitAtDesk）時再出現
        CharacterController cc = StandUp();
        walking = true;
        hud.gameObject.SetActive(true);
        // 提示字加深色底：不然會跟後面同事頭上的名牌疊在一起看不清楚
        RectTransform back = Ui.Rect("Walk Hint Back", hud.transform.parent, new Color(0, 0, 0, 0.6f), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(760, 56));
        back.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        back.SetSiblingIndex(hud.transform.GetSiblingIndex());
        // 先讓玩家試一次轉視角，會了才開始找人
        while (!AutoWalk && Mathf.Abs(walkYaw) < 20)
        {
            hud.text = "先試試看：按住滑鼠右鍵左右拖，或按 Q／E 轉視角";
            WalkStep(cc);
            yield return null;
        }
        while (order.Count > 0)
        {
            hud.text = $"WASD 走路、Q／E 轉視角，跟著地上的箭頭去打招呼（還有 {order.Count} 位）";
            Animator near = null;
            float t0 = Time.time;
            autoGoal = order[0].transform.position + new Vector3(0.9f, 0, -0.3f);
            while (near == null)
            {
                if (AutoWalk && Time.time - t0 >= AutoWalkSeconds) Teleport(cc, autoGoal.Value);
                WalkStep(cc);
                foreach (Animator a in order) if (Flat(a.transform.position - player.transform.position).magnitude < MeetRange) near = a;
                yield return null;
            }
            Halt(cc);
            HideGuide();
            // 同事站起來握手，兩人面對面站著聊（參考握手照片）；聊完坐回去
            RuntimeAnimatorController seatCtrl = near.runtimeAnimatorController;
            Vector3 seatPos = near.transform.position;
            Quaternion seatRot = near.transform.rotation;
            Vector3 toMe = Flat(player.transform.position - seatPos).normalized;
            near.runtimeAnimatorController = boss.runtimeAnimatorController;   // 借主管的站姿、說話動作
            near.transform.SetPositionAndRotation(seatPos + toMe * 0.6f, Quaternion.LookRotation(toMe));
            Vector3 me = near.transform.position + toMe * 0.9f;   // 伸手握得到的距離
            Teleport(cc, new Vector3(me.x, player.transform.position.y, me.z));
            player.transform.rotation = Quaternion.LookRotation(-toMe);
            yield return ShakeHands(near);
            foreach (Say s in says[near])
            {
                if (s.who == "you") yield return PlayerSays(s.text, false);
                else yield return Says(s.who, s.text, "Talk");
                trust = Mathf.Clamp(trust + s.trust, 0, 100);
            }
            near.runtimeAnimatorController = seatCtrl;
            near.transform.SetPositionAndRotation(seatPos, seatRot);
            bar.SetActive(false);
            order.Remove(near);
            Cut(walkCam, null);   // 聊完回到跟在你後面的鏡頭
        }

        hud.text = "打完招呼了，走回自己的座位";
        float back0 = Time.time;
        autoGoal = StandSpot;
        while (Flat(StandSpot - player.transform.position).magnitude > 0.8f)
        {
            if (AutoWalk && Time.time - back0 >= AutoWalkSeconds) Teleport(cc, StandSpot);
            WalkStep(cc);
            yield return null;
        }
        Halt(cc);
        autoGoal = null;
        HideGuide();
        hud.gameObject.SetActive(false);
        Destroy(back.gameObject);
        walking = false;
        cc.enabled = false;   // 坐下後由導演直接擺位置
        SitAtDesk();
    }

    // 握手：側面半身鏡頭（看得到兩張臉和握住的手），放手時慢慢拉回講話的鏡頭
    IEnumerator ShakeHands(Animator other)
    {
        player.CrossFadeInFixedTime("Idle", 0.2f);
        TalkShot(other);
        Vector3 center = (player.transform.position + other.transform.position) / 2 + Vector3.up * 1.32f;
        Quaternion talkRot = twoShot.transform.rotation, closeRot = Quaternion.LookRotation(center - twoShot.transform.position);
        float talkFov = twoShot.Lens.FieldOfView;
        float closeFov = Mathf.Min(talkFov, 2 * Mathf.Atan(0.68f / Vector3.Distance(center, twoShot.transform.position)) * Mathf.Rad2Deg);
        Handshake shake = Handshake.Begin(player, other);
        while (!shake.Done)
        {
            twoShot.transform.rotation = Quaternion.Slerp(closeRot, talkRot, shake.ReleaseWeight);
            twoShot.Lens.FieldOfView = Mathf.Lerp(closeFov, talkFov, shake.ReleaseWeight);
            yield return null;
        }
        Destroy(shake);
    }

    CharacterController StandUp()
    {
        if (!player.TryGetComponent(out CharacterController cc))
        {
            cc = player.gameObject.AddComponent<CharacterController>();
            cc.center = new Vector3(0, 0.9f, 0);
            cc.height = 1.7f;
            cc.radius = 0.25f;
        }
        Teleport(cc, StandSpot);
        player.transform.rotation = seat.rotation * Quaternion.Euler(0, 180, 0);   // 轉身面向走道
        player.CrossFadeInFixedTime("Idle", 0.2f);
        wasMoving = false;
        walkYaw = camYaw = 0;
        walkCam.transform.position = WalkCamSpot();
        walkCam.transform.LookAt(player.transform.position + Vector3.up);
        Cut(walkCam, null);
        return cc;
    }

    void Teleport(CharacterController cc, Vector3 p)
    {
        cc.enabled = false;
        player.transform.position = p;
        cc.enabled = true;
    }

    // 鏡頭位置：在你後上方，繞著你轉 walkYaw 度；夾在教室裡面，貼著牆轉也不會跑到牆外
    Vector3 WalkCamSpot()
    {
        Vector3 p = player.transform.position + Quaternion.Euler(0, camYaw, 0) * WalkCamOffset;
        return new Vector3(Mathf.Clamp(p.x, -9.6f, 9.6f), p.y, Mathf.Clamp(p.z, -6.6f, 6.6f));
    }

    void WalkStep(CharacterController cc)
    {
        Guide();
        Vector3 dir = Vector3.zero;
        Mouse m = Mouse.current;
        if (m != null && m.rightButton.isPressed) walkYaw += m.delta.ReadValue().x * 0.25f;
        Keyboard k = Keyboard.current;
        if (k != null && !AutoWalk)
        {
            if (k.qKey.isPressed) walkYaw -= 110 * Time.deltaTime;
            if (k.eKey.isPressed) walkYaw += 110 * Time.deltaTime;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) dir.z += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) dir.z -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) dir.x += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) dir.x -= 1;
        }
        dir = Quaternion.Euler(0, walkYaw, 0) * dir;   // 「往前」是鏡頭看出去的方向
        if (AutoWalk && autoGoal != null) dir = Flat(NextCorner() - player.transform.position).normalized;
        dir = Vector3.ClampMagnitude(dir, 1);
        cc.SimpleMove(dir * WalkSpeed);
        bool moving = dir.sqrMagnitude > 0.01f;
        if (moving) player.transform.rotation = Quaternion.Slerp(player.transform.rotation, Quaternion.LookRotation(dir), 12 * Time.deltaTime);
        if (moving != wasMoving) { player.CrossFadeInFixedTime(moving ? "Walk" : "Idle", 0.15f); wasMoving = moving; }
        // 平滑的是「角度」：Q/E 和右鍵拖都是繞著你轉，距離不變（2026-12-21 試玩：Q/E 沒有以自己為圓心）
        camYaw = Mathf.LerpAngle(camYaw, walkYaw, 1 - Mathf.Exp(-10 * Time.deltaTime));
        walkCam.transform.position = WalkCamSpot();
        walkCam.transform.LookAt(player.transform.position + Vector3.up);
    }

    void Halt(CharacterController cc)
    {
        cc.SimpleMove(Vector3.zero);
        if (wasMoving) player.CrossFadeInFixedTime("Idle", 0.15f);
        wasMoving = false;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
}
