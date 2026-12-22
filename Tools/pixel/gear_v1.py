#!/usr/bin/env python3
"""장비 그림 v1 — 무기 24종(용사가 든 모습 + 아이콘)과 방어구(몸통 갑옷) 아이콘 24종 (D78·D81·D82).

실행 (프로젝트 루트에서):  python -I Tools/pixel/gear_v1.py
출력
- Art/hero/weapons/hero_v2_<등급>_<단계>_sheet.png   무기마다 용사 애니메이션 시트 24장. 칸·줄·프레임 순서가 기본 시트
  (Art/hero/hero_v2_anim_sheet.png)와 같아서 메타데이터는 Art/hero/hero_v2_anim.json 하나를 같이 쓴다.
- Art/items/items_sheet.png, Art/items/items.json   장비 아이콘 48종 (칸 32×32. 1줄 무기 · 2줄 방어구, 왼쪽부터 순위
  0 = 일반4 … 23 = 초월1 — EquipmentCatalog의 순위와 같음)
- Docs/images/gear_v1_weapons.png   검토용: 무기 24종 (줄 = 등급 일반→초월, 칸 = 4단계 검 · 3단계 도끼 · 2단계 망치 · 1단계 대검),
  칸마다 대기·공격(타격 프레임) 2배
- Docs/images/gear_v1_icons.png     검토용: 아이콘 48종 3배, 게임과 같은 장비 칸(40×40, 아이콘 1px 위) 위 (왼쪽 무기 · 오른쪽 방어구,
  줄 = 단계 4→1, 칸 = 등급 일반→초월)
- Docs/images/gear_v1_preview.png   검토용 움직이는 미리보기 (APNG, 2배): 24종이 공격 5프레임 뒤 대기 자세로 쉼

그리는 방식 (03_art_guide §3): hero_anim.py의 22자세(손 위치·무기 각도)를 그대로 쓰고 무기만 바꿔 프레임마다 새로 찍는다.
완성된 그림을 돌리거나 늘리지 않는다. 무기는 손 가운데를 원점으로 한 (t, n) 좌표의 도형으로 정의한다:
t = 무기 방향(손잡이 → 끝), n = 그 수직(휘두를 때 앞서는 쪽 = 도끼날 쪽). 아이콘은 같은 도형을 45도로 놓고 32×32에
들어가게 도형 크기를 줄여 새로 찍는다 (보스처럼 도형을 다시 찍는 것이지 그림을 줄이는 것이 아님).
같은 공격 동작·잔상을 모든 무기가 쓴다 (D81). 쓰러진 뒤 바닥에 놓인 무기는 바닥(127) 아래로 들어가지 않게 들어 올린다.
"""
import json
import math
import os
import sys
from multiprocessing import Pool

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_anim as A  # noqa: E402  자세·용사 그리기 (무기만 바꿔 끼움)
import hero_v2 as V  # noqa: E402  팔레트
import ui_v1 as UI  # noqa: E402  검토 그림의 장비 칸(slot) 틀
from pixellib import Canvas, mask_ellipse, mask_polygon, mask_segment, outline_sprite, shade_regions  # noqa: E402

ROOT = A.ROOT
ART_W = os.path.join(ROOT, "Art", "hero", "weapons")
ART_I = os.path.join(ROOT, "Art", "items")
DOCS_IMG = A.DOCS_IMG
GRADE_KEYS = ["common", "rare", "epic", "unique", "legendary", "transcend"]   # EquipmentCatalog.GradeKeys와 같음
GRADE_KO = ["일반", "희귀", "에픽", "유니크", "레전더리", "초월"]
GRADE_UI = [(190, 195, 210), (100, 170, 255), (190, 120, 255), (255, 222, 80), (255, 150, 50), (255, 86, 86)]  # EquipView 등급 색
KIND_OF_STEP = {4: "검", 3: "도끼", 2: "망치", 1: "대검"}   # D81
ICON = 32

# ---------------------------------------------------------------- 팔레트 (0 어두움 → 4 밝음)
# 용사·UI 재질을 먼저 쓰고, 없는 색(보라·보랏빛 강철·불꽃·진홍)만 더한다.
OUTLINE = V.OUTLINE
STEEL, BLADE, GOLD, RED, BLUE, LEATHER, PANTS = V.STEEL, V.BLADE, V.GOLD, V.RED, V.BLUE, V.LEATHER, V.PANTS
NAVY = UI.NAVY
WHITE = (255, 255, 255)
PURPLE = [(34, 16, 56), (62, 32, 100), (98, 56, 150), (140, 96, 198), (190, 152, 236)]
ARCANE = [(54, 44, 90), (104, 90, 156), (156, 142, 208), (204, 194, 240), (244, 240, 255)]
FLAME = [(96, 22, 14), (166, 46, 18), (224, 96, 28), (250, 156, 52), (255, 224, 128)]
CRIMSON = [(62, 8, 28), (118, 14, 42), (182, 28, 54), (232, 74, 88), (255, 164, 166)]
GLOW = (236, 214, 255)                       # 에픽 룬 빛


# ================================================================ 무기 좌표
class Local:
    """무기 좌표 (t, n) → 화면 좌표. k: 도형 크기 배율 (아이콘용 — 도형을 작게 다시 찍음)."""

    def __init__(self, c, U, N, w, h, k=1.0):
        self.c, self.U, self.N, self.w, self.h, self.k = c, U, N, w, h, k
        self.parts = []
        self.marks = []

    def L(self, t, n):
        k = self.k
        return (self.c[0] + k * (t * self.U[0] + n * self.N[0]), self.c[1] + k * (t * self.U[1] + n * self.N[1]))

    def inv(self, x, y):
        dx, dy = x - self.c[0], y - self.c[1]
        return (dx * self.U[0] + dy * self.U[1]) / self.k, (dx * self.N[0] + dy * self.N[1]) / self.k

    def poly(self, pts):
        return mask_polygon(self.w, self.h, [self.L(t, n) for t, n in pts])

    def seg(self, t0, n0, t1, n1, r):
        a, b = self.L(t0, n0), self.L(t1, n1)
        return mask_segment(self.w, self.h, a[0], a[1], b[0], b[1], max(0.75, r * self.k))

    def path(self, pts, r):
        out = set()
        for a, b in zip(pts, pts[1:]):
            out |= self.seg(a[0], a[1], b[0], b[1], r)
        return out

    def disc(self, t, n, r):
        x, y = self.L(t, n)
        rr = max(0.75, r * self.k)
        return mask_ellipse(self.w, self.h, x, y, rr, rr)

    def part(self, name, mask, ramp, layer="front", base=2, **kw):
        self.parts.append(dict(name=name, mask=mask, ramp=ramp, layer=layer, base=base, **kw))

    # ---- 세부 (명암을 칠한 뒤, 그 영역이 맨 앞에 보이는 칸에만)
    def paint(self, names, fn):
        """fn(t, n, x, y) → 색 또는 None."""
        self.marks.append(("fn", tuple(names), fn))

    def dot(self, t, n, color, names):
        self.marks.append(("dot", t, n, color, tuple(names)))

    def line(self, t0, n0, t1, n1, color, names):
        steps = max(1, int(math.hypot(t1 - t0, n1 - n0) / 0.35))
        for i in range(steps + 1):
            u = i / steps
            self.dot(t0 + (t1 - t0) * u, n0 + (n1 - n0) * u, color, names)

    def edge(self, names, side, color):
        """가장자리: side "lit" = 위·왼쪽(빛 받는 쪽) 바깥과 닿은 칸, "+n"·"-n" = 그 방향 바깥과 닿은 칸."""
        self.marks.append(("edge", tuple(names), side, color))

    def spark(self, t, n, names, arm=None):
        """반짝임: 가운데 흰색 + 위아래·양옆 한 칸 (화면 기준 + 모양)."""
        self.marks.append(("spark", t, n, tuple(names), arm))


