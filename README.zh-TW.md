<div align="center">

<h1>ClipJuggle 🤹</h1>

<p align="center">
  <img src="https://img.shields.io/badge/unity-2021.3%2B-222c37?style=for-the-badge" alt="unity: 2021.3+">
  <img src="https://img.shields.io/badge/%E5%9C%A8%20Unity%20%E8%A3%A1%E8%A9%A6%E9%81%8E-%E9%82%84%E6%B2%92%E6%9C%89-b3261e?style=for-the-badge" alt="在 Unity 裡試過: 還沒有">
  <img src="https://img.shields.io/badge/%E6%AF%8F%E5%B9%80%E7%94%A2%E7%94%9F%E7%9A%84%E5%9E%83%E5%9C%BE-.NET%20%E6%B8%AC%E8%A9%A6%E6%98%AF%200-2c7a4b?style=for-the-badge" alt="每幀產生的垃圾: .NET 測試是 0">
  <img src="https://img.shields.io/badge/%E6%8E%88%E6%AC%8A-MIT-30363d?style=for-the-badge" alt="授權: MIT">
</p>

<h3><a href="README.md">English</a> | 繁體中文</h3>

用<b>幾行 C#</b> 在 Unity 角色上播放、淡入淡出、混合動畫片段，<br>
不需要 Animator Controller。

</div>

```mermaid
flowchart LR
    I["待機"] --> M["依速度混合<br>待機、走、跑"]
    W["走"] --> M
    R["跑"] --> M
    M --> F{"淡入淡出<br>0.25 秒"}
    A["攻擊"] --> F
    F --> B["全身"]
    L["換彈"] --> U["上半身圖層<br>加上 mask"]
    B --> P["這一幀的姿勢"]
    U --> P
```

> [!WARNING]
> **這個套件從沒在 Unity 裡開過。** 寫的時候沒有 Unity 編輯器。C# 是對一份 Unity API 的小型替身編譯，測試在一般 .NET 上跑。還沒有人看過它讓角色動起來、沒匯入過任何專案、也沒建置過任何遊戲執行檔，所以這裡也沒有角色動起來的畫面。下面[檢查過什麼](#檢查過什麼-)一節寫清楚哪些試過、哪些沒有。如果你在 Unity 試了，不管結果好壞，開個 issue 說一聲會很有幫助。

```csharp
using ClipJuggle;
using UnityEngine;

public class Hero : MonoBehaviour
{
    public AnimationClip idle, walk, run, attack;
    ClipJuggler anim;
    Blend1D move;

    void Awake()
    {
        anim = GetComponent<ClipJuggler>();                  // 同一個物件上要有 Animator
        move = anim.CreateBlend1D((idle, 0f), (walk, 1.5f), (run, 5f));
        var swing = anim.GetState(attack);
        swing.Events.Add(0.4, () => Debug.Log("hit"));      // 在片段 40% 的地方
        swing.Events.OnEnd = () => anim.Play(move, 0.25f);  // 播完回到移動
        anim.Play(move);
    }

    void Update()
    {
        move.Parameter = GetComponent<CharacterController>().velocity.magnitude;
        if (Input.GetKeyDown(KeyCode.Space)) anim.PlayFromStart(attack, 0.1f);
    }
}
```

## 功能特色 🎯

- [x] **播放和淡入淡出**一次呼叫就好，中途打斷也沒關係
- [x] **重播不跳動**，適合連續攻擊
- [x] **混合**：用一個數值（速度）或兩個數值（方向），片段保持同步
- [x] **圖層**：加上 mask 可以邊跑邊換彈，也可以用疊加的方式
- [x] **程式裡的動畫事件**，片段的任何位置和結尾都可以
- [x] **速度、倒放、跳到某個時間**，每個狀態都能設
- [x] **每幀不產生垃圾**（.NET 測試的結果）

細節：

- **播放和淡入淡出。** `Play(clip, 0.25f)` 用 0.25 秒把這個片段淡入、其他片段淡出。所有淡入淡出同時結束，權重加起來
  一直不變，中途打斷也一樣。
- **重播不跳動。** `PlayFromStart(attack, 0.1f)` 在攻擊還在播時重新開始：舊的姿勢變成一份複本淡出，片段本身從第一格淡入。
- **混合。** `CreateBlend1D` 用一個數值（例如速度）混合片段。`CreateBlend2D` 把片段放在平面上的點，用兩個數值
  （例如移動方向）混合，算法是 gradient band interpolation。混合裡的片段會保持同步（走和跑同時踩到同一隻腳），
  `Synchronize = false` 可以關掉。
- **圖層。** `AddLayer(upperBodyMask)` 會多一層，播在其他動畫上面，而且只影響 mask 開啟的部位，例如邊跑邊換彈。
  additive 圖層則是把片段疊加到下面的姿勢上，例如呼吸或後座力。播第一個片段時整層淡入，`Stop` 時淡出；每層有自己的狀態、
  混合和事件。
