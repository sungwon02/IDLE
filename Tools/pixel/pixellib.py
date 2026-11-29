"""픽셀 아트용 공용 도구 (외부 라이브러리 없음).

- Canvas: RGBA 픽셀 캔버스, PNG 저장, 확대 붙이기
- 도형 마스크: 다각형·타원·굵은 선분
- shade_regions: 재질별 명암 단계(램프)로 영역을 칠하는 간단한 방향광 명암
- outline_sprite: 선택적 외곽선(빛 받는 위·왼쪽은 밝게, 아래·오른쪽은 어둡게)
"""
import base64
import math
import os
import struct
import zlib


def png_bytes(w, h, px):
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            raw.extend(px[y * w + x])

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    return (b"\x89PNG\r\n\x1a\n"
            + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
            + chunk(b"IEND", b""))


class Canvas:
    def __init__(self, w, h, bg=(0, 0, 0, 0)):
        self.w, self.h = w, h
        self.px = [bg] * (w * h)

    def inside(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h

    def set(self, x, y, c):
        if self.inside(x, y):
            if len(c) == 3:
                c = (c[0], c[1], c[2], 255)
            self.px[y * self.w + x] = c

    def get(self, x, y):
        return self.px[y * self.w + x]

    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.set(x, y, c)

    def frame_rect(self, x0, y0, x1, y1, c, t=1, dash=0):
        for i in range(t):
            for x in range(x0, x1 + 1):
                if not dash or ((x - x0) // dash) % 2 == 0:
                    self.set(x, y0 + i, c)
                    self.set(x, y1 - i, c)
            for y in range(y0, y1 + 1):
                if not dash or ((y - y0) // dash) % 2 == 0:
                    self.set(x0 + i, y, c)
                    self.set(x1 - i, y, c)

    def blit(self, spr, ox, oy, scale=1):
        for y in range(spr.h):
            for x in range(spr.w):
                c = spr.get(x, y)
                if c[3] == 0:
                    continue
                for dy in range(scale):
                    for dx in range(scale):
                        self.set(ox + x * scale + dx, oy + y * scale + dy, c)

    def checker(self, cell, a=(236, 236, 242), b=(250, 250, 252)):
        for y in range(self.h):
            for x in range(self.w):
                self.set(x, y, a if ((x // cell) + (y // cell)) % 2 else b)

    def save(self, path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(png_bytes(self.w, self.h, self.px))

    def b64(self):
        return base64.b64encode(png_bytes(self.w, self.h, self.px)).decode()


# ---------------------------------------------------------------- 도형 마스크
def mask_polygon(w, h, pts):
    """다각형 안에 픽셀 중심이 들어가는 칸들 (짝홀 규칙)."""
    out = set()
    n = len(pts)
    for y in range(h):
        cy = y + 0.5
        xs = []
        for i in range(n):
            (x1, y1), (x2, y2) = pts[i], pts[(i + 1) % n]
            if (y1 <= cy < y2) or (y2 <= cy < y1):
                xs.append(x1 + (cy - y1) * (x2 - x1) / (y2 - y1))
        xs.sort()
        for i in range(0, len(xs) - 1, 2):
            for x in range(math.ceil(xs[i] - 0.5), math.floor(xs[i + 1] - 0.5) + 1):
                if 0 <= x < w:
                    out.add((x, y))
    return out


def mask_ellipse(w, h, cx, cy, rx, ry):
    out = set()
    for y in range(max(0, int(cy - ry - 1)), min(h, int(cy + ry + 2))):
        for x in range(max(0, int(cx - rx - 1)), min(w, int(cx + rx + 2))):
            if ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1.0:
                out.add((x, y))
    return out


def mask_segment(w, h, x0, y0, x1, y1, r):
    """굵기 2r 선분 (끝은 둥글게)."""
    out = set()
    dx, dy = x1 - x0, y1 - y0
    L2 = dx * dx + dy * dy or 1
    for y in range(max(0, int(min(y0, y1) - r - 1)), min(h, int(max(y0, y1) + r + 2))):
        for x in range(max(0, int(min(x0, x1) - r - 1)), min(w, int(max(x0, x1) + r + 2))):
            px, py = x + 0.5, y + 0.5
            t = max(0.0, min(1.0, ((px - x0) * dx + (py - y0) * dy) / L2))
            qx, qy = x0 + t * dx, y0 + t * dy
            if (px - qx) ** 2 + (py - qy) ** 2 <= r * r:
                out.add((x, y))
    return out


# ---------------------------------------------------------------- 명암
def _distance_inside(mask, cap):
    """영역 밖까지의 4방향 거리 (cap까지)."""
    dist = {}
    frontier = []
    for (x, y) in mask:
        if any((x + dx, y + dy) not in mask for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            dist[(x, y)] = 1
            frontier.append((x, y))
    d = 1
    while frontier and d < cap:
        d += 1
        nxt = []
        for (x, y) in frontier:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                p = (x + dx, y + dy)
                if p in mask and p not in dist:
                    dist[p] = d
                    nxt.append(p)
        frontier = nxt
    for p in mask:
        dist.setdefault(p, cap)
    return dist


def shade_regions(w, h, regions):
    """regions: z 순서(뒤→앞) 목록. 각 항목 dict(name, mask, ramp, base, hi=1, lo=2).
    반환: (색 맵 dict[(x,y)] -> rgb, 소유 영역 맵 dict[(x,y)] -> index)."""
    owner = {}
    for i, r in enumerate(regions):
        for p in r["mask"]:
            owner[p] = i
    colors = {}
    for i, r in enumerate(regions):
        ramp, base = r["ramp"], r["base"]
        dist = _distance_inside(r["mask"], 3)

        def hh(p):
            return dist.get(p, 0)

        for p in r["mask"]:
            if owner.get(p) != i:
                continue
            x, y = p
            gx = hh((x + 1, y)) - hh((x - 1, y))
            gy = hh((x, y + 1)) - hh((x, y - 1))
            s = gx + gy
            tone = base
            d = dist[p]
            if d == 1 and s >= 3:
                tone = base + r.get("hi", 1) + 1
            elif d == 1 and s >= 1:
                tone = base + r.get("hi", 1)
            elif s <= -3:
                tone = base - r.get("lo", 2)
            elif s <= -1:
                tone = base - 1
            # 앞에 있는 영역이 위·왼쪽을 가리면 그림자 한 단계
            for dx, dy in ((-1, 0), (0, -1), (-1, -1)):
                q = owner.get((x + dx, y + dy))
                if q is not None and q > i and regions[q].get("casts", True):
                    tone -= 1
                    break
            tone = max(r.get("min", 0), min(len(ramp) - 1, tone))
            colors[p] = ramp[tone]
    return colors, owner


def outline_sprite(cv, owner_ramp, dark):
    """투명 칸 중 그림과 맞닿은 칸에 외곽선. 위·왼쪽(빛 받는 쪽)은 재질의 어두운 색, 나머지는 공통 어두운 색."""
    w, h = cv.w, cv.h
    filled = [[cv.get(x, y)[3] > 0 for x in range(w)] for y in range(h)]
    out = []
    for y in range(h):
        for x in range(w):
            if filled[y][x]:
                continue
            lit_side = None
            dark_side = False
            for dx, dy in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and filled[ny][nx]:
                    if (dx, dy) in ((1, 0), (0, 1)):     # 그림이 오른쪽·아래 → 이 칸은 위·왼쪽 외곽
                        lit_side = owner_ramp.get((nx, ny))
                    else:
                        dark_side = True
            if lit_side is None and not dark_side:
                continue
            if lit_side is not None and not dark_side:
                out.append((x, y, lit_side[1]))
            else:
                out.append((x, y, dark))
    for x, y, c in out:
        cv.set(x, y, c)