def apply_marks(cv, g, name_at, mask_of):
    for m in g.marks:
        kind = m[0]
        if kind == "fn":
            _, names, fn = m
            for name in names:
                for (x, y) in mask_of.get(name, ()):
                    if name_at.get((x, y)) != name:
                        continue
                    t, n = g.inv(x + 0.5, y + 0.5)
                    col = fn(t, n, x, y)
                    if col is not None:
                        cv.set(x, y, col)
        elif kind == "dot":
            _, t, n, col, names = m
            x, y = g.L(t, n)
            q = (math.floor(x), math.floor(y))
            if name_at.get(q) in names:
                cv.set(q[0], q[1], col)
        elif kind == "edge":
            _, names, side, col = m
            if side == "lit":
                d = None
            else:
                s = 1 if side == "+n" else -1
                d = (round(s * g.N[0]), round(s * g.N[1]))
            for name in names:
                mk = mask_of.get(name, set())
                for (x, y) in mk:
                    if name_at.get((x, y)) != name:
                        continue
                    if d is None:
                        hit = (x - 1, y) not in mk and (x, y - 1) not in mk
                    else:
                        hit = (x + d[0], y + d[1]) not in mk
                    if hit:
                        cv.set(x, y, col)
        elif kind == "spark":
            _, t, n, names, arm = m
            x, y = g.L(t, n)
            q = (math.floor(x), math.floor(y))
            if name_at.get(q) not in names:
                continue
            cv.set(q[0], q[1], WHITE)
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                p = (q[0] + dx, q[1] + dy)
                if name_at.get(p) in names:
                    cv.set(p[0], p[1], arm or CRIMSON[4])


# ---------------------------------------------------------------- 도형 도우미
def box(t0, t1, n0, n1, ch=0.0):
    if ch <= 0:
        return [(t0, n0), (t1, n0), (t1, n1), (t0, n1)]
    return [(t0 + ch, n0), (t1 - ch, n0), (t1, n0 + ch), (t1, n1 - ch), (t1 - ch, n1), (t0 + ch, n1), (t0, n1 - ch),
            (t0, n0 + ch)]


def blade(g, t0, t1, wfn, tip, ramp, base=2, name="w_blade", cut=None):
    """칼날: t0(코등이)에서 t1(칼끝)까지 반폭 wfn(t), 마지막 tip 동안 한 점으로 좁아진다."""
    ts = [t0 + 0.5 * i for i in range(int((t1 - t0) / 0.5) + 1)]
    if ts[-1] < t1:
        ts.append(t1)

    def half(t):
        w = wfn(t)
        if t > t1 - tip:
            w *= max(0.0, (t1 - t) / tip)
        return w

    m = g.poly([(t, -half(t)) for t in ts] + [(t, half(t)) for t in reversed(ts)])
    if cut:
        m -= cut
    g.part(name, m, ramp, base=base, casts=False)
    return m


def stripes(g, name, color, period=1.6):
    """손잡이에 감은 끈 (무기 방향으로 번갈아)."""
    g.paint([name], lambda t, n, x, y: color if math.floor(t / period) % 2 == 0 else None)


def star_pts(t, n, Rt, Rn, r, k=4, rot=0.0):
    """별 다각형: 바깥 꼭짓점은 t·n 방향 반지름 Rt·Rn인 타원 위, 안쪽은 반지름 r."""
    pts = []
    for i in range(2 * k):
        a = math.radians(rot + i * 180.0 / k)
        if i % 2 == 0:
            pts.append((t + Rt * math.cos(a), n + Rn * math.sin(a)))
        else:
            pts.append((t + r * math.cos(a), n + r * math.sin(a)))
    return pts


# ================================================================ 무기 24종 (D81: 4단계 검 · 3단계 도끼 · 2단계 망치 · 1단계 대검)
DESIGNS = {}


def design(grade, step, label):
    def deco(fn):
        DESIGNS[(grade, step)] = (label, fn)
        return fn
    return deco


# ---- 일반: 철·나무, 장식 없는 실용품
@design(0, 4, "낡은 철검")
def _w(g):
    g.part("w_grip", g.seg(-3.6, 0, 3.6, 0, 1.15), LEATHER, layer="back")
    stripes(g, "w_grip", LEATHER[1])
    blade(g, 4.6, 31.2, lambda t: 1.45, 2.6, STEEL, cut=g.disc(16.0, 2.0, 0.8) | g.disc(23.5, -2.0, 0.7))
    g.edge(["w_blade"], "lit", STEEL[4])
    g.part("w_guard", g.seg(4.0, -3.5, 4.0, 3.5, 1.05), STEEL)
    g.part("w_pommel", g.disc(-4.4, 0, 1.5), STEEL)


@design(0, 3, "나무꾼 도끼")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 26.0, 0, 1.15), LEATHER, layer="back")
    head = g.poly([(19.0, -1.7), (25.5, -1.7), (25.5, 1.7), (27.0, 4.2), (27.6, 7.8), (25.0, 8.5), (21.6, 8.7),
                   (18.0, 8.1), (16.4, 6.8), (18.8, 2.6)])
    g.part("w_head", head, STEEL, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: STEEL[3] if n > 6.4 else None)
    g.edge(["w_head"], "+n", STEEL[4])
    g.part("w_poll", g.poly([(19.8, -1.6), (24.6, -1.6), (24.2, -3.5), (20.2, -3.5)]), STEEL, base=1)


@design(0, 2, "쇠망치")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 21.0, 0, 1.2), LEATHER, layer="back")
    g.part("w_head", g.poly(box(20.0, 27.0, -4.6, 4.6, 1.0)), STEEL, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: STEEL[1] if abs(n) > 3.7 else None)
    g.part("w_ring", g.seg(19.2, -1.7, 19.2, 1.7, 0.85), STEEL, base=1)


@design(0, 1, "철 대검")
def _w(g):
    g.part("w_grip", g.seg(-6.8, 0, 3.8, 0, 1.25), LEATHER, layer="back")
    stripes(g, "w_grip", LEATHER[1])
    blade(g, 5.1, 35.0, lambda t: 2.3, 3.0, STEEL)
    g.line(7.0, 0, 30.5, 0, STEEL[1], ["w_blade"])
    g.edge(["w_blade"], "lit", STEEL[4])
    g.part("w_guard", g.seg(4.5, -5.0, 4.5, 5.0, 1.3), STEEL)
    g.part("w_pommel", g.disc(-7.6, 0, 1.9), STEEL)


# ---- 희귀: 밝은 강철 + 파랑
@design(1, 4, "강철 기사검")
def _w(g):
    g.part("w_grip", g.seg(-3.9, 0, 3.9, 0, 1.2), BLUE, layer="back")
    stripes(g, "w_grip", BLUE[1])
    blade(g, 5.0, 34.7, lambda t: 1.65, 3.2, BLADE)
    g.line(6.6, 0, 28.5, 0, BLADE[1], ["w_blade"])
    g.edge(["w_blade"], "lit", BLADE[4])
    g.part("w_guard", g.path([(6.3, -4.9), (4.4, -3.7), (4.4, 3.7), (6.3, 4.9)], 1.1), BLADE)
    g.dot(4.4, 0, BLUE[4], ["w_guard"])
    g.part("w_pommel", g.disc(-4.8, 0, 1.9), BLUE, base=3)


@design(1, 3, "수염 도끼")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 26.6, 0, 1.15), LEATHER, layer="back")
    g.part("w_wrap", g.seg(-4.4, 0, 4.2, 0, 1.3), BLUE, layer="back")
    stripes(g, "w_wrap", BLUE[1])
    head = g.poly([(20.4, -1.8), (26.0, -1.8), (26.0, 1.8), (27.7, 5.0), (28.1, 8.6), (25.4, 9.0), (22.0, 8.1),
                   (18.2, 7.8), (14.0, 8.9), (12.7, 7.4), (16.2, 4.8), (19.4, 1.8)])
    g.part("w_head", head, BLADE, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: BLADE[3] if n > 6.6 else None)
    g.edge(["w_head"], "+n", WHITE)
    g.dot(22.4, 0, BLUE[3], ["w_head"])
    g.dot(24.4, 0, BLUE[3], ["w_head"])
    g.part("w_cap", g.disc(27.2, 0, 1.6), BLUE, base=3)


@design(1, 2, "전투 망치")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 24.0, 0, 1.15), LEATHER, layer="back")
    g.part("w_band", g.seg(-4.4, 0, 4.2, 0, 1.3) | g.seg(10.0, 0, 11.4, 0, 1.35), BLUE, layer="back")
    face = g.poly(box(20.2, 26.2, -1.6, 5.8, 0.9))
    spike = g.poly([(20.9, -1.5), (25.5, -1.5), (23.3, -7.8)])
    g.part("w_head", face | spike, BLADE, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: BLADE[1] if n > 4.9 else (BLUE[2] if 22.6 <= t <= 23.8 and n > -1.4 else None))
    g.edge(["w_head"], "lit", WHITE)
    g.part("w_top", g.poly([(25.9, -1.2), (30.4, 0.0), (25.9, 1.2)]), BLADE, base=3, casts=False)


