<div align="center">

<h1>ClipJuggle 🤹</h1>

<p align="center">
  <img src="https://img.shields.io/badge/unity-2021.3%2B-222c37?style=for-the-badge" alt="unity: 2021.3+">
  <img src="https://img.shields.io/badge/tried%20in%20unity-not%20yet-b3261e?style=for-the-badge" alt="tried in unity: not yet">
  <img src="https://img.shields.io/badge/garbage%20per%20frame-none%20in%20.NET%20tests-2c7a4b?style=for-the-badge" alt="garbage per frame: none in .NET tests">
  <img src="https://img.shields.io/badge/license-MIT-30363d?style=for-the-badge" alt="license: MIT">
</p>

<h3>English | <a href="README.zh-TW.md">繁體中文</a></h3>

Play, cross-fade and blend animation clips on a Unity character<br>
from <b>a few lines of C#</b>, with no Animator Controller.

</div>

```mermaid
flowchart LR
    I["idle"] --> M["Blend by speed<br>idle, walk, run"]
    W["walk"] --> M
    R["run"] --> M
    M --> F{"Cross-fade<br>0.25 s"}
    A["attack"] --> F
    F --> B["Whole body"]
    L["reload"] --> U["Upper body layer<br>with a mask"]
    B --> P["The pose<br>of this frame"]
    U --> P
```

