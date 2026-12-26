"""LINE TACTICS 배경음악 생성기. 모두 직접 지은 선율이다.
실행: python3 ArtSource/bgm.py  ->  Assets/Resources/BGM/*.wav (22050Hz, 끊김 없이 반복)
곡을 바꾸려면 아래 SONGS를 고치거나, 같은 이름의 wav로 덮어쓰면 된다."""
import os, wave
import numpy as np

RATE = 22050
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "BGM")


def hz(note):
    return 440.0 * 2 ** ((note - 69) / 12.0)


def tone(kind, note, seconds):
    t = np.arange(int(seconds * RATE)) / RATE
    f = hz(note)
    p = 2 * np.pi * f * t
    if kind == "pad":      # 느리게 차오르는 화음
        x = sum(np.sin(p * m * (1 + d)) / m for m in (1, 2) for d in (-0.003, 0.003)) / 3
        a, r = min(0.6, seconds / 3), min(0.8, seconds / 3)
    elif kind == "choir":
        v = 1 + 0.004 * np.sin(2 * np.pi * 5 * t)
        x = sum(np.sin(p * m * v) * g for m, g in ((1, 1), (2, .45), (3, .25), (4, .1))) / 1.8
        a, r = min(0.5, seconds / 3), min(0.7, seconds / 3)
    elif kind == "pluck":
        x = (np.sin(p) + .5 * np.sin(2 * p) * np.exp(-6 * t) + .25 * np.sin(3 * p) * np.exp(-9 * t)) * np.exp(-4 * t)
        a, r = .005, .05
    elif kind == "bell":
        x = (np.sin(p) + .6 * np.sin(2.76 * p) * np.exp(-3 * t) + .3 * np.sin(5.4 * p) * np.exp(-6 * t)) * np.exp(-2 * t)
        a, r = .003, .1
    elif kind == "brass":
        x = sum(np.sin(p * m) / m ** 1.3 for m in range(1, 7)) / 1.8
        a, r = .05, .12
    elif kind == "low":
        x = np.tanh(2.2 * (np.sin(p) + .4 * np.sin(2 * p))) * .7
        a, r = .02, .1
    else:                  # bass
        x = np.sin(p) + .3 * np.sin(2 * p)
        a, r = .01, .08
    env = np.ones_like(t)
    na, nr = max(1, int(a * RATE)), max(1, int(r * RATE))
    env[:na] = np.linspace(0, 1, min(na, len(env)))
    env[-nr:] *= np.linspace(1, 0, min(nr, len(env)))
    return x * env


def drum(kind, rng):
    n = int(RATE * {"kick": .25, "snare": .18, "tom": .4, "hat": .05}[kind])
    t = np.arange(n) / RATE
    if kind == "kick":
        return np.sin(2 * np.pi * (45 * t + 60 * (1 - np.exp(-25 * t)) / 25)) * np.exp(-14 * t)
    if kind == "tom":
        return np.sin(2 * np.pi * (70 * t + 40 * (1 - np.exp(-12 * t)) / 12)) * np.exp(-9 * t)
    noise = rng.uniform(-1, 1, n)
    if kind == "snare":
        return (noise * .7 + np.sin(2 * np.pi * 190 * t) * .4) * np.exp(-22 * t)
    return np.diff(noise, prepend=0) * np.exp(-90 * t)