@design(1, 1, "청강 대검")
def _w(g):
    g.part("w_grip", g.seg(-7.0, 0, 3.9, 0, 1.25), BLUE, layer="back")
    stripes(g, "w_grip", BLUE[1])
    blade(g, 5.3, 35.3, lambda t: 2.45, 3.4, BLADE)
    g.paint(["w_blade"], lambda t, n, x, y: BLUE[2] if abs(n) < 0.9 and 7.0 < t < 29.5 else None)
    g.edge(["w_blade"], "lit", WHITE)
    guard = (g.path([(7.7, -6.3), (4.7, -4.3), (4.7, 4.3), (7.7, 6.3)], 1.15)
             | g.disc(8.2, -6.8, 1.35) | g.disc(8.2, 6.8, 1.35))
    g.part("w_guard", guard, BLADE)
    g.dot(4.7, 0, BLUE[4], ["w_guard"])
    g.part("w_pommel", g.disc(-8.0, 0, 2.0), BLADE, base=3)


# ---- 에픽: 보랏빛 강철 + 빛나는 룬
@design(2, 4, "룬 검")
def _w(g):
    g.part("w_grip", g.seg(-3.9, 0, 3.9, 0, 1.2), PURPLE, layer="back")
    stripes(g, "w_grip", PURPLE[0])

    def leaf(t):
        return 1.45 + 0.6 * math.sin(math.pi * min(1.0, max(0.0, (t - 5.0) / 27.0)))
    blade(g, 5.0, 34.6, leaf, 4.2, ARCANE)
    g.line(7.0, 0, 29.0, 0, PURPLE[1], ["w_blade"])
    for t in (9.0, 13.0, 17.0, 21.0, 25.0):
        g.dot(t, 0, GLOW, ["w_blade"])
    g.edge(["w_blade"], "lit", ARCANE[4])
    g.part("w_guard", g.path([(7.0, -5.0), (4.7, -3.1), (4.3, 0.0), (4.7, 3.1), (7.0, 5.0)], 1.05), PURPLE, base=3)
    g.part("w_pommel", g.disc(-4.9, 0, 1.9), PURPLE, base=3)
    g.dot(-4.9, 0, GLOW, ["w_pommel"])


@design(2, 3, "초승달 도끼")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 27.0, 0, 1.15), PURPLE, base=1, layer="back")
    g.part("w_wrap", g.seg(-4.4, 0, 4.2, 0, 1.3), PURPLE, layer="back")
    crescent = (g.disc(22.0, 4.4, 6.7) - g.disc(22.0, 0.6, 5.5)) | g.poly(box(19.4, 24.6, -1.9, 1.9, 0.6))
    g.part("w_head", crescent, ARCANE, casts=False)
    g.edge(["w_head"], "+n", WHITE)
    for t in (18.0, 20.5, 23.5, 26.0):                     # 날 가운데를 따라 룬 빛
        no = 4.4 + math.sqrt(max(0.0, 6.7 ** 2 - (t - 22.0) ** 2))
        ni = 0.6 + math.sqrt(max(0.0, 5.5 ** 2 - (t - 22.0) ** 2))
        g.dot(t, (no + ni) / 2, GLOW, ["w_head"])
    g.part("w_spike", g.poly([(20.2, -1.7), (23.8, -1.7), (22.0, -6.6)]), PURPLE, base=2)
    g.part("w_cap", g.disc(27.4, 0, 1.5), PURPLE, base=3)


@design(2, 2, "마력 망치")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 21.0, 0, 1.2), PURPLE, base=1, layer="back")
    g.part("w_wrap", g.seg(-4.4, 0, 4.2, 0, 1.3) | g.seg(12.0, 0, 13.4, 0, 1.35), PURPLE, layer="back")
    g.part("w_head", g.poly(box(19.6, 28.4, -5.2, 5.2, 1.4)), ARCANE, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: BLADE[3] if (20.4 <= t <= 21.2 or 26.8 <= t <= 27.6) else None)
    g.part("w_core", g.disc(24.0, 0, 2.2), PURPLE, base=3, casts=False)
    g.edge(["w_core"], "lit", GLOW)
    g.part("w_top", g.poly([(28.2, -1.6), (30.6, 0.0), (28.2, 1.6)]), ARCANE, base=3, casts=False)


@design(2, 1, "공허 대검")
def _w(g):
    g.part("w_grip", g.seg(-7.0, 0, 3.9, 0, 1.25), PURPLE, layer="back")
    stripes(g, "w_grip", PURPLE[0])
    blade(g, 5.3, 35.2, lambda t: 2.6, 4.0, ARCANE)
    g.paint(["w_blade"], lambda t, n, x, y: PURPLE[0] if abs(n) < 1.15 and 7.0 < t < 30.0 else None)
    for t in (9.0, 13.5, 18.0, 22.5, 27.0):
        g.dot(t, 0, GLOW, ["w_blade"])
    g.edge(["w_blade"], "lit", ARCANE[4])
    wing = g.path([(9.6, -6.9), (6.8, -5.8), (4.8, -3.3), (4.5, 0.0), (4.8, 3.3), (6.8, 5.8), (9.6, 6.9)], 1.15)
    g.part("w_guard", wing, ARCANE, base=3)
    g.part("w_pommel", g.disc(-8.0, 0, 2.0), PURPLE, base=3)
    g.dot(-8.0, 0, GLOW, ["w_pommel"])


# ---- 유니크: 황금 + 보석
@design(3, 4, "황금 검")
def _w(g):
    g.part("w_grip", g.seg(-3.9, 0, 3.9, 0, 1.2), RED, base=1, layer="back")
    stripes(g, "w_grip", GOLD[2])
    blade(g, 5.1, 34.7, lambda t: 1.75, 3.4, GOLD, base=3)
    g.line(7.0, 0, 28.5, 0, GOLD[2], ["w_blade"])
    g.edge(["w_blade"], "lit", WHITE)
    g.part("w_guard", g.seg(4.4, -4.6, 4.4, 4.6, 1.2) | g.disc(4.4, -5.4, 1.45) | g.disc(4.4, 5.4, 1.45), GOLD)
    g.part("w_gem", g.disc(4.4, 0, 1.4), RED, base=3, casts=False)
    g.part("w_pommel", g.disc(-5.0, 0, 2.0), GOLD, base=3)
    g.dot(-5.0, 0, RED[3], ["w_pommel"])


@design(3, 3, "황금 양날 도끼")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 27.4, 0, 1.15), LEATHER, base=1, layer="back")
    g.part("w_band", g.seg(-4.4, 0, 4.2, 0, 1.3) | g.seg(13.0, 0, 14.4, 0, 1.35), GOLD, layer="back")
    wing = [(18.0, 1.9), (15.8, 5.2), (16.4, 8.4), (22.0, 9.6), (27.6, 8.4), (28.2, 5.2), (26.0, 1.9)]
    head = g.poly(wing) | g.poly([(t, -n) for (t, n) in wing]) | g.poly(box(18.0, 26.0, -2.0, 2.0, 0.6))
    g.part("w_head", head, GOLD, base=3, casts=False)
    g.edge(["w_head"], "+n", WHITE)
    g.edge(["w_head"], "-n", GOLD[4])
    g.part("w_gem", g.disc(22.0, 0, 1.45), RED, base=3, casts=False)
    g.part("w_cap", g.disc(27.8, 0, 1.4), GOLD, base=3)


@design(3, 2, "황금 망치")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 21.0, 0, 1.2), LEATHER, base=1, layer="back")
    g.part("w_band", g.seg(-4.4, 0, 4.2, 0, 1.3) | g.seg(17.6, 0, 19.6, 0, 1.6), GOLD, layer="back")
    g.part("w_head", g.poly(box(19.6, 28.0, -5.6, 5.6, 2.2)), GOLD, base=3, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: GOLD[1] if abs(n) > 4.7 else None)
    g.part("w_gem", g.disc(23.8, 0, 1.9), RED, base=3, casts=False)
    g.edge(["w_gem"], "lit", WHITE)
    crown = g.poly([(27.6, -3.6), (30.0, -2.6), (28.6, -1.2), (30.6, 0.0), (28.6, 1.2), (30.0, 2.6), (27.6, 3.6)])
    g.part("w_crown", crown, GOLD, base=3, casts=False)