> [!WARNING]
> **This package has never been opened in Unity.** It was written without a Unity editor. The C# compiles against a small stand-in for Unity's API, and its tests run in plain .NET. Nobody has yet seen it animate a character, imported it into a project, or built a player with it. That is also why there is no picture of a moving character here. The section [What has been checked](#what-has-been-checked-) says exactly what was and wasn't tried. If you try it in Unity, an issue saying what happened, good or bad, helps a lot.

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
        anim = GetComponent<ClipJuggler>();                  // needs an Animator on the same object
        move = anim.CreateBlend1D((idle, 0f), (walk, 1.5f), (run, 5f));
        var swing = anim.GetState(attack);
        swing.Events.Add(0.4, () => Debug.Log("hit"));      // at 40% of the clip
        swing.Events.OnEnd = () => anim.Play(move, 0.25f);  // back to moving when it ends
        anim.Play(move);
    }

    void Update()
    {
        move.Parameter = GetComponent<CharacterController>().velocity.magnitude;
        if (Input.GetKeyDown(KeyCode.Space)) anim.PlayFromStart(attack, 0.1f);
    }
}
```

## Features 🎯

- [x] **Play and cross-fade** in one call, also when you interrupt a fade halfway
- [x] **Restart without a snap**, for attacks in quick succession
- [x] **Blends** by one value (speed) or two (direction), kept in step
- [x] **Layers** with a mask, such as reload while running, or additive
- [x] **Events in code**, at any point of a clip and at its end
- [x] **Speed, reverse and seeking** on every state
- [x] **No garbage per frame**, in the .NET tests

In detail:

- **Play and cross-fade.** `Play(clip, 0.25f)` fades that clip in and every other one out over 0.25 seconds. All the
  fades end together and the weights keep adding up to the same total, even when you interrupt a fade halfway.
- **Restart without a snap.** `PlayFromStart(attack, 0.1f)` starts an attack again while it is still playing: the old
  pose fades out as a copy while the clip fades in from its first frame.
- **Blends.** `CreateBlend1D` mixes clips by one value, such as speed. `CreateBlend2D` places clips at points and mixes
  them by two values, such as a strafe set by move direction, using gradient band interpolation. Clips in a blend are
  kept in step (a run and a walk reach the same foot together); turn that off with `Synchronize = false`.
- **Layers.** `AddLayer(upperBodyMask)` gives a layer that plays clips on top of everything else, only on the parts the
  mask turns on: reload while running. An additive layer adds its clips to the pose below instead, such as breathing or
  a recoil. The layer fades in with the first clip and out again with `Stop`, and has its own states, blends and events.
- **Events in code.** `state.Events.Add(0.4, callback)` runs a callback at 40% of the clip, once per loop.
  `Events.OnEnd` runs at the end of each pass. Events fire in time order, also when one long frame passes several of
  them or several loops (up to 16). A state that is fading out stays quiet unless you set `FireWhileFadingOut`.
  A callback may play or restart other states; the rest of that state's events for the frame are then skipped.
- **Speed, reverse and seeking.** Set `Speed` (negative plays backwards), `Time` or `NormalizedTime` on any state.
- **No garbage per frame.** After warm-up, a frame allocates nothing, in the .NET tests (see below).

## Requirements 📦

| You need | For |
| :-- | :-- |
| Unity 2021.3 or later | Using the package |
| A character with an **Animator** | The clips to play. It doesn't need a controller |
| .NET 8 SDK and Node 20 or later | Only for running the checks, without Unity |

## Install 🚀

In the Package Manager, choose **Add package from git URL** and enter:

```
https://github.com/jackychenlu/clipjuggle.git
```

Then add a **Clip Juggler** component next to the **Animator** of your character. *This install path hasn't been tried in Unity.*

The package comes with two samples, **Basic** and **Performance**.

## How to use it 🎮

| Call | What it does |
|---|---|
| `juggler.Play(clip, fade)` | Fades to the clip. Keeps its time if it is still visible; starts from the beginning if it had faded out. |
| `juggler.PlayFromStart(clip, fade)` | Plays the clip from its first frame, fading the old pose out as a copy. |
| `juggler.GetState(clip)` | The clip's state, to set `Speed`, `Time`, `Events` and so on before or while it plays. |
| `juggler.CreateBlend1D((clip, threshold), ...)` | A blend by `Parameter`. Thresholds must go up. |
| `juggler.CreateBlend2D((clip, new Vector2(x, y)), ...)` | A blend by `ParameterX` and `ParameterY`. |
| `juggler.Play(state, fade)` | Plays a blend or any other state. |
| `juggler.Stop(fade)` | Fades everything out. The character then keeps the last pose it was given. |
| `juggler.Remove(state)` | Removes a state and frees its playables. |
| `juggler.AddLayer(mask, additive)` | Adds a layer on top. Both arguments are optional; without a mask it covers the whole body. |
| `layer.Play`, `PlayFromStart`, `GetState`, `CreateBlend1D`, `CreateBlend2D`, `Remove` | The same calls as above, on that layer. |
| `layer.Stop(fade)` | Fades the layer out so the ones below show again, then stops its states. |
| `layer.FullWeight`, `layer.SetWeight(w)`, `layer.StartFade(w, seconds)` | How much the layer covers when it plays, and its weight by hand. |
| `state.SetWeight(w)`, `state.StartFade(w, seconds)` | Sets one state's weight by hand, for mixing that Play doesn't cover. |
| `juggler.ManualUpdate`, `juggler.Step(dt)` | Advance the animation yourself instead of every frame. |
| `juggler.UnscaledTime` | Keep animating while `Time.timeScale` is 0. |

```csharp
var upper = anim.AddLayer(upperBodyMask);                       // an AvatarMask asset with only the upper body on
upper.GetState(reload).Events.OnEnd = () => upper.Stop(0.2f);   // hands the arms back to the run
upper.PlayFromStart(reload, 0.1f);
```

A layer stays until the component is destroyed. Additive clips need an additive reference pose in their import settings.

A clip that doesn't loop holds its last frame at the end, and `IsFinished` turns true. Calling `Play` on it again
leaves it there; use `PlayFromStart` to replay it.

## How it works 🧭

```mermaid
flowchart TD
    C["Your code<br>Play, Stop, Parameter"] --> K["Core, plain C#<br>states, weights, fades,<br>blends, events"]
    K -->|"for each clip:<br>weight, speed,<br>time after a jump"| Q["Clip Juggler component"]
    Q --> G["PlayableGraph<br>on the Animator"]
    G --> V["Unity evaluates it<br>in LateUpdate"]