# 화음(반음 번호), 선율(박자 위치, 음, 길이) 은 8마디 4/4
SONGS = {
    "lobby": dict(bpm=84, chords=[(60, 64, 67), (57, 60, 64), (65, 69, 72), (67, 71, 74)] * 2,
                  pad="pad", lead="pluck", arp=(0, 1, 2, 1, 0, 2, 1, 2), arpg=.22,
                  melody=[76, 0, 79, 76, 72, 0, 74, 76, 77, 0, 76, 72, 74, 0, 71, 0,
                          76, 79, 81, 79, 76, 0, 72, 74, 77, 81, 79, 77, 74, 0, 72, 0], drums={}),
    "spectator": dict(bpm=104, chords=[(62, 65, 69), (67, 71, 74), (60, 64, 67), (57, 60, 64)] * 2,
                      pad="pad", lead="bell", arp=(0, 2, 1, 2, 0, 2, 1, 2), arpg=.14,
                      melody=[74, 0, 77, 0, 79, 77, 74, 0, 72, 0, 76, 0, 72, 69, 71, 0,
                              74, 77, 81, 0, 79, 0, 74, 76, 72, 0, 67, 72, 69, 0, 0, 0],
                      drums={"kick": (0, 2), "hat": (.5, 1.5, 2.5, 3.5)}),
    "humanic": dict(bpm=112, chords=[(62, 66, 69), (62, 66, 69), (67, 71, 74), (69, 73, 76),
                                     (71, 74, 78), (67, 71, 74), (64, 67, 71), (69, 73, 76)],
                    pad="pad", lead="brass", arp=(0, 0, 2, 0, 1, 0, 2, 0), arpg=.12,
                    melody=[74, 74, 78, 81, 81, 0, 78, 74, 79, 79, 83, 79, 81, 0, 76, 0,
                            83, 81, 78, 74, 79, 0, 83, 0, 79, 78, 76, 79, 81, 0, 81, 0],
                    drums={"kick": (0, 2), "snare": (1, 3, 3.5), "hat": (.5, 1.5, 2.5)}),
    "demonic": dict(bpm=96, chords=[(52, 55, 59), (53, 57, 60), (52, 55, 59), (50, 53, 57),
                                    (52, 55, 59), (53, 57, 60), (55, 58, 62), (53, 57, 60)],
                    pad="choir", lead="low", arp=(0, 0, 1, 0, 0, 2, 1, 0), arpg=.16,
                    melody=[64, 0, 65, 64, 0, 60, 65, 0, 64, 0, 67, 65, 62, 0, 0, 0,
                            64, 65, 67, 0, 69, 67, 65, 0, 70, 0, 69, 67, 65, 0, 64, 0],
                    drums={"tom": (0, .75, 2, 2.5), "kick": (0, 2), "snare": (3,)}),
    "angelic": dict(bpm=76, chords=[(65, 69, 72), (67, 71, 74), (64, 67, 71), (69, 72, 76),
                                    (65, 69, 72), (67, 71, 74), (60, 64, 67), (60, 64, 67)],
                    pad="choir", lead="bell", arp=(0, 1, 2, 1, 2, 1, 2, 1), arpg=.12,
                    melody=[84, 0, 0, 81, 83, 0, 86, 0, 83, 0, 0, 79, 81, 0, 84, 0,
                            81, 0, 84, 88, 86, 0, 83, 0, 84, 0, 0, 79, 84, 0, 0, 0],
                    drums={"kick": (0,)}),
    # 모드 곡: 귀가 아프지 않게 높은 음과 옥타브 위 덧소리를 쓰지 않는다.
    "expedition": dict(bpm=100, chords=[(57, 60, 64), (55, 59, 62), (53, 57, 60), (55, 59, 62),
                                        (57, 60, 64), (60, 64, 67), (55, 59, 62), (57, 60, 64)],
                       pad="pad", lead="brass", arp=(0, 1, 0, 2, 0, 1, 0, 2), arpg=.12, shine=False,
                       melody=[64, 0, 69, 0, 67, 64, 62, 0, 65, 0, 64, 62, 59, 0, 62, 0,
                               64, 0, 69, 71, 72, 0, 67, 0, 71, 69, 67, 62, 64, 0, 0, 0],
                       drums={"tom": (0, 1.5, 2), "kick": (0, 2), "snare": (3, 3.5)}),
    "daily": dict(bpm=120, chords=[(55, 59, 62), (60, 64, 67), (57, 60, 64), (62, 66, 69)] * 2,
                  pad="pad", lead="pluck", arp=(0, 2, 1, 2, 0, 2, 1, 2), arpg=.18, shine=False,
                  melody=[67, 71, 74, 0, 72, 71, 67, 0, 69, 0, 72, 69, 66, 69, 74, 0,
                          67, 71, 74, 76, 72, 0, 67, 72, 69, 72, 76, 72, 74, 0, 66, 0],
                  drums={"kick": (0, 2), "snare": (1, 3), "hat": (.5, 1.5, 2.5, 3.5)}),
    "protect": dict(bpm=92, chords=[(50, 53, 57), (46, 50, 53), (48, 52, 55), (45, 49, 52)] * 2,
                    pad="choir", lead="brass", arp=(0, 0, 2, 0, 0, 1, 0, 2), arpg=.14, shine=False,
                    melody=[62, 0, 0, 65, 64, 62, 58, 0, 60, 0, 64, 67, 69, 0, 64, 0,
                            62, 65, 69, 0, 70, 69, 65, 0, 67, 64, 60, 64, 61, 0, 0, 0],
                    drums={"kick": (0, 1, 2, 3), "tom": (1.5, 3.5)}),
}


def render(name, s):
    rng = np.random.default_rng(len(name) * 97)
    beat = 60.0 / s["bpm"]
    bars = len(s["chords"]) * 2                      # 8마디 진행을 두 번, 두 번째는 선율을 더한다
    total = int(bars * 4 * beat * RATE)
    mix = np.zeros(total)

    def put(at_beat, sound, gain):
        start = int(at_beat * beat * RATE) % total
        idx = (start + np.arange(len(sound))) % total  # 끝을 넘친 소리는 처음으로 감아 이음매를 없앤다
        np.add.at(mix, idx, sound * gain)

    for bar in range(bars):
        chord = s["chords"][bar % len(s["chords"])]
        second = bar >= len(s["chords"])
        for n in chord:
            put(bar * 4, tone(s["pad"], n, 4 * beat + .3), .10)
        for i, b in enumerate((0, 1.5, 2, 3)):
            put(bar * 4 + b, tone("bass", chord[0] - 24 + (7 if i == 3 else 0), beat * .9), .24)
        for i, step in enumerate(s["arp"]):
            put(bar * 4 + i * .5, tone("pluck", chord[step] + (12 if second and i % 4 == 2 else 0), beat * .8), s["arpg"])
        for kind, beats in s["drums"].items():
            for b in beats:
                put(bar * 4 + b, drum(kind, rng), {"kick": .42, "snare": .2, "tom": .3, "hat": .12}[kind])
    for half in range(2):
        for i, note in enumerate(s["melody"]):
            if note:
                at = half * len(s["chords"]) * 4 + i
                put(at, tone(s["lead"], note, beat * 1.4), .2)
                if half and s.get("shine", True):
                    put(at + .5, tone("bell", note + 12, beat), .045)
    mix = mix / np.abs(mix).max() * .7
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
        f.writeframes((mix * 32767).astype("<i2").tobytes())
    print(name, f"{total / RATE:.1f}s", f"rms {np.sqrt((mix ** 2).mean()):.3f}", f"seam {abs(mix[0] - mix[-1]):.3f}")