@design(3, 1, "왕의 대검")
def _w(g):
    g.part("w_grip", g.seg(-7.0, 0, 3.9, 0, 1.25), RED, base=1, layer="back")
    stripes(g, "w_grip", GOLD[2])
    blade(g, 5.4, 35.3, lambda t: 2.5, 3.6, GOLD, base=3)
    g.line(8.0, 0, 30.0, 0, WHITE, ["w_blade"])
    g.edge(["w_blade"], "lit", GOLD[4])
    g.dot(9.0, 0, BLUE[3], ["w_blade"])
    g.dot(9.6, 0, BLUE[4], ["w_blade"])
    crown = (g.seg(4.7, -6.2, 4.7, 6.2, 1.25) | g.seg(4.7, -6.2, 7.4, -6.8, 1.0) | g.seg(4.7, 6.2, 7.4, 6.8, 1.0)
             | g.disc(6.4, 0, 1.6))
    g.part("w_guard", crown, GOLD, base=3)
    g.part("w_gem", g.disc(4.7, 0, 1.45), RED, base=3, casts=False)
    g.part("w_pommel", g.disc(-8.0, 0, 2.1), GOLD, base=3)
    g.dot(-8.0, 0, RED[3], ["w_pommel"])


# ---- 레전더리: 불꽃 + 그을린 쇠 + 금
@design(4, 4, "불꽃 검")
def _w(g):
    g.part("w_grip", g.seg(-3.9, 0, 3.9, 0, 1.2), PANTS, layer="back")
    stripes(g, "w_grip", PANTS[0])
    blade(g, 5.0, 34.6, lambda t: 1.55 + 0.45 * math.sin(t * 0.95), 3.6, FLAME, base=3)
    g.paint(["w_blade"], lambda t, n, x, y: FLAME[2] if t < 9.5 else None)
    g.line(7.0, 0, 30.0, 0, FLAME[4], ["w_blade"])
    horns = g.path([(7.2, -5.3), (5.0, -4.3), (4.4, -2.0), (4.4, 2.0), (5.0, 4.3), (7.2, 5.3)], 1.1)
    g.part("w_guard", horns, GOLD, base=3)
    g.part("w_pommel", g.disc(-4.9, 0, 1.9), GOLD)
    g.dot(-4.9, 0, FLAME[4], ["w_pommel"])


@design(4, 3, "용암 도끼")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 26.6, 0, 1.15), PANTS, layer="back")
    g.part("w_band", g.seg(-4.4, 0, 4.2, 0, 1.3), PANTS, base=1, layer="back")
    head = g.poly([(20.2, -1.8), (26.0, -1.8), (26.0, 1.8), (27.8, 5.0), (29.0, 8.2), (26.8, 8.0), (26.0, 10.5),
                   (24.0, 8.7), (22.2, 10.9), (20.6, 8.7), (18.6, 10.1), (17.6, 8.0), (14.9, 8.4), (16.3, 5.4),
                   (19.2, 1.8)])
    g.part("w_head", head, PANTS, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: FLAME[4] if n > 8.2 else FLAME[3] if n > 6.9 else FLAME[2] if n > 5.6 else None)
    g.line(21.0, 1.6, 23.0, 5.0, FLAME[3], ["w_head"])
    g.line(24.0, 1.6, 23.0, 4.4, FLAME[2], ["w_head"])
    g.part("w_spike", g.poly([(20.6, -1.6), (25.0, -1.6), (22.8, -6.2)]), PANTS, base=1)


@design(4, 2, "화산 망치")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 21.0, 0, 1.2), PANTS, layer="back")
    g.part("w_band", g.seg(17.4, 0, 19.6, 0, 1.6), GOLD, layer="back")
    g.part("w_head", g.poly(box(19.5, 28.5, -5.4, 5.4, 1.2)), PANTS, casts=False)
    g.paint(["w_head"], lambda t, n, x, y: FLAME[3] if abs(n) > 4.5 else None)
    g.line(21.0, -3.0, 23.6, -0.6, FLAME[3], ["w_head"])
    g.line(23.6, -0.6, 25.0, 2.6, FLAME[4], ["w_head"])
    g.line(25.0, 2.6, 27.2, 3.4, FLAME[3], ["w_head"])
    flame = g.poly([(28.3, -2.8), (31.0, -1.8), (30.0, -0.4), (32.6, 0.6), (30.4, 1.6), (31.2, 3.0), (28.3, 2.8)])
    g.part("w_flame", flame, FLAME, base=3, casts=False)


@design(4, 1, "화염 대검")
def _w(g):
    g.part("w_grip", g.seg(-7.0, 0, 3.9, 0, 1.25), PANTS, layer="back")
    stripes(g, "w_grip", PANTS[0])
    blade(g, 5.3, 35.2, lambda t: 2.35 + 0.55 * math.sin(t * 0.8), 3.8, FLAME, base=2)
    g.paint(["w_blade"], lambda t, n, x, y: FLAME[1] if t < 11.0 else (FLAME[3] if t > 24.0 else None))
    g.line(7.0, 0, 31.0, 0, FLAME[4], ["w_blade"])
    wings = g.path([(9.9, -7.0), (7.6, -6.0), (5.6, -4.6), (4.6, -2.0), (4.6, 2.0), (5.6, 4.6), (7.6, 6.0),
                    (9.9, 7.0)], 1.2)
    g.part("w_guard", wings, GOLD, base=3)
    g.part("w_pommel", g.disc(-8.0, 0, 2.1), GOLD)
    g.dot(-8.0, 0, FLAME[4], ["w_pommel"])


# ---- 초월: 진홍 수정 + 밤하늘 + 별빛
@design(5, 4, "별빛 검")
def _w(g):
    g.part("w_grip", g.seg(-3.9, 0, 3.9, 0, 1.2), NAVY, base=3, layer="back")
    stripes(g, "w_grip", NAVY[1])
    blade(g, 5.0, 35.0, lambda t: 1.8, 4.6, CRIMSON)
    g.paint(["w_blade"], lambda t, n, x, y: CRIMSON[4] if abs(n) < 0.45 else None)
    for t in (12.0, 21.0, 29.0):
        g.spark(t, 0.0, ["w_blade"])
    g.part("w_guard", g.poly(star_pts(4.6, 0, 1.9, 5.4, 1.3)), BLADE, base=3)
    g.part("w_pommel", g.disc(-5.0, 0, 1.9), NAVY, base=3)
    g.dot(-5.0, 0, WHITE, ["w_pommel"])


@design(5, 3, "성운 도끼")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 26.8, 0, 1.15), NAVY, base=3, layer="back")
    stripes(g, "w_haft", NAVY[2], period=3.2)
    head = g.poly([(19.6, -1.8), (26.4, -1.8), (26.4, 1.8), (29.6, 6.0), (27.4, 11.0), (23.2, 8.2), (20.0, 11.4),
                   (15.6, 7.0), (19.6, 1.8)])
    g.part("w_head", head, CRIMSON, casts=False)
    g.line(22.8, 2.2, 27.4, 10.6, CRIMSON[4], ["w_head"])
    g.line(22.8, 2.2, 20.2, 10.8, CRIMSON[1], ["w_head"])
    g.edge(["w_head"], "+n", WHITE)
    g.spark(24.4, 5.8, ["w_head"])
    g.part("w_spike", g.poly([(20.4, -1.6), (25.6, -1.6), (23.0, -6.9)]), CRIMSON, base=3, casts=False)
    g.part("w_cap", g.disc(27.2, 0, 1.5), BLADE, base=3)


@design(5, 2, "운석 망치")
def _w(g):
    g.part("w_haft", g.seg(-5.0, 0, 20.0, 0, 1.2), NAVY, base=3, layer="back")
    g.part("w_band", g.seg(-4.4, 0, 4.2, 0, 1.3) | g.seg(16.6, 0, 18.4, 0, 1.6), BLADE, layer="back")
    shards = (g.poly([(27.0, -3.4), (31.0, -5.0), (28.6, -1.2)]) | g.poly([(27.4, 2.6), (30.6, 5.6), (28.8, 1.0)])
              | g.poly([(28.6, -0.9), (32.0, 0.4), (28.8, 1.2)]))
    g.part("w_shard", shards, CRIMSON, base=3, casts=False)
    g.part("w_head", g.disc(24.2, 0, 5.8), NAVY, base=2, casts=False)
    g.line(20.6, -3.4, 23.6, -0.4, CRIMSON[3], ["w_head"])
    g.line(23.6, -0.4, 26.4, 1.8, CRIMSON[4], ["w_head"])
    g.line(26.4, 1.8, 27.6, 4.2, CRIMSON[3], ["w_head"])
    g.line(22.2, 2.6, 24.4, 4.8, CRIMSON[2], ["w_head"])
    g.dot(21.6, 2.0, WHITE, ["w_head"])
    g.dot(26.8, -2.8, WHITE, ["w_head"])
    g.spark(24.0, -3.2, ["w_head"], arm=NAVY[4])


