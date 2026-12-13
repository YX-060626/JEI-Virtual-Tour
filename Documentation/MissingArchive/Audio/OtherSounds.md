# Campus ambience, lift and interface sounds

These 17 sounds are original procedural effects created for The Missing Archive.
The source is [OtherSounds.py](OtherSounds.py). No third-party recordings, samples
or melodies were used in this set, and no third-party credit is required.
Run `python Documentation/MissingArchive/Audio/OtherSounds.py` from the project
root with Python 3 to regenerate just these files. Each output is a mono
24 kHz, 16-bit PCM WAV in `Assets/Resources/JEIAudio`.

| Directory | Files | Design |
| --- | --- | --- |
| Ambience | IndoorAir.wav, NightAir.wav | Slowly varying air with no repeating pitched drone. The loops last 14 and 22 seconds. |
| Ambience | ComputerHum.wav, EmergencyHum.wav | Local fan and low electrical room tone without sustained sine waves. |
| Ambience | LeafRustle.wav | A soft, irregular cluster of leaf sounds. |
| SFX/Elevator | LiftButton.wav, LiftDing.wav | A tactile button and a single decaying bell. |
| SFX/Elevator | LiftDoorOpen.wav, LiftDoorClose.wav | Roller movement with a light stop near the end of the lift's 0.625-second opening or closing motion. |
| SFX/Elevator | LiftMove.wav | An eight-second loop of filtered motor and air noise. |
| SFX/Power | Power.wav, TerminalBoot.wav | A short relay contact for each floor, a fan starting and a brief acknowledgement at boot. |
| SFX/Archive | PageTurn.wav | A 162 ms brush of two photo prints, made from filtered noise with a soft trailing contact. |
| SFX/Archive | Confirm.wav, ArchiveComplete.wav | A short single acknowledgement and a more sustained version when a set is complete. |
| UI | UIClick.wav, UIHover.wav | Short, subdued mechanical contacts. |

## Technical checks

All 17 files decoded as non-silent PCM without clipping. The highest peak was
−5.8 dBFS. Five looping files use a one-second equal-power overlap and start near a
zero crossing. The largest difference between their final and first samples was
35 counts out of 32,768. All one-shots start and end at zero.

The original photo acknowledgement and set-completion sounds measured −15.5 and
−14.8 dBFS RMS over each clip. The revisions measured −27.8 and −26.4 dBFS RMS.
The hover sound dropped from −17.7 to −29.0 dBFS RMS. These measurements describe
the files before Unity gain, spatial falloff and mixer settings. They do not
measure perceived loudness or replace a listening test.
