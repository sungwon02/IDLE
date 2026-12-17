#!/usr/bin/env python3
"""전투 배경 v1 — 챕터 10개 × 3겹 (원경 far · 중경 mid · 땅 ground), 가로로 끝없이 이어 붙는 타일.

실행 (프로젝트 루트에서):  python -I Tools/pixel/bg_v1.py
출력
- Art/backgrounds/chNN_far.png      256×224, 빈 곳 투명. 먼 풍경 (하늘 아래쪽 색으로 당긴 낮은 대비) + 위쪽 구름
- Art/backgrounds/chNN_mid.png      256×224, 빈 곳 투명. 가까운 풍경, 맨 아래 줄(223)이 땅선
- Art/backgrounds/chNN_ground.png   256×64, 불투명. 맨 위 3~6줄이 걷는 가장자리, 아래는 흙·바위·길
- Art/backgrounds/backgrounds.json  타일 폭 · 겹별 흐름 비율 · 챕터별 파일 이름
- Docs/images/backgrounds_v1.png    검토용: 챕터마다 400×288 합성 (게임처럼 하늘 띠 6개 + 3겹 + 용사·몬스터)을 2배로

하늘 그라데이션은 게임이 chapters.json 색(skyTop → skyBottom, 띠 6개)으로 칠하므로 그리지 않는다.
규칙 (Docs/03_art_guide.md §3): 점 단위, 안티에일리어싱·흐림·부드러운 그라데이션 없음 (계단 띠만), 빛은 왼쪽 위,
알파는 0 또는 255, 완성된 그림을 늘리거나 돌리지 않음. 캐릭터 뒤에서 읽히도록 대비·채도를 캐릭터보다 낮게 둔다.
모든 겹은 가로로 이어진다: 좌표를 256으로 나눈 나머지에 찍으므로 이음매를 넘는 그림은 반대쪽에서 이어진다.
타일(256)이 화면(360~440)보다 좁아 같은 그림이 한 화면에 두 번 보일 수 있다 → 달처럼 하나뿐이어야 하는 것은 그리지 않는다.
실행하면 챕터별 색 수(겹마다·합계), 캐릭터 높이의 가장 밝은 칸, 이음매 검사를 표로 찍는다.
"""
import json
import math
import os
import random
import sys
import unicodedata

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_v2 as V  # noqa: E402  PNG 읽기 (용사·몬스터 시트)
from pixellib import Canvas, mask_ellipse, mask_polygon, mask_segment  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(ROOT, "Art", "backgrounds")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
CHAPTERS_JSON = os.path.join(ROOT, "Game", "Assets", "_Game", "Resources", "Data", "chapters.json")
TW = 256                 # 타일 폭 (세 겹 모두)
SKY_H = 224              # 원경·중경 높이 (맨 아래 줄 223 = 땅선)
GROUND_H = 64            # 땅 높이
LAYERS = [("far", 0.2), ("mid", 0.5), ("ground", 1.0)]


# ---------------------------------------------------------------- 색
def hexc(s):
    s = s.lstrip("#")
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))


def clamp(i, n=5):
    return max(0, min(n - 1, i))


# ---------------------------------------------------------------- 이어지는 겹
class Layer:
    """가로로 이어지는 겹. x는 256으로 나눈 나머지에 찍으므로 이음매(열 255 → 열 0)가 저절로 이어진다."""

    def __init__(self, h, fill=None):
        self.h = h
        self.px = {}
        if fill is not None:
            for y in range(h):
                for x in range(TW):
                    self.px[(x, y)] = fill

    def put(self, x, y, c):
        if 0 <= y < self.h:
            self.px[(x % TW, y)] = c

    def get(self, x, y):
        return self.px.get((x % TW, y))

    def fill(self, mask, c):
        for (x, y) in mask:
            self.put(x, y, c)

    def canvas(self):
        cv = Canvas(TW, self.h)
        for (x, y), c in self.px.items():
            cv.set(x, y, c)
        return cv

    def colors(self):
        return set(self.px.values())


# ---------------------------------------------------------------- 도형 마스크 (x는 256 나머지로 감김)
def _wrap(m):
    return {((x - TW) % TW, y) for (x, y) in m}


def poly(pts, h=SKY_H):
    return _wrap(mask_polygon(3 * TW, h, [(x + TW, y) for (x, y) in pts]))


def ell(cx, cy, rx, ry, h=SKY_H):
    return _wrap(mask_ellipse(3 * TW, h, cx + TW, cy, rx, ry))


def seg(x0, y0, x1, y1, r, h=SKY_H):
    return _wrap(mask_segment(3 * TW, h, x0 + TW, y0, x1 + TW, y1, r))


def box(x0, y0, x1, y1, h=SKY_H):
    return {(x % TW, y) for y in range(max(0, y0), min(h - 1, y1) + 1) for x in range(x0, x1 + 1)}


def union(*ms):
    out = set()
    for m in ms:
        out |= m
    return out


def has(m, x, y):
    return (x % TW, y) in m


def wdist(a, b):
    """이음매를 넘어 잰 가로 거리."""
    d = abs(a - b) % TW
    return min(d, TW - d)


def line(x0, y0, x1, y1):
    """1픽셀 선 (브레즌햄)."""
    pts, dx, dy = [], abs(x1 - x0), -abs(y1 - y0)
    sx, sy = (1 if x0 < x1 else -1), (1 if y0 < y1 else -1)
    err = dx + dy
    while True:
        pts.append((x0, y0))
        if (x0, y0) == (x1, y1):
            return pts
        e2 = 2 * err
        if e2 >= dy:
            err += dy
            x0 += sx
        if e2 <= dx:
            err += dx
            y0 += sy


def wave(rng, terms):
    """주기가 256의 약수인 사인 합 → 이음매에서 그대로 이어지는 높이 곡선."""
    ph = [rng.random() * 2 * math.pi for _ in terms]
    return [sum(a * math.sin(2 * math.pi * k * x / TW + p) for (k, a), p in zip(terms, ph)) for x in range(TW)]


def below(ys, h=SKY_H):
    """높이 곡선 아래를 모두 채운 마스크."""
    return {(x, y) for x in range(TW) for y in range(max(0, int(round(ys[x]))), h)}


def scatter(rng, n, x0, x1, y0, y1, gap, avoid=()):
    """서로 gap 이상 떨어진 점 n개 (이음매를 넘어 잰 거리)."""
    pts = list(avoid)
    out = []
    tries = 0
    while len(out) < n and tries < n * 200:
        tries += 1
        x, y = rng.randrange(x0, x1), rng.randrange(y0, y1)
        if all(wdist(x, px) ** 2 + (y - py) ** 2 >= gap * gap for (px, py) in pts):
            pts.append((x, y))
            out.append((x, y))
    return out


def joints(rng, n, wmin, wmax, x0=0):
    """이음매 x 위치 n개: 간격은 wmin~wmax 사이에서 들쭉날쭉하되 합이 정확히 256.
    (간격이 256의 약수가 아닌 규칙 무늬는 타일 이음매에서 간격이 튀므로 쓰지 않는다)"""
    g = [rng.randint(wmin, wmax) for _ in range(n)]
    d, i = TW - sum(g), 0
    while d:
        s = 1 if d > 0 else -1
        if wmin <= g[i % n] + s <= wmax or i > 50 * n:
            g[i % n] += s
            d -= s
        i += 1
    xs, x = [], x0
    for w in g:
        xs.append(x % TW)
        x += w
    return xs


def dashes(rng, on, off):
    """이음매에서 끊기지 않는 점선 무늬 (길이 256, True = 켜짐): 켜짐·꺼짐 길이를 번갈아 놓고 합을 256에 맞춘다.
    켜짐으로 시작해 꺼짐으로 끝나므로 열 255 → 0에서도 켜짐 두 개가 붙지 않는다."""
    runs = []
    while sum(runs) < TW:
        runs += [rng.randint(*on), rng.randint(*off)]
    over, i = sum(runs) - TW, len(runs) - 1
    while over > 0:
        cut = min(over, runs[i] - 1)
        runs[i] -= cut
        over -= cut
        i -= 1
    out = []
    for k, r in enumerate(runs):
        out += [k % 2 == 0] * r
    return out


# ---------------------------------------------------------------- 명암 (빛은 왼쪽 위)
def cyl(L, m, ramp, base=2, lit_w=1, dark_w=2):
    """세로 기둥 명암: 줄마다 왼쪽 lit_w칸 밝게, 오른쪽 dark_w칸 어둡게."""
    for (x, y) in m:
        if any(((x - k) % TW, y) not in m for k in range(1, lit_w + 1)):
            t = base + 1
        elif any(((x + k) % TW, y) not in m for k in range(1, dark_w + 1)):
            t = base - 1
        else:
            t = base
        L.put(x, y, ramp[clamp(t, len(ramp))])


def balls(L, items, ramp, h=SKY_H):
    """둥근 덩어리 묶음 (나뭇잎·덤불): items = [(cx, cy, r, base)] 뒤 → 앞.
    덩어리마다 오른쪽 아래 초승달은 한 단계 어둡게, 왼쪽 위 안쪽은 한 단계 밝게."""
    for (cx, cy, r, base) in items:
        body = ell(cx, cy, r, r, h)
        keep = ell(cx - 0.22 * r, cy - 0.3 * r, r, r, h)
        hi = ell(cx - 0.3 * r, cy - 0.42 * r, 0.55 * r, 0.45 * r, h)
        for p in body:
            t = base - 1 if p not in keep else base + 1 if p in hi else base
            L.put(p[0], p[1], ramp[clamp(t, len(ramp))])


def cloud(L, puffs, bottom, ramp):
    """뭉게구름: puffs = [(cx, cy, r)], 아랫면은 bottom 줄에서 평평. ramp = [그늘, 몸, 빛].
    덩어리마다 왼쪽 위는 빛, 아래 2줄과 오른쪽 아래 가장자리는 그늘."""
    body = set()
    parts = []
    for (cx, cy, r) in puffs:
        part = {p for p in ell(cx, cy, r, r * 0.82) if p[1] <= bottom}
        parts.append((part, ell(cx - 0.28 * r, cy - 0.32 * r, 0.72 * r, 0.55 * r)))
        body |= part
    for part, hi in parts:
        for p in part:
            L.put(p[0], p[1], ramp[2] if p in hi else ramp[1])
    for (x, y) in body:
        if y >= bottom - 1 or ((x + 1) % TW, y + 1) not in body and (x, y + 1) not in body:
            L.put(x, y, ramp[0])
        elif (x, y + 2) not in body and ((x + 2) % TW, y) not in body:
            L.put(x, y, ramp[0])


def streak(L, x, y, length, thick, ramp, rng, lobes=2):
    """밤하늘의 가늘고 긴 구름 (층운): 납작한 타원 몸통 위에 완만한 혹 몇 개, 아랫면(y 줄)은 평평.
    작은 덩어리를 줄줄이 붙이면 윤곽이 오돌토돌한 애벌레처럼 보여서, 큰 타원 몇 개로 매끈한 계단 윤곽을 만든다.
    윗면 한 줄은 달빛 (밝음), 아랫면 한 줄은 그늘. ramp = [그늘, 몸, 빛]. x = 왼쪽 끝."""
    body = {p for p in ell(x + length / 2, y - thick * 0.45, length / 2, thick) if p[1] <= y}
    for i in range(lobes):
        f = (i + 0.5) / lobes
        lx = x + length * (0.22 + 0.5 * f) + rng.uniform(-0.05, 0.05) * length
        body |= {p for p in ell(lx, y - thick * 0.45, length * rng.uniform(0.14, 0.2), thick * rng.uniform(1.5, 1.9))
                 if p[1] <= y}
    top = {}
    for (px, py) in body:
        top[px] = min(py, top.get(px, py))
    for px, ty in list(top.items()):                          # 덩어리가 만나는 곳의 한 칸짜리 홈은 메워 윤곽을 매끈하게
        a, b = top.get((px - 1) % TW), top.get((px + 1) % TW)
        if a is not None and b is not None and ty > max(a, b):
            body |= {(px, yy) for yy in range(max(a, b), ty)}
    for (px, py) in body:
        if (px, py - 1) not in body:
            c = ramp[2]
        elif py == y or (px, py + 1) not in body:
            c = ramp[0]
        else:
            c = ramp[1]
        L.put(px, py, c)
    return body


def stars(L, n, y0, y1, colors, rng, gap=14):
    """별: 한 칸 점 (몇 개는 십자 모양으로 반짝). 빈 하늘에만."""
    for i, (x, y) in enumerate(scatter(rng, n, 0, TW, y0, y1, gap)):
        if L.get(x, y) is not None:
            continue
        c = colors[0] if i % 4 else colors[1]
        L.put(x, y, c)
        if i % 7 == 0:
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                if L.get(x + dx, y + dy) is None:
                    L.put(x + dx, y + dy, colors[0])


def rim_top(L, m, c, lit_only=True):
    """위가 비어 있는 칸(윗면)에 밝은 테두리. lit_only면 오른쪽으로 내려가는 비탈은 건너뜀."""
    for (x, y) in m:
        if (x, y - 1) in m:
            continue
        if lit_only and ((x + 1) % TW, y) not in m and ((x + 1) % TW, y + 1) in m:
            continue
        L.put(x, y, c)


