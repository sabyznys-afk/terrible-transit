"""Edit engine for the Terrible Transit shorts: edit.py <project.py> [--out dir] [--draft]
A project file defines NAME, SHOTS, VOICE, SFX, MUSIC, TEXT, GRADE. Times are seconds on the finished timeline unless said otherwise.
SHOT : dict(c=clip, a=in point s, d=length s, sp=speed, z=(zoom from, zoom to), cx, cy = zoom centre 0..1, fx=list of effects, card=callable)
VOICE: (line id, start, caption text, speaker colour) ; captions are drawn word group by word group over the spoken line
SFX  : (file stem, start, gain dB[, length]) ; MUSIC: (file, start, in point, length, gain dB, fade in, fade out)
TEXT : dict(t, d, s, style='hook'|'label'|'big'|'small', y)
"""
import sys, os, json, subprocess, math, importlib.util
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import wave, warnings, torch
warnings.filterwarnings('ignore')
import torch.nn.functional as TF
DEV='cuda' if torch.cuda.is_available() else 'cpu'

R = os.path.dirname(os.path.abspath(__file__)); W, H, FPS, SR = 1080, 1920, 30, 48000
M = os.path.dirname(os.path.dirname(R))                      # the Marketing folder
FOOT = os.path.join(M, "Recordings", "first_five"); SND = os.path.join(M, "Assets", "SoundEffects"); MUS = os.path.join(M, "Assets", "Music"); ELA = os.path.join(M, "Assets", "ElevenLabs")
FD = os.path.join(M, "Assets", "Graphics", "fonts"); BLACK = os.path.join(FD, "TTRubik-Black.ttf"); BOLD = os.path.join(FD, "TTRubik-Bold.ttf"); SIGN = os.path.join(FD, "TTSign-Black.ttf")
_f = {}
def font(p, s):
    if (p, s) not in _f: _f[(p, s)] = ImageFont.truetype(p, s)
    return _f[(p, s)]

def decode(path, rate=SR):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(rate), "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).copy()