- **程式裡的動畫事件。** `state.Events.Add(0.4, callback)` 在片段 40% 的地方呼叫，循環片段每圈一次。`Events.OnEnd`
  在每次播完時呼叫。事件照時間順序觸發，一個很長的幀跨過好幾個事件或好幾圈時也一樣（最多 16 圈）。正在淡出的狀態不觸發
  事件，除非設 `FireWhileFadingOut`。回呼裡可以播放或重播別的狀態，這時這個狀態這一幀剩下的事件就略過。
- **速度、倒放、跳到某個時間。** 任何狀態都可以設 `Speed`（負數倒放）、`Time`、`NormalizedTime`。
- **每幀不產生垃圾。** 暖機後每幀配置 0 位元組（.NET 測試的結果，見下面）。

## 環境需求 📦

| 需要 | 用途 |
| :-- | :-- |
| Unity 2021.3 以上 | 使用這個套件 |
| 有 **Animator** 的角色 | 播放片段，不需要 controller |
| .NET 8 SDK 和 Node 20 以上 | 只有不用 Unity 執行檢查時才需要 |

## 安裝 🚀

在 Package Manager 選 **Add package from git URL**，輸入：

```
https://github.com/jackychenlu/clipjuggle.git
```

然後在角色的 **Animator** 旁邊加一個 **Clip Juggler** 元件。*這個安裝方式還沒在 Unity 裡試過。*

套件附了 **Basic** 和 **Performance** 兩個範例。

## 用法 🎮

| 呼叫 | 作用 |
|---|---|
| `juggler.Play(clip, fade)` | 淡入到這個片段。還看得到時接著原本的時間播；已經完全淡出的從頭開始。 |
| `juggler.PlayFromStart(clip, fade)` | 從第一格開始播，舊姿勢變成複本淡出。 |
| `juggler.GetState(clip)` | 片段的狀態，可在播放前或播放中設 `Speed`、`Time`、`Events` 等。 |
| `juggler.CreateBlend1D((clip, threshold), ...)` | 用 `Parameter` 混合。門檻值要遞增。 |
| `juggler.CreateBlend2D((clip, new Vector2(x, y)), ...)` | 用 `ParameterX`、`ParameterY` 混合。 |
| `juggler.Play(state, fade)` | 播放混合或任何狀態。 |
| `juggler.Stop(fade)` | 全部淡出，角色停在最後收到的姿勢。 |
| `juggler.Remove(state)` | 移除狀態並釋放它的 playable。 |
| `juggler.AddLayer(mask, additive)` | 在上面加一層。兩個參數都可省略；沒有 mask 就蓋住全身。 |
| `layer.Play`、`PlayFromStart`、`GetState`、`CreateBlend1D`、`CreateBlend2D`、`Remove` | 和上面一樣的呼叫，作用在那一層。 |
| `layer.Stop(fade)` | 整層淡出，露出下面的動畫，然後停掉這層的狀態。 |
| `layer.FullWeight`、`layer.SetWeight(w)`、`layer.StartFade(w, seconds)` | 播放時蓋住多少，以及手動設這層的權重。 |
| `state.SetWeight(w)`、`state.StartFade(w, seconds)` | 手動設單一狀態的權重，處理 Play 管不到的混合。 |
| `juggler.ManualUpdate`、`juggler.Step(dt)` | 自己推進動畫，不讓它每幀自動跑。 |
| `juggler.UnscaledTime` | `Time.timeScale` 為 0 時照樣播。 |

```csharp
var upper = anim.AddLayer(upperBodyMask);                       // 只開上半身的 AvatarMask
upper.GetState(reload).Events.OnEnd = () => upper.Stop(0.2f);   // 播完把手還給跑步動畫
upper.PlayFromStart(reload, 0.1f);
```

圖層加了之後會留到元件被銷毀。additive 片段要在匯入設定裡指定 additive reference pose。

不循環的片段播完會停在最後一格，`IsFinished` 變成 true。再呼叫 `Play` 會留在那裡；要重播請用 `PlayFromStart`。

## 運作方式 🧭

```mermaid
flowchart TD
    C["你的程式<br>Play、Stop、Parameter"] --> K["核心，純 C#<br>狀態、權重、淡入淡出、<br>混合、事件"]
    K -->|"每個片段的<br>權重、速度、<br>跳動後的時間"| Q["Clip Juggler 元件"]
    Q --> G["Animator 上的<br>PlayableGraph"]
    G --> V["Unity 在 LateUpdate<br>計算姿勢"]
```

`Runtime/Core` 是混合器：狀態、權重、淡入淡出、混合和事件，純 C#，沒有 Unity 型別，所以哪裡都能測。
`Runtime/Unity` 在 Animator 上建一個 PlayableGraph（一個 output、一個根 mixer、每個片段一個 clip
playable、每個混合一個巢狀 mixer），設成手動更新。第一次呼叫 `AddLayer` 才會在根 mixer 上面加一個圖層 mixer。每幀在 LateUpdate 早期更新混合器，把權重、速度和時間跳躍寫進
playable，再 evaluate。核心會告訴元件每個片段要設的時間（只在跳躍後）和這一幀的速度，讓 playable 自己的時間在這幀
結束時剛好等於核心算的時間。跳躍時會設兩次時間，這樣跳躍應該不會被算成根運動（root motion）。沒變的權重和速度不會再送一次。

