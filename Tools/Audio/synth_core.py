"""Tiny deterministic DSP kit for the H02/H04 CANDIDATE sounds. Standard library only (math, random, wave, struct).

Everything here is original synthesis from sines, saws, noise and filters: no sample, no model, no third-party audio.
Output is deterministic for a given Python (random.Random is stable across versions for the calls used here), so the
generator can be re-run on a CI runner and must give the same files.

Nothing made with this has been listened to. Levels and shapes are PROVISIONAL.
"""
import math, random, struct, wave

SR = 44100
TAU = 2.0 * math.pi


def n(sec):
    return max(1, int(round(sec * SR)))


def rng(seed):
    return random.Random(seed)


def white(r, count):
    rr = r.random
    return [rr() * 2.0 - 1.0 for _ in range(count)]


def _freqs(f, count):
    if isinstance(f, (int, float)):
        return [float(f)] * count
    if len(f) >= count:
        return list(f[:count])
    return list(f) + [f[-1]] * (count - len(f))


def sweep(f0, f1, count, curve=1.0):
    """Frequency track from f0 to f1 (curve > 1 bends the movement toward the end)."""
    if count <= 1:
        return [float(f0)]
    return [f0 + (f1 - f0) * ((i / (count - 1)) ** curve) for i in range(count)]


def osc(kind, f, count, phase=0.0):
    fr = _freqs(f, count)
    out = [0.0] * count
    ph = phase
    inv = 1.0 / SR
    for i in range(count):
        ph += fr[i] * inv
        ph -= math.floor(ph)
        if kind == "sine":
            v = math.sin(TAU * ph)
        elif kind == "saw":
            v = 2.0 * ph - 1.0
        elif kind == "square":
            v = 1.0 if ph < 0.5 else -1.0
        elif kind == "tri":
            v = 4.0 * abs(ph - 0.5) - 1.0
        elif kind == "pulse":
            v = 1.0 if ph < 0.2 else -1.0
        else:
            raise ValueError(kind)
        out[i] = v
    return out


def env_ad(count, attack, decay_tau):
    """Linear attack (seconds), then exponential decay with time constant decay_tau (seconds)."""
    a = max(1, int(attack * SR))
    out = [0.0] * count
    k = math.exp(-1.0 / (max(decay_tau, 1e-4) * SR))
    v = 1.0
    for i in range(count):
        if i < a:
            out[i] = i / a
        else:
            out[i] = v
            v *= k
    return out


def env_adsr(count, a, d, s, r):
    out = [0.0] * count
    A, D, R = int(a * SR), int(d * SR), int(r * SR)
    for i in range(count):
        if i < A:
            v = i / max(1, A)
        elif i < A + D:
            v = 1.0 + (s - 1.0) * ((i - A) / max(1, D))
        elif i < count - R:
            v = s
        else:
            v = s * max(0.0, (count - i) / max(1, R))
        out[i] = v
    return out


def mul(a, b):
    m = min(len(a), len(b))
    return [a[i] * b[i] for i in range(m)]


def scale(a, g):
    return [x * g for x in a]


def add(*sigs):
    L = max(len(s) for s in sigs)
    out = [0.0] * L
    for s in sigs:
        for i, v in enumerate(s):
            out[i] += v
    return out


def at(sig, offset_sec, total=None):
    """Place sig into silence starting at offset_sec."""
    o = int(offset_sec * SR)
    L = o + len(sig) if total is None else n(total)
    out = [0.0] * L
    for i, v in enumerate(sig):
        if o + i < L:
            out[o + i] = v
    return out


def concat(*sigs):
    out = []
    for s in sigs:
        out.extend(s)
    return out


def lp(x, fc):
    a = 1.0 - math.exp(-TAU * fc / SR)
    y = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        y += a * (v - y)
        out[i] = y
    return out


def hp(x, fc):
    l = lp(x, fc)
    return [x[i] - l[i] for i in range(len(x))]


def _biquad(x, b0, b1, b2, a1, a2):
    x1 = x2 = y1 = y2 = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, y
        out[i] = y
    return out


def bp(x, f, q=4.0):
    """Constant-peak-gain band-pass (RBJ). f in Hz."""
    f = min(max(f, 20.0), SR * 0.45)
    w = TAU * f / SR
    al = math.sin(w) / (2.0 * q)
    a0 = 1.0 + al
    return _biquad(x, al / a0, 0.0, -al / a0, -2.0 * math.cos(w) / a0, (1.0 - al) / a0)


def notch_free_lp(x, f, q=0.707):
    f = min(max(f, 20.0), SR * 0.45)
    w = TAU * f / SR
    al = math.sin(w) / (2.0 * q)
    c = math.cos(w)
    a0 = 1.0 + al
    return _biquad(x, (1 - c) / 2 / a0, (1 - c) / a0, (1 - c) / 2 / a0, -2 * c / a0, (1 - al) / a0)


