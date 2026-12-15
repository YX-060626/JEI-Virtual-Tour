# Dean Gao audio

## Music credits

All four recordings are by Kevin MacLeod ([incompetech.com](https://incompetech.com/)). They are used under [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/). The exploration cue is a loop edit. The other three active tracks use the original MP3 files. Unity streams the recordings and adjusts volume, looping, crossfades and ducking at runtime. The player can find the attribution under **Development Team** in **Credits**.

| Recording and original download | Role |
| --- | --- |
| [Come Play with Me](https://incompetech.com/music/royalty-free/mp3-royaltyfree/Come%20Play%20with%20Me.mp3) | Normal exploration, edited for level and looping |
| [Unseen Horrors](https://incompetech.com/music/royalty-free/mp3-royaltyfree/Unseen%20Horrors.mp3) | Proximity, alert, investigation and search |
| [Chase Pulse Faster](https://incompetech.com/music/royalty-free/mp3-royaltyfree/Chase%20Pulse%20Faster.mp3) | Pursuit |
| [Bathed in the Light](https://incompetech.com/music/royalty-free/mp3-royaltyfree/Bathed%20in%20the%20Light.mp3) | Restoration and free exploration |

[Come Play with Me](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1400042) by Kevin MacLeod (incompetech.com), ISRC USUAN1400042, is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). For The Missing Archive we balanced the quiet passages against the orchestral middle, trimmed the opening silence and blended the final decay into the first three seconds. The stereo Vorbis loop runs for 125.806 seconds at 44.1 kHz.

The previous cue [The Dread](https://incompetech.com/music/royalty-free/mp3-royaltyfree/The%20Dread.mp3) by Kevin MacLeod remains in the source project under the same license. It is no longer assigned to gameplay.

See the [author's licensing page](https://incompetech.com/music/royalty-free/licenses/) and [credit guidance for games](https://music.kevin.macleod.incompetech.com/music/royalty-free/faq.html). Keep these credits with the project and include them in the description of a public gameplay video.

## Dialogue and effects

The 23 dialogue files are English synthetic speech rendered locally with Windows System.Speech, Microsoft Zira Desktop, from the supplied script. No recording or imitation of a real person's voice is used. No Creative Commons claim is made for synthesized speech. Check the applicable voice terms before public distribution or replace the slots with separately cleared recordings. The clips and matching captions are editable in the Speech array of Encounters.asset. Keep their order.

Pulse.wav, Breath.wav and Sting.wav are original procedural effects made for this project using decaying oscillator pairs, filtered noise and an inharmonic pitch sweep. They contain no third-party samples. Breath is a synthetic pant, not a human recording.

| Clip | Caption |
| --- | --- |
| Line0.wav | Have you finished your assignment? |
| Line1.wav | Have you submitted your report? |
| Line2.wav | Where is your coursework? |
| Line3.wav | The deadline is approaching. |
| Line4.wav | You! Have you submitted your report? |
| Line5.wav | Stop! I need to see your coursework! |
| Line6.wav | Come back here! |
| Line7.wav | Don't run away from your responsibilities! |
| Line8.wav | Your deadline has already passed! |
| Line9.wav | Who's there? |
| Line10.wav | Where did you go? |
| Line11.wav | I know you're in here. |
| Line12.wav | I'm afraid you'll have to do it again. |
| Line13.wav | Your assignment needs to be resubmitted! |
| Line14.wav | No excuses. Back to work! |
| Line15.wav | Please keep quiet. This is a library. |
| Line16.wav | Have you submitted your final report? |
| Line17.wav | Stop! Have you finished your final assignment? |
| Line18.wav | Well done! Your final assignment has been accepted. |
| Line19.wav | Thank you for restoring our college's memories. |
| Line20.wav | Now you can explore the building freely. |
| Line21.wav | Well done! Your final assignment has been accepted. You have recovered our memories and brought the light back to our building. Now you can explore freely. |
| Line22.wav | Let's see what you've learned. |

The four tracks use the existing Ambience mixer fader. Speech, pulse, breath and stings use SFX. In Encounters.asset, Exploration Volume starts at 0.45 before dialogue ducking and mixer settings. Score controls the other cues. The exploration loop continues silently through danger and pursuit, then fades back in at its current position. Restoration stops it until a new game. Ordinary calls follow the character in 3D. The library announcement and closing narration use the non-spatial channel so the narration remains audible during the exterior camera move.


## Office trial

Four original, procedurally synthesized cues are stored in `Assets/Resources/JEIAudio/SFX/Doors`. KeyTaken accompanies the brass key. RingClick marks a detent, LatchRefused a blocked bolt and LatchOpen a successful release. These clips use no external samples.