```

`Runtime/Core` holds the mixer: states, weights, fades, blends and events, in plain C# with no Unity types, so it can
be tested anywhere. `Runtime/Unity` builds a PlayableGraph on the Animator (an output, a root mixer,
one clip playable per clip and a nested mixer per blend), set to manual update. The first `AddLayer` puts a layer mixer
above the root mixer; without layers it isn't there. Each frame, early in LateUpdate, it
updates the mixer, copies weights, speeds and any time jumps into the playables, and evaluates the graph. The core
tells the component, for each clip, the time to set (only after a jump) and the speed for this frame, so that the
playable's own time ends the frame where the core says it should. Jumps set the time twice, so a jump shouldn't
count as root motion. Unchanged weights and speeds aren't sent again.

## What has been checked ✅

| Part | How it was checked | Result |
|---|---|---|
| Core: fades, blends, layers, events, speed, seeking | 56 NUnit tests in .NET 8, including 15,000 random frames that check the times the core hands over | all pass |
| `Runtime/Unity` | Compiled with C# 9 against a stand-in for Unity, then 19 tests drive it and compare the stand-in's graph (clips, times, weights) with the core over 9,000 random frames, and check removal, errors, clocks and allocations | all pass |
| Unity API names and signatures | All 80 declarations the stand-in copies were found in Unity's C# reference source at 2021.3.58f1, 2022.3.76f1, 6000.0.87f1, 6000.3.31f1, 6000.7.1f1 and 7000.0.0b2 | all found |
| Samples | Compiled against the stand-in | compile |
| .NET API level | `Runtime` and the samples compiled against .NET Standard 2.1, which Unity 2021.3 and later offer | compiles |
| Speed | Core only, in .NET 8 on a cloud Linux machine: [Documentation~/benchmark.md](Documentation~/benchmark.md) | about 0.13 to 0.23 microseconds per character per frame, nothing allocated |

The stand-in's behaviour (how time moves through the graph, how weights multiply) is this project's own simple model.
For layers it only checks that each clip gets the right time and weight and each layer its mask and kind. It doesn't
model one layer covering another.
Passing against it shows that the component asks for the right things. It doesn't show what Unity does with them.

**Never tried:**

- Opening the package in a Unity editor, or importing it from the git URL. The `.meta` files were generated by a script.
- Any animation on screen. No person has watched a fade, a blend or an event happen.
- The tests in `Tests/Editor` under Unity's Test Framework. They are the same files that ran in .NET.
- Building a player, with Mono or IL2CPP, for any platform.
- Layers, avatar masks and additive clips on a real character.
- Root motion, humanoid clips, foot IK, and clips that carry their own Unity animation events.
- How Unity's speed and time behave when they're set every frame from the outside, and how much Unity's own graph
  evaluation costs. The benchmark times the core in .NET 8, which is not Unity's runtime, so it isn't a Unity number.
- The Performance sample, which has produced no numbers yet.
- Windows and macOS. Everything ran on Linux.

## Not in this version 🚫

Removing a layer or changing its mask, IK, an inspector or editor tools, transition assets, using an existing
Animator Controller alongside, saving state between sessions, and Unity 7's new animation API (`Unity.Animations`).

## Questions 🤔

### ❓ My attack doesn't start again

A clip that doesn't loop holds its last frame, and `Play` leaves it there. Use `PlayFromStart`.

### ❓ The character stays in the reload pose

Call `Stop` on the layer when the clip ends, as in the example under [How to use it](#how-to-use-it-).

### ❓ An additive layer looks wrong

Additive clips need an additive reference pose in their import settings.

## Compared with other options 🧰

- [Animancer](https://kybernetik.itch.io/animancer-pro) is the mature, well-known library for this, with far more
  features and real-world use. Animancer Pro is listed at 90 US dollars on itch.io; the free Lite version only runs
  in the editor.
- [uPlayableAnimation](https://github.com/EricHu33/uPlayableAnimation) is the largest open source one I found (151
  stars, last updated March 2024).
- Unity's own [SimpleAnimation](https://github.com/Unity-Technologies/SimpleAnimation) was archived in 2020.

ClipJuggle is new and small, and untested in Unity. It aims to be a free, readable option whose core you can test
without Unity.

## Running the checks 🛠️

You need the .NET 8 SDK and Node 20 or later. No Unity.

```
Tools~/test.sh                              # core tests, component tests, samples, .meta check
Tools~/fetch-unity-reference.sh /tmp/ref    # downloads part of UnityCsReference for the six versions
Tools~/test.sh /tmp/ref                     # also checks the Unity API names
dotnet run -c Release --project "DotNetTests~/Bench"
```

To run the core tests inside Unity, add `"testables": ["com.jackychenlu.clipjuggle"]` to your project's
`Packages/manifest.json` and open the Test Runner.

## License 📝

MIT. See [LICENSE.md](LICENSE.md).
