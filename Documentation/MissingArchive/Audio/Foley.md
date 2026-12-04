# Door, flashlight and paper sounds

Kenney distributed the source samples under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). The license allows use and adaptation without required attribution. The official downloads also contain a copy of the license.

| Source pack | Creator | Original OGG samples used |
| --- | --- | --- |
| [RPG Audio](https://kenney.nl/assets/rpg-audio) | Kenney Vleugels | `metalLatch`, `doorOpen_1`, `doorOpen_2`, `doorClose_4`, `handleSmallLeather2`, `bookOpen`, `bookFlip1`, `bookFlip2` |
| [Interface Sounds](https://kenney.nl/assets/interface-sounds) | Kenney | `switch_007` |
| [Impact Sounds](https://kenney.nl/assets/impact-sounds) | Kenney | `impactMetal_light_004`, `impactMetal_light_002`, `impactMetal_light_001` |

| In-game WAV | Sample(s) and treatment |
| --- | --- |
| `DoorHandle` | A single short strike from `metalLatch` |
| `WoodDoorOpen` | The movement in `doorOpen_1` |
| `WoodDoorClose` | The impact in `doorClose_4` |
| `GlassDoorOpen` | `doorOpen_2` with a light frame contact from `impactMetal_light_004` |
| `GlassDoorClose` | `doorClose_4` with a frame contact from `impactMetal_light_002` |
| `FlashlightPickup` | `handleSmallLeather2` with a light `impactMetal_light_001` contact |
| `FlashlightOn`, `FlashlightOff` | Two separate mechanical contacts from `switch_007` |
| `ArchivePaper` | `bookOpen` and `bookFlip2` layered to suggest a stack |
| `PageTurn` | A shorter cut of `bookFlip1` |

The clips were trimmed, downmixed to mono, equalized, and given short fades. Each output is 24 kHz, 16-bit PCM. The ten clips are 0.075–0.468 seconds long and peak between −12.4 and −5.2 dBFS. The wood and glass close sounds use the frame impact and play when each door reaches its closed position.