def mountain(L, apex, left, right, lit, dark, rng, base=SKY_H, snow=None, ridge=0.35, rough=1.5):
    """뾰족한 산 하나: apex=(x, y), left/right = 땅(base)까지 가로 폭. 왼쪽 면은 lit, 오른쪽 면은 dark.
    가운데 능선은 꼭대기에서 오른쪽 아래로 비스듬히 내려간다. snow=(깊이, 밝은 눈, 어두운 눈)."""
    ax, ay = apex
    pts = [(ax - left, base)]
    n = 5
    for i in range(1, n):
        t = i / n
        pts.append((ax - left * (1 - t) + rng.uniform(-rough, rough), base - (base - ay) * t + rng.uniform(-rough, rough)))
    pts.append((ax, ay))
    for i in range(1, n):
        t = 1 - i / n
        pts.append((ax + right * (1 - t) + rng.uniform(-rough, rough), base - (base - ay) * t + rng.uniform(-rough, rough)))
    pts.append((ax + right, base))
    m = poly(pts)
    jit = []
    v = 0
    for y in range(SKY_H):                  # 능선 흔들림: 3~5줄마다 한 칸씩만 (잔 노이즈 없음)
        if y % 4 == 0:
            v = rng.choice((-1, 0, 0, 1))
        jit.append(v)
    for (x, y) in m:
        dx = (x - ax + TW // 2) % TW - TW // 2
        split = (y - ay) * ridge + jit[y]
        side_lit = dx < split
        c = lit if side_lit else dark
        if snow and y < ay + snow[0] + jit[(x * 7) % SKY_H] * 2:
            c = snow[1] if side_lit else snow[2]
        L.put(x, y, c)
    return m


# ---------------------------------------------------------------- 나무·덤불
def lobe(L, cx, cy, rx, ry, ramp, base, band=2.2, h=SKY_H, dark=True):
    """잎 덩어리 하나: 왼쪽 위 가장자리 띠(band칸)는 한 단계 밝게, 오른쪽 아래 띠는 한 단계 어둡게 (dark=False면 생략)."""
    body = ell(cx, cy, rx, ry, h)
    lit = body - ell(cx + band, cy + band * 1.15, rx, ry, h)
    drk = body - ell(cx - band * 0.9, cy - band, rx, ry, h) if dark else set()
    for p in body:
        t = base + 1 if p in lit and p not in drk else base - 1 if p in drk else base
        L.put(p[0], p[1], ramp[clamp(t, len(ramp))])
    return body


CANOPY = [  # (x/rx, y/ry, r/ry, 밝기 차) 아래 줄 → 위 줄 순서로 겹쳐 찍음
    (-0.66, 0.42, 0.40, -1), (-0.16, 0.52, 0.40, -1), (0.36, 0.46, 0.42, -1), (0.80, 0.26, 0.34, -1),
    (-0.84, 0.02, 0.36, 0), (-0.38, 0.06, 0.50, 0), (0.24, 0.02, 0.50, 0), (0.74, -0.08, 0.38, 0),
    (-0.50, -0.42, 0.42, 0), (0.08, -0.52, 0.46, 0), (0.58, -0.40, 0.32, 0), (-0.14, -0.80, 0.26, 0),
]


def canopy(L, cx, cy, rx, ry, leaf, rng, base=2, shape=CANOPY, after_back=None):
    """나무 잎: 큰 덩어리를 아래 줄(그늘) → 가운데 줄 → 윗줄 순서로 겹쳐 찍는다.
    위 덩어리의 오른쪽 아래 어두운 띠가 아래 덩어리 위에 얹혀 잎 뭉치가 나뉘어 보인다.
    after_back: 아래 줄을 찍은 뒤 부를 함수 (가지가 잎 사이로 들어가 보이게)."""
    body = set()
    for i, (fx, fy, fr, db) in enumerate(shape):
        if i == 4 and after_back:
            after_back()
        bx = cx + fx * rx + rng.uniform(-1.2, 1.2)
        by = cy + fy * ry + rng.uniform(-1.2, 1.2)
        r = ry * fr * rng.uniform(0.94, 1.06)
        body |= lobe(L, bx, by, r * 1.12, r, leaf, base + db, band=max(1.6, r * 0.22))
    return body


def round_tree(L, x, top, rx, ry, leaf, bark, rng, ground=SKY_H - 1, trunk_w=6):
    """둥근 활엽수: 밑동이 퍼진 굵은 줄기 → 잎 아래에서 두 갈래 가지 → 잎 덩어리."""
    cy = top + ry
    tw = trunk_w
    fy = cy + ry * 0.62                     # 갈라지는 높이 (잎 아래 줄 사이)
    trunk = poly([(x - tw / 2 + 0.5, fy), (x + tw / 2 - 0.5, fy), (x + tw / 2, ground - 5), (x + tw / 2 + 4, ground + 1),
                  (x - tw / 2 - 4, ground + 1), (x - tw / 2, ground - 5)])
    cyl(L, trunk, bark, base=1, lit_w=1, dark_w=2)
    for (dx, y0, n) in ((-0.15, 0.25, 4), (0.2, 0.5, 3), (-0.05, 0.72, 3)):   # 나무껍질 결 (짧은 세로 줄)
        gx = int(round(x + dx * tw))
        gy = int(fy + (ground - fy) * y0)
        for y in range(gy, gy + n):
            if has(trunk, gx - 1, y) and has(trunk, gx + 1, y):
                L.put(gx, y, bark[0])

    def branches():
        fork = union(seg(x - tw * 0.2, fy + 2, x - rx * 0.42, cy + ry * 0.12, tw * 0.26),
                     seg(x + tw * 0.2, fy + 2, x + rx * 0.36, cy + ry * 0.08, tw * 0.24))
        cyl(L, fork, bark, base=1, lit_w=1, dark_w=1)
    canopy(L, x, cy, rx, ry, leaf, rng, after_back=branches)


WILLOW_CROWN = [
    (-0.62, 0.30, 0.46, -1), (0.0, 0.38, 0.48, -1), (0.60, 0.30, 0.44, -1),
    (0.0, -0.05, 0.5, 0), (-0.40, -0.12, 0.56, 0), (0.30, -0.16, 0.56, 0), (-0.05, -0.55, 0.42, 0),
]


def willow(L, x, top, rx, ry, leaf, bark, rng, ground=SKY_H - 1):
    """수양버들: 줄기 + 둥근 잎 지붕 + 지붕 밑에서 늘어진 잎 가닥 (가운데는 짧아 줄기가 보이고 바깥은 땅 가까이)."""
    cr = ry * 0.36
    cy = top + cr
    trunk = poly([(x - 3, cy + 4), (x + 3, cy + 4), (x + 4.5, ground - 5), (x + 8, ground + 1), (x - 6.5, ground + 1),
                  (x - 3.5, ground - 5)])
    cyl(L, trunk, bark, base=1)
    sx = int(x - rx * 0.86)
    k = 0
    while sx <= x + rx * 0.86:
        w = 2 if rng.random() < 0.7 else 3
        t = (sx + w / 2 - x) / rx
        at = min(1.0, abs(t))
        if at < 0.13:
            sx += w
            continue
        y0 = int(cy + cr * (0.05 + 0.9 * at * at))            # 바깥 가닥일수록 지붕 옆면 아래에서 시작
        y1 = int(min(ground - 5, ground - 14 - 32 * (1 - at) ** 1.5 + rng.uniform(-4, 4)))
        tone = (3 if t < -0.45 else 2 if t < 0.35 else 1) - (k % 2)
        flare = (1 if t > 0 else -1) * max(0.0, at - 0.45) * 0.16  # 아래로 갈수록 바깥으로 살짝 퍼짐
        for i, xx in enumerate(range(sx, sx + w)):
            end = y1 - (2 if i == w - 1 else 0) - (1 if i == 0 else 0)
            for yy in range(y0, end + 1):
                dx = int(round((yy - y0) * flare))
                L.put(xx + dx, yy, leaf[clamp(tone if yy < end else tone - 1, len(leaf))])
        sx += w
        k += 1
    canopy(L, x, cy, rx * 1.1, cr, leaf, rng, shape=WILLOW_CROWN)


def bush(L, x, ground, w, h, leaf, rng, base=2):
    """땅에 붙은 덤불: 뒤 줄(어둡게) → 앞 줄 잎 덩어리, 아래는 땅선에서 평평."""
    n = max(2, int(round(w / (h * 1.1))))
    body = set()
    for row, (fy, fr, db) in enumerate(((0.75, 0.62, 0), (0.42, 0.55, 0))):
        k = n if row == 0 else max(1, n - 1)
        for i in range(k):
            t = (i + 0.5) / k
            r = h * fr * (0.8 + 0.4 * math.sin(math.pi * t)) * rng.uniform(0.9, 1.1)
            bx = x - w / 2 + w * t + rng.uniform(-1, 1)
            by = ground - h * fy + h * 0.5 - r * 0.2
            body |= lobe(L, bx, by, r * 1.15, r, leaf, base + db, band=max(1.4, r * 0.25))
    return body


def facet(L, pts, ramp, base=2, band=2.6, light=(-0.6, -0.8), top_boost=True):
    """각진 덩어리 (바위·기둥·수정): 다각형 가장자리 band칸 안쪽을 그 변이 향한 방향으로 칠한다.
    위·왼쪽을 향한 변은 밝게, 오른쪽·아래를 향한 변은 어둡게, 가운데는 base."""
    m = poly(pts, L.h)
    n = len(pts)
    cx = sum(p[0] for p in pts) / n
    cy = sum(p[1] for p in pts) / n
    edges = []
    for i in range(n):
        (x1, y1), (x2, y2) = pts[i], pts[(i + 1) % n]
        dx, dy = x2 - x1, y2 - y1
        ln = math.hypot(dx, dy) or 1
        nx, ny = dy / ln, -dx / ln
        mx, my = (x1 + x2) / 2, (y1 + y2) / 2
        if (mx + nx - cx) ** 2 + (my + ny - cy) ** 2 < (mx - nx - cx) ** 2 + (my - ny - cy) ** 2:
            nx, ny = -nx, -ny
        edges.append((x1, y1, dx, dy, ln * ln, nx * light[0] + ny * light[1]))
    for (xw, y) in m:
        x = xw + TW * round((cx - xw) / TW)
        px, py = x + 0.5, y + 0.5
        best, lit = 1e9, 0.0
        for (x1, y1, dx, dy, l2, li) in edges:
            t = max(0.0, min(1.0, ((px - x1) * dx + (py - y1) * dy) / l2))
            d = (px - x1 - t * dx) ** 2 + (py - y1 - t * dy) ** 2
            if d < best:
                best, lit = d, li
        t = base
        if best <= band * band:
            if lit > 0.75 and top_boost:
                t = base + 2 if best <= 1.2 else base + 1
            elif lit > 0.3:
                t = base + 1
            elif lit < -0.35:
                t = base - 1
        L.put(xw, y, ramp[clamp(t, len(ramp))])
    return m


def shadow_side(L, m, cx, ramp, split=0.64, keep=(), rng=None):
    """덩어리의 오른쪽 그늘 면: 줄마다 덩어리 폭의 split 지점(명암 경계선, 3줄마다 한 칸씩만 흔들림)보다
    오른쪽 칸을 ramp[1]로. keep 색(윗면 빛 같은 것)은 그대로 둔다. 빛은 왼쪽 위라 왼쪽 앞면·오른쪽 옆면이 나뉘어 보인다."""
    rows = {}
    for (x, y) in m:
        ux = x + TW * round((cx - x) / TW)
        lo, hi = rows.get(y, (ux, ux))
        rows[y] = (min(lo, ux), max(hi, ux))
    jit, v = {}, 0
    for y in sorted(rows):
        if rng and y % 3 == 0:
            v = rng.choice((-1, 0, 0, 1))
        jit[y] = v
    for (x, y) in m:
        ux = x + TW * round((cx - x) / TW)
        lo, hi = rows[y]
        if hi - lo >= 4 and ux > lo + (hi - lo) * split + jit[y] and L.get(x, y) not in keep:
            L.put(x, y, ramp[1])


def rock_pts(x, ground, w, h, rng, n=9, flat=0.0, jag=0.1):
    """둥근 바위 윤곽 (아래는 땅선에서 평평): 왼쪽 → 위 → 오른쪽으로 n개 꼭짓점."""
    pts = [(x - w / 2, ground + 1)]
    for i in range(n + 1):
        a = math.pi + math.pi * i / n
        rr = 1 + rng.uniform(-jag, jag)
        yy = ground + 1 + math.sin(a) * h * rr
        if flat:
            yy = max(yy, ground + 1 - h * (1 - flat)) if abs(math.cos(a)) < 0.5 else yy
        pts.append((x + math.cos(a) * w / 2 * rr, yy))
    pts.append((x + w / 2, ground + 1))
    return pts


def spike(L, x, base_y, w, h, ramp, rng, up=True, bend=0.0, base=2):
    """종유석(아래로)·석순(위로): 옆면이 살짝 굽은 뾰족한 뿔."""
    s = -1 if up else 1
    tip = (x + bend * h, base_y + s * h)
    pts = [(x - w / 2, base_y - s)]
    for t in (0.3, 0.6, 0.85):
        pts.append((x - w / 2 * (1 - t) ** 0.8 + bend * h * t * t + rng.uniform(-0.6, 0.6), base_y + s * h * t))
    pts.append(tip)
    for t in (0.85, 0.6, 0.3):
        pts.append((x + w / 2 * (1 - t) ** 0.8 + bend * h * t * t + rng.uniform(-0.6, 0.6), base_y + s * h * t))
    pts.append((x + w / 2, base_y - s))
    return facet(L, pts, ramp, base=base, band=2.2)


def crystal(L, x, base_y, h, w, ramp, lean=0.0):
    """빛나는 수정 하나: 뾰족한 육각 기둥. ramp = [어두운 면, 몸, 밝은 면, 빛 줄]."""
    tx = x + lean * h
    pts = [(x - w / 2, base_y), (x - w / 2 + lean * h * 0.75, base_y - h * 0.75), (tx, base_y - h),
           (x + w / 2 + lean * h * 0.75, base_y - h * 0.75), (x + w / 2, base_y)]
    m = poly(pts, L.h)
    for (px, py) in m:
        ux = px + TW * round((x - px) / TW)
        mid_x = x + lean * (base_y - py)
        c = ramp[2] if ux < mid_x - 0.5 else ramp[1] if ux < mid_x + w * 0.2 else ramp[0]
        L.put(px, py, c)
    for k in range(int(h * 0.6)):                       # 빛 받는 모서리 한 줄
        yy = base_y - 2 - k
        L.put(int(round(x - w / 2 + 1 + lean * (base_y - yy))), yy, ramp[3])
    return m


def halo(L, cx, cy, rings, h=SKY_H, only_empty=True):
    """계단식 빛 번짐: rings = [(rx, ry, 색)] 바깥 → 안. 빈 칸(하늘)에만 칠한다."""
    for (rx, ry, c) in rings:
        for (x, y) in ell(cx, cy, rx, ry, h):
            if not only_empty or L.get(x, y) is None or L.get(x, y) in [r[2] for r in rings]:
                L.put(x, y, c)


def mushroom(L, x, ground, h, cap_w, cap_h, stem, cap, spot, rng, lean=0.0, gill=None):
    """버섯: 살짝 굽은 줄기 + 반구 갓 (갓 밑 주름 줄) + 빛나는 점. stem/cap = 명암 단계, spot = [점, 점 빛]."""
    top = ground - h
    sw = max(2, cap_w * 0.2)
    tx = x + lean * h
    sm = poly([(x - sw / 2 - 2, ground + 1), (x - sw / 2 - 0.5, ground - 2), (tx - sw / 2 + 0.5, top + 2),
               (tx + sw / 2 - 0.5, top + 2), (x + sw / 2 + 0.5, ground - 2), (x + sw / 2 + 2, ground + 1)])
    cyl(L, sm, stem, base=2, lit_w=1, dark_w=1)
    cx = x + lean * h
    capm = {p for p in ell(cx, top + 1, cap_w / 2, cap_h) if p[1] <= top + 1}
    capm |= ell(cx, top + 1, cap_w / 2, 1.6)
    for (px, py) in capm:
        ux = px + TW * round((cx - px) / TW)
        t = 2
        if (px, py - 1) not in capm or ux < cx - cap_w * 0.3 and ((px - 1) % TW, py) not in capm:
            t = 3
        elif ux > cx + cap_w * 0.22 or py >= top:
            t = 1
        L.put(px, py, cap[clamp(t, len(cap))])
    for xx in range(int(cx - cap_w / 2) + 1, int(cx + cap_w / 2)):   # 갓 밑 주름
        if has(capm, xx, top + 1):
            L.put(xx, top + 2, gill or cap[0])
    for _ in range(max(2, int(cap_w / 6))):
        a = rng.uniform(math.pi * 1.1, math.pi * 1.9)
        d = rng.uniform(0.35, 0.75)
        sx, sy = int(round(cx + math.cos(a) * cap_w / 2 * d)), int(round(top + 1 + math.sin(a) * cap_h * d))
        if has(capm, sx, sy) and has(capm, sx + 1, sy + 1):
            L.put(sx, sy, spot[1])
            L.put(sx + 1, sy, spot[0])
            L.put(sx, sy + 1, spot[0])
            if cap_w > 24:
                L.put(sx + 1, sy + 1, spot[0])
    return capm


def thatch(L, pts, straw, rng, rows=7):
    """짚 지붕: 다각형을 짚 색으로 칠하고 rows줄마다 아랫단을 들쭉날쭉한 어두운 줄로 (겹쳐 얹은 짚단).
    왼쪽 1/3은 한 단계 밝게, 오른쪽 1/4은 한 단계 어둡게. straw = 명암 5단계."""
    m = poly(pts)
    xs = [p[0] for p in pts]
    x0, x1 = min(xs), max(xs)
    ys = [p[1] for p in pts]
    top = min(ys)
    jag = [rng.choice((0, 0, 1, 1, 2)) for _ in range(TW)]
    for (px, py) in m:
        ux = px + TW * round(((x0 + x1) / 2 - px) / TW)
        f = (ux - x0) / max(1, x1 - x0)
        t = 3 if f < 0.33 else 1 if f > 0.76 else 2
        r = (py - top) % rows
        if r >= rows - 1 - jag[px]:
            t -= 1
        L.put(px, py, straw[clamp(t, len(straw))])
    for (px, py) in m:                                  # 맨 아랫단 늘어진 짚
        if (px, py + 1) not in m:
            for k in range(1, 1 + jag[(px * 3) % TW]):
                L.put(px, py + k, straw[1])
    return m


def planks(L, x0, y0, x1, y1, wood, plank=4, door=None):
    """나무 판자 벽: 판자마다 세로 줄, 왼쪽 판자 밝게·오른쪽 판자 어둡게. door = (x0, y0, x1) 아치 문."""
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            f = (x - x0) / max(1, x1 - x0)
            t = 3 if f < 0.18 else 1 if f > 0.8 else 2
            if (x - x0) % plank == plank - 1:
                t = 0 if t == 1 else 1
            L.put(x, y, wood[clamp(t, len(wood))])
    if door:
        dx0, dy0, dx1 = door
        m = box(dx0, dy0 + 2, dx1, y1)
        m |= ell((dx0 + dx1) / 2 + 0.5, dy0 + 3, (dx1 - dx0 + 1) / 2, 3)
        m = {p for p in m if p[1] <= y1}
        L.fill(m, wood[0])
        for (px, py) in m:
            if ((px - 1) % TW, py) not in m or (px, py - 1) not in m:
                L.put(px, py, wood[4] if len(wood) > 4 else wood[3])


def smoke(L, x, y, n, ramp, rng, drift=0.35, r0=3.0, grow=0.45, gap=7):
    """굴뚝·모닥불 연기: 아래 → 위로 커지며 옆으로 흐르는 덩어리 기둥. 위(오래된 연기)부터 찍어
    아래 덩어리가 앞에 오게 하고, 덩어리마다 왼쪽 위 띠는 밝게·오른쪽 아래 띠는 어둡게."""
    puffs = []
    cy, rise = float(y), 0.0
    for i in range(n):
        r = r0 + grow * i * rng.uniform(0.85, 1.15)
        if i:
            step = r * 1.05 * gap / 7.0                     # 덩어리 사이를 반지름만큼만 띄워 서로 많이 겹치게
            cy -= step
            rise += step
        cx = x + drift * rise * (0.5 + rise / (rise + 40.0)) + math.sin(i * 1.9) * r * 0.25
        puffs.append((cx, cy, r))
        if i > 0 and rng.random() < 0.75:                 # 옆으로 붙은 작은 덩어리 (기둥이 구슬처럼 보이지 않게)
            side = rng.choice((-1, 1))
            puffs.append((cx + side * r * rng.uniform(0.7, 0.95), cy + r * rng.uniform(0.1, 0.45), r * rng.uniform(0.5, 0.7)))
    body = set()
    for (cx, cy, r) in sorted(puffs, key=lambda p: p[1]):
        body |= lobe(L, cx, cy, r * 1.12, r, ramp, 1, band=max(1.2, r * 0.28), dark=False)
    for (px, py) in body:                                 # 기둥 전체의 오른쪽 아래 가장자리만 한 단계 어둡게
        if ((px + 1) % TW, py) not in body or (px, py + 1) not in body:
            if L.get(px, py) == ramp[1]:
                L.put(px, py, ramp[0])


def dead_tree(L, x, ground, h, ramp, rng, lean=0.0, r0=3.2, depth=4, spread=0.55):
    """마른 나무: 굽은 줄기에서 두 갈래씩 갈라지는 가지 (잎 없음). ramp = [어두움, 몸, 밝음]."""
    parts = []

    def branch(x0, y0, ang, length, r, d):
        x1 = x0 + math.cos(ang) * length
        y1 = y0 - math.sin(ang) * length
        parts.append(seg(x0, y0, x1, y1, r))
        if d <= 0:
            return
        k = 2 if d > 1 or rng.random() < 0.6 else 1
        for i in range(k):
            da = (-spread if i == 0 else spread * 0.8) + rng.uniform(-0.25, 0.25)
            branch(x1, y1, ang + da, length * rng.uniform(0.58, 0.74), max(0.5, r * 0.62), d - 1)

    trunk_top = (x + lean * h * 0.5, ground - h * 0.42)
    parts.append(poly([(x - r0 - 2.5, ground + 1), (x + r0 + 2.5, ground + 1), (x + r0, ground - 4),
                       (trunk_top[0] + r0 * 0.7, trunk_top[1]), (trunk_top[0] - r0 * 0.7, trunk_top[1]),
                       (x - r0, ground - 4)]))
    branch(trunk_top[0], trunk_top[1] + 2, math.pi / 2 + 0.5 + rng.uniform(-0.1, 0.1), h * 0.36, r0 * 0.6, depth - 1)
    branch(trunk_top[0], trunk_top[1] + 1, math.pi / 2 - 0.45 + rng.uniform(-0.1, 0.1), h * 0.4, r0 * 0.62, depth - 1)
    branch(trunk_top[0], trunk_top[1] + 4, math.pi / 2 + lean * 0.4, h * 0.3, r0 * 0.55, depth - 2)
    m = union(*parts)
    cyl(L, m, ramp, base=1, lit_w=1, dark_w=1)
    return m


def pine(L, x, ground, h, w, ramp, trunk, rng, tiers=4):
    """침엽수: 짧은 줄기 + 아래에서 위로 좁아지는 가지 층 (층 끝이 살짝 처짐). 왼쪽은 밝게, 오른쪽·층 아랫단은 어둡게.
    ramp = [가장 어두움, 어두움, 몸, 밝음]."""
    th = max(3, int(h * 0.14))
    cyl(L, box(x - 1, ground - th, x + 1, ground), trunk, base=1, lit_w=1, dark_w=1)
    top = ground - h
    body = set()
    for i in range(tiers):
        f0 = i / tiers
        yb = ground - th - (h - th) * f0 * 0.92
        yt = top + (h - th) * 0.04 * i if i == tiers - 1 else ground - th - (h - th) * (f0 + 1.45 / tiers)
        yt = max(top, yt)
        half = w / 2 * (1 - f0 * 0.78)
        pts = [(x - half, yb + 1.5), (x - half * 0.55, yb - 0.5), (x, yt), (x + half * 0.55, yb - 0.5), (x + half, yb + 1.5),
               (x + half * 0.3, yb), (x - half * 0.3, yb)]
        m = poly(pts)
        for (px, py) in m:
            ux = px + TW * round((x - px) / TW)
            t = 3 if ux < x - half * 0.25 else 2 if ux <= x + 0.5 else 1
            if (px, py + 1) not in m or (px, py + 2) not in m and py > yb - 2:
                t -= 1
            L.put(px, py, ramp[clamp(t, len(ramp))])
        body |= m
    return body


def basalt(L, x0, ground, w, h, ramp, rng):
    """육각 현무암 기둥 하나 (옆에서 봄): 위에서 내려다본 납작한 육각 윗면 + 앞의 세 면
    (왼쪽 면 밝게 · 가운데 면 · 오른쪽 면 어둡게), 가끔 가로로 갈라진 금. ramp = [가장 어두움, 어두움, 몸, 밝음, 윗면]."""
    x1 = x0 + w - 1
    top = ground - h
    a, b = x0 + max(2, w // 4), x1 - max(2, w // 4)
    for xx in range(x0, x1 + 1):                         # 윗면 (납작한 육각형: 위 두 줄은 양 끝이 깎임)
        for k in range(3):
            if (k == 0 and (xx < a or xx > b)) or (k == 1 and xx in (x0, x1)):
                continue
            L.put(xx, top + k, ramp[4] if xx < b - 1 or k == 0 else ramp[3])
    cracks = {top + rng.randint(8, 20)} | ({top + rng.randint(26, 40)} if h > 46 else set())
    for yy in range(top + 3, ground + 1):
        for xx in range(x0, x1 + 1):
            t = 3 if xx < a else 2 if xx < b else 1
            if xx == a:
                t = 2
            elif xx == b:
                t = 0
            if yy in cracks and xx not in (a, b):
                t = max(0, t - 2)
            L.put(xx, yy, ramp[t])
    for xx in range(x0, x1 + 1):                         # 윗면 바로 밑 그늘 한 줄
        if a <= xx < b:
            L.put(xx, top + 3, ramp[1])
    return box(x0, top, x1, ground)


def basalt_cluster(L, x, ground, cols, ramp, rng):
    """현무암 기둥 무리: cols = [(폭, 높이)] 왼쪽부터 빈틈 없이 붙여 세운다 (낮은 기둥이 앞)."""
    xs = []
    cx = x
    for (w, h) in cols:
        xs.append((cx, w, h))
        cx += w - 1
    for (x0, w, h) in sorted(xs, key=lambda c: -c[2]):
        basalt(L, x0, ground, w, h, ramp, rng)


def reeds(L, x, ground, n, h, ramp, head, rng, spread=None):
    """갈대·부들: 1칸 잎줄기 n개 (왼쪽으로 기운 잎은 밝게), 몇 개는 끝에 갈색 이삭. head = [어두움, 밝음]."""
    spread = spread or n * 1.3
    for i in range(n):
        bx = int(round(x - spread / 2 + spread * (i + rng.random()) / n))
        bh = int(h * rng.uniform(0.45, 1.0))
        lean = rng.uniform(-0.3, 0.3)
        tx = int(round(bx + lean * bh))
        pts = line(bx, ground, tx, ground - bh)
        c = ramp[2] if lean < -0.05 else ramp[1] if lean < 0.12 else ramp[0]
        for (px, py) in pts:
            L.put(px, py, c)
        if bh > h * 0.6:
            L.put(bx + (1 if lean >= 0 else -1), ground, c)
            L.put(bx + (1 if lean >= 0 else -1), ground - 1, c)
        if rng.random() < 0.38 and bh > h * 0.55:
            hy = ground - bh + 3
            hx = int(round(bx + lean * (bh - 3)))
            for yy in range(hy, hy + 5):
                L.put(hx, yy, head[1])
                L.put(hx + 1, yy, head[0])
            L.put(hx, hy - 1, head[1])
            L.put(hx, hy - 2, c)


# ---------------------------------------------------------------- 땅 공통
def ground_lip(G, ramp, h, rng, shadow, teeth=(1, 3), tooth_w=(2, 5)):
    """걷는 가장자리: 맨 윗줄 밝게, 아래로 h줄, 아랫단에 늘어진 풀·돌 끝 (톱니) + 그 밑 그림자 1줄.
    ramp = [톱니(어두움), 몸, 빛]."""
    for x in range(TW):
        G.put(x, 0, ramp[2])
        for y in range(1, h):
            G.put(x, y, ramp[1])
        G.put(x, h, shadow)
    x = 0
    widths = []
    while x < TW:
        w = rng.randint(*tooth_w)
        if TW - x - w < tooth_w[0]:
            w = TW - x
        widths.append((x, w))
        x += w
    for (x0, w) in widths:
        d = rng.randint(*teeth)
        for i in range(w):
            depth = d if 0 < i < w - 1 or w <= 2 else max(0, d - 1)
            for y in range(h, h + depth):
                G.put(x0 + i, y, ramp[0])
            G.put(x0 + i, h + depth, shadow)


def turf_rows(G, colors, bounds, rng, blade=None, amp=1.2):
    """원근 줄 (풀밭·흙): bounds = 줄이 바뀌는 y (아래로 갈수록 두꺼움), colors를 차례로 되풀이.
    경계는 완만한 물결(amp)이고, blade 색이 있으면 경계마다 풀잎(1~2칸)이 드문드문 위 줄로 솟는다."""
    rows = [(bounds[i], bounds[i + 1] if i + 1 < len(bounds) else GROUND_H) for i in range(len(bounds))]
    for i, (y0, y1) in enumerate(rows):
        c = colors[i % len(colors)]
        w = wave(rng, [(3, amp * 0.6), (5, amp * 0.4)]) if i else [0] * TW
        for x in range(TW):
            for y in range(y0 + int(round(w[x])), GROUND_H):
                G.put(x, y, c)
        if blade and i:
            x = rng.randrange(6)
            while x < TW:
                yb = y0 + int(round(w[x % TW]))
                hgt = 1 + (rng.random() < 0.45) + (y0 > 34 and rng.random() < 0.3)
                for dy in range(1, hgt + 1):
                    G.put(x, yb - dy, c)
                G.put(x, yb - hgt, blade) if hgt > 1 else None
                x += rng.randint(3, 7)


TUFTS = [  # 풀포기 (dx, dy): 아래 줄이 뿌리, 위로 갈수록 잎 끝
    [(-2, 0), (-1, 0), (0, 0), (1, 0), (2, 0), (-2, -1), (0, -1), (1, -1), (-3, -2), (0, -2), (2, -2)],
    [(-1, 0), (0, 0), (1, 0), (-1, -1), (1, -1), (-2, -2), (1, -2)],
    [(-2, 0), (-1, 0), (0, 0), (1, 0), (-1, -1), (0, -1), (1, -1), (-1, -2), (1, -2), (2, -3)],
]


def tuft(L, x, y, c, tip, rng, big=False):
    """풀포기 하나: 잎 끝 한두 칸만 밝은 색."""
    pts = TUFTS[rng.randrange(len(TUFTS))]
    top = min(dy for _, dy in pts)
    for (dx, dy) in pts:
        L.put(x + dx, y + dy, tip if dy == top else c)
    if big:
        L.put(x - 1, y + 1, c)
        L.put(x + 1, y + 1, c)


def embedded_stones(G, n, ramp, rng, y0=13, y1=58, gap=34):
    """땅에 반쯤 묻힌 큰 돌: 아래로 갈수록 크게 (원근). ramp = [그림자, 어두움, 몸, 밝음, (가장 밝음)]."""
    for (x, y) in scatter(rng, n, 0, TW, y0, y1, gap):
        big = (y - y0) / max(1, y1 - y0)
        w = 7 + big * 9 + rng.uniform(-1, 1)
        h = 3 + big * 3
        facet(G, rock_pts(x, y, w, h, rng, n=6, jag=0.2), ramp, base=2, band=1.2)
        for k in range(int(-w / 2), int(w / 2) + 1):          # 돌 밑 그림자 한 줄
            if G.get(x + k, y + 2) not in ramp[1:]:
                G.put(x + k, y + 2, ramp[0])


def pebble(L, x, y, w, h, ramp):
    """작은 돌: ramp = [그림자, 몸, 빛]."""
    m = ell(x, y, w / 2, h / 2, L.h)
    for (px, py) in m:
        c = ramp[1]
        if (px, py - 1) not in m or ((px - 1) % TW, py) not in m:
            c = ramp[2]
        if (px, py + 1) not in m or ((px + 1) % TW, py) not in m and (px, py - 1) in m:
            c = ramp[0]
        L.put(px, py, c)


# ---------------------------------------------------------------- 챕터 1 초원
def ch01(C):
    rng = random.Random(1)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 뭉게구름 · 먼 푸른 산 · 낮은 언덕과 언덕 위 숲
    CLOUD = [(186, 222, 246), (224, 241, 252), (248, 252, 255)]
    cloud(far, [(28, 74, 8), (40, 67, 12), (55, 62, 14), (70, 67, 11), (83, 73, 7)], 78, CLOUD)
    cloud(far, [(158, 45, 6), (168, 40, 9), (180, 42, 7), (190, 46, 5)], 49, CLOUD)
    cloud(far, [(224, 96, 4), (231, 92, 6), (239, 95, 4)], 98, CLOUD)
    MTN_L, MTN_D = (146, 200, 236), (128, 184, 226)
    for apex, l, r in (((34, 134), 70, 56), ((118, 150), 52, 60), ((186, 128), 66, 72), ((246, 152), 40, 44)):
        mountain(far, apex, l, r, MTN_L, MTN_D, rng, base=200, rough=0.8)
    HILL = [(98, 164, 146), (112, 178, 152), (136, 196, 164)]
    ys = [186 + v for v in wave(rng, [(1, 5), (2, 4), (3, 2.5), (5, 1.2)])]
    hill = below(ys)
    far.fill(hill, HILL[1])
    rim_top(far, hill, HILL[2])
    for (x, _) in scatter(rng, 16, 0, TW, 0, 1, 11):
        y = int(round(ys[x]))
        balls(far, [(x - 3, y + 1, 3.4, 1), (x + 3, y + 1, 3.6, 1), (x, y - 2, 3.4, 1)], HILL)
    # 중경: 풀밭 둔덕 · 덤불 · 둥근 나무 2그루 · 꽃 (캐릭터보다 흐리고 푸른 초록)
    LEAF = [(40, 98, 84), (56, 124, 92), (80, 150, 100), (112, 176, 112), (150, 200, 132)]
    BARK = [(64, 50, 54), (92, 68, 60), (122, 92, 70), (150, 118, 84)]
    FLOWER = [(226, 228, 210), (240, 206, 100), (228, 148, 162)]
    ys = [205 + v for v in wave(rng, [(1, 4), (2, 3), (3, 2)])]
    meadow = below(ys)
    mid.fill(meadow, LEAF[2])
    rim_top(mid, meadow, LEAF[3])
    round_tree(mid, 62, 102, 42, 34, LEAF, BARK, rng, trunk_w=12)
    round_tree(mid, 196, 146, 26, 21, LEAF, BARK, rng, trunk_w=8)
    for (x, w, h) in ((4, 34, 14), (118, 22, 9), (152, 38, 15), (238, 26, 11)):
        bush(mid, x, SKY_H - 1, w, h, LEAF, rng)
    for (x, y) in scatter(rng, 9, 0, TW, 0, 1, 18):
        yy = int(round(ys[x])) + 3 + rng.randint(0, 6)
        if has(meadow, x, yy) and mid.get(x, yy) == LEAF[2]:
            mid.put(x, yy, FLOWER[rng.randint(0, 2)])
    # 땅: 밝은 풀 가장자리 · 원근 풀밭 줄 · 풀포기 · 꽃 · 돌
    soil, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, soil)
    LIP = [(80, 160, 60), C["grass"], (150, 216, 98)]
    SHADOW = (40, 98, 44)
    turf_rows(G, [soil, alt], [5, 12, 21, 32, 46], rng, blade=LIP[0])
    ground_lip(G, LIP, 4, rng, SHADOW)
    for (x, y) in scatter(rng, 16, 0, TW, 10, 60, 16):
        tuft(G, x, y, LIP[0], LIP[1], rng, big=y > 36)
    STONE = [SHADOW, (118, 122, 104), (164, 166, 140)]
    for (x, y) in scatter(rng, 7, 0, TW, 14, 58, 30):
        c = FLOWER[rng.randint(0, 2)]
        for (dx, dy) in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            G.put(x + dx, y + dy, c)
        G.put(x, y, FLOWER[1] if c != FLOWER[1] else FLOWER[0])
    for (x, y) in scatter(rng, 5, 0, TW, 16, 60, 40):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, STONE)
    return far, mid, G


