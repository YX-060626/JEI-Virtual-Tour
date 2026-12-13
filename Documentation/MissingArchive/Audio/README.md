# The Missing Archive audio

Normal exploration uses Kevin MacLeod’s *Come Play with Me*. See the [music credits, license and loop edits](../../DeanGao/Audio.md) for this track and the danger, pursuit and ending cues. The title menu uses quiet interface cues. During play, indoor air gives way to outdoor wind as the player leaves the building. The exterior finale uses the same outdoor ambience.

| Sound | Source and license |
| --- | --- |
| Footsteps on stone, concrete, wood, paving and grass, plus landings | Field recordings under CC0. [Source inventory](Steps.md) |
| Wood and glass doors, flashlight and paper | Edited CC0 source samples. [Source inventory](Foley.md) |
| Lift, power relays, archive confirmation, interface and ambience | Original effects created for this project. [File inventory and signal checks](OtherSounds.md) |

The **Settings → Audio** page offers Master Volume, Sound Effects, Ambient Volume and UI Volume. Defaults are 100%, 75%, 40% and 65%. Changes apply immediately and persist between sessions. Pausing lowers the ambience, pauses its local sources and leaves interface feedback available.

The WAV files live in `Assets/Resources/JEIAudio`. Unity streams the two air loops and decompresses the short effects to mono PCM. Doors, footsteps, lifts and local ambience use spatial attenuation. The mixer is shared across the existing tour and story systems. To rebuild its four exposed faders, use **Tools → JEI → Story → Build Audio Mixer**.