## 檢查過什麼 ✅

| 部分 | 怎麼檢查 | 結果 |
|---|---|---|
| 核心：淡入淡出、混合、圖層、事件、速度、跳時間 | .NET 8 上 56 個 NUnit 測試，含 15,000 個隨機幀，檢查核心交給元件的時間 | 全過 |
| `Runtime/Unity` | 用 C# 9 對 Unity 替身編譯，再用 19 個測試操作它，在 9,000 個隨機幀裡比對替身的圖（片段、時間、權重）和核心，也檢查移除、錯誤、時鐘和記憶體配置 | 全過 |
| Unity API 名稱和簽章 | 替身抄的 80 個宣告，在 Unity C# 參考原始碼的 2021.3.58f1、2022.3.76f1、6000.0.87f1、6000.3.31f1、6000.7.1f1、7000.0.0b2 都找到 | 全部找到 |
| 範例 | 對替身編譯 | 可編譯 |
| .NET API 層級 | `Runtime` 和範例對 .NET Standard 2.1（Unity 2021.3 以上提供的）編譯 | 可編譯 |
| 速度 | 只測核心，.NET 8，雲端 Linux 機器：[Documentation~/benchmark.md](Documentation~/benchmark.md) | 每個角色每幀約 0.13 到 0.23 微秒，沒有配置記憶體 |

替身的行為（時間怎麼在圖裡前進、權重怎麼相乘）是這個專案自己寫的簡單模型。
圖層只檢查每個片段拿到對的時間和權重、每層拿到對的 mask 和種類，沒有模擬上層蓋住下層的效果。對它測試通過，代表元件向 Unity 要求的
東西是對的，不代表 Unity 實際會怎麼做。

**從沒試過：**

- 在 Unity 編輯器裡開這個套件，或從 git 網址匯入。`.meta` 檔是腳本產生的。
- 畫面上的任何動畫。沒有人看過淡入淡出、混合或事件實際發生。
- 用 Unity Test Framework 跑 `Tests/Editor` 的測試。這些檔案和 .NET 上跑的是同一份。
- 建置任何平台的執行檔（Mono 或 IL2CPP）。
- 在真的角色上使用圖層、avatar mask 和 additive 片段。
- 根運動、Humanoid 片段、腳部 IK，以及片段本身帶的 Unity 動畫事件。
- 每幀從外面設速度和時間時 Unity 的實際行為，以及 Unity 自己 evaluate 圖的成本。效能測試是在 .NET 8 上量核心，不是
  Unity 的執行環境，所以不是 Unity 的數字。
- 效能範例，還沒有產生任何數字。
- Windows 和 macOS。全部只在 Linux 上跑過。

## 這一版沒有的 🚫

移除圖層或更換它的 mask、IK、Inspector 或編輯器工具、轉場資產、和現有 Animator Controller 並用、
存檔，以及 Unity 7 新的動畫 API（`Unity.Animations`）。

## 常見問題 🤔

### ❓ 攻擊播完後再按沒反應

不循環的片段會停在最後一格，`Play` 不會讓它重來，請用 `PlayFromStart`。

### ❓ 角色一直停在換彈的姿勢

片段結束時要對圖層呼叫 `Stop`，寫法見[用法](#用法-)的範例。

### ❓ additive 圖層看起來怪怪的

additive 片段要在匯入設定裡指定 additive reference pose。

## 和其他選擇比較 🧰

- [Animancer](https://kybernetik.itch.io/animancer-pro) 是這類工具裡成熟、知名的一套，功能多很多，也有大量實際使用。
  Animancer Pro 在 itch.io 標價 90 美元；免費的 Lite 版只能在編輯器裡跑。
- [uPlayableAnimation](https://github.com/EricHu33/uPlayableAnimation) 是我找到最大的開源專案（151 顆星，最後更新 2024 年 3 月）。
- Unity 官方的 [SimpleAnimation](https://github.com/Unity-Technologies/SimpleAnimation) 在 2020 年封存。

ClipJuggle 是新的、小的，也還沒在 Unity 測過。目標是做一個免費、好讀、核心不用 Unity 就能測的選擇。

## 執行檢查 🛠️

需要 .NET 8 SDK 和 Node 20 以上，不需要 Unity。

```
Tools~/test.sh                              # 核心測試、元件測試、範例、.meta 檢查
Tools~/fetch-unity-reference.sh /tmp/ref    # 下載六個版本的部分 UnityCsReference
Tools~/test.sh /tmp/ref                     # 再加上 Unity API 名稱檢查
dotnet run -c Release --project "DotNetTests~/Bench"
```

要在 Unity 裡跑核心測試，在專案的 `Packages/manifest.json` 加上 `"testables": ["com.jackychenlu.clipjuggle"]`，再開 Test Runner。

## 授權 📝

MIT，見 [LICENSE.md](LICENSE.md)。