# ---------------------------------------------------------------- 챕터 2 호숫가
def ch02(C):
    rng = random.Random(2)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 납작한 구름 · 먼 푸른 산 · 건너편 기슭 숲 · 호수 (기슭 그림자 + 반짝이는 물결)
    CLOUD = [(194, 230, 245), (230, 246, 251), (250, 254, 255)]
    cloud(far, [(20, 60, 6), (31, 55, 9), (44, 57, 8), (56, 59, 6)], 62, CLOUD)
    cloud(far, [(132, 86, 5), (141, 82, 7), (152, 81, 8), (163, 84, 6), (171, 87, 4)], 89, CLOUD)
    cloud(far, [(214, 40, 6), (224, 36, 8), (235, 39, 6)], 43, CLOUD)
    MTN_L, MTN_D = (166, 212, 233), (148, 198, 225)
    for apex, l, r in (((20, 150), 60, 52), ((92, 160), 46, 50), ((150, 140), 64, 70), ((222, 158), 44, 40)):
        mountain(far, apex, l, r, MTN_L, MTN_D, rng, base=192, rough=0.6)
    LAKE = 190
    SHORE = [(104, 160, 158), (120, 176, 168), (140, 192, 178)]
    W = [(136, 198, 222), (160, 216, 236), (204, 234, 244)]   # 물결 반짝임은 흰색보다 한 단계 낮게
    ys = [LAKE - 6 + v for v in wave(rng, [(2, 1.5), (3, 1.2), (5, 0.8)])]
    land = below(ys)
    far.fill(land, SHORE[1])
    for (x, _) in scatter(rng, 26, 0, TW, 0, 1, 8):
        y = int(round(ys[x]))
        balls(far, [(x - 2, y - 1, 2.8 + rng.random(), 1), (x + 2, y - 2, 3.0 + rng.random(), 1),
                    (x, y - 4, 2.6, 1)], SHORE)
    for y in range(LAKE, SKY_H):
        for x in range(TW):
            far.put(x, y, W[1])
    refl = [LAKE + 2 + int(round(v)) for v in wave(rng, [(2, 1.0), (5, 0.8)])]
    for x in range(TW):                                  # 건너편 숲 그림자 (물에 비친 띠, 가로로 끊김)
        for y in range(LAKE, refl[x]):
            far.put(x, y, W[0])
    for (x, y) in scatter(rng, 18, 0, TW, LAKE + 4, LAKE + 9, 10):
        for k in range(rng.randint(3, 7)):
            far.put(x + k, y, W[0])
    for (x, y) in scatter(rng, 30, 0, TW, LAKE + 4, SKY_H - 2, 10):
        n = 2 + (y - LAKE) // 7 + rng.randint(0, 2)
        c = W[2]
        for k in range(n):
            far.put(x + k, y, c)
    # 중경: 수양버들 · 이끼 낀 바위 · 갈대와 부들 · 작은 덤불
    LEAF = [(64, 106, 80), (90, 134, 88), (118, 162, 100), (150, 188, 118), (184, 210, 142)]
    BARK = [(70, 58, 58), (100, 80, 68), (132, 104, 80), (160, 128, 94)]
    ROCK = [(86, 96, 104), (112, 122, 128), (140, 148, 150), (170, 176, 174), (196, 200, 194)]
    willow(mid, 46, 106, 44, 64, LEAF, BARK, rng)
    for (x, w, h) in ((122, 30, 16), (144, 16, 9), (206, 20, 11)):
        m = facet(mid, rock_pts(x, SKY_H - 1, w, h, rng), ROCK, base=2)
        tops = {}
        for (px, py) in m:
            if py < tops.get(px, 999):
                tops[px] = py
        for px, py in tops.items():                       # 바위 윗면의 이끼
            if rng.random() < 0.75 and (px - x + w // 2) % TW < w * 0.7:
                mid.put(px, py, LEAF[3])
                if rng.random() < 0.5:
                    mid.put(px, py + 1, LEAF[2])
    reeds(mid, 98, SKY_H - 1, 10, 30, LEAF[1:4], BARK[1:3], rng)
    reeds(mid, 172, SKY_H - 1, 13, 34, LEAF[1:4], BARK[1:3], rng)
    reeds(mid, 236, SKY_H - 1, 8, 24, LEAF[1:4], BARK[1:3], rng)
    bush(mid, 214, SKY_H - 1, 18, 8, LEAF, rng)
    # 땅: 풀 가장자리 · 모래 (물결 자국) · 조개 · 조약돌 · 작은 물웅덩이
    sand, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, sand)
    LIP = [(104, 170, 96), C["grass"], (172, 222, 150)]
    SHADOW = (156, 132, 88)
    RIP = (216, 198, 146)
    turf_rows(G, [sand, alt], [5, 16, 30, 47], rng, amp=1.6)
    ground_lip(G, LIP, 4, rng, SHADOW, teeth=(1, 2))
    for (x, y) in scatter(rng, 20, 0, TW, 9, 62, 13):    # 모래 물결 자국: 가운데가 한 칸 오르는 긴 줄
        n = 7 + y // 6 + rng.randint(0, 4)
        for k in range(n):
            up = 1 if n // 3 <= k < 2 * n // 3 else 0
            G.put(x + k, y - up, RIP)
            if y > 24 and not up:
                G.put(x + k, y + 1, alt)
    for (x, y) in scatter(rng, 4, 0, TW, 22, 58, 50):
        m = ell(x, y, 6 + (y > 40) * 3, 1.6 + (y > 40), GROUND_H)
        G.fill(m, W[1])
        for (px, py) in m:
            if (px, py - 1) not in m:
                G.put(px, py, W[0])
        G.put(x - 2, y, W[2])
        G.put(x - 1, y, W[2])
    for (x, y) in scatter(rng, 6, 0, TW, 12, 60, 30):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, ROCK[0:3])
    for (x, y) in scatter(rng, 5, 0, TW, 12, 60, 36):
        for (dx, dy, c) in ((0, 0, (240, 222, 206)), (1, 0, (240, 222, 206)), (-1, 1, SHADOW), (0, 1, (214, 186, 170)),
                            (1, 1, (214, 186, 170)), (2, 1, SHADOW)):
            G.put(x + dx, y + dy, c)
    return far, mid, G