class Clip:
    """Frames of a 60 fps take at the timeline's 30; two neighbours are averaged for a little motion blur."""
    def __init__(s, name, start, speed):
        vf = ("tblend=all_mode=average," if speed >= .8 else "") + f"setpts=(PTS-STARTPTS)/{speed},fps={FPS}"
        s.p = subprocess.Popen(["ffmpeg", "-v", "error", "-ss", f"{start:.3f}", "-i", os.path.join(FOOT, name + ".mp4"), "-vf", vf, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE, bufsize=W*H*3*2); s.cur = None; s.name = name; s.short = 0
    def next(s):
        b = s.p.stdout.read(W*H*3)
        if len(b) == W*H*3: s.cur = np.frombuffer(b, np.uint8).reshape(H, W, 3)
        else:
            s.short += 1
            if s.short == 5: print("take too short:", s.name)
        return s.cur
    def close(s): s.p.kill()

def outline(d, xy, s, f, fill, stroke=10, anchor="mm"):
    x, y = xy; d.text((x, y + 5), s, font=f, fill=(0, 0, 0, 160), stroke_width=stroke + 3, stroke_fill=(0, 0, 0, 110), anchor=anchor)
    d.text((x, y), s, font=f, fill=fill, stroke_width=stroke, stroke_fill=(0, 0, 0, 255), anchor=anchor)

def wrap(words, f, width):
    lines, cur = [], ""
    for w in words:
        t = (cur + " " + w).strip()
        if cur and f.getlength(t) > width: lines.append(cur); cur = w
        else: cur = t
    return lines + ([cur] if cur else [])

def layer(): return Image.new("RGBA", (W, H), (0, 0, 0, 0))

def scaled(im, k, cx, cy):
    """grow a small layer about a point: the pop of a caption"""
    if abs(k - 1) < 0.004: return im
    return im.transform((W, H), Image.AFFINE, (1/k, 0, cx - cx/k, 0, 1/k, cy - cy/k), Image.BILINEAR)

_cache = {}
def caption(text, colour, y, size=84):
    key = ("c", text, colour, y, size)
    if key not in _cache:
        im = layer(); d = ImageDraw.Draw(im); f = font(BLACK, size); ls = wrap(text.split(), f, 860)
        for i, l in enumerate(ls): outline(d, (W//2, y + (i - (len(ls)-1)/2) * size * 1.12), l, f, colour)
        _cache[key] = im
    return _cache[key]

def hook(text, y, size=62):
    key = ("h", text, y, size)
    if key not in _cache:
        im = layer(); d = ImageDraw.Draw(im); f = font(BOLD, size); ls = [l for part in text.split("\n") for l in wrap(part.split(), f, 820)]; lh = int(size * 1.36)
        for i, l in enumerate(ls):
            w = f.getlength(l); cy = y + i * lh
            d.rounded_rectangle((W/2 - w/2 - 28, cy - lh/2 - 4, W/2 + w/2 + 28, cy + lh/2 + 4), 20, fill=(255, 255, 255, 255))
        for i, l in enumerate(ls): d.text((W/2, y + i * lh), l, font=f, fill=(12, 12, 14, 255), anchor="mm")
        _cache[key] = im
    return _cache[key]

_box = {}
def over(frame, im, k, cy):
    if id(im) not in _box: _box[id(im)] = (im.getbbox(), im)
    bb = _box[id(im)][0]
    if not bb: return
    p = im.crop(bb); x, y = bb[0], bb[1]
    if abs(k - 1) > 0.004:
        p = p.resize((max(1, round(p.width * k)), max(1, round(p.height * k))), Image.BILINEAR); x = round(W/2 + (x - W/2) * k); y = round(cy + (y - cy) * k)
    frame.paste(p, (x, y), p)

def draw_text(frame, t, T):
    for x in T:
        if not (x["t"] <= t < x["t"] + x["d"]): continue
        u = t - x["t"]; st = x.get("style", "hook"); y = x.get("y", 330)
        if st == "hook": im = hook(x["s"], y, x.get("size", 62)); k = 1
        elif st == "big": im = caption(x["s"], x.get("col", (255, 255, 255, 255)), y, x.get("size", 150)); k = 1 + 0.35 * math.exp(-u * 16)
        elif st == "draw":
            key = ("d", id(x), int(u * FPS) if x.get("live") else 0)
            if key not in _cache: im = layer(); x["fn"](im, ImageDraw.Draw(im), u); _cache[key] = im
            im = _cache[key]; k = 1 + 0.12 * math.exp(-u * 14)
        else: im = caption(x["s"], x.get("col", (255, 255, 255, 255)), y, x.get("size", 46)); k = 1
        over(frame, im, k, y)

def groups(text, dur):
    """2 to 4 words at a time, timed by their length"""
    ws = text.split(); out, cur = [], []
    for w in ws:
        cur.append(w)
        if len(cur) >= 4 or len(" ".join(cur)) >= 15 or w[-1] in ".,?!:": out.append(" ".join(cur)); cur = []
    if cur: out.append(" ".join(cur))
    if len(out) > 1 and len(out[-1]) <= 4 and out[-2][-1] not in ".?!:": out[-2:] = [out[-2] + " " + out[-1]]
    weight = [len(g) + 2 + (3 if g[-1] in ".,?!:" else 0) for g in out]; s = sum(weight); t = 0; res = []
    for g, w in zip(out, weight): res.append((t, g)); t += dur * w / s
    return res

def grade(a, g, t):
    """a: float32 0..1. Night gets lifted and cooled, day gets a little contrast."""
    lift, con, sat, tint = g.get("lift", 1.0), g.get("con", 1.06), g.get("sat", 1.08), g.get("tint", (1, 1, 1))
    if lift != 1.0: a = a ** (1 / lift)
    l = a @ np.array([.299, .587, .114], np.float32); a = l[..., None] + (a - l[..., None]) * sat
    a = (a - .5) * con + .5
    if tint != (1, 1, 1): a = a * np.array(tint, np.float32)
    return a

_vig = None
def vignette(s):
    global _vig
    if _vig is None:
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); _vig = np.clip(((xx/W - .5)**2 * 1.5 + (yy/H - .5)**2) * 2.2, 0, 1)[..., None]
    return 1 - _vig * s

def render(P, out, draft):
    shots = P.SHOTS; total = sum(s["d"] for s in shots); n = round(total * FPS)
    tmp = out + ".v.mp4"; rng = np.random.default_rng(5); G0 = getattr(P, "GRADE", {})
    enc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-", "-c:v", "h264_nvenc", "-preset", "p6", "-rc", "vbr", "-cq", "19", "-b:v", "14M", "-maxrate", "24M", "-bufsize", "30M", "-pix_fmt", "yuv420p", "-movflags", "+faststart", tmp], stdin=subprocess.PIPE)
    D = json.load(open(os.path.join(R, "durations.json")))
    caps = []
    for v in P.VOICE:
        i, st, text, col = v[:4]; y = v[4] if len(v) > 4 else 1290; dur = D[i]; gs = groups(text, dur)
        for k, (a, g) in enumerate(gs): caps.append((st + a, st + (gs[k+1][0] if k + 1 < len(gs) else dur + 0.28), g, col, y))
    LW = torch.tensor([.299, .587, .114], device=DEV).view(1, 3, 1, 1); vignette(0); VG = torch.from_numpy(_vig[..., 0].copy()).to(DEV)[None, None]
    caps = [(a, min([b] + [q[0] for q in caps if q[0] > a + .01]), g, c, y) for (a, b, g, c, y) in caps]     # never two captions at once
    t0 = 0; k = 0
    for s in shots:
        m = round((t0 + s["d"]) * FPS) - k; c = Clip(s["c"], s.get("a", 0), s.get("sp", 1.0)) if s.get("c") else None
        z0, z1 = s.get("z", (1, 1)); cx, cy = s.get("cx", .5), s.get("cy", .42); fx = s.get("fx", []); g = {**G0, **s.get("g", {})}; hold = None
        for j in range(m):
            t = k / FPS; lt = j / FPS; u = j / max(1, m - 1)
            if c is None: a = np.zeros((H, W, 3), np.uint8)
            else: a = c.next()
            e = u * u * (3 - 2 * u); z = z0 + (z1 - z0) * (e if "ease" in fx else u)
            if "punch" in s:                                     # [(time in shot, zoom)]: hard punch-ins
                for pt, pz in s["punch"]:
                    if lt >= pt: z = pz
            if "freeze" in s and lt >= s["freeze"]: z *= 1.12 + .03 * (lt - s["freeze"])
            dx = dy = 0
            for q in s.get("shake", []):                         # (time, strength px, decay)
                if lt >= q[0]: v = q[1] * math.exp(-(lt - q[0]) * q[2]); dx += rng.uniform(-v, v); dy += rng.uniform(-v, v); z = max(z, 1 + v / 420)
            q = torch.from_numpy(np.ascontiguousarray(a)).to(DEV).permute(2, 0, 1)[None].float() / 255
            if z > 1.001 or dx or dy:
                w, h = W / z, H / z; x = min(max(W * cx - w * cx + dx, 0), W - w); y = min(max(H * cy - h * cy + dy, 0), H - h)
                th = torch.tensor([[[1/z, 0, (2*x + w) / W - 1], [0, 1/z, (2*y + h) / H - 1]]], device=DEV)
                q = TF.grid_sample(q, TF.affine_grid(th, q.shape, align_corners=False), mode="bicubic", padding_mode="border", align_corners=False)
            lift, con, sat, tint = g.get("lift", 1.0), g.get("con", 1.06), g.get("sat", 1.08), g.get("tint", (1, 1, 1))
            q = q.clamp(0, 1) ** (1 / lift); l = (q * LW).sum(1, keepdim=True); q = ((l + (q - l) * sat) - .5) * con + .5; q = q * torch.tensor(tint, device=DEV).view(1, 3, 1, 1)
            if "flicker" in fx: q = q * (0.25 if (int(lt * 15) * 7919) % 5 < 2 else 1.0)
            if "mirror" in fx: q = q.flip(3)
            vg = g.get("vig", .18); q = q * (1 - VG * vg)
            if "fadein" in fx: q = q * min(1, lt / .35)
            im = Image.fromarray((q[0].clamp(0, 1) * 255).byte().permute(1, 2, 0).cpu().numpy())
            if "mirror" in fx: im = mirror_frame(im)
            if "bars" in fx: d = ImageDraw.Draw(im); d.rectangle((0, 0, W, 150), fill=0); d.rectangle((0, H - 150, W, H), fill=0)
            for (ca, cb, txt, col, y) in caps:
                if ca <= t < cb:
                    over(im, caption(txt, col, y), 1 + .16 * math.exp(-(t - ca) * 20), y)
            draw_text(im, t, P.TEXT)
            enc.stdin.write(im.tobytes()); k += 1
        if c: c.close()
        t0 += s["d"]
    enc.stdin.close(); enc.wait()
    audio(P, total, out + ".a.wav", D)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp, "-i", out + ".a.wav", "-c:v", "copy", "-c:a", "aac", "-b:a", "256k", "-shortest", "-movflags", "+faststart", out], check=True)
    os.remove(tmp); os.replace(out + ".a.wav", out[:-4] + ".mix.wav"); print(os.path.basename(out), round(total, 2), "s")

