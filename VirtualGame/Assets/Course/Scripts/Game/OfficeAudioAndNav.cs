using Unity.AI.Navigation;
using UnityEngine;

// 開場時：烘焙 NavMesh（主管巡邏要用；場景是程式產生的，所以執行時烘焙，不另存檔）再讓主管出場
public class OfficeAudioAndNav : MonoBehaviour
{
    public NavMeshSurface surface;
    public GameObject boss;
    public AudioSource[] keyboards;

    void Awake()
    {
        surface.BuildNavMesh();
        if (boss) boss.SetActive(true);   // NavMeshAgent 要在 NavMesh 建好之後才能啟用
    }

    // 冷氣嗡嗡聲和同事的打字聲都拿掉了：一直響太吵（keyboards 留著，場景裡還有參照）
}