# ---------------------------------------------------------------- 챕터 3 동굴
def ch03(C):
    rng = random.Random(3)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 천장과 종유석 · 위아래가 이어진 먼 바위기둥 · 석순 · 희미한 수정
    FR = [(38, 32, 48), (48, 40, 60), (58, 49, 72), (70, 60, 86), (84, 72, 100)]
    FC = [(52, 86, 104), (64, 116, 128), (90, 152, 156), (120, 182, 178)]
    ceil = [6 + v for v in wave(rng, [(2, 2), (3, 1.5), (7, 1)])]
    far.fill({(x, y) for x in range(TW) for y in range(0, int(round(ceil[x])))}, FR[1])
    for (x, w, h) in ((8, 14, 36), (30, 9, 22), (48, 16, 52), (100, 11, 30), (122, 18, 44), (150, 8, 18),
                      (214, 15, 48), (236, 9, 26)):
        spike(far, x, int(ceil[x % TW]), w, h, FR, rng, up=False, bend=rng.uniform(-0.05, 0.05), base=1)
    for (x, wt, wm) in ((76, 34, 18), (178, 44, 24)):
        pts = []
        for y in range(0, SKY_H + 8, 8):
            t = y / SKY_H
            half = wm / 2 + (wt - wm) / 2 * (abs(t - 0.5) * 2) ** 1.6 + rng.uniform(-1.2, 1.2)
            pts.append((x - half, y))
        for y in range(SKY_H + 8, -1, -8):
            t = y / SKY_H
            half = wm / 2 + (wt - wm) / 2 * (abs(t - 0.5) * 2) ** 1.6 + rng.uniform(-1.2, 1.2)
            pts.append((x + half, y))
        facet(far, pts, FR, base=1, band=2.0)
    ys = [206 + v for v in wave(random.Random(33), [(2, 2.5), (3, 2.0), (7, 1.0)])]
    rubble = below(ys)                                     # 먼 바닥의 돌무더기 줄 (기둥·석순 밑동이 여기서 솟음)
    far.fill(rubble, FR[1])
    rim_top(far, rubble, FR[2])
    for (x, w, h) in ((22, 16, 40), (40, 10, 22), (118, 14, 34), (132, 9, 18), (226, 18, 46), (246, 10, 24),
                      (146, 12, 26)):
        spike(far, x, SKY_H - 1, w, h, FR, rng, up=True, bend=rng.uniform(-0.06, 0.06), base=1)
    for (x, n) in ((34, 3), (138, 2), (238, 3)):
        for i in range(n):
            crystal(far, x + i * 4 - n * 2, SKY_H - 1, 7 + (i % 2) * 5, 4, FC, lean=(i - 1) * 0.15)
    # 중경: 큰 석순 무리 · 바위 언덕 · 빛나는 수정 무리 (계단식 빛 번짐) · 위에서 내려온 종유석
    MR = [(40, 33, 50), (56, 47, 68), (76, 65, 90), (100, 88, 116), (126, 112, 142)]
    CR = [(36, 128, 144), (64, 192, 196), (146, 232, 226), (180, 248, 238)]
    GLOW = [(52, 62, 82), (58, 76, 96)]
    for (x, cy, n) in ((108, 210, 4), (218, 214, 3)):
        halo(mid, x, cy, [(18, 15, GLOW[0]), (11, 10, GLOW[1])])
    spike(mid, 34, SKY_H - 1, 30, 92, MR, rng, up=True, bend=0.04)
    spike(mid, 14, SKY_H - 1, 16, 46, MR, rng, up=True, bend=-0.08)
    spike(mid, 54, SKY_H - 1, 14, 34, MR, rng, up=True, bend=0.1)
    facet(mid, rock_pts(162, SKY_H - 1, 50, 22, rng, n=10, jag=0.14), MR, base=2)
    spike(mid, 168, SKY_H - 20, 14, 26, MR, rng, up=True, bend=0.05)
    spike(mid, 152, SKY_H - 16, 10, 16, MR, rng, up=True, bend=-0.05)
    for (x, w, h) in ((92, 20, 62), (112, 10, 30), (204, 16, 46)):
        spike(mid, x, 0, w, h, MR, rng, up=False, bend=rng.uniform(-0.04, 0.04), base=1)
    for (x, n, hmax) in ((108, 5, 26), (218, 3, 17)):
        for i in range(n):
            t = i - (n - 1) / 2
            crystal(mid, x + t * 5, SKY_H - 1, int(hmax * (1 - abs(t) * 0.28)), 5, CR, lean=t * 0.12)
    # 땅: 돌 가장자리 · 바위 바닥 · 금 · 조약돌 · 수정 조각
    rock, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, rock)
    LIP = [(84, 74, 94), C["grass"], (134, 120, 144)]
    SHADOW = (44, 38, 54)
    turf_rows(G, [rock, alt], [5, 15, 28, 44], rng, amp=1.4)
    ground_lip(G, LIP, 5, rng, SHADOW, teeth=(0, 2), tooth_w=(4, 9))
    embedded_stones(G, 6, [SHADOW, MR[1], MR[2], MR[3], MR[4]], rng)
    for x in joints(random.Random(31), 11, 18, 28):         # 가장자리 돌 이음매 (간격 합 = 256)
        for y in range(1, 5):
            G.put(x + (y > 2), y, LIP[0])
    for (x, y) in scatter(rng, 9, 0, TW, 12, 60, 28):     # 금 (짧은 꺾은선)
        px, py = x, y
        for k in range(rng.randint(3, 5)):
            nx, ny = px + rng.choice((-3, -2, 2, 3)), py + rng.choice((1, 1, 2))
            for (lx, ly) in line(px, py, nx, ny):
                G.put(lx, ly, SHADOW)
            px, py = nx, ny
    for (x, y) in scatter(rng, 8, 0, TW, 10, 62, 24):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, [SHADOW, MR[3], MR[4]])
    for (x, y) in scatter(rng, 5, 0, TW, 14, 58, 40):
        for (dx, dy, c) in ((0, 0, CR[1]), (0, -1, CR[2]), (1, 0, CR[0]), (-1, 0, CR[1]), (-1, -1, CR[2]), (0, -2, CR[2])):
            G.put(x + dx, y + dy, c)
    return far, mid, G