def cymbal(rng, seconds):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    return np.diff(rng.uniform(-1, 1, n), prepend=0) * np.exp(-3.5 * t / seconds)


def jingle(name, seconds, parts):
    """경기가 끝날 때 한 번만 나는 곡. parts는 (시각, 소리, 크기)."""
    mix = np.zeros(int(seconds * RATE))
    for at, sound, gain in parts:
        start = int(at * RATE)
        part = sound[:len(mix) - start]
        mix[start:start + len(part)] += part * gain
    fade = int(.6 * RATE)
    mix[-fade:] *= np.linspace(1, 0, fade)
    mix = np.tanh(1.6 * mix / np.abs(mix).max()) / np.tanh(1.6) * .85   # 배경음악보다 또렷하게
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
        f.writeframes((mix * 32767).astype("<i2").tobytes())
    print(name, f"{seconds:.1f}s", f"rms {np.sqrt((mix ** 2).mean()):.3f}")


def victory():
    """C장조 팡파르: 세 번 두드리고 올라가 큰 화음과 종소리로 맺는다 (8초)."""
    rng = np.random.default_rng(7)
    p = []
    for i in range(6):                                   # 작은북 구르기
        p.append((i * .07, drum("snare", rng), .12 + i * .04))
    # (시각, 음, 길이)
    for at, note, length in ((.45, 67, .22), (.70, 67, .22), (.95, 67, .22), (1.20, 72, .85),
                             (2.10, 68, .55), (2.70, 70, .55), (3.30, 72, .35), (3.70, 70, .22),
                             (3.95, 72, 3.6)):
        p.append((at, tone("brass", note, length + .12), .30))
        p.append((at, tone("brass", note - (5 if note == 67 else 4), length + .12), .15))
    for at, chord, length in ((1.20, (48, 60, 64, 67), 1.0), (2.10, (44, 56, 60, 63), .65),
                              (2.70, (46, 58, 62, 65), .65), (3.95, (48, 60, 64, 67, 72), 3.9)):
        p.append((at, tone("bass", chord[0] - 12, length), .26))
        for n in chord[1:]:
            p.append((at, tone("pad", n, length + .2) if length > 2 else tone("brass", n, length), .09))
        p.append((at, drum("kick", rng), .55))
        p.append((at, drum("tom", rng), .30))
    p.append((1.20, cymbal(rng, 1.0), .13))
    p.append((3.95, cymbal(rng, 2.4), .17))
    for i, n in enumerate((84, 88, 91, 96, 91, 96)):     # 종소리
        p.append((4.15 + i * .16, tone("bell", n, 1.2), .08))
    for i in range(10):                                  # 마지막 화음 밑에서 구르는 북
        p.append((5.4 + i * .09, drum("tom", rng), .06 + i * .02))
    p.append((6.35, drum("kick", rng), .6))
    p.append((6.35, cymbal(rng, 1.4), .14))
    jingle("victory", 8.0, p)


def defeat():
    """A단조: 느리게 내려앉는 선율과 무거운 북 (8초)."""
    rng = np.random.default_rng(11)
    p = []
    for at, note, length in ((.0, 64, 1.0), (1.1, 62, .5), (1.65, 60, 1.0), (2.8, 59, 1.1),
                             (4.0, 60, .45), (4.5, 59, .45), (5.0, 57, 2.9)):
        p.append((at, tone("choir", note, length + .25), .28))
        p.append((at, tone("low", note - 12, length + .1), .17))
    for at, chord, length in ((0, (45, 57, 60, 64), 1.7), (1.65, (41, 53, 57, 60), 1.2),
                              (2.8, (40, 52, 56, 59), 2.2), (5.0, (45, 52, 57, 60), 2.9)):
        p.append((at, tone("bass", chord[0] - 12 if chord[0] > 43 else chord[0], length), .22))
        for n in chord[1:]:
            p.append((at, tone("pad", n, length + .3), .11))
        p.append((at, drum("tom", rng), .5))
    for at in (5.0, 6.2):
        p.append((at, tone("bell", 57, 1.8), .10))
    p.append((6.2, drum("tom", rng), .28))
    jingle("defeat", 8.0, p)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    victory()
    defeat()
    for n, song in SONGS.items():
        render(n, song)