@design(5, 1, "천공 대검")
def _w(g):
    g.part("w_grip", g.seg(-7.0, 0, 3.9, 0, 1.25), NAVY, base=3, layer="back")
    stripes(g, "w_grip", NAVY[1])
    blade(g, 5.3, 35.3, lambda t: 2.6, 5.0, CRIMSON)
    g.line(7.5, 0, 30.5, 0, WHITE, ["w_blade"])
    g.edge(["w_blade"], "lit", CRIMSON[4])
    for (t, n) in ((10.5, 1.4), (17.5, -1.4), (24.5, 1.4)):
        g.spark(t, n, ["w_blade"])
    star = g.poly(star_pts(5.0, 0, 2.6, 7.2, 1.6)) | g.poly(star_pts(5.0, 0, 3.4, 3.4, 1.4, rot=45))
    g.part("w_guard", star, BLADE, base=3)
    g.part("w_gem", g.disc(5.0, 0, 1.5), CRIMSON, base=3, casts=False)
    g.edge(["w_gem"], "lit", WHITE)
    g.part("w_pommel", g.poly(star_pts(-8.0, 0, 2.6, 2.6, 1.0, rot=45)), BLADE, base=3)


# ================================================================ 무기 (용사 시트에 끼우는 쪽)
class Weapon:
    """hero_anim.build가 부르는 무기: build(c, U, N, lying) → (부위 목록, 무기 문맥), details(...)로 세부를 칠한다."""

    def __init__(self, grade, step):
        self.grade, self.step = grade, step
        self.label, self.draw = DESIGNS[(grade, step)]
        self.last_extent = None              # 마지막 build의 실제 범위 (캔버스 밖으로 나가는지 검사)

    @property
    def key(self):
        return f"{GRADE_KEYS[self.grade]}_{self.step}"

    @property
    def rank(self):
        return self.grade * 4 + (4 - self.step)

    def local(self, c, U, N, w, h, k=1.0):
        g = Local(c, U, N, w, h, k)
        self.draw(g)
        return g

    def probe(self, c, U, N):
        """캔버스에 잘리지 않은 범위 (x0, y0, x1, y1): 64칸 옮겨 넓은 캔버스에 찍어 잰다."""
        g = self.local((c[0] + 64, c[1] + 64), U, N, A.W + 128, A.H + 128)
        pts = [p for part in g.parts for p in part["mask"]]
        return (min(p[0] for p in pts) - 64, min(p[1] for p in pts) - 64,
                max(p[0] for p in pts) - 64, max(p[1] for p in pts) - 64)

    def build(self, c, U, N, lying):
        if lying:                             # 바닥에 놓인 무기: 도끼날은 위로, 바닥(127) 아래로 들어가지 않게 들어 올림
            if self.step == 3:
                N = (-N[0], -N[1])
            low = self.probe(c, U, N)[3]
            if low != 127:                    # 위아래 모두 바닥(127)에 맞춘다 (떠 있지도, 파묻히지도 않게)
                c = (c[0], c[1] - (low - 127))
        self.last_extent = self.probe(c, U, N)
        g = self.local(c, U, N, A.W, A.H)
        reach = max(g.inv(x + 0.5, y + 0.5)[0] for part in g.parts for (x, y) in part["mask"])
        return [dict(p) for p in g.parts], dict(local=g, p0=g.L(4.3, 0), tip=g.L(reach, 0))

    def details(self, cv, name_at, mask_of, wctx):
        apply_marks(cv, wctx["local"], name_at, mask_of)


def in_frame(box):
    """무기가 칸 안에 들어가나: 외곽선이 들어갈 1칸을 남기고 x 1~126, 위 1~, 아래는 바닥(127)까지."""
    x0, y0, x1, y1 = box
    return x0 >= 1 and y0 >= 1 and x1 <= 126 and y1 <= 127


def render_weapon(key):
    """한 무기의 22프레임 → 범위 검사를 통과하면 시트 저장 (통과하지 못하면 예전 파일을 그대로 둠).
    검토용 프레임(대기 1·공격 타격), 미리보기용 프레임(공격 5 + 대기 1), 범위를 돌려준다."""
    grade, step = key
    w = Weapon(grade, step)
    rendered, extents = [], []
    for name, ko, loop, durs, poses in A.ANIMS:
        frames = []
        for p in poses:
            frames.append(A.render(p, weapon=w))
            extents.append(w.last_extent)
        rendered.append((name, frames))
    box = (min(e[0] for e in extents), min(e[1] for e in extents), max(e[2] for e in extents), max(e[3] for e in extents))
    if in_frame(box):
        cols = max(len(f) for _, f in rendered)
        sheet = Canvas(cols * A.W, len(rendered) * A.H)
        for row, (_, frames) in enumerate(rendered):
            for i, fr in enumerate(frames):
                sheet.blit(fr, i * A.W, row * A.H)
        sheet.save(os.path.join(ART_W, f"hero_v2_{w.key}_sheet.png"))
    frames = dict(rendered)
    return dict(key=key, label=w.label, file=f"hero_v2_{w.key}_sheet.png", box=box,
                idle=frames["idle"][0], attack=frames["attack"][2], loop=list(frames["attack"]) + [frames["idle"][0]])


# ================================================================ 아이콘 (32×32)
def shade_and_outline(size, regions, marks_fn=None):
    colors, owner = shade_regions(size, size, regions)
    cv = Canvas(size, size)
    for (x, y), c in colors.items():
        cv.set(x, y, c)
    if marks_fn:
        name_at = {p: regions[i]["name"] for p, i in owner.items()}
        mask_of = {r["name"]: r["mask"] for r in regions}
        marks_fn(cv, name_at, mask_of)
    outline_sprite(cv, {p: regions[i]["ramp"] for p, i in owner.items()}, OUTLINE)
    return cv


def weapon_icon(grade, step):
    """무기를 45도(손잡이 왼쪽 아래 → 끝 오른쪽 위)로 놓고 32×32 안(테두리 1칸)에 들어가게 도형 크기를 맞춘다."""
    w = Weapon(grade, step)
    th = math.radians(45)
    U = (math.cos(th), -math.sin(th))
    N = (-U[1], U[0])
    k = 1.0
    while True:
        g = w.local((128, 128), U, N, 256, 256, k)
        pts = [p for part in g.parts for p in part["mask"]]
        x0, x1 = min(p[0] for p in pts), max(p[0] for p in pts)
        y0, y1 = min(p[1] for p in pts), max(p[1] for p in pts)
        if x1 - x0 + 1 <= ICON - 2 and y1 - y0 + 1 <= ICON - 2:
            break
        k *= 0.97
    ox = round((ICON - (x1 - x0 + 1)) / 2) - x0           # 정수만큼 옮김 (도형이 같은 칸에 찍히게)
    oy = round((ICON - (y1 - y0 + 1)) / 2) - y0
    g = w.local((128 + ox, 128 + oy), U, N, ICON, ICON, k)
    back = [p for p in g.parts if p["layer"] == "back"]
    front = [p for p in g.parts if p["layer"] != "back"]
    regions = []
    for p in back + front:
        d = dict(p)
        d.pop("layer")
        regions.append(d)
    cv = shade_and_outline(ICON, regions, lambda cv, name_at, mask_of: apply_marks(cv, g, name_at, mask_of))
    return cv, k


# ---- 방어구: 몸통 갑옷 (앞모습, 좌우 대칭 — 가운데 x = 16.0)
def mirror(pts):
    return [(32 - x, y) for (x, y) in reversed(pts)]


TORSO = [(12, 6), (16, 9.5), (20, 6), (25, 8), (26.2, 12), (24, 15), (23, 21), (23.6, 25), (16, 27.2), (8.4, 25),
         (9, 21), (8, 15), (5.8, 12), (7, 8)]