# ---------------------------------------------------------------- 챕터 4 깊은 동굴
def ch04(C):
    rng = random.Random(4)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 천장 종유석 · 건너편 절벽 위 거대 버섯 그림자 · 그 아래 깊은 낭떠러지 (어둠 속 희미한 빛 점)
    FR = [(16, 11, 24), (26, 19, 38), (34, 26, 50), (44, 34, 62), (56, 44, 78)]
    FG = [(58, 92, 112), (84, 136, 150)]
    ceil = [5 + v for v in wave(rng, [(2, 2), (3, 1.5), (6, 1)])]
    far.fill({(x, y) for x in range(TW) for y in range(0, int(round(ceil[x])))}, FR[1])
    for (x, w, h) in ((16, 12, 30), (40, 16, 46), (84, 10, 24), (132, 14, 40), (170, 9, 20), (204, 16, 50),
                      (238, 10, 28)):
        spike(far, x, int(ceil[x % TW]), w, h, FR, rng, up=False, bend=rng.uniform(-0.05, 0.05), base=1)
    ABYSS = 196
    ledges = [(-14, 104, 150), (138, 238, 166)]
    for (x0, x1, top) in ledges:
        pts = [(x0, ABYSS + 2), (x0 + 3, ABYSS - 12), (x0 + 1, ABYSS - 24), (x0 + 7, top + 14), (x0 + 6, top + 6),
               (x0 + 14, top + 2), (x0 + 22, top)]
        k = x0 + 22
        while k < x1 - 24:
            k += rng.randint(7, 13)
            pts.append((min(k, x1 - 24), top + rng.choice((-2, -1, 0, 0, 1))))
        pts += [(x1 - 14, top + 2), (x1 - 8, top + 8), (x1 - 9, top + 16), (x1 - 3, ABYSS - 20), (x1 - 4, ABYSS - 8),
                (x1, ABYSS + 2)]
        facet(far, pts, FR, base=1, band=2.0)
        for gx in range(x0 + 16, x1 - 12, 23):           # 절벽 면의 긴 갈라짐 몇 줄
            gx += rng.randint(-4, 4)
            gy = top + rng.randint(8, 14)
            for (lx, ly) in line(gx, gy, gx + rng.choice((-2, 2)), ABYSS - rng.randint(0, 8)):
                if far.get(lx, ly) in FR[1:3]:
                    far.put(lx, ly, FR[0])
    MC = [FR[1], FR[2], FR[3], FR[4]]
    for (x, h, w) in ((24, 34, 30), (52, 22, 18), (78, 44, 36), (168, 24, 22), (206, 30, 26)):
        top = [t for (a, b, t) in ledges if a <= x <= b][0]
        mushroom(far, x, top + 1, h, w, w * 0.4, MC[:3], MC, FG, rng, lean=rng.uniform(-0.05, 0.05))
    for y in range(ABYSS, SKY_H):
        for x in range(TW):
            far.put(x, y, FR[0])
    for x in range(TW):                                     # 낭떠러지 가장자리 (절벽 아래로 사라지는 곳)
        if far.get(x, ABYSS - 1) is None:
            far.put(x, ABYSS, FR[1])
    for (x, y) in scatter(rng, 10, 0, TW, ABYSS + 5, SKY_H - 3, 18):
        far.put(x, y, FG[0])
    for (x, y) in scatter(rng, 16, 0, TW, 70, 150, 22):
        if far.get(x, y) is None:
            far.put(x, y, FG[0])
    # 중경: 빛나는 버섯 (큰 것 · 중간 · 작은 무리) · 어두운 바위 · 떠다니는 포자
    STEM = [(66, 56, 88), (96, 84, 122), (128, 116, 156), (162, 150, 186)]
    CAP = [(58, 28, 82), (88, 42, 116), (120, 62, 150), (156, 92, 184), (190, 132, 212)]
    SPOT = [(96, 220, 210), (176, 246, 236)]
    GLOW = [(40, 30, 58), (48, 37, 70)]
    ROCK = [(26, 20, 36), (38, 30, 52), (52, 42, 70), (68, 56, 90), (86, 72, 110)]
    for (x, cy, rx, ry) in ((60, 140, 40, 24), (118, 178, 24, 15), (192, 204, 20, 12)):
        halo(mid, x, cy, [(rx, ry, GLOW[0]), (rx * 0.72, ry * 0.7, GLOW[1])])
    facet(mid, rock_pts(156, SKY_H - 1, 30, 16, rng, jag=0.16), ROCK, base=2)
    facet(mid, rock_pts(238, SKY_H - 1, 40, 22, rng, jag=0.14), ROCK, base=2)
    spike(mid, 244, SKY_H - 18, 14, 22, ROCK, rng, up=True, bend=0.06)
    mushroom(mid, 60, SKY_H - 1, 84, 52, 20, STEM, CAP, SPOT, rng, lean=-0.03, gill=SPOT[0])
    mushroom(mid, 36, SKY_H - 1, 22, 16, 7, STEM, CAP, SPOT, rng, lean=-0.1, gill=CAP[0])
    mushroom(mid, 118, SKY_H - 1, 46, 30, 12, STEM, CAP, SPOT, rng, lean=0.04, gill=SPOT[0])
    for (x, h, w, ln) in ((186, 18, 14, -0.08), (196, 26, 18, 0.05), (206, 13, 10, 0.12), (168, 11, 9, -0.1)):
        mushroom(mid, x, SKY_H - 1, h, w, w * 0.4, STEM, CAP, SPOT, rng, lean=ln, gill=CAP[0])
    for (x, y) in scatter(rng, 14, 0, TW, 96, 200, 20):
        if mid.get(x, y) in (None, GLOW[0], GLOW[1]):
            mid.put(x, y, SPOT[0])
    # 땅: 보라 돌 가장자리 · 어두운 바위 바닥 · 금 · 빛나는 이끼 점
    rock, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, rock)
    LIP = [(58, 44, 74), C["grass"], (98, 78, 122)]
    SHADOW = (24, 18, 32)
    turf_rows(G, [rock, alt], [5, 15, 29, 45], rng, amp=1.4)
    ground_lip(G, LIP, 5, rng, SHADOW, teeth=(0, 2), tooth_w=(4, 9))
    embedded_stones(G, 6, [SHADOW, ROCK[1], ROCK[2], ROCK[3], ROCK[4]], rng)
    for x in joints(random.Random(41), 13, 15, 24):         # 가장자리 돌 이음매 (간격 합 = 256)
        for y in range(1, 5):
            G.put(x + (y > 2), y, LIP[0])
    for (x, y) in scatter(rng, 8, 0, TW, 12, 60, 30):
        px, py = x, y
        for k in range(rng.randint(3, 5)):
            nx, ny = px + rng.choice((-3, -2, 2, 3)), py + rng.choice((1, 1, 2))
            for (lx, ly) in line(px, py, nx, ny):
                G.put(lx, ly, SHADOW)
            px, py = nx, ny
    for (x, y) in scatter(rng, 7, 0, TW, 10, 62, 26):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, [SHADOW, ROCK[3], ROCK[4]])
    for (x, y) in scatter(rng, 9, 0, TW, 8, 60, 22):      # 빛나는 이끼
        for (dx, dy) in ((0, 0), (1, 0), (-1, 1), (0, 1)):
            G.put(x + dx, y + dy, SPOT[0] if (dx, dy) != (0, 0) else SPOT[1])
    return far, mid, G


