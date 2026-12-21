# 工程師的一天

讓**不是資工系的人**，用 20 分鐘左右體驗資工系畢業生的第一份工作：先面試，再上班三天。

Unity 6 製作，主角是作者本人的 3D 掃描模型。

![面試：銘傳大學的電腦教室](docs/images/classroom.jpg)

遊戲裡有三樣東西是真的：
- **人**：主角是作者本人。
- **場地**：面試的電腦教室照銘傳大學的教室照片重建。
- **天氣**：開遊戲時查桃園龜山現在的天氣（[Open-Meteo](https://open-meteo.com/)），辦公室窗外跟著變；下雨的早上會先看到窗外的雨。沒有網路也能玩。

> 下載檔正在做最後測試，通過後會放到下面的 Releases。

## 怎麼玩

1. 到 [Releases](../../releases/latest) 下載 `EngineerDay-Demo.zip`（114 MB，只有 Windows 版），在 zip 上按右鍵選「解壓縮全部」。旁邊的 Source code 不是遊戲。
2. 打開 `工程師的一天.exe`，不用安裝。如果 Windows 跳出保護畫面，點「其他資訊」→「仍要執行」。
3. 大部分只要用滑鼠點，選項也可以按數字鍵。週一要用 WASD 或方向鍵走去認識同事，同事會站起來跟你握手。

一個關卡的流程：
- 客服接到客訴 → 組長 Joe 寄一封「公文」到你的公司信箱 → 你才開始處理。
- 同事在工作群組問你問題。題目從題庫隨機抽，選項也每次打亂。
- 你在電腦螢幕上玩一個小遊戲，拿 0～3 顆星。
- 結果卡會教一個資工小知識，外加一則「刻板印象 vs 真相」。

| 章節 | 關卡 |
|---|---|
| 面試・銘傳大學校園徵才 | 寫程式給外送機器人 |
| 週一・菜鳥報到 | 除錯大逃殺（求生射擊）、術語節奏大師（A S D 或 ← ↓ → 打節奏）、第一次上線 |
| 週三・上線連環爆 | 收信審查站（查出假冒的信）、硬碟搶救隊（排檔案方塊消行） |
| 週五・裁員名單 | 行事曆拼圖、防火牆守城戰（塔防）、週五魔王關（蟲、假流量、釣魚信一起來） |

- 上班會被打擾：玩到一半有訊息跳出來，按 E 回覆；按住 F 可以摸魚，聽到主管的皮鞋聲要快放開。
- 印表機會隨機壞掉，壞了就是你修（因為你是資工系的）。
- 魔王關裡，這週你幫過的同事會來救你。
- 玩到結局會拿到一張成績單，上面有你的稱號。
- 你的選擇會影響「主管信任」和「技術債」，最後走向 6 種不同的結局。
- 全部 9 關，大約 20 分鐘玩到結局。

## 六個結局

你的選擇會決定走到哪一個。**下面的動圖就是完整的結局**（每個約 15 秒，會一直重播）。想看清楚的，點「下載影片」拿 1080p 檔（沒有聲音）。

| 1. 面試沒過 | 2. 通過試用期，但⋯⋯ |
|---|---|
| [![結局 1：面試沒過](docs/endings/ending1.gif)](docs/endings/ending1.mp4?raw=true) | [![結局 2：通過試用期，但⋯⋯](docs/endings/ending2.gif)](docs/endings/ending2.mp4?raw=true) |
| 面試拿到的星星沒有超過一半。[⬇ 下載影片](docs/endings/ending1.mp4?raw=true) | 週五答應主管，在漏洞報告上簽名。[⬇ 下載影片](docs/endings/ending2.mp4?raw=true) |
| **3. 轉正加薪** | **4. 準時下班的人** |
| [![結局 3：轉正加薪](docs/endings/ending3.gif)](docs/endings/ending3.mp4?raw=true) | [![結局 4：準時下班的人](docs/endings/ending4.gif)](docs/endings/ending4.mp4?raw=true) |
| 主管信任 75 以上，星星也拿到七成二以上。[⬇ 下載影片](docs/endings/ending3.mp4?raw=true) | 不替主管背鍋，主管信任 60 以上。[⬇ 下載影片](docs/endings/ending4.mp4?raw=true) |
| **5. 撐過第一週** | **6. 試用期沒過** |
| [![結局 5：撐過第一週](docs/endings/ending5.gif)](docs/endings/ending5.mp4?raw=true) | [![結局 6：試用期沒過](docs/endings/ending6.gif)](docs/endings/ending6.mp4?raw=true) |
| 主管信任 45 以上，還不到加薪的標準。[⬇ 下載影片](docs/endings/ending5.mp4?raw=true) | 主管信任掉到 45 以下。[⬇ 下載影片](docs/endings/ending6.mp4?raw=true) |

## 遊戲畫面

**前期：面試和週一**

| 認識同事會握手 | 公文派工 |
|---|---|
| ![](docs/images/handshake.jpg) | ![](docs/images/memo.jpg) |
| **除錯大逃殺** | **術語節奏大師** |
| ![](docs/images/swarm.jpg) | ![](docs/images/rhythm.jpg) |
| **玩到一半要回訊息** | **按住 F 摸魚** |
| ![](docs/images/reply.jpg) | ![](docs/images/slack.jpg) |

**後期：週三到結局**

| 收信審查站 | 硬碟搶救隊 |
|---|---|
| ![](docs/images/inspect.jpg) | ![](docs/images/blocks.jpg) |
| **行事曆拼圖** | **防火牆守城戰** |
| ![](docs/images/schedule.jpg) | ![](docs/images/tower.jpg) |
| **下雨的早上，先看窗外** | **週五魔王關** |
| ![](docs/images/rain.jpg) | ![](docs/images/boss.jpg) |
| **關卡地圖和真實天氣** | **結局成績單** |
| ![](docs/images/map.jpg) | ![](docs/images/report.jpg) |

## 開發

- Unity **6000.3.25f1**、URP、Cinemachine 3、Input System。
- 場景由程式產生，不要手動改 `Round1.unity`。下面的指令都要**先關掉 Unity** 再跑。

```bash
sh build-scene.sh            # 重建場景
sh run-tests.sh RoundTest    # 自動試玩全部關卡並截圖
```

素材：辦公室的沙發、層架、盆栽、時鐘、文具等模型和地板、木紋、牆面貼圖來自 [Poly Haven](https://polyhaven.com)（CC0）。