def fade(x, ms_in=2.0, ms_out=8.0):
    out = list(x)
    a, b = int(ms_in * SR / 1000), int(ms_out * SR / 1000)
    L = len(out)
    for i in range(min(a, L)):
        out[i] *= i / a
    for i in range(min(b, L)):
        out[L - 1 - i] *= i / b
    return out


def make_loop(x, xfade_sec=0.25):
    """Equal-power cross-fade of the tail into the head so the end runs straight into the start."""
    xf = min(int(xfade_sec * SR), len(x) // 3)
    L = len(x) - xf
    out = list(x[:L])
    for i in range(xf):
        t = i / xf
        out[i] = x[i] * math.sin(t * math.pi / 2) + x[L + i] * math.cos(t * math.pi / 2)
    return out


def rms(x):
    return math.sqrt(sum(v * v for v in x) / max(1, len(x)))


def db(v):
    return 20.0 * math.log10(max(v, 1e-9))


def finish(x, target_rms_db, peak_ceiling_db=-1.0, loop=False):
    """Scale so the RMS of the audible part (samples above -50 dB of the peak, so a short tick is not judged by its silence)
    is target_rms_db, then pull the peak under the ceiling with a gentle tanh shoulder, then trim the DC offset."""
    pk = max((abs(v) for v in x), default=0.0)
    if pk < 1e-9:
        return list(x)
    dc = sum(x) / len(x)
    if abs(dc) > 1e-4:
        x = [v - dc for v in x]
    gate = pk * 0.003
    loud = [v for v in x if abs(v) > gate] or x
    g = 10 ** (target_rms_db / 20.0) / max(rms(loud), 1e-9)
    ceil = 10 ** (peak_ceiling_db / 20.0)
    y = [v * g for v in x]
    return soft_limit(y, ceil)


def soft_limit(y, ceil):
    """Pull samples over ceil (linear) under it with a gentle tanh shoulder that starts at 70 % of the ceiling."""
    pk = max((abs(v) for v in y), default=0.0)
    if pk > ceil:
        knee = ceil * 0.7
        y = [v if abs(v) <= knee else math.copysign(knee + (ceil - knee) * math.tanh((abs(v) - knee) / (ceil - knee)), v) for v in y]
        pk = max(abs(v) for v in y)
        if pk > ceil:
            y = [v * ceil / pk for v in y]
    return y


def write_wav(path, x):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))


def read_wav(path):
    with wave.open(str(path), "rb") as w:
        assert w.getsampwidth() == 2 and w.getnchannels() == 1
        raw = w.readframes(w.getnframes())
        sr = w.getframerate()
    cnt = len(raw) // 2
    return [s / 32768.0 for s in struct.unpack("<%dh" % cnt, raw)], sr


def measure(x, sr=SR):
    """The audio-check numbers, stdlib only. rms_dbfs is plain RMS of the audible part, NOT LUFS."""
    pk = max((abs(v) for v in x), default=0.0)
    gate = pk * 0.003
    audible = [i for i, v in enumerate(x) if abs(v) > gate]
    lead = (audible[0] / sr) if audible else len(x) / sr
    trail = ((len(x) - 1 - audible[-1]) / sr) if audible else len(x) / sr
    loud = [v for v in x if abs(v) > gate] or x
    h = min(int(sr * 0.5), len(x) // 4) or 1
    t = min(int(sr * 0.1), len(x) // 4) or 1
    diffs = sorted(abs(x[i + 1] - x[i]) for i in range(len(x) - 1)) or [0.0]
    typical = diffs[int(0.995 * (len(diffs) - 1))]
    return {
        "seconds": round(len(x) / sr, 3), "sample_rate": sr,
        "peak_dbfs": round(db(pk), 2), "rms_dbfs": round(db(rms(loud)), 2),
        "leading_silence_s": round(lead, 3), "trailing_silence_s": round(trail, 3),
        "dc_offset": round(sum(x) / max(1, len(x)), 5),
        "loop_seam_step": round(abs(x[0] - x[-1]), 5), "loop_typical_step": round(typical, 5),
        "loop_level_jump_db": round(db(rms(x[:h])) - db(rms(x[-h:])), 2),
        "loop_end_dip_db": round(min(db(rms(x[:t])), db(rms(x[-t:]))) - db(rms(x)), 2),
    }


def loop_ok(m):
    """Same rules as the toolkit's audio_report --loop: no click, no level jump, no dip at the ends."""
    bad = []
    if m["loop_seam_step"] > max(2 * m["loop_typical_step"], 0.02):
        bad.append("click at the seam")
    if abs(m["loop_level_jump_db"]) > 6:
        bad.append("level jump between start and end")
    if m["loop_end_dip_db"] < -6:
        bad.append("dip at the ends")
    return bad


def trim_lead(x, keep_ms=4.0):
    """Cut leading near-silence (below -50 dB of the peak) so a one-shot starts when it is triggered."""
    pk = max((abs(v) for v in x), default=0.0)
    gate = pk * 0.003
    for i, v in enumerate(x):
        if abs(v) > gate:
            s = max(0, i - int(keep_ms * SR / 1000))
            return x[s:]
    return x