# ---------------------------------------------------------------- 챕터 5 고블린 마을
def ch05(C):
    rng = random.Random(5)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 노을빛 구름 · 먼 언덕 두 겹 · 언덕 위 오두막 그림자와 연기 기둥
    CLOUD = [(236, 176, 136), (250, 206, 164), (255, 230, 200)]
    cloud(far, [(30, 64, 7), (41, 59, 10), (54, 61, 8), (64, 64, 5)], 67, CLOUD)
    cloud(far, [(150, 92, 5), (159, 88, 7), (170, 87, 8), (181, 90, 6)], 93, CLOUD)
    cloud(far, [(218, 46, 6), (228, 42, 9), (240, 45, 6)], 49, CLOUD)
    HB = [(214, 168, 128), (226, 184, 142)]
    HF = [(184, 136, 104), (198, 152, 114), (212, 170, 128)]
    ys = [168 + v for v in wave(rng, [(1, 6), (2, 4), (3, 3)])]
    back = below(ys)
    far.fill(back, HB[0])
    rim_top(far, back, HB[1])
    ys2 = [188 + v for v in wave(rng, [(1, 4), (2, 3), (4, 2)])]
    front = below(ys2)
    far.fill(front, HF[1])
    rim_top(far, front, HF[2])
    SM = [HF[1], HF[2], HB[1]]                              # 연기는 언덕 색을 같이 씀 (색 수 절약)
    for (x, s) in ((40, 1), (58, 0), (150, 1), (172, 1), (226, 0)):
        y = int(round(ys2[x % TW]))
        hw = 6 + 2 * s
        far.fill(poly([(x - hw, y + 1), (x, y - 9 - 3 * s), (x + hw, y + 1)]), HF[0])
        far.fill(box(x - hw + 2, y, x + hw - 2, y + 3), HF[0])
    for x in range(96, 136, 3):                            # 먼 울타리
        y = int(round(ys2[x % TW]))
        far.fill(box(x, y - 4, x, y), HF[0])
        far.put(x, y - 5, HF[0]) if x % 6 == 0 else None
    tx = 122
    ty = int(round(ys2[tx]))
    far.fill(box(tx - 3, ty - 22, tx + 3, ty), HF[0])     # 망루
    far.fill(poly([(tx - 6, ty - 21), (tx, ty - 30), (tx + 6, ty - 21)]), HF[0])
    smoke(far, 58, int(round(ys2[58])) - 16, 7, SM, rng, drift=0.5, r0=2.2, grow=0.5, gap=6)
    smoke(far, 172, int(round(ys2[172])) - 18, 6, SM, rng, drift=0.45, r0=2.0, grow=0.45, gap=6)
    # 중경: 짚 지붕 둥근 오두막 · 긴 오두막 · 말뚝 울타리 · 깃발 · 모닥불과 연기 · 통
    STRAW = [(118, 74, 40), (160, 108, 52), (200, 146, 72), (226, 180, 98), (240, 208, 130)]
    WOOD = [(70, 44, 34), (100, 64, 42), (132, 88, 54), (162, 114, 68), (190, 142, 88)]
    CLOTH = [(104, 30, 34), (146, 44, 42), (186, 66, 52)]
    FIRE = [(222, 92, 42), (250, 152, 62), (255, 222, 128)]
    BONE = (232, 220, 190)
    # 둥근 오두막
    hx = 58
    planks(mid, hx - 17, 196, hx + 17, SKY_H - 1, WOOD, plank=4, door=(hx - 5, 203, hx + 4))
    thatch(mid, [(hx - 26, 200), (hx - 15, 176), (hx - 4, 156), (hx + 4, 156), (hx + 15, 176), (hx + 26, 200),
                 (hx + 20, 203), (hx - 20, 203)], STRAW, rng)
    mid.fill(seg(hx - 1, 157, hx - 6, 145, 0.7), WOOD[1])            # 지붕 꼭대기 뼈 장식
    mid.fill(seg(hx + 1, 157, hx + 6, 145, 0.7), WOOD[1])
    for (bx, by) in ((hx - 6, 145), (hx + 6, 145)):
        mid.put(bx, by, BONE)
        mid.put(bx + (1 if bx > hx else -1), by - 1, BONE)
    # 긴 오두막
    lx = 190
    planks(mid, lx - 24, 200, lx + 24, SKY_H - 1, WOOD, plank=5, door=(lx + 6, 206, lx + 14))
    thatch(mid, [(lx - 31, 204), (lx - 6, 168), (lx + 6, 168), (lx + 31, 204), (lx + 26, 206), (lx - 26, 206)],
           STRAW, rng, rows=6)
    win = ell(lx - 10, 212, 3.2, 3.2)
    mid.fill(win, WOOD[0])
    for (px, py) in win:
        if (px, py - 1) not in win:
            mid.put(px, py, WOOD[3])
    mid.put(lx - 10, 212, FIRE[1])
    # 말뚝 울타리
    for x0, x1 in ((92, 150), (226, 258)):
        for x in range(x0, x1, 5):
            hgt = 19 + (x * 7) % 5
            stake = poly([(x, SKY_H), (x, SKY_H - hgt), (x + 1.5, SKY_H - hgt - 3), (x + 3, SKY_H - hgt), (x + 3, SKY_H)])
            cyl(mid, stake, WOOD, base=2, lit_w=1, dark_w=1)
        for ry_ in (SKY_H - 15, SKY_H - 7):
            for x in range(x0, x1 - 2):
                if mid.get(x, ry_) not in WOOD[1:4]:
                    mid.put(x, ry_, WOOD[1])
    # 깃발
    px = 100
    mid.fill(box(px, 150, px + 1, SKY_H - 1), WOOD[1])
    mid.put(px, 149, BONE)
    mid.put(px + 1, 149, BONE)
    flag = poly([(px + 2, 153), (px + 17, 153), (px + 17, 174), (px + 13, 170), (px + 9, 175), (px + 5, 170),
                 (px + 2, 174)])
    for (fx, fy) in flag:
        mid.put(fx, fy, CLOTH[2] if fy < 155 else CLOTH[0] if (fx - px) > 14 else CLOTH[1])
    for (dx, dy) in ((7, 158), (8, 158), (11, 158), (12, 158), (7, 159), (8, 159), (9, 159), (10, 159), (11, 159),
                     (12, 159), (8, 160), (9, 160), (10, 160), (11, 160), (8, 162), (10, 162)):
        mid.put(px + dx, dy, BONE)
    # 모닥불 + 연기
    fx = 132
    smoke(mid, fx, 198, 8, SM, rng, drift=0.25, r0=2.4, grow=0.55, gap=7)
    mid.fill(seg(fx - 7, SKY_H - 2, fx + 7, SKY_H - 4, 1.3), WOOD[1])
    mid.fill(seg(fx - 7, SKY_H - 4, fx + 7, SKY_H - 2, 1.3), WOOD[2])
    for (dx, dy, c) in ((-3, -5, 0), (3, -5, 0), (-2, -6, 0), (0, -6, 1), (2, -6, 0), (-1, -7, 1), (0, -7, 2),
                        (1, -7, 1), (-1, -8, 1), (0, -8, 2), (1, -9, 0), (0, -9, 1), (0, -10, 1), (-1, -11, 0),
                        (1, -12, 0), (-2, -6, 0), (-1, -6, 1), (1, -6, 1), (-1, -5, 1), (0, -5, 2), (1, -5, 1),
                        (2, -5, 0), (-2, -5, 0)):
        mid.put(fx + dx, SKY_H - 1 + dy, FIRE[c])
    for (sx, sy) in ((fx - 5, SKY_H - 4), (fx + 5, SKY_H - 4), (fx - 7, SKY_H - 3), (fx + 6, SKY_H - 2)):
        mid.fill(ell(sx, sy, 1.6, 1.3), HF[0])
    # 통
    bx = 228
    barrel = poly([(bx - 6, SKY_H), (bx - 7, SKY_H - 7), (bx - 6, SKY_H - 14), (bx + 6, SKY_H - 14), (bx + 7, SKY_H - 7),
                   (bx + 6, SKY_H)])
    cyl(mid, barrel, WOOD, base=2, lit_w=2, dark_w=2)
    for yy in (SKY_H - 12, SKY_H - 4):
        for xx in range(bx - 7, bx + 8):
            if has(barrel, xx, yy):
                mid.put(xx, yy, WOOD[0])
    # 땅: 풀 가장자리 · 흙길 (수레바퀴 자국) · 조약돌 · 흩어진 짚
    dirt, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, dirt)
    LIP = [(112, 148, 66), C["grass"], (176, 204, 112)]
    SHADOW = (108, 72, 42)
    turf_rows(G, [dirt, alt], [5, 14, 27, 44], rng, amp=1.2)
    ground_lip(G, LIP, 4, rng, SHADOW)
    for (ry_, amp) in ((22, 0.8), (37, 1.0)):            # 바퀴 자국: 어두운 홈 + 위쪽 밝은 턱
        w = wave(rng, [(2, amp), (3, amp * 0.6)])
        for x in range(TW):
            y = ry_ + int(round(w[x]))
            G.put(x, y, SHADOW)
            G.put(x, y + 1, SHADOW if ry_ > 30 else alt)
            G.put(x, y - 1, WOOD[4])
    for (x, y) in scatter(rng, 9, 0, TW, 9, 62, 22):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, [SHADOW, HF[0], HF[2]])
    for (x, y) in scatter(rng, 10, 0, TW, 8, 62, 20):
        d = rng.choice((-1, 1))
        for k in range(3 + (y > 36)):
            G.put(x + k, y + (k * d) // 2, STRAW[3])
    return far, mid, G


# ---------------------------------------------------------------- 챕터 6 화산 기슭
def volcano(L, cx, rim_y, rim_w, base_y, half_base, lit, dark, rng):
    """화산: 아래는 완만하고 위로 갈수록 가팔라지는 원뿔 + 꼭대기 분화구 홈. 왼쪽 면 lit, 오른쪽 면 dark."""
    pts = []
    n = 12
    for i in range(n + 1):
        t = i / n
        pts.append((cx - half_base + (half_base - rim_w / 2) * t + rng.uniform(-0.7, 0.7),
                    base_y - (base_y - rim_y) * t ** 1.9 + (rng.uniform(-0.7, 0.7) if 0 < i < n else 0)))
    pts += [(cx - rim_w / 2 + 4, rim_y + 3), (cx + rim_w / 2 - 4, rim_y + 3)]
    for i in range(n, -1, -1):
        t = i / n
        pts.append((cx + half_base - (half_base - rim_w / 2) * t + rng.uniform(-0.7, 0.7),
                    base_y - (base_y - rim_y) * t ** 1.9 + (rng.uniform(-0.7, 0.7) if 0 < i < n else 0)))
    m = poly(pts)
    for (x, y) in m:
        dx = (x - cx + TW // 2) % TW - TW // 2
        L.put(x, y, lit if dx < (y - rim_y) * 0.28 - 2 else dark)
    return m


def ch06(C):
    rng = random.Random(6)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 분화구가 빛나는 화산 · 흘러내리는 용암 줄 · 연기 기둥 · 작은 봉우리 · 앞 능선 · 불티
    # 색: 이 챕터 몬스터(고블린·박쥐 _alt, 고블린 족장 _alt)가 붉은 갈색이라 산·바위까지 붉으면 몬스터가 묻힌다
    #     → 산·바위는 붉은 기를 뺀 자줏빛 잿빛 (붉은 하늘 앞 실루엣), 붉은색·주황은 용암·불빛에만 쓴다.
    #     값(밝기)도 몬스터와 겹치지 않게: 원경 화산 L*24~30 → 원경 능선 L*18 → 중경 바위 L*11 (가까울수록 어둡게)
    V_L, V_D = (86, 64, 72), (72, 52, 62)
    LAVA = [(186, 64, 34), (232, 112, 44), (255, 184, 88), (255, 232, 160)]
    GLOW = [(140, 52, 34), (172, 70, 38)]
    R = [(38, 26, 36), (56, 38, 48), V_L]                  # 앞 능선 (어두움, 몸, 윗면 빛)
    ASH = [R[1], V_D, V_L]                                  # 연기는 산 색을 같이 씀 (색 수 절약)
    vx, rim = 150, 92
    halo(far, vx, rim + 2, [(30, 18, GLOW[0]), (19, 11, GLOW[1])])
    smoke(far, vx - 2, rim - 8, 9, ASH, rng, drift=0.55, r0=4.0, grow=1.1, gap=8)
    volcano(far, 36, 150, 16, 206, 52, V_L, V_D, rng)       # 식은 작은 화산 (빛 없음)
    volcano(far, vx, rim, 22, 206, 102, V_L, V_D, rng)
    for x in range(vx - 8, vx + 9):                       # 분화구 안쪽 빛
        for y in range(rim, rim + 4):
            if far.get(x, y) in (V_L, V_D) and far.get(x, y - 1) not in (V_L, V_D):
                far.put(x, y, LAVA[2] if abs(x - vx) < 5 else LAVA[1])
                far.put(x, y + 1, LAVA[1] if abs(x - vx) < 6 else LAVA[0])
    for (sx, dirn, ln) in ((vx - 3, -1, 70), (vx + 4, 1, 52), (vx - 1, -1, 34)):
        x, y = float(sx), rim + 4
        for k in range(ln):
            y += 1
            x += dirn * (0.45 + 0.35 * (k / ln)) + rng.uniform(-0.35, 0.35)
            if far.get(int(round(x)), y) not in (V_L, V_D):
                break
            if k < ln * 0.45 or (k // 3) % 2 == 0:
                far.put(int(round(x)), y, LAVA[1] if k < ln * 0.25 else LAVA[0])
    ys = [190 + v for v in wave(rng, [(2, 4), (3, 3), (5, 2), (9, 1)])]
    ridge = below(ys)
    far.fill(ridge, R[1])
    rim_top(far, ridge, R[2])
    for (x, y) in scatter(rng, 14, 0, TW, 40, 176, 20):
        if far.get(x, y) is None:
            far.put(x, y, LAVA[1] if rng.random() < 0.6 else LAVA[2])
    # 중경: 각진 검은 바위산 · 불탄 나무 · 바위 밑 용암 틈 · 김
    #       바위 = 짙은 자줏빛 숯색, 윗면 가장자리 한 줄만 붉은 하늘빛 (빛은 왼쪽 위)
    ROCK = [(20, 14, 20), (26, 18, 26), R[0], (60, 42, 52), (118, 54, 44)]
    CHAR = ROCK[1:4]
    crag = [(14, SKY_H), (18, 196), (24, 176), (30, 168), (36, 150), (44, 142), (50, 150), (56, 160), (62, 158),
            (70, 176), (76, 194), (84, SKY_H)]
    facet(mid, crag, ROCK, base=2, band=2.6)
    facet(mid, [(84, SKY_H), (88, 206), (96, 198), (104, 204), (110, SKY_H)], ROCK, base=2)
    dead_tree(mid, 126, SKY_H - 1, 64, CHAR, rng, lean=0.08, r0=2.6, depth=4, spread=0.6)
    facet(mid, rock_pts(178, SKY_H - 1, 40, 22, rng, n=7, jag=0.2), ROCK, base=2)
    facet(mid, [(196, SKY_H), (200, 190), (206, 178), (212, 184), (216, 196), (220, SKY_H)], ROCK, base=2)
    facet(mid, rock_pts(238, SKY_H - 1, 26, 12, rng, n=6, jag=0.2), ROCK, base=2)
    for (x0, x1) in ((40, 62), (166, 190)):              # 바위 밑 빛나는 틈
        for x in range(x0, x1):
            yy = SKY_H - 1 - (1 if (x * 5) % 7 < 3 else 0)
            mid.put(x, yy, LAVA[1] if (x * 3) % 5 else LAVA[2])
            mid.put(x, yy - 1, LAVA[0]) if (x * 7) % 9 < 3 else None
    for (x, y) in scatter(rng, 10, 0, TW, 90, 210, 22):
        if mid.get(x, y) is None:
            mid.put(x, y, LAVA[2] if rng.random() < 0.4 else LAVA[1])
    # 땅: 붉은 흙 가장자리 · 재 섞인 흙 · 빛나는 금 · 불티 · 검은 돌
    soil, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, soil)
    LIP = [(84, 46, 36), C["grass"], (134, 76, 52)]
    SHADOW = (34, 20, 18)
    turf_rows(G, [soil, alt], [5, 14, 27, 43], rng, amp=1.4)
    ground_lip(G, LIP, 4, rng, SHADOW, teeth=(1, 2))
    embedded_stones(G, 6, [SHADOW, ROCK[1], ROCK[2], ROCK[3], V_D], rng)
    for (x, y) in scatter(rng, 9, 0, TW, 12, 60, 28):
        px, py = x, y
        for k in range(rng.randint(3, 6)):
            nx, ny = px + rng.choice((-3, -2, 2, 3, 4)), py + rng.choice((0, 1, 1, 2))
            for (lx, ly) in line(px, py, nx, ny):
                G.put(lx, ly, SHADOW)
            if k in (1, 2) and rng.random() < 0.6:
                G.put(nx, ny, LAVA[0])
            px, py = nx, ny
    for (x, y) in scatter(rng, 8, 0, TW, 10, 62, 24):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, [SHADOW, ROCK[2], ROCK[3]])
    for (x, y) in scatter(rng, 10, 0, TW, 8, 62, 18):
        G.put(x, y, LAVA[1] if rng.random() < 0.5 else LAVA[0])
    return far, mid, G


# ---------------------------------------------------------------- 챕터 7 묘지
def tombstone(L, x, ground, kind, w, h, ramp, rng):
    """비석: round(둥근 머리) · cross(십자) · obelisk(뾰족 기둥) · broken(비스듬히 부러짐)."""
    g = ground + 1
    if kind == "round":
        pts = [(x - w / 2, g), (x - w / 2, g - h + w / 2)]
        for i in range(1, 8):
            a = math.pi + math.pi * i / 8
            pts.append((x + math.cos(a) * w / 2, g - h + w / 2 + math.sin(a) * w / 2))
        pts += [(x + w / 2, g - h + w / 2), (x + w / 2, g)]
    elif kind == "cross":
        a, t = w / 2, max(2.5, w / 6)
        cy = g - h * 0.72
        pts = [(x - t, g), (x - t, cy + t), (x - a, cy + t), (x - a, cy - t), (x - t, cy - t), (x - t, g - h),
               (x + t, g - h), (x + t, cy - t), (x + a, cy - t), (x + a, cy + t), (x + t, cy + t), (x + t, g)]
    elif kind == "obelisk":
        pts = [(x - w / 2 - 1, g), (x - w / 2 - 1, g - 3), (x - w / 2 + 1, g - 4), (x - w / 2 + 2, g - h + 7),
               (x, g - h), (x + w / 2 - 2, g - h + 7), (x + w / 2 - 1, g - 4), (x + w / 2 + 1, g - 3), (x + w / 2 + 1, g)]
    else:
        pts = [(x - w / 2, g), (x - w / 2, g - h), (x - w / 2 + 3, g - h - 1), (x, g - h + 3), (x + 2, g - h + 1),
               (x + w / 2, g - h + 5), (x + w / 2, g)]
    m = facet(L, pts, ramp, base=2, band=1.6)
    if kind in ("round", "broken"):
        for k in (0, 3):
            yy = int(g - h * 0.55) + k
            for xx in range(int(x - w / 2 + 3), int(x + w / 2 - 2)):
                if has(m, xx, yy) and has(m, xx - 2, yy) and has(m, xx + 2, yy):
                    L.put(xx, yy, ramp[1])
    return m


def iron_fence(L, x0, x1, ground, h, c, hi, gap=5):
    """쇠 울타리: 창끝 기둥 + 가로대 2줄, 양 끝은 굵은 기둥과 둥근 머리."""
    for x in range(x0, x1 + 1, gap):
        end = x in (x0, x1 - (x1 - x0) % gap)
        top = ground - h - (3 if end else 0)
        for y in range(top, ground + 1):
            L.put(x, y, c)
            if end:
                L.put(x + 1, y, c)
                L.put(x - 1, y, hi)
        if end:
            L.fill(ell(x + 0.5, top - 1, 2, 2), c)
            L.put(x - 1, top - 2, hi)
        else:
            L.put(x, top - 1, c)
            L.put(x, top - 2, hi)
            L.put(x - 1, top, c)
            L.put(x + 1, top, c)
    for ry in (ground - h + 4, ground - 5):
        for x in range(x0, x1 - (x1 - x0) % gap + 1):
            L.put(x, ry, c)


def ch07(C):
    rng = random.Random(7)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 달빛 받은 밤구름 (달은 타일마다 되풀이되면 두 개로 보여서 그리지 않음) · 먼 언덕과 마른 나무 ·
    #       첨탑 예배당 (불 켜진 창) · 바닥 안개
    NC = [(54, 62, 92), (70, 78, 110), (102, 110, 140)]     # 달빛 받은 밤구름 (하늘보다 한두 단계 밝게)
    stars(far, 18, 4, 112, [(120, 130, 164), (176, 184, 208)], rng)
    streak(far, 136, 86, 84, 3.8, NC, rng, lobes=3)
    streak(far, 14, 54, 60, 3.2, NC, rng, lobes=2)
    streak(far, 92, 112, 36, 2.4, NC, rng, lobes=1)
    HB = [(62, 72, 100), (70, 80, 108)]
    ys = [176 + v for v in wave(rng, [(1, 6), (2, 4), (3, 3)])]
    hills = below(ys)
    far.fill(hills, HB[0])
    rim_top(far, hills, HB[1])
    TREE = [(48, 56, 82), (54, 62, 88), (60, 68, 96)]
    for (x, h) in ((22, 30), (92, 22), (230, 26)):
        dead_tree(far, x, int(round(ys[x])) + 2, h, TREE, rng, lean=rng.uniform(-0.1, 0.1), r0=1.4, depth=3)
    cx = 140
    cy_ = int(round(ys[cx]))
    chapel = union(box(cx - 10, cy_ - 16, cx + 10, cy_ + 2), poly([(cx - 12, cy_ - 15), (cx, cy_ - 24), (cx + 12, cy_ - 15)]),
                   box(cx + 3, cy_ - 32, cx + 8, cy_ - 16), poly([(cx + 2, cy_ - 31), (cx + 5.5, cy_ - 44), (cx + 9, cy_ - 31)]))
    far.fill(chapel, TREE[0])
    far.fill(box(cx + 5, cy_ - 48, cx + 5, cy_ - 43), TREE[0])
    far.fill(box(cx + 4, cy_ - 46, cx + 6, cy_ - 46), TREE[0])
    WIN = (214, 186, 112)
    for (wx, wy) in ((cx - 6, cy_ - 10), (cx - 1, cy_ - 10), (cx + 5, cy_ - 27)):
        far.fill(box(wx, wy, wx + 1, wy + 2), WIN)
    MIST = [(80, 90, 120), (90, 100, 128)]
    ys2 = [204 + v for v in wave(rng, [(2, 2), (3, 1.5), (5, 1)])]
    mist = below(ys2)
    far.fill(mist, MIST[0])
    rim_top(far, mist, MIST[1], lit_only=False)
    # 중경: 비석 여러 모양 · 쇠 울타리 · 굽은 마른 나무 · 비석 밑 풀
    STONE = [(52, 56, 68), (70, 76, 88), (92, 98, 110), (116, 122, 132), (140, 146, 154)]
    BARK = [(34, 34, 44), (48, 48, 60), (64, 64, 78)]
    MOSS = [(60, 84, 62), (79, 107, 74)]
    dead_tree(mid, 40, SKY_H - 1, 98, BARK, rng, lean=-0.12, r0=4.2, depth=5, spread=0.62)
    iron_fence(mid, 150, 232, SKY_H - 1, 30, (34, 34, 46), (62, 62, 80))
    for (x, kind, w, h) in ((84, "round", 16, 24), (106, "cross", 16, 30), (126, "broken", 14, 18), (170, "obelisk", 12, 38),
                            (196, "round", 14, 20), (218, "cross", 12, 24), (248, "round", 12, 14)):
        m = tombstone(mid, x, SKY_H - 1, kind, w, h, STONE, rng)
        for (px, py) in m:
            if py >= SKY_H - 3 and rng.random() < 0.5:
                mid.put(px, py, MOSS[rng.randint(0, 1)])
        for k in range(-int(w / 2) - 2, int(w / 2) + 3, 3):
            tuft(mid, x + k, SKY_H - 1, MOSS[0], MOSS[1], rng)
    # 땅: 짙은 풀 가장자리 · 어두운 흙 · 작은 뼈 · 돌 · 뿌리
    soil, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, soil)
    LIP = [MOSS[0], C["grass"], (104, 134, 90)]
    SHADOW = (34, 38, 34)
    turf_rows(G, [soil, alt], [5, 15, 29, 45], rng, amp=1.4, blade=MOSS[0])
    ground_lip(G, LIP, 4, rng, SHADOW)
    embedded_stones(G, 5, [SHADOW, STONE[1], STONE[2], STONE[3], STONE[4]], rng, gap=40)
    BONE = [(120, 118, 108), (170, 166, 150)]
    for (x, y) in scatter(rng, 5, 0, TW, 14, 58, 40):
        for (dx, dy, c) in ((-2, 0, 1), (-1, 0, 1), (0, 0, 1), (1, 0, 1), (2, 0, 1), (-3, -1, 1), (-3, 1, 1), (3, -1, 1),
                            (3, 1, 1), (-1, 1, 0), (0, 1, 0), (1, 1, 0)):
            G.put(x + dx, y + dy, BONE[c])
    for (x, y) in scatter(rng, 8, 0, TW, 10, 62, 24):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, [SHADOW, STONE[2], STONE[3]])
    for (x, y) in scatter(rng, 6, 0, TW, 10, 60, 34):
        px, py = x, y
        for k in range(rng.randint(4, 7)):
            nx, ny = px + rng.choice((2, 3)), py + rng.choice((-1, 0, 1))
            for (lx, ly) in line(px, py, nx, ny):
                G.put(lx, ly, SHADOW)
            px, py = nx, ny
    return far, mid, G