BELT = [(8.8, 20.4), (23.2, 20.4), (23.5, 23.0), (8.5, 23.0)]
TASSET_L = [(8.5, 23.0), (15.2, 23.0), (14.8, 29.4), (9.2, 28.0)]
ROBE = [(8.8, 20.4), (23.2, 20.4), (26.2, 30.2), (16, 29.2), (5.8, 30.2)]
COLLAR = [(10.4, 6.6), (12.0, 3.4), (20.0, 3.4), (21.6, 6.6), (19.4, 7.4), (16, 10.4), (12.6, 7.4)]
CAPE = [(6.5, 8.0), (25.5, 8.0), (28.8, 30.4), (16, 29.4), (3.2, 30.4)]
TABARD = [(13.4, 9.0), (18.6, 9.0), (18.6, 29.6), (16, 28.4), (13.4, 29.6)]
WING_L = [(7.0, 9.0), (1.4, 3.6), (2.6, 8.6), (0.8, 10.8), (3.6, 13.4), (2.0, 16.4), (6.6, 15.2)]
PAULDRON = {3: (7.6, 10.6, 3.4, 3.0), 2: (7.1, 10.4, 4.2, 3.6), 1: (6.6, 10.0, 5.0, 4.3)}   # 단계: (cx, cy, rx, ry)
SPIKE_L = [(3.6, 7.4), (4.4, 2.2), (7.4, 6.0)]
FLAME_PAULDRON_L = [(2.4, 13.6), (1.6, 9.4), (3.2, 10.4), (3.4, 6.2), (5.4, 8.8), (7.0, 4.6), (8.4, 8.4), (10.6, 7.4),
                    (11.4, 11.8), (9.6, 14.6), (5.6, 15.2)]


class ArmorBuilder:
    def __init__(self):
        self.regions = []
        self.details = []

    def add(self, name, mask, ramp, base=2, **kw):
        self.regions.append(dict(name=name, mask=mask, ramp=ramp, base=base, **kw))

    def poly(self, pts):
        return mask_polygon(ICON, ICON, pts)

    def ell(self, cx, cy, rx, ry):
        return mask_ellipse(ICON, ICON, cx, cy, rx, ry)

    def pair(self, name, pts, ramp, base=2, **kw):
        self.add(name + "_l", self.poly(pts), ramp, base, **kw)
        self.add(name + "_r", self.poly(mirror(pts)), ramp, base, **kw)

    def pauldrons(self, step, ramp, base=3):
        cx, cy, rx, ry = PAULDRON[step]
        self.add("pauldron_l", self.ell(cx, cy, rx, ry), ramp, base)
        self.add("pauldron_r", self.ell(32 - cx, cy, rx, ry), ramp, base)

    def detail(self, fn):
        """fn(cv, name_at) — 명암을 칠한 뒤 무늬를 찍는다."""
        self.details.append(fn)

    def render(self):
        def marks(cv, name_at, mask_of):
            for fn in self.details:
                fn(cv, name_at)
        return shade_and_outline(ICON, self.regions, marks)


def put(cv, name_at, pts, color, names):
    for (x, y) in pts:
        if name_at.get((x, y)) in names:
            cv.set(x, y, color)


def sym(pts):
    """왼쪽 칸 목록 → 좌우 대칭으로 (x ↔ 31 - x)."""
    return list(pts) + [(31 - x, y) for (x, y) in pts]


BODY = ("torso",)
PAUL = ("pauldron_l", "pauldron_r")


def ridge(b, lit, dark, y0=9, y1=20):
    b.detail(lambda cv, na: (put(cv, na, [(15, y) for y in range(y0, y1)], lit, BODY),
                             put(cv, na, [(16, y) for y in range(y0, y1)], dark, BODY)))


def lames(b, color, ys=(16, 18)):
    b.detail(lambda cv, na: put(cv, na, [(x, y) for y in ys for x in range(8, 24)], color, BODY))


def gem(b, ramp, x=15, y=13, names=BODY):
    b.detail(lambda cv, na: (put(cv, na, [(x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1)], ramp[2], names),
                             put(cv, na, [(x + 1, y + 1)], ramp[1], names),
                             put(cv, na, [(x, y)], WHITE, names)))


def trim(b, color, names=BODY):
    """영역 가장자리 1칸을 테두리 색으로 (금장·은장)."""
    def fn(cv, na):
        for (x, y), nm in list(na.items()):
            if nm in names and any(na.get((x + dx, y + dy)) != nm for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                cv.set(x, y, color)
    b.detail(fn)


def stars(b, pts, names, color=WHITE):
    b.detail(lambda cv, na: put(cv, na, pts, color, names))


def sparkle_px(b, x, y, names, arm):
    b.detail(lambda cv, na: (put(cv, na, [(x, y)], WHITE, names),
                             put(cv, na, [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)], arm, names)))


def armor_shape(b, step, torso, pauldron=None, tasset=None, belt=None, collar=None, skirt=None, tabard=None):
    """단계별 모양: 4단계 몸통 + 허리띠, 3단계 + 작은 어깨, 2단계 + 허리 갑옷·중간 어깨, 1단계 + 큰 어깨·목 보호대.
    겹치는 순서 (뒤 → 앞): 몸통 · 허리 갑옷 · 치마 · 허리띠 · 목 보호대 · 겉옷 · 어깨."""
    b.add("torso", b.poly(TORSO), torso[0], torso[1])
    if step <= 2 and tasset:
        b.pair("tasset", TASSET_L, tasset[0], tasset[1])
    if skirt:
        b.add("skirt", b.poly([(8.8, 22.4), (23.2, 22.4), (24.2, 28.6), (16, 27.6), (7.8, 28.6)]), skirt[0], skirt[1])
    if belt:
        b.add("belt", b.poly(BELT), belt[0], belt[1])
    if step == 1 and collar:
        b.add("collar", b.poly(COLLAR), collar[0], collar[1])
    if tabard:
        b.add("tabard", b.poly(TABARD), tabard[0], tabard[1])
    if step <= 3 and pauldron:
        b.pauldrons(step, pauldron[0], pauldron[1])


