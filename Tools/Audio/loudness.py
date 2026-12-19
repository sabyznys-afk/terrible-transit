"""ITU-R BS.1770-4 integrated loudness and true peak for mono audio, standard library only.

integrated_lufs: K-weighting (the two BS.1770 biquads, derived for any sample rate), 400 ms blocks with 75 % overlap,
absolute gate -70 LUFS, relative gate -10 LU. A file shorter than one block (400 ms) has no defined integrated loudness
in the standard; here the whole file is measured as one ungated block.
true_peak_dbtp: 4x oversampling with a windowed-sinc polyphase FIR (16 taps per phase).
"""
import math

ABS_GATE, REL_GATE = -70.0, -10.0
# H05 targets, documented in Documentation/AUDIO.md (check_loudness.py fails when the two differ). PROVISIONAL: nobody has listened.
TARGETS_LUFS = {"sfx": -18.0, "ui": -22.0, "stinger": -17.0, "loop": -25.0, "bark": -20.0, "music_mix": -21.5}
TOLERANCE_LU = 2.0
TRUE_PEAK_MAX_DBTP = -1.0
TAPS = 16


def _biquad(x, b0, b1, b2, a1, a2):
    x1 = x2 = y1 = y2 = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, y
        out[i] = y
    return out


def k_weight(x, sr):
    # stage 1: high shelf (head), stage 2: high pass (RLB)
    k = math.tan(math.pi * 1681.974450955533 / sr)
    q = 0.7071752369554196
    vh = 10 ** (3.999843853973347 / 20.0)
    vb = vh ** 0.4996667741545416
    a0 = 1 + k / q + k * k
    y = _biquad(x, (vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0,
                2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0)
    k = math.tan(math.pi * 38.13547087602444 / sr)
    q = 0.5003270373238773
    a0 = 1 + k / q + k * k
    return _biquad(y, 1.0, -2.0, 1.0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0)


def _lufs(mean_square):
    return -0.691 + 10 * math.log10(mean_square) if mean_square > 0 else float("-inf")


def integrated_lufs(x, sr):
    if not x:
        return float("-inf")
    y = k_weight(x, sr)
    block, hop = int(round(0.4 * sr)), int(round(0.1 * sr))
    if len(y) < block:
        return _lufs(sum(v * v for v in y) / len(y))
    acc = [0.0]
    total = 0.0
    for v in y:
        total += v * v
        acc.append(total)
    z = [(acc[s + block] - acc[s]) / block for s in range(0, len(y) - block + 1, hop)]
    z = [v for v in z if _lufs(v) > ABS_GATE]
    if not z:
        return float("-inf")
    gate = _lufs(sum(z) / len(z)) + REL_GATE
    z = [v for v in z if _lufs(v) > gate]
    return _lufs(sum(z) / len(z))


def _phases():
    """Fractional-delay filters for offsets 1/4, 2/4, 3/4 between samples (Hann-windowed sinc, unity gain at DC)."""
    half = TAPS // 2
    out = []
    for p in (1, 2, 3):
        frac = p / 4.0
        h = []
        for j in range(-half + 1, half + 1):
            t = j - frac
            h.append(math.sin(math.pi * t) / (math.pi * t) * (0.5 + 0.5 * math.cos(math.pi * t / half)))
        s = sum(h)
        out.append([v / s for v in h])
    return out


PHASES = _phases()
MAX_GAIN = max(sum(abs(v) for v in h) for h in PHASES)      # no interpolated value can exceed this times the local sample peak


def true_peak(x):
    """Linear true peak. Only neighbourhoods that could beat the best value so far are oversampled (exact, not a shortcut)."""
    if not x:
        return 0.0
    best = max(abs(v) for v in x)
    half = TAPS // 2
    padded = [0.0] * (half - 1) + list(x) + [0.0] * half
    need = best / MAX_GAIN
    done = 0                                                  # first window start not yet evaluated
    for i, v in enumerate(padded):
        if v > need or v < -need:
            for s in range(max(done, i - TAPS + 1), min(i + 1, len(padded) - TAPS + 1)):
                window = padded[s:s + TAPS]
                for h in PHASES:
                    u = abs(sum(a * b for a, b in zip(h, window)))
                    if u > best:
                        best = u
                done = s + 1
    return best


def true_peak_dbtp(x):
    return 20 * math.log10(max(true_peak(x), 1e-9))


def self_test():
    for sr in (44100, 48000):
        x = [math.sin(2 * math.pi * 997 * i / sr) for i in range(sr * 2)]
        got = integrated_lufs(x, sr)
        assert abs(got - (-3.01)) < 0.05, f"full-scale 997 Hz sine at {sr}: {got} LUFS, expected -3.01"
    sr = 44100
    tone = [0.1 * math.sin(2 * math.pi * 997 * i / sr) for i in range(sr * 2)]
    gated = integrated_lufs(tone + [0.0] * (sr * 4), sr)
    assert abs(gated - integrated_lufs(tone, sr)) < 0.5, "silence must be gated out"
    # a quarter-rate sine sampled 45 degrees off its crests: samples reach 0.707, the signal reaches 1.0
    q = [math.sin(math.pi / 2 * i + math.pi / 4) for i in range(400)]
    assert abs(max(abs(v) for v in q) - 0.7071) < 1e-3
    assert abs(true_peak_dbtp(q)) < 0.3, f"inter-sample peak missed: {true_peak_dbtp(q)} dBTP"
    assert integrated_lufs([0.0] * sr, sr) == float("-inf")