# ---------------------------------------------------------------- 챕터 8 저주받은 성
def flagstones(G, y0, heights, colors, mortar, hi, rng, wmin=12, wmax=26):
    """돌바닥: 줄마다 높이가 다른 (아래로 갈수록 큰) 돌판을 엇갈려 깔고 줄눈 1칸, 돌 윗줄은 밝게.
    줄마다 돌 폭의 합 = 256 이라 이음매에서 그대로 이어진다."""
    y = y0
    for i, hgt in enumerate(heights):
        scale = 1 + i * 0.35
        xs = []
        x = rng.randrange(int(wmax * scale))
        start = x
        while x < start + TW:
            w = int(rng.randint(wmin, wmax) * scale)
            if start + TW - (x + w) < wmin * scale:
                w = start + TW - x
            xs.append((x, w))
            x += w
        for (sx, w) in xs:
            c = colors[rng.randrange(len(colors))]
            for yy in range(y, min(GROUND_H, y + hgt)):
                for xx in range(sx, sx + w):
                    G.put(xx, yy, c)
            for xx in range(sx, sx + w):
                G.put(xx, y, hi)
                G.put(xx, y + hgt - 1, mortar) if y + hgt - 1 < GROUND_H else None
            for yy in range(y, min(GROUND_H, y + hgt)):
                G.put(sx, yy, mortar)
                G.put(sx + 1, yy, hi) if yy > y else None
        y += hgt
        if y >= GROUND_H:
            break