_mf = None
def mirror_frame(im):
    global _mf
    if _mf is None:
        _mf = layer(); m = Image.new("L", (W, H), 255); d = ImageDraw.Draw(m); d.rounded_rectangle((34, 250, W - 34, H - 380), 110, fill=0)
        body = Image.new("RGBA", (W, H), (13, 14, 18, 255)); _mf.paste(body, (0, 0), m)
        d2 = ImageDraw.Draw(_mf); d2.rounded_rectangle((34, 250, W - 34, H - 380), 110, outline=(58, 62, 72, 255), width=16); d2.rounded_rectangle((20, 236, W - 20, H - 366), 122, outline=(30, 32, 38, 255), width=14)
    im.paste(_mf, (0, 0), _mf); return im

def loud(p):
    e = subprocess.run(["ffmpeg", "-hide_banner", "-i", p, "-af", "ebur128", "-f", "null", "-"], capture_output=True, text=True).stderr
    return float(e[e.rindex("I:") + 2:].split()[0])
def db(x): return 10 ** (x / 20)
def audio(P, total, out, D):
    n = int(total * SR) + SR // 4; V = np.zeros(n, np.float32); X = np.zeros(n, np.float32); M = np.zeros(n, np.float32)
    def put(B, x, t, g):
        a = int(t * SR)
        if a < 0: x = x[-a:]; a = 0
        m = min(len(x), n - a)
        if m > 0: B[a:a+m] += x[:m] * g
    def find(s):
        for d in ((ELA,) if getattr(P, "EL", False) else ("sfx", "game", "voice")):   # EL: ElevenLabs audio only
            p = os.path.join(SND, d, s + ".wav")
            if os.path.exists(p): return p
        raise SystemExit("no sound " + s)
    for v in P.VOICE: put(V, decode(os.path.join(ELA if getattr(P, "EL", False) else SND, "voice", v[0] + ".wav")), v[1], db(v[5] if len(v) > 5 else 0))
    for s in P.SFX:
        x = decode(find(s[0])); pk = np.abs(x).max(); x = x / max(pk, 1e-4)
        if len(s) > 3:                                           # a loop cut to length, soft ends
            m = int(s[3] * SR); x = np.tile(x, m // len(x) + 1)[:m]; r = min(m // 3, int(.12 * SR)); x[:r] *= np.linspace(0, 1, r); x[-r:] *= np.linspace(1, 0, r)
        put(X, x, s[1], db(s[2]))
    for f, t, a, d, g, fi, fo in P.MUSIC:
        x = decode(os.path.join(ELA, "music_" + f + ".wav") if getattr(P, "EL", False) else os.path.join(MUS, f + ".mp3"))[int(a * SR):int((a + d) * SR)]; x = x / max(np.sqrt((x ** 2).mean()), 1e-4) * .1
        i, o = int(fi * SR) + 1, int(fo * SR) + 1; x[:i] *= np.linspace(0, 1, i); x[-o:] *= np.linspace(1, 0, o); put(M, x, t, db(g))
    env = np.convolve(np.abs(V)[::48], np.ones(120) / 120, "same"); duck = np.interp(np.arange(n), np.arange(len(env)) * 48, 1 - .62 * np.clip(env * 14, 0, 1)).astype(np.float32)
    mix = V * 1.0 + X * .55 * (0.45 + .55 * duck) + M * duck
    # a soft ceiling, then loudness
    mix = np.tanh(mix * 1.1) / 1.1
    w = wave.open(out + ".r.wav", "wb"); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(mix[:int(total * SR)], -1, 1) * 32000).astype(np.int16).tobytes()); w.close()
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", out + ".r.wav", "-af", f"volume={-14 - loud(out + '.r.wav')}dB,alimiter=limit=0.8:attack=3:release=60:level=false,aresample=48000", "-ac", "2", out], check=True)
    again = -14 - loud(out)
    if abs(again) > .4: os.replace(out, out + ".2.wav"); subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", out + ".2.wav", "-af", f"volume={again}dB,alimiter=limit=0.8:attack=3:release=60:level=false", out], check=True); os.remove(out + ".2.wav"); os.remove(out + ".r.wav")

if __name__ == "__main__":
    f = sys.argv[1]; sp = importlib.util.spec_from_file_location("p", f); P = importlib.util.module_from_spec(sp); sys.path.insert(0, R); sys.path.insert(0, os.path.dirname(os.path.abspath(f))); sp.loader.exec_module(P)
    o = os.path.join(R, "out"); os.makedirs(o, exist_ok=True); render(P, os.path.join(o, P.NAME + ".mp4"), "--draft" in sys.argv)
