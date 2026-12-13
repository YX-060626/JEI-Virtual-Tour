"""Rebuild the non-musical campus beds, lift, relay and interface cues. Python 3."""
from array import array
import math
from pathlib import Path
import random
import sys
import wave

RATE = 24000
TAU = math.tau
ROOT = Path(__file__).resolve().parents[3] / "Assets/Resources/JEIAudio"


def band(seconds, low, high, seed):
    """Air or friction in a specific range. Two poles tame the brittle HF tail."""
    rng = random.Random(seed)
    a, b = [1 - math.exp(-TAU * f / RATE) for f in (low, high)]
    lo = mid = hi = 0.
    frames = array("f")
    for _ in range(round(seconds * RATE)):
        hi += b * (rng.uniform(-1, 1) - hi)
        mid += b * (hi - mid)
        lo += a * (mid - lo)
        frames.append(mid - lo)
    scale = 1 / math.sqrt(sum(x*x for x in frames) / len(frames))
    return array("f", (x * scale for x in frames))


def save(name, samples, peak, loop=False):
    samples = array("f", samples)
    if loop:
        # Crossfade to the matching pre-roll at constant power, staying in time.
        n = RATE
        for j in range(n):
            u = .25 * TAU * j / (n - 1)
            samples[-n+j] = math.cos(u)*samples[-n+j] + math.sin(u)*samples[j]
        samples = samples[n:]
        # Start motor/fan loops at a zero crossing. This also removes the DC step on play.
        offset = min(range(RATE//20), key=lambda i: abs(samples[i])+abs(samples[i-1]))
        samples = samples[offset:] + samples[:offset]
    else:
        for i in range(360):
            samples[-i-1] *= i/360
    gain = 32767 * peak / max(map(abs, samples))
    pcm = array("h", (round(s*gain) for s in samples))
    if sys.byteorder != "little":
        pcm.byteswap()
    dest = ROOT/(name + ".wav")
    with wave.open(str(dest), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(pcm.tobytes())


class Cue:
    def __init__(self, duration, seed):
        self.frames = array("f", [0.]) * round(duration * RATE)
        self.rng = random.Random(seed)

    def layer(self, start, attack, decay, level, lo, hi=None):
        pos = round(start*RATE)
        length = min(len(self.frames)-pos, round((attack+decay*7)*RATE))
        if hi:
            signal = band(length/RATE, lo, hi, self.rng.getrandbits(32))
        else:
            signal = (math.sin(TAU*lo*j/RATE) for j in range(length))
        for j, x in enumerate(signal):
            t = j / RATE
            env = min(1, t/attack) * math.exp(-max(0, t-attack)/decay)
            self.frames[pos+j] += level * env * x

    def contact(self, at, gain, body):
        self.layer(at, .0007, .004, .36*gain, 1000, 3800)
        self.layer(at, .0014, .009, .54*gain, body, body*3.3)
        self.layer(at+.0023, .002, .018, .66*gain, body*.57, body*1.5)


def photo_slide():
    """A print sliding across another print, followed by a soft edge settling."""
    cue = Cue(.162, 417)
    cue.layer(.001, .025, .022, .15, 940, 2200)
    cue.layer(.007, .039, .019, .48, 365, 1200)
    cue.layer(.016, .040, .021, .71, 170, 495)
    cue.layer(.064, .006, .014, .44, 110, 330)
    cue.layer(.071, .005, .009, .10, 700, 1590)
    save("SFX/Archive/PageTurn", cue.frames, .115)


def actions():
    photo_slide()
    for name, gain, body, duration, peak in [
        ("UI/UIHover", 0, 575, .080, .21),
        ("UI/UIClick", .44, 420, .112, .39),
        ("SFX/Elevator/LiftButton", .57, 290, .216, .51),
        ("SFX/Power/Power", .73, 175, .263, .51),
        ("SFX/Power/TerminalBoot", .23, 275, .510, .45),
    ]:
        cue = Cue(duration, body)
        cue.contact(.003, 1, body)
        if gain:
            cue.contact(.014 if body > 300 else .033, gain, body*1.25)
        if body == 290:
            cue.layer(.043, .004, .028, .42, 780)
        if body == 175:
            cue.layer(.031, .005, .048, .38, 65, 156)
        if body == 275:
            cue.layer(.03, .090, .105, .22, 85, 450)
            cue.layer(.095, .015, .067, .29, 534)
        save(name, cue.frames, peak)

    # The control panel, archive acknowledgement and completion each have a
    # single acoustic event. No arpeggio plays on repeat page advances.
    for name, freq, decay, peak in [
        ("SFX/Elevator/LiftDing", 681, .195, .24),
        ("SFX/Archive/Confirm", 633, .031, .19),
        ("SFX/Archive/ArchiveComplete", 545, .114, .23),
    ]:
        cue = Cue(decay*5+.035, freq)
        cue.layer(.004, .008, decay, 1., freq)
        cue.layer(.004, .004, decay*.45, .118, freq*2.67)
        cue.layer(.004, .002, .010, .08, 500, 1800)
        if freq == 681:
            cue.layer(.004, .009, .137, .41, 684.5)
        save(name, cue.frames, peak)

    # Lift travel lasts 1 / 1.6 s. Bring the panel stop forward by 23 ms
    # to allow for Unity's small random variation in playback speed.
    for opening in (True, False):
        cue = Cue(.775, 10+opening)
        cue.contact(.006, .41 if opening else .24, 190)
        for i in range(34):
            at = .012 + .017*i + cue.rng.uniform(-.003, .003)
            strength = math.sin(math.pi*(i+1)/35)**.65
            cue.layer(at, .012, .030, .24*strength, 78, 276)
            cue.layer(at, .007, .024, .064*strength, 470, 1370)
        cue.contact(.602, .60 if opening else 1., 139 if opening else 112)
        cue.layer(.598, .006, .049, .27 if opening else .43, 64, 128)
        save("SFX/Elevator/LiftDoor" + ("Open" if opening else "Close"), cue.frames, .46)

    cue = Cue(2.08, 340)
    for _ in range(119):
        t = cue.rng.uniform(.015, 1.81)
        a = math.sin(math.pi*t/1.84)*cue.rng.uniform(.14, 1)
        cue.layer(t, .003, cue.rng.uniform(.007, .047), a, 740, cue.rng.uniform(1360, 3800))
    cue.layer(.012, .59, .36, .51, 205, 880)
    save("Ambience/LeafRustle", cue.frames, .37)


def beds():
    for seed, (name, seconds, lo, hi, air, drift, peak) in enumerate([
        ("Ambience/IndoorAir", 14, 72, 351, .18, .08, .34),
        ("Ambience/NightAir", 22, 84, 432, .34, .33, .39),
        ("Ambience/ComputerHum", 7, 121, 515, .32, .065, .32),
        ("Ambience/EmergencyHum", 6, 86, 164, .17, .041, .24),
        ("SFX/Elevator/LiftMove", 8, 55, 198, .165, .113, .41),
    ], 1000):
        base = band(seconds+1, lo, hi, seed)
        breath = band(seconds+1, 440, 1350, seed+60)
        swell = band(seconds+1, .09, .42, seed+75)
        save(name, ((x+y*air)*(1+drift*math.tanh(z))
                    for x, y, z in zip(base, breath, swell)), peak, loop=True)


if __name__ == "__main__":
    actions()
    beds()