def ch08(C):
    rng = random.Random(8)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 어두운 보랏빛 구름 · 길게 이어진 성벽 (총안) · 원뿔 지붕 탑과 네모 탑 · 희미하게 빛나는 창
    NC = [(36, 24, 56), (48, 32, 72), (72, 52, 100)]
    stars(far, 14, 4, 104, [(96, 80, 130), (150, 132, 182)], rng)
    streak(far, 6, 72, 74, 3.6, NC, rng, lobes=3)
    streak(far, 144, 42, 58, 3.2, NC, rng, lobes=2)
    streak(far, 198, 104, 38, 2.4, NC, rng, lobes=1)
    K = [(20, 13, 32), (27, 18, 42), (46, 33, 70)]          # 성 실루엣: 가장 어두운 하늘 띠보다도 어둡게 (탑 꼭대기까지 읽히게)
    WIN = [(150, 216, 140), (110, 170, 110)]
    hill = [196 + v for v in wave(rng, [(1, 3), (2, 2), (5, 1)])]
    far.fill(below(hill), K[0])
    WALL = 170
    wall = box(0, WALL, TW - 1, 200)
    for x in range(0, TW, 8):                               # 총안 (성가퀴): 8칸 주기 → 256에 딱 맞아 이음매에서 안 튐
        wall |= box(x, WALL - 4, x + 3, WALL - 1)
    far.fill(wall, K[1])
    towers = [(28, 14, 96, "cone"), (60, 10, 138, "flat"), (118, 18, 116, "flat"), (178, 12, 84, "cone"),
              (204, 9, 126, "cone"), (238, 12, 148, "flat")]
    for (x, w, top, roof) in towers:
        m = box(x - w // 2, top, x + w // 2, WALL)
        if roof == "cone":
            m |= poly([(x - w / 2 - 3, top + 1), (x + 0.5, top - w * 1.6), (x + w / 2 + 4, top + 1)])
            m |= box(x, int(top - w * 1.6) - 6, x, int(top - w * 1.6))
            far.put(x - 1, int(top - w * 1.6) - 4, K[1])
            far.put(x + 1, int(top - w * 1.6) - 4, K[1])
        else:
            m |= box(x - w // 2 - 2, top - 2, x + w // 2 + 2, top + 1)
            for k in range(x - w // 2 - 2, x + w // 2 + 3, 4):
                m |= box(k, top - 5, k + 1, top - 3)
        far.fill(m, K[1])
        for (px, py) in m:                                  # 왼쪽 가장자리 빛
            if ((px - 1) % TW, py) not in m and (px, py) not in wall:
                far.put(px, py, K[2])
        for (wx, wy) in ((x - 2, top + 10), (x + 1, top + 24), (x - 1, top + 40)):
            if wy < WALL - 6 and rng.random() < 0.75:
                far.fill(box(wx, wy, wx + 1, wy + 3), WIN[1])
                far.put(wx, wy, WIN[0])
    for (px, py) in list(wall):
        if (px, py - 1) not in wall and (px, py - 1) not in far.px:
            far.put(px, py, K[2])
    # 중경: 부서진 기둥 (홈 파인 몸통·머리·받침) · 뾰족 아치 창이 뚫린 무너진 벽과 찢어진 깃발 · 떨어진 돌
    ST = [(42, 36, 54), (58, 50, 72), (78, 68, 94), (100, 90, 118), (124, 114, 142)]
    BAN = [(64, 22, 46), (96, 30, 60), (128, 44, 74)]
    GOLD = [(132, 102, 58), (176, 140, 74)]

    def column(x, w, h, broken):
        top = SKY_H - h
        m = facet(mid, [(x - w / 2 - 3, SKY_H), (x - w / 2 - 3, SKY_H - 6), (x + w / 2 + 3, SKY_H - 6),
                        (x + w / 2 + 3, SKY_H)], ST, base=2, band=1.5)
        shaft = box(int(x - w / 2), top + 6, int(x + w / 2), SKY_H - 7)
        if broken:
            cut = [top + 6 + int(abs(math.sin(k * 1.3)) * 7) for k in range(w + 1)]
            shaft = {(px, py) for (px, py) in shaft if py >= cut[(px - int(x - w / 2)) % TW % (w + 1)]}
        cyl(mid, shaft, ST, base=2, lit_w=2, dark_w=2)
        for k in range(int(x - w / 2) + 3, int(x + w / 2) - 1, 3):          # 세로 홈
            for (px, py) in shaft:
                if px == k % TW and (px, py - 1) in shaft:
                    mid.put(px, py, ST[1])
        if not broken:
            facet(mid, [(x - w / 2 - 4, top + 7), (x - w / 2 - 4, top + 2), (x - w / 2 - 1, top), (x + w / 2 + 1, top),
                        (x + w / 2 + 4, top + 2), (x + w / 2 + 4, top + 7)], ST, base=2, band=1.5)
        return m | shaft

    column(26, 12, 104, False)
    column(152, 12, 62, True)
    column(214, 10, 30, True)
    wx, ww, wh = 88, 40, 84                                  # 무너진 벽
    wpts = [(wx - ww / 2, SKY_H), (wx - ww / 2, SKY_H - wh + 6), (wx - ww / 2 + 6, SKY_H - wh), (wx - 2, SKY_H - wh + 4),
            (wx + 4, SKY_H - wh + 14), (wx + 10, SKY_H - wh + 12), (wx + ww / 2, SKY_H - wh + 26), (wx + ww / 2, SKY_H)]
    wm = facet(mid, wpts, ST, base=1, band=1.8)
    for (px, py) in wm:                                      # 벽돌 줄눈
        ux = px + TW * round((wx - px) / TW)
        r = (SKY_H - py) // 6
        if (SKY_H - py) % 6 == 0 or (ux + (r % 2) * 5) % 10 == 0:
            if mid.get(px, py) == ST[1]:
                mid.put(px, py, ST[0])
    arch = union(box(wx - 6, SKY_H - 52, wx + 5, SKY_H - 22), ell(wx - 0.5, SKY_H - 52, 6, 9))
    arch = {p for p in arch if p[1] <= SKY_H - 22 and (p[1] > SKY_H - 52 or abs((p[0] - wx + 128) % TW - 128 + 0.5) <
                                                       6 - (SKY_H - 52 - p[1]) * 0.55)}
    for (px, py) in arch:
        mid.px.pop((px, py), None)
    for (px, py) in list(arch):
        for (dx, dy, c) in ((-1, 0, ST[3]), (0, 1, ST[3]), (1, 0, ST[0])):
            q = ((px + dx) % TW, py + dy)
            if q not in arch and q in mid.px:
                mid.put(q[0], q[1], c)
    bx0 = wx - 15                                            # 찢어진 깃발
    for xx in range(bx0 - 1, bx0 + 12):
        mid.put(xx, SKY_H - 76, GOLD[0])
    for xx in range(bx0, bx0 + 11):
        ln = 34 - (5 if xx % 4 == 1 else 0) - (9 if xx in (bx0 + 6, bx0 + 7) else 0)
        for yy in range(SKY_H - 75, SKY_H - 75 + ln):
            f = (xx - bx0) / 10
            mid.put(xx, yy, BAN[2] if f < 0.25 else BAN[0] if f > 0.8 else BAN[1])
    for (dx, dy) in ((4, 8), (5, 8), (6, 8), (3, 9), (4, 9), (5, 9), (6, 9), (7, 9), (4, 10), (6, 10), (4, 12), (6, 12),
                     (5, 11)):
        mid.put(bx0 + dx, SKY_H - 75 + dy, GOLD[1])
    for (x, w, h) in ((118, 14, 8), (176, 12, 7), (186, 8, 5), (240, 18, 9)):
        facet(mid, rock_pts(x, SKY_H - 1, w, h, rng, n=5, jag=0.25), ST, base=2, band=1.5)
    # 땅: 돌 가장자리 (턱) · 크기가 다른 돌판 바닥 · 금 · 이끼 대신 보랏빛 얼룩
    a, b = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, a)
    LIP = [(70, 58, 88), C["grass"], (114, 96, 136)]
    SHADOW = (34, 28, 42)
    flagstones(G, 6, [8, 10, 12, 15, 19], [a, b, a], SHADOW, (68, 58, 82), rng)
    ground_lip(G, LIP, 5, rng, SHADOW, teeth=(0, 1), tooth_w=(5, 12))
    for x in range(3, TW, 16):
        for y in range(1, 5):
            G.put(x, y, LIP[0])
        G.put(x + 1, 1, LIP[2])
    for (x, y) in scatter(rng, 7, 0, TW, 14, 60, 30):
        px, py = x, y
        for k in range(rng.randint(2, 4)):
            nx, ny = px + rng.choice((-2, 2, 3)), py + rng.choice((1, 2))
            for (lx, ly) in line(px, py, nx, ny):
                G.put(lx, ly, SHADOW)
            px, py = nx, ny
    return far, mid, G


# ---------------------------------------------------------------- 챕터 9 바위 산
def ch09(C):
    rng = random.Random(9)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 구름 · 눈 덮인 먼 산맥 · 산 사이 안개 띠 · 가까운 회청색 능선
    CLOUD = [(204, 214, 224), (226, 232, 240), (242, 245, 249)]
    cloud(far, [(44, 58, 6), (55, 53, 9), (68, 55, 7), (78, 58, 5)], 61, CLOUD)
    cloud(far, [(186, 34, 5), (196, 30, 7), (207, 32, 6)], 36, CLOUD)
    M1 = [(170, 186, 204), (152, 168, 190)]
    SNOW = [(226, 233, 241), (202, 212, 226)]
    for apex, l, r in (((20, 98), 62, 58), ((96, 82), 70, 66), ((170, 102), 56, 60), ((226, 90), 54, 62)):
        mountain(far, apex, l, r, M1[0], M1[1], rng, base=190, snow=(min(22, 116 - apex[1]), SNOW[0], SNOW[1]),
                 rough=1.2)
    MIST = [(184, 197, 210), (194, 206, 218)]
    ys = [170 + v for v in wave(rng, [(2, 2), (3, 1.5), (6, 1)])]
    mist = below(ys)
    far.fill(mist, MIST[0])
    rim_top(far, mist, MIST[1], lit_only=False)
    M2 = [(152, 166, 184), (138, 152, 172)]                 # 가까운 능선도 하늘 쪽으로 당겨 골렘(회청색)보다 한 단계 밝게
    for apex, l, r in (((58, 146), 54, 48), ((138, 158), 44, 52), ((206, 140), 56, 50)):
        mountain(far, apex, l, r, M2[0], M2[1], rng, base=224, rough=1.0)
    # 중경: 층진 바위 절벽 (위에 소나무) · 큰 바위들 · 드문드문 소나무
    #       바위 = 햇빛 받은 따뜻한 화강암색. 이 챕터 골렘(차가운 회색 L*47)·해골(뼈 L*87) 사이 밝기(L*57~73)로 둬서
    #       둘 다 바위 앞에서 묻히지 않게 한다 (예전 회색 바위는 골렘과 거의 같은 색)
    ROCK = [(120, 110, 96), (146, 136, 118), (168, 158, 138), (188, 180, 158), (206, 200, 180)]
    PINE = [(46, 66, 62), (58, 82, 72), (74, 100, 84), (94, 120, 98)]
    BARK = [(70, 58, 52), (92, 76, 64), (114, 96, 78)]
    # 층층이 얹힌 바위 판 (아래 → 위): 판마다 윗면이 밝은 턱이 되고, 세로 틈과 판 밑 그늘로 덩어리가 나뉜다
    slabs = [
        [(-8, SKY_H), (-8, 186), (-3, 179), (6, 175), (30, 173), (54, 172), (62, 176), (68, 186), (71, 204), (72, SKY_H)],
        [(2, 178), (2, 160), (7, 153), (20, 150), (42, 149), (50, 153), (55, 162), (56, 178)],
        [(12, 154), (13, 141), (18, 134), (30, 131), (39, 134), (44, 142), (45, 154)],
    ]
    masks = [facet(mid, pts, ROCK, base=2, band=2.4) for pts in slabs]
    for pts, m in zip(slabs, masks):                          # 판마다 오른쪽 옆면은 그늘
        shadow_side(mid, m, sum(p[0] for p in pts) / len(pts), ROCK, split=0.7, keep=(ROCK[3], ROCK[4]), rng=rng)
    for lower, upper in ((masks[0], masks[1]), (masks[1], masks[2])):
        for (px, py) in upper:                               # 윗판 바로 밑 그늘 줄
            q = (px, py + 1)
            if q in lower and q not in upper:
                mid.put(q[0], q[1], ROCK[1])
    for (x, y, ln) in ((24, 178, 14), (50, 184, 18), (8, 192, 12), (36, 158, 10), (28, 138, 8)):
        for (lx, ly) in line(x, y, x + 1, y + ln):
            if mid.get(lx, ly) in ROCK[1:4]:
                mid.put(lx, ly, ROCK[0])
    pine(mid, 30, 132, 30, 16, PINE, BARK, rng, tiers=4)
    pine(mid, 58, 174, 22, 12, PINE, BARK, rng, tiers=3)
    TUFT = [(118, 124, 100), (146, 150, 124)]               # 땅의 마른 풀과 같은 색
    for (x, y) in ((8, 175), (16, 174), (44, 173), (6, 153), (46, 150), (22, 133)):
        tuft(mid, x, y, TUFT[0], TUFT[1], rng)
    for (x, w, h) in ((118, 36, 22), (138, 20, 12), (200, 46, 30), (226, 18, 10)):
        m = facet(mid, rock_pts(x, SKY_H - 1, w, h, rng, n=7, jag=0.16), ROCK, base=2, band=2.6)
        shadow_side(mid, m, x, ROCK, split=0.62, keep=(ROCK[3], ROCK[4]), rng=rng)
    pine(mid, 94, SKY_H - 1, 58, 24, PINE, BARK, rng, tiers=5)
    pine(mid, 170, SKY_H - 1, 40, 18, PINE, BARK, rng, tiers=4)
    pine(mid, 246, SKY_H - 1, 30, 14, PINE, BARK, rng, tiers=3)
    # 땅: 자갈 가장자리 · 바위 흙 · 박힌 돌 · 금 · 마른 풀
    soil, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, soil)
    LIP = [(128, 128, 118), C["grass"], (180, 180, 166)]
    SHADOW = (88, 84, 78)
    turf_rows(G, [soil, alt], [5, 15, 28, 44], rng, amp=1.5)
    ground_lip(G, LIP, 4, rng, SHADOW, teeth=(1, 2))
    embedded_stones(G, 7, [SHADOW] + ROCK[1:], rng)
    for (x, y) in scatter(rng, 10, 0, TW, 9, 62, 20):
        pebble(G, x, y, 3 + (y > 40), 2 + (y > 40), [SHADOW, ROCK[2], ROCK[3]])
    for (x, y) in scatter(rng, 7, 0, TW, 10, 60, 30):
        tuft(G, x, y, (118, 124, 100), (146, 150, 124), rng)
    return far, mid, G


# ---------------------------------------------------------------- 챕터 10 용암 지대
def ch10(C):
    rng = random.Random(10)
    far, mid = Layer(SKY_H), Layer(SKY_H)
    # 원경: 검붉은 먼 산 (용암 줄) · 연기 기둥 · 검은 평원 위로 굽이치는 용암 강 · 불티
    LAVA = [(150, 44, 22), C["grass"], (255, 160, 64), (255, 220, 140)]
    M = [(56, 18, 14), (46, 14, 12), (70, 26, 18)]
    ASH = [(56, 22, 18), (72, 30, 24), (92, 42, 30)]
    smoke(far, 92, 140, 8, ASH, rng, drift=0.5, r0=3.0, grow=0.9, gap=8)
    smoke(far, 214, 150, 7, ASH, rng, drift=0.45, r0=2.6, grow=0.8, gap=8)
    for apex, l, r in (((30, 138), 58, 50), ((104, 156), 48, 44), ((178, 128), 66, 60), ((238, 160), 36, 42)):
        mountain(far, apex, l, r, M[2], M[0], rng, base=196, rough=1.2)
    for (sx, sy, ln, d) in ((178, 132, 30, -1), (30, 142, 22, 1)):
        x, y = float(sx), sy
        for k in range(ln):
            y += 1
            x += d * 0.5 + rng.uniform(-0.3, 0.3)
            if (k // 2) % 3 != 2:
                far.put(int(round(x)), y, LAVA[0] if k > ln * 0.5 else LAVA[1])
    PLAIN = 186
    ys = [PLAIN + v for v in wave(rng, [(2, 1.5), (3, 1.0), (7, 0.6)])]
    far.fill(below(ys), M[1])
    rim_top(far, below(ys), M[0], lit_only=False)
    for (base, amp, w0) in ((196, 3.0, 1), (209, 4.0, 2)):  # 용암 강 (아래쪽일수록 굵음)
        w = wave(rng, [(1, amp), (2, amp * 0.6), (3, amp * 0.4)])
        hot = dashes(random.Random(100 + w0), *(((3, 7), (3, 6)) if w0 > 1 else ((2, 4), (7, 13))))
        for x in range(TW):
            yc = base + int(round(w[x]))
            for k in range(-w0, w0 + 1):
                far.put(x, yc + k, LAVA[1])
            far.put(x, yc - w0 - 1, LAVA[0])
            if hot[x]:                                       # 밝은 흐름 (이음매에서 끊기지 않는 점선)
                far.put(x, yc, LAVA[2])
    for (x, y) in scatter(rng, 14, 0, TW, 30, 176, 20):
        if far.get(x, y) is None:
            far.put(x, y, LAVA[2] if rng.random() < 0.4 else LAVA[1])
    # 중경: 현무암 기둥 무리 · 기둥 밑 용암 웅덩이 (계단식 빛) · 불티
    #       현무암 = 차가운 숯빛 회색 (이 챕터 골렘·고대 골렘 _alt가 갈색이라 갈색 기둥 앞에서는 묻힌다)
    BAS = [(16, 14, 20), (26, 22, 32), (38, 32, 44), (54, 46, 60), (82, 66, 74)]
    GLOW = [(110, 34, 18), (140, 46, 22)]
    halo(mid, 112, SKY_H - 1, [(26, 10, GLOW[0]), (17, 6, GLOW[1])])
    for (x, h0) in ((40, 30), (176, 20)):
        halo(mid, x, SKY_H - 1, [(30, 9, GLOW[0])])
    basalt_cluster(mid, 8, SKY_H - 1, [(10, 44), (11, 70), (12, 92), (11, 78), (12, 100), (11, 64), (10, 46), (9, 30)],
                   BAS, rng)
    basalt_cluster(mid, 154, SKY_H - 1, [(10, 36), (12, 58), (11, 70), (10, 50), (9, 32)], BAS, rng)
    basalt_cluster(mid, 222, SKY_H - 1, [(10, 26), (11, 38), (9, 22)], BAS, rng)
    for (x0, x1) in ((6, 86), (152, 205), (220, 251)):       # 기둥 밑 빛나는 틈
        for x in range(x0, x1):
            if (x * 7) % 11 < 4:
                mid.put(x, SKY_H - 1, LAVA[1])
                if (x * 7) % 11 == 1:
                    mid.put(x, SKY_H - 2, LAVA[0])
    for x in range(98, 128):                                 # 용암 웅덩이
        d = abs(x - 112.5)
        for y in range(SKY_H - 3 + (d > 12), SKY_H):
            mid.put(x, y, LAVA[2] if y == SKY_H - 3 and d < 9 else LAVA[1])
    for x in range(97, 129):
        if mid.get(x, SKY_H - 4) in GLOW or mid.get(x, SKY_H - 4) is None:
            mid.put(x, SKY_H - 4 + (abs(x - 112.5) > 12), LAVA[0])
    for (x, y) in scatter(rng, 12, 0, TW, 90, 214, 20):
        if mid.get(x, y) is None:
            mid.put(x, y, LAVA[2] if rng.random() < 0.4 else LAVA[1])
    # 땅: 빛나는 용암 가장자리 · 금 간 검은 바위판 · 용암이 흐르는 금 · 불티
    soil, alt = C["ground"], C["groundAlt"]
    G = Layer(GROUND_H, soil)
    LIP = [(96, 36, 24), (150, 50, 26), C["grass"]]
    SHADOW = (32, 22, 20)
    turf_rows(G, [soil, alt], [5, 15, 28, 44], rng, amp=1.4)
    ground_lip(G, LIP, 3, rng, SHADOW, teeth=(1, 2))
    embedded_stones(G, 6, [SHADOW, BAS[1], BAS[2], BAS[3], BAS[4]], rng)
    for (x, y) in scatter(rng, 12, 0, TW, 10, 60, 22):
        px, py = x, y
        hot = rng.random() < 0.5
        for k in range(rng.randint(3, 6)):
            nx, ny = px + rng.choice((-4, -3, 3, 4, 5)), py + rng.choice((-1, 0, 1, 2))
            ny = max(8, min(62, ny))
            for (lx, ly) in line(px, py, nx, ny):
                G.put(lx, ly, LAVA[1] if hot else SHADOW)
                if hot:
                    G.put(lx, ly + 1, LAVA[0])
            px, py = nx, ny
    for (x, y) in scatter(rng, 8, 0, TW, 10, 62, 24):
        pebble(G, x, y, 4 + (y > 40) * 2, 3, [SHADOW, BAS[2], BAS[3]])
    for (x, y) in scatter(rng, 8, 0, TW, 8, 62, 18):
        G.put(x, y, LAVA[2])
    return far, mid, G


CHAPTER_FUNCS = {1: ch01, 2: ch02, 3: ch03, 4: ch04, 5: ch05, 6: ch06, 7: ch07, 8: ch08, 9: ch09, 10: ch10}


# ---------------------------------------------------------------- 검토 그림
FONT = {
    "A": ["010", "101", "111", "101", "101"], "B": ["110", "101", "110", "101", "110"],
    "C": ["011", "100", "100", "100", "011"], "D": ["110", "101", "101", "101", "110"],
    "E": ["111", "100", "110", "100", "111"], "F": ["111", "100", "110", "100", "100"],
    "G": ["011", "100", "101", "101", "011"], "H": ["101", "101", "111", "101", "101"],
    "I": ["111", "010", "010", "010", "111"], "J": ["001", "001", "001", "101", "010"],
    "K": ["101", "101", "110", "101", "101"], "L": ["100", "100", "100", "100", "111"],
    "M": ["10001", "11011", "10101", "10001", "10001"], "N": ["1001", "1101", "1011", "1001", "1001"],
    "O": ["010", "101", "101", "101", "010"], "P": ["110", "101", "110", "100", "100"],
    "Q": ["010", "101", "101", "110", "011"], "R": ["110", "101", "110", "101", "101"],
    "S": ["011", "100", "010", "001", "110"], "T": ["111", "010", "010", "010", "010"],
    "U": ["101", "101", "101", "101", "111"], "V": ["101", "101", "101", "101", "010"],
    "W": ["10001", "10001", "10101", "11011", "10001"], "X": ["101", "101", "010", "101", "101"],
    "Y": ["101", "101", "010", "010", "010"], "Z": ["111", "001", "010", "100", "111"],
    "0": ["111", "101", "101", "101", "111"], "1": ["01", "11", "01", "01", "01"],
    "2": ["111", "001", "111", "100", "111"], "3": ["111", "001", "011", "001", "111"],
    "4": ["101", "101", "111", "001", "001"], "5": ["111", "100", "111", "001", "111"],
    "6": ["111", "100", "111", "101", "111"], "7": ["111", "001", "001", "010", "010"],
    "8": ["111", "101", "111", "101", "111"], "9": ["111", "101", "111", "001", "111"],
    " ": ["0", "0", "0", "0", "0"], "-": ["00", "00", "11", "00", "00"], "/": ["001", "001", "010", "100", "100"],
    "+": ["000", "010", "111", "010", "000"], "=": ["000", "111", "000", "111", "000"], ".": ["0", "0", "0", "0", "1"],
}


def text(cv, s, x, y, c, scale=2):
    cx = x
    for ch in s:
        g = FONT.get(ch, FONT[" "])
        for gy, row in enumerate(g):
            for gx, bit in enumerate(row):
                if bit == "1":
                    for dy in range(scale):
                        for dx in range(scale):
                            cv.set(cx + gx * scale + dx, y + gy * scale + dy, c)
        cx += (len(g[0]) + 1) * scale
    return cx


def sky_rows(top, bottom, h=SKY_H, bands=6):
    """게임의 PixelTextures.Sky와 같은 계단 띠 (위 = skyTop, 땅선 = skyBottom)."""
    rows = []
    for r in range(h):
        t = 1 - r / (h - 1)
        s = min(1.0, math.floor(t * bands) / (bands - 1))
        rows.append(tuple(int(bottom[i] + (top[i] - bottom[i]) * s) for i in range(3)))
    return rows


def cell(path, size):
    sheet = V.load_png(path)
    out = Canvas(size, size)
    for y in range(size):
        for x in range(size):
            out.px[y * size + x] = sheet.get(x, y)
    return out


def composite(C, layers, hero, mon, scroll=300, w=400):
    """게임 화면처럼: 하늘 띠 → 원경·중경(땅선 위) → 땅 (겹마다 흐름 비율만큼 밀린 위치) → 용사(x 92)·몬스터(x 250)."""
    H = SKY_H + GROUND_H
    cv = Canvas(w, H)
    for y, c in enumerate(sky_rows(C["skyTop"], C["skyBottom"])):
        for x in range(w):
            cv.px[y * w + x] = c + (255,)
    for (name, factor), L in zip(LAYERS, layers):
        off = int(scroll * factor) % TW
        y0 = SKY_H if name == "ground" else 0
        for (x, y), c in L.px.items():
            sx = (x - off) % TW
            while sx < w:
                cv.px[(y0 + y) * w + sx] = c + (255,)
                sx += TW
    if hero:
        cv.blit(hero, 92 - 64, SKY_H - 1 - 127)
    if mon:
        cv.blit(mon, 250 - 48, SKY_H - 1 - 95)
    return cv


# ---------------------------------------------------------------- 실행
def load_chapters():
    with open(CHAPTERS_JSON, encoding="utf-8") as f:
        data = json.load(f)
    out = []
    for i, ch in enumerate(data["chapters"]):
        C = {k: hexc(ch[k]) for k in ("skyTop", "skyBottom", "grass", "ground", "groundAlt")}
        C.update(id=i + 1, name=ch["name"], monsters=ch["monsters"])
        out.append(C)
    return out


EN = ["GRASSLAND", "LAKESIDE", "CAVE", "DEEP CAVE", "GOBLIN VILLAGE", "VOLCANO FOOTHILLS", "GRAVEYARD",
      "CURSED CASTLE", "ROCKY MOUNTAIN", "LAVA FIELD"]


def pad(text, width, right=False):
    """한글(전각 2칸)을 고려한 칸 맞춤."""
    w = sum(2 if unicodedata.east_asian_width(ch) in "WF" else 1 for ch in str(text))
    fill = " " * max(0, width - w)
    return fill + str(text) if right else str(text) + fill


def luma(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def zone_brightness(L, y0=120):
    """캐릭터가 서는 높이(y 120~223)에서 가장 밝은 칸의 밝기. 겹이 흐르므로 모든 열을 본다."""
    return max((luma(c) for (x, y), c in L.px.items() if y >= y0), default=0)


def seam_ok(L):
    """이음매(열 255 → 0)에서 색이 바뀌는 줄 수가 타일 안쪽 이웃 열들보다 튀지 않는지."""
    def diff(x):
        return sum(1 for y in range(L.h) if L.px.get((x, y)) != L.px.get(((x + 1) % TW, y)))
    inner = sorted(diff(x) for x in range(TW - 1))
    return diff(TW - 1) <= inner[int(len(inner) * 0.97)]


def main():
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except (AttributeError, ValueError):
        pass
    os.makedirs(OUT_DIR, exist_ok=True)
    chapters = load_chapters()
    hero = cell(os.path.join(ROOT, "Art", "hero", "hero_v2_anim_sheet.png"), 128)
    results = []
    print(pad("챕터", 16) + "".join(pad(h, 7, True) for h in ("원경", "중경", "땅", "합계")) + pad("밝기", 8, True)
          + "  이음매")
    for C in chapters:
        fn = CHAPTER_FUNCS.get(C["id"])
        if fn is None:
            continue
        layers = fn(C)
        far, mid, gr = layers
        assert len(gr.px) == TW * GROUND_H, "땅은 빈 칸 없이 채워야 함"
        nn = f"{C['id']:02d}"
        for (name, _), L in zip(LAYERS, layers):
            L.canvas().save(os.path.join(OUT_DIR, f"ch{nn}_{name}.png"))
        counts = [len(L.colors()) for L in layers]
        total = len(far.colors() | mid.colors() | gr.colors())
        bright = max(zone_brightness(far), zone_brightness(mid))
        seams = "OK" if all(seam_ok(L) for L in layers) else "확인 필요"
        print(pad(f"{nn} {C['name']}", 16) + "".join(pad(n, 7, True) for n in counts + [total])
              + pad(f"{bright:.0f}", 8, True) + "  " + seams)
        mons = [m for m in C["monsters"] if m["species"] != "bat"] or C["monsters"]
        m = mons[0]
        mon = cell(os.path.join(ROOT, "Art", "monsters", f"{m['species']}{'_alt' if m['alt'] else ''}_anim_sheet.png"), 96)
        results.append((C, layers, composite(C, layers, hero, mon), counts, total))
    print("밝기 = 캐릭터 높이(y 120~223)에서 원경·중경의 가장 밝은 칸 (0~255, 흰색에 가까운 230 넘으면 다시 볼 것)")
    meta = {"tile_width": TW, "layers": [{"name": n, "factor": f} for n, f in LAYERS],
            "chapters": [{"id": C["id"], "name": C["name"], "far": f"ch{C['id']:02d}_far.png",
                          "mid": f"ch{C['id']:02d}_mid.png", "ground": f"ch{C['id']:02d}_ground.png"}
                         for C in chapters]}
    with open(os.path.join(OUT_DIR, "backgrounds.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
        f.write("\n")
    sheet(results)


def sheet(results):
    S = 2
    cw, chh = 400 * S, 288 * S
    pad, lab, head = 16, 26, 40
    cols = 2
    rows = (len(results) + cols - 1) // cols
    W = cols * cw + (cols + 1) * pad
    H = head + rows * (chh + lab) + (rows + 1) * pad
    BG = (20, 22, 32)
    sh = Canvas(W, H, BG + (255,))
    text(sh, "IDLE BATTLE BACKGROUNDS V1  -  400X288 AT 2X  -  FAR 0.2 / MID 0.5 / GROUND 1.0", pad, 14,
         (232, 240, 250), 3)
    for i, (C, layers, comp, counts, total) in enumerate(results):
        cx = pad + (i % cols) * (cw + pad)
        cy = head + pad + (i // cols) * (chh + lab + pad)
        label = f"{C['id']:02d} {EN[C['id'] - 1]}   COLORS {counts[0]}+{counts[1]}+{counts[2]} = {total}"
        text(sh, label, cx, cy + 4, (246, 204, 94), 3)
        sh.blit(comp, cx, cy + lab, S)
    sh.save(os.path.join(DOCS_IMG, "backgrounds_v1.png"))
    print("검토 그림:", os.path.join(DOCS_IMG, "backgrounds_v1.png"), f"{W}x{H}")


if __name__ == "__main__":
    main()