def armor_icon(grade, step):
    b = ArmorBuilder()
    if grade == 0:                                        # 일반: 천·가죽·쇠
        if step == 4:                                     # 천 옷
            armor_shape(b, step, (LEATHER, 3), belt=(LEATHER, 1))
            b.detail(lambda cv, na: put(cv, na, [(16, y) for y in range(11, 20, 2)] + [(15, y) for y in range(12, 20, 2)],
                                        LEATHER[1], BODY))
        elif step == 3:                                   # 가죽 조끼
            armor_shape(b, step, (LEATHER, 2), pauldron=(LEATHER, 2), belt=(LEATHER, 1))
            b.detail(lambda cv, na: put(cv, na, [(15 if (y // 2) % 2 else 16, y) for y in range(10, 20)], LEATHER[4], BODY))
            b.detail(lambda cv, na: put(cv, na, [(15, 21), (16, 21), (15, 22), (16, 22)], STEEL[3], ("belt",)))
        elif step == 2:                                   # 징 박은 가죽 갑옷
            armor_shape(b, step, (LEATHER, 2), pauldron=(STEEL, 2), tasset=(LEATHER, 1), belt=(LEATHER, 1))
            stars(b, sym([(11, 12), (13, 15), (11, 18), (13, 11)]), BODY, STEEL[4])
            stars(b, sym([(11, 25), (13, 27)]), ("tasset_l", "tasset_r"), STEEL[4])
        else:                                             # 쇠 흉갑
            armor_shape(b, step, (STEEL, 2), pauldron=(STEEL, 3), tasset=(STEEL, 1), belt=(LEATHER, 1), collar=(STEEL, 2))
            ridge(b, STEEL[4], STEEL[1])
            lames(b, STEEL[1])
    elif grade == 1:                                      # 희귀: 밝은 강철 + 파랑
        if step == 4:                                     # 사슬 갑옷
            armor_shape(b, step, (BLADE, 2), belt=(BLUE, 2))
            b.detail(lambda cv, na: put(cv, na, [(x, y) for y in range(32) for x in range(32) if (x + y) % 2 == 0],
                                        BLADE[1], BODY))
        elif step == 3:                                   # 강철 흉갑 + 파란 천
            armor_shape(b, step, (BLADE, 2), pauldron=(BLADE, 3), belt=(LEATHER, 1), skirt=(BLUE, 2))
            ridge(b, BLADE[4], BLADE[1], 9, 20)
        elif step == 2:                                   # 기사 갑옷 (파란 겉옷)
            armor_shape(b, step, (BLADE, 2), pauldron=(BLADE, 3), tasset=(BLADE, 2), belt=(LEATHER, 1), tabard=(BLUE, 2))
            b.detail(lambda cv, na: put(cv, na, [(15, 13), (16, 13), (15, 14), (16, 14), (14, 14), (17, 14), (15, 15),
                                                 (16, 15), (15, 16), (16, 16)], GOLD[3], ("tabard",)))
        else:                                             # 청기사 갑옷
            armor_shape(b, step, (BLUE, 2), pauldron=(BLADE, 3), tasset=(BLUE, 1), belt=(LEATHER, 1), collar=(BLADE, 2))
            trim(b, BLADE[4])
            ridge(b, BLUE[4], BLUE[1], 10, 13)
            gem(b, [BLUE[0], BLUE[1], BLUE[4], BLUE[4]], 15, 14)
    elif grade == 2:                                      # 에픽: 보라 + 룬 빛
        if step == 4:                                     # 마법사 로브
            b.add("robe", b.poly(ROBE), PURPLE, 1)
            armor_shape(b, step, (PURPLE, 2), belt=(GOLD, 1))
            b.detail(lambda cv, na: put(cv, na, [(15, y) for y in range(10, 31)] + [(16, y) for y in range(10, 31)],
                                        GOLD[3], ("torso", "robe")))
            stars(b, sym([(11, 13), (12, 16)]), BODY, GLOW)
        elif step == 3:                                   # 룬 가죽 갑옷
            armor_shape(b, step, (PURPLE, 1), pauldron=(ARCANE, 2), belt=(PURPLE, 2))
            stars(b, [(15, 11), (16, 11), (14, 12), (17, 12), (14, 13), (17, 13), (15, 14), (16, 14)], BODY, GLOW)
            stars(b, sym([(11, 16), (12, 17), (11, 18)]), BODY, PURPLE[4])
        elif step == 2:                                   # 마력 판금
            armor_shape(b, step, (ARCANE, 2), pauldron=(ARCANE, 3), tasset=(ARCANE, 1), belt=(PURPLE, 1))
            ridge(b, ARCANE[4], ARCANE[1])
            stars(b, sym([(12, y) for y in range(11, 19)]), BODY, PURPLE[3])
            stars(b, sym([(12, 14)]), BODY, GLOW)
        else:                                             # 공허 갑옷
            armor_shape(b, step, (PURPLE, 1), pauldron=(ARCANE, 2), tasset=(PURPLE, 1), belt=(PURPLE, 2),
                        collar=(PURPLE, 2))
            b.add("spike_l", b.poly(SPIKE_L), ARCANE, 3)
            b.add("spike_r", b.poly(mirror(SPIKE_L)), ARCANE, 3)
            b.add("core", b.ell(16.0, 14.5, 2.4, 2.4), PURPLE, 4)
            b.detail(lambda cv, na: put(cv, na, [(15, 13), (14, 14)], GLOW, ("core",)))
            stars(b, sym([(11, 12), (12, 17), (11, 19)]), BODY, GLOW)
    elif grade == 3:                                      # 유니크: 황금 + 보석
        if step == 4:                                     # 금장 갑옷
            armor_shape(b, step, (STEEL, 2), belt=(GOLD, 2))
            trim(b, GOLD[3])
            ridge(b, STEEL[4], STEEL[1], 10, 19)
        elif step == 3:                                   # 황금 흉갑
            armor_shape(b, step, (GOLD, 2), pauldron=(GOLD, 3), belt=(LEATHER, 1))
            ridge(b, GOLD[4], GOLD[1])
            b.detail(lambda cv, na: put(cv, na, [(15, 21), (16, 21), (15, 22), (16, 22)], GOLD[3], ("belt",)))
            stars(b, [(15, 13), (16, 13)], BODY, RED[3])
        elif step == 2:                                   # 황금 판금 + 루비
            armor_shape(b, step, (GOLD, 2), pauldron=(GOLD, 3), tasset=(GOLD, 2), belt=(RED, 1))
            ridge(b, GOLD[4], GOLD[1], 9, 12)
            lames(b, GOLD[1], (17, 19))
            gem(b, RED, 15, 13)
        else:                                             # 왕의 갑옷 (붉은 망토 + 흰 털 깃)
            b.add("cape", b.poly(CAPE), RED, 2)
            armor_shape(b, step, (GOLD, 2), pauldron=(GOLD, 3), tasset=(GOLD, 2), belt=(RED, 1), collar=(BLADE, 3))
            ridge(b, GOLD[4], GOLD[1], 11, 13)
            gem(b, RED, 15, 14)
            stars(b, sym([(11, 17)]), BODY, BLUE[3])
            lames(b, GOLD[1], (18,))
    elif grade == 4:                                      # 레전더리: 그을린 쇠 + 불꽃
        def flames(cv, na):
            for x in range(32):
                top = 12 + round(3 * abs(math.sin(abs(x - 15.5) * 1.2)))
                for y in range(top, 21):
                    d = 20 - y
                    put(cv, na, [(x, y)], FLAME[4] if d < 2 else FLAME[3] if d < 4 else FLAME[2], BODY)
        if step == 4:                                     # 불꽃 가죽 갑옷
            armor_shape(b, step, (PANTS, 2), belt=(PANTS, 1))
            b.detail(flames)
            b.detail(lambda cv, na: put(cv, na, [(15, 21), (16, 21), (15, 22), (16, 22)], GOLD[3], ("belt",)))
        elif step == 3:                                   # 용암 흉갑
            armor_shape(b, step, (PANTS, 2), pauldron=(PANTS, 2), belt=(PANTS, 1))
            crack = [(12, 9), (12, 10), (13, 11), (13, 12), (14, 13), (14, 14), (15, 15), (16, 16), (17, 16), (18, 17),
                     (18, 18), (19, 19), (20, 12), (19, 13), (19, 14), (18, 15), (11, 17), (12, 18), (12, 19)]
            stars(b, crack, BODY, FLAME[3])
            stars(b, [(14, 14), (15, 15), (16, 16), (19, 13)], BODY, FLAME[4])
            trim(b, FLAME[2], PAUL)
        elif step == 2:                                   # 화염 갑옷 (불꽃 어깨)
            armor_shape(b, step, (PANTS, 2), tasset=(PANTS, 1), belt=(GOLD, 1))
            b.add("pauldron_l", b.poly(FLAME_PAULDRON_L), FLAME, 3)
            b.add("pauldron_r", b.poly(mirror(FLAME_PAULDRON_L)), FLAME, 3)
            b.add("core", b.ell(16.0, 14.0, 2.6, 2.6), FLAME, 3)
            b.detail(lambda cv, na: put(cv, na, [(15, 13), (16, 13), (15, 14)], FLAME[4], ("core",)))
            stars(b, sym([(12, 17), (13, 18), (13, 19)]), BODY, FLAME[2])
            b.detail(lambda cv, na: put(cv, na, sym([(10, 27), (11, 28), (13, 29)]), FLAME[3], ("tasset_l", "tasset_r")))
        else:                                             # 불사조 갑옷 (불꽃 날개)
            b.add("wing_l", b.poly(WING_L), FLAME, 3)
            b.add("wing_r", b.poly(mirror(WING_L)), FLAME, 3)
            armor_shape(b, step, (FLAME, 2), pauldron=(GOLD, 3), tasset=(FLAME, 1), belt=(GOLD, 1), collar=(GOLD, 2))
            ridge(b, FLAME[4], FLAME[1], 11, 20)
            gem(b, [FLAME[0], FLAME[2], FLAME[4], FLAME[4]], 15, 13)
    else:                                                 # 초월: 진홍 수정 + 밤하늘 + 별빛
        if step == 4:                                     # 별빛 로브
            b.add("robe", b.poly(ROBE), NAVY, 2)
            armor_shape(b, step, (NAVY, 3), belt=(CRIMSON, 2))
            b.detail(lambda cv, na: put(cv, na, [(15, y) for y in range(10, 31)] + [(16, y) for y in range(10, 31)],
                                        CRIMSON[3], ("torso", "robe")))
            stars(b, [(11, 12), (20, 14), (12, 17), (9, 26), (22, 27), (19, 24), (12, 29)], ("torso", "robe"), WHITE)
            sparkle_px(b, 20, 11, BODY, NAVY[4])
        elif step == 3:                                   # 수정 흉갑
            armor_shape(b, step, (CRIMSON, 2), pauldron=(CRIMSON, 3), belt=(NAVY, 3))
            stars(b, [(8 + i, 9 + i) for i in range(7)] + [(23 - i, 9 + i) for i in range(7)], BODY, CRIMSON[4])
            stars(b, [(15, y) for y in range(16, 26)], BODY, CRIMSON[1])
            sparkle_px(b, 12, 12, BODY, CRIMSON[4])
            sparkle_px(b, 19, 19, BODY, CRIMSON[4])
        elif step == 2:                                   # 성운 갑옷
            armor_shape(b, step, (NAVY, 2), pauldron=(CRIMSON, 3), tasset=(NAVY, 2), belt=(BLADE, 2))
            neb = [(10, 13), (11, 13), (12, 14), (13, 14), (14, 15), (15, 15), (16, 16), (17, 16), (18, 16), (19, 15),
                   (20, 14), (21, 14), (12, 18), (13, 18), (14, 17), (18, 18), (19, 18)]
            stars(b, neb, BODY, CRIMSON[2])
            stars(b, [(13, 15), (16, 15), (17, 15), (19, 14)], BODY, CRIMSON[3])
            stars(b, [(11, 10), (20, 11), (21, 18), (10, 19), (16, 12)], BODY, WHITE)
        else:                                             # 천공 갑옷
            armor_shape(b, step, (CRIMSON, 2), pauldron=(BLADE, 3), tasset=(CRIMSON, 1), belt=(NAVY, 3),
                        collar=(BLADE, 2))
            ridge(b, CRIMSON[4], CRIMSON[1], 9, 12)
            ridge(b, CRIMSON[4], CRIMSON[1], 17, 20)
            sparkle_px(b, 15, 14, BODY, CRIMSON[4])
            stars(b, [(16, 14)], BODY, WHITE)
            stars(b, [(5, 9), (8, 11), (26, 9), (23, 11)], PAUL, CRIMSON[3])
    return b.render()


# ================================================================ 검토 그림
SHEET_BG = UI.SHEET_BG


def slot_cell(size=40):
    return UI.nine(UI.spr_slot(), [6, 6, 6, 6], size, size)


def icon_cell(icon, grade, size=40):
    """게임의 장비 칸과 같은 모양: 칸 틀 + 가운데 아이콘 + 아래 등급 색 띠 2px."""
    cell = slot_cell(size)
    off = (size - ICON) // 2
    cell.blit(icon, off, off - 1)          # 게임(ItemCell)처럼 1px 위: 아이콘 맨 아래 줄이 등급 띠에 가려지지 않게
    for x in range(3, size - 3):
        for y in (size - 5, size - 4):
            cell.set(x, y, GRADE_UI[grade])
    return cell


def review_icons(weapons, armors):
    sc, cs, gap, pad = 3, 40, 6, 20
    cw = cs * sc
    block = 6 * cw + 5 * gap
    W = pad * 2 + block * 2 + 40
    H = pad * 2 + 4 * cw + 3 * gap + 16
    cv = Canvas(W, H, SHEET_BG + (255,))
    for side, icons in enumerate((weapons, armors)):
        bx = pad + side * (block + 40)
        for grade in range(6):
            x = bx + grade * (cw + gap)
            cv.rect(x, pad, x + cw - 1, pad + 7, GRADE_UI[grade])         # 등급 색 막대
            for row, step in enumerate((4, 3, 2, 1)):
                y = pad + 16 + row * (cw + gap)
                cv.blit(icon_cell(icons[(grade, step)], grade), x, y, sc)
    return cv


def review_weapons(results):
    sc, x0, y0, cw, ch, gap, pad = 2, 28, 46, 100, 82, 14, 20
    cell_w = 2 * cw * sc + 6
    W = pad * 2 + 10 + 4 * cell_w + 3 * gap
    H = pad * 2 + 6 * ch * sc + 5 * gap
    cv = Canvas(W, H, SHEET_BG + (255,))
    for r in results:
        grade, step = r["key"]
        col = (4, 3, 2, 1).index(step)
        x = pad + 10 + col * (cell_w + gap)
        y = pad + grade * (ch * sc + gap)
        cv.rect(pad, y, pad + 5, y + ch * sc - 1, GRADE_UI[grade])
        cv.blit(A.stage_cell(r["idle"], x0, y0, cw, ch, sc), x, y)
        cv.blit(A.stage_cell(r["attack"], x0, y0, cw, ch, sc), x + cw * sc + 6, y)
    return cv


def review_preview(results):
    """움직이는 미리보기 (APNG, 2배): 줄 = 등급, 칸 = 검·도끼·망치·대검. 공격 5프레임(90·70·60·100·120ms) 뒤 대기 자세로 560ms 쉼."""
    sc, x0, y0, cw, ch, gap = 2, 28, 34, 100, 94, 6
    durs = [90, 70, 60, 100, 120, 560]
    W = 4 * (cw * sc) + 3 * gap
    H = 6 * (ch * sc) + 5 * gap
    cells = {r["key"]: [A.stage_cell(fr, x0, y0, cw, ch, sc) for fr in r["loop"]] for r in results}
    out = []
    for f in range(len(durs)):
        cv = Canvas(W, H, SHEET_BG + (255,))
        for (g, s), frames in cells.items():
            col = (4, 3, 2, 1).index(s)
            cv.blit(frames[f], col * (cw * sc + gap), g * (ch * sc + gap))
        out.append(cv)
    return A.apng_bytes(out, durs)


def main():
    os.makedirs(ART_W, exist_ok=True)
    os.makedirs(ART_I, exist_ok=True)
    keys = [(g, s) for g in range(6) for s in (4, 3, 2, 1)]
    with Pool(min(8, os.cpu_count() or 2)) as pool:
        results = pool.map(render_weapon, keys)
    bad = []
    for r in results:
        x0, y0, x1, y1 = r["box"]
        print(f"{r['file']:<36} {r['label']:<8} 범위 x {x0}-{x1}, y {y0}-{y1}")
        if not in_frame(r["box"]):
            bad.append(r["file"])
    if bad:
        print("캔버스 밖으로 나가는 무기 (이 시트들은 저장하지 않음):", bad)
        sys.exit(1)

    # 아이콘 시트: 1줄 무기 · 2줄 방어구, 칸 = 순위 (0 = 일반4 … 23 = 초월1)
    weapons, armors, scale = {}, {}, {}
    for key in keys:
        weapons[key], scale[key] = weapon_icon(*key)
        armors[key] = armor_icon(*key)
    sheet = Canvas(24 * ICON, 2 * ICON)
    names = {"weapon": [], "armor": []}
    for key in keys:
        grade, step = key
        rank = grade * 4 + (4 - step)
        sheet.blit(weapons[key], rank * ICON, 0)
        sheet.blit(armors[key], rank * ICON, ICON)
        names["weapon"].append(DESIGNS[key][0])
    for name in ARMOR_NAMES:
        names["armor"].append(name)
    sheet.save(os.path.join(ART_I, "items_sheet.png"))
    meta = {"cell": [ICON, ICON], "columns": 24, "rows": ["weapon", "armor"], "ppu": 32,
            "note": "줄 0 무기 · 줄 1 방어구, 칸 = 순위 (0 = 일반4 … 23 = 초월1, EquipmentCatalog 순위). 이름은 참고용",
            "names": names,
            "hero_sheets": [f"weapons/hero_v2_{GRADE_KEYS[g]}_{s}_sheet.png" for (g, s) in keys]}
    with open(os.path.join(ART_I, "items.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    print("아이콘 도형 배율:", ", ".join(f"{GRADE_KEYS[g]}{s} {scale[(g, s)]:.2f}" for (g, s) in keys))

    review_weapons(results).save(os.path.join(DOCS_IMG, "gear_v1_weapons.png"))
    review_icons(weapons, armors).save(os.path.join(DOCS_IMG, "gear_v1_icons.png"))
    data = review_preview(results)
    with open(os.path.join(DOCS_IMG, "gear_v1_preview.png"), "wb") as f:
        f.write(data)
    print("완료: 무기 시트 24장, 아이콘 48종, 검토 그림 3장 (미리보기", len(data) // 1024, "KB)")


ARMOR_NAMES = ["천 옷", "가죽 조끼", "징 가죽 갑옷", "쇠 흉갑",
               "사슬 갑옷", "강철 흉갑", "기사 갑옷", "청기사 갑옷",
               "마법사 로브", "룬 가죽 갑옷", "마력 판금", "공허 갑옷",
               "금장 갑옷", "황금 흉갑", "황금 판금", "왕의 갑옷",
               "불꽃 가죽 갑옷", "용암 흉갑", "화염 갑옷", "불사조 갑옷",
               "별빛 로브", "수정 흉갑", "성운 갑옷", "천공 갑옷"]


if __name__ == "__main__":
    main()
