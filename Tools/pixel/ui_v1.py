#!/usr/bin/env python3
"""UI 키트 v1 — 방치형 RPG 화면용 판·버튼·막대·아이콘 (픽셀 아트, 9-slice).

실행 (프로젝트 루트에서):  python -I Tools/pixel/ui_v1.py
출력
- Art/ui/<이름>.png          스프라이트마다 PNG 하나 (RGBA, 투명 배경, 그림 1칸 = 화면 논리 픽셀 1칸)
- Art/ui/ui_atlas.json       이름·크기·9-slice 테두리 (Unity 순서 [왼쪽, 아래, 오른쪽, 위])
- Docs/images/ui_kit_v1.png  검토용: ① 모든 스프라이트 3배 ② 9-slice를 실제로 늘린 모습 3배 ③ 조립 예시 3배

용사·몬스터(hero_v2.py)와 같은 규칙: 재질마다 5단계 명암(빛은 왼쪽 위), 1px 외곽선 V.OUTLINE,
안티에일리어싱·흐림·그라데이션 없음(명암 단계 띠만), 완성된 그림을 늘리거나 돌리지 않음.
반투명은 pill 채움(알파 215)과 dim(알파 160)뿐이다. bar_bg(막대 홈)는 배경이 비치지 않게 불투명.
9-slice 그림은 늘어나는 가운데 줄·칸이 모두 같아서 어떤 크기로 늘려도 깨지지 않는다 (실행할 때 검사).
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_v2 as V  # noqa: E402  외곽선 색·재질 팔레트 (용사와 같은 색)
from pixellib import Canvas, mask_ellipse, mask_polygon, mask_segment  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(ROOT, "Art", "ui")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
PPU = 32

# ---------------------------------------------------------------- 팔레트 (0 어두움 → 4 밝음)
OUTLINE = V.OUTLINE
GOLD, STEEL, RED, BLUE, LEATHER = V.GOLD, V.STEEL, V.RED, V.BLUE, V.LEATHER
NAVY = [(12, 14, 22), (22, 25, 36), (34, 39, 56), (54, 62, 88), (90, 102, 138)]
GREEN = [(18, 58, 34), (30, 100, 54), (52, 146, 76), (100, 194, 106), (168, 232, 150)]
GRAY = [NAVY[1], NAVY[2], NAVY[3], NAVY[4], STEEL[2]]      # 비활성 버튼 (남색 2~4단계)
SKY = [BLUE[1], BLUE[2], (46, 140, 200), (96, 200, 240), (190, 240, 255)]   # SP 별 (파랑 → 하늘색)
WHITE = (255, 255, 255)
DEEP = (7, 8, 14)                                            # 안쪽 그림자 (NAVY[0]보다 한 단계 어둡게)
BAR_TOP, BAR_MID, BAR_LOW = (255, 255, 255), (225, 225, 225), (170, 170, 170)
A_FILL, A_DIM = 215, 160
SHEET_BG = (20, 22, 32)                                      # 검토 그림 바탕 #141620

RAMPS = [NAVY, GOLD, GREEN, BLUE, RED, STEEL, LEATHER]


# ---------------------------------------------------------------- 도형
def clamp(i):
    return max(0, min(4, i))


def rect(x0, y0, x1, y1):
    return {(x, y) for y in range(y0, y1 + 1) for x in range(x0, x1 + 1)}


# 둥근 모서리: 위에서부터 줄마다 잘라 낼 칸 수 (픽셀 아트식 원호)
CUT = {0: [], 1: [1], 2: [2, 1], 3: [3, 1, 1], 4: [4, 2, 1, 1], 5: [5, 3, 2, 1, 1]}


def rrect(x0, y0, x1, y1, r):
    return rrect_cuts(x0, y0, x1, y1, CUT[r])


def chamfer(x0, y0, x1, y1, c):
    """모서리를 45도로 c칸 깎은 사각형 (팔각형)."""
    return rrect_cuts(x0, y0, x1, y1, list(range(c, 0, -1)))


def rrect_cuts(x0, y0, x1, y1, cuts):
    """cuts[k] = 위·아래 끝에서 k번째 줄의 양쪽에서 잘라 낼 칸 수."""
    out = set()
    for y in range(y0, y1 + 1):
        dy = min(y - y0, y1 - y)
        for x in range(x0, x1 + 1):
            dx = min(x - x0, x1 - x)
            if dy < len(cuts) and dx < cuts[dy]:
                continue
            out.add((x, y))
    return out


def rings(mask):
    """바깥에서부터 1칸씩 벗긴 고리. 반환 {(x,y): (깊이, 바깥 방향 'T''L''B''R' 조합)}."""
    info = {}
    cur = set(mask)
    d = 0
    while cur:
        ring = {}
        for (x, y) in cur:
            s = ""
            if (x, y - 1) not in cur:
                s += "T"
            if (x - 1, y) not in cur:
                s += "L"
            if (x, y + 1) not in cur:
                s += "B"
            if (x + 1, y) not in cur:
                s += "R"
            if s:
                ring[(x, y)] = s
        for p, s in ring.items():
            info[p] = (d, s)
        cur -= set(ring)
        d += 1
    return info


def lit(s):
    """빛(왼쪽 위)을 받는 면: 위·왼쪽만 바깥."""
    return ("T" in s or "L" in s) and not ("B" in s or "R" in s)


def shaded(s):
    return ("B" in s or "R" in s) and not ("T" in s or "L" in s)


def paint(cv, mask, fn):
    for (x, y), (d, s) in rings(mask).items():
        c = fn(x, y, d, s)
        if c is not None:
            cv.set(x, y, c)


def bevel(cv, mask, ramp, base=2, hi=1, lo=1, width=1):
    """mask를 ramp[base]로 칠하고 위·왼쪽 가장자리는 밝게, 아래·오른쪽은 어둡게 (width칸)."""
    for (x, y), (d, s) in rings(mask).items():
        t = base
        if d < width:
            if lit(s):
                t = base + hi
            elif shaded(s):
                t = base - lo
        cv.set(x, y, ramp[clamp(t)])


def vol(cv, mask, ramp, base=2, lit_w=2, dark_w=1, hi=1, lo=1):
    """둥근 덩어리 명암: 왼쪽 위로 lit_w칸 안에 바깥이 있으면 밝게, 오른쪽 아래로 dark_w칸 안이면 어둡게."""
    for (x, y) in mask:
        a = ((x - 1, y) not in mask or (x, y - 1) not in mask
             or any((x - k, y - k) not in mask for k in range(1, lit_w + 1)))
        b = any((x + k, y + k) not in mask or (x + k, y) not in mask or (x, y + k) not in mask
                for k in range(1, dark_w + 1))
        t = base
        if a and not b:
            t = base + hi
        elif b and not a:
            t = base - lo
        cv.set(x, y, ramp[clamp(t)])


def put(cv, pts, c):
    for (x, y) in pts:
        cv.set(x, y, c)


def solid(cv):
    return {(x, y) for y in range(cv.h) for x in range(cv.w) if cv.get(x, y)[3] > 0}


def ramp_of(c):
    for r in RAMPS:
        if c in r:
            return r
    return None


def outline(cv, color=OUTLINE, selective=True):
    """그림 둘레 1px 외곽선 (4방향). selective: 그림의 위·왼쪽 바깥 칸은 그 재질의 가장 어두운 색 (용사와 같은 방식)."""
    fill = solid(cv)
    out = []
    for y in range(cv.h):
        for x in range(cv.w):
            if (x, y) in fill:
                continue
            nb = [(dx, dy) for dx, dy in ((1, 0), (0, 1), (-1, 0), (0, -1)) if (x + dx, y + dy) in fill]
            if not nb:
                continue
            c = color
            if selective and all(d in ((1, 0), (0, 1)) for d in nb):
                r = ramp_of(cv.get(x + nb[0][0], y + nb[0][1])[:3])
                if r is not None and r is not NAVY:
                    c = r[0]
            out.append((x, y, c))
    for x, y, c in out:
        cv.set(x, y, c)


def sparkle(cv, x, y, big=False):
    """반짝임 (+ 모양, 가운데 흰색)."""
    cv.set(x, y, WHITE)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        cv.set(x + dx, y + dy, GOLD[4])
    if big:
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            cv.set(x + dx, y + dy, GOLD[3])


# ================================================================ 9-slice 틀
def spr_panel():
    """큰 판: 외곽선 · 금 테(위·왼쪽 밝게, 아래·오른쪽 어둡게) · 안쪽 그림자 · 모서리 금 꺾쇠와 징 · 남색 바탕."""
    w = h = 24
    cv = Canvas(w, h)

    def fn(x, y, d, s):
        cx = x if x < w // 2 else w - 1 - x                          # 가장 가까운 모서리까지 거리
        cy = y if y < h // 2 else h - 1 - y
        arm = max(cx, cy)
        if d == 0:
            return OUTLINE
        if d == 1:
            return GOLD[3] if lit(s) else GOLD[1] if shaded(s) else GOLD[2]
        if d == 2 and arm <= 6:                                      # 모서리 꺾쇠 (금 2줄 두께)
            return GOLD[2]
        if d == 2 and arm == 7:
            return OUTLINE                                           # 꺾쇠 끝
        if d == 3 and arm <= 6:
            if cx == 3 and cy == 3:
                return GOLD[4] if (x < w // 2 and y < h // 2) else GOLD[3]   # 징
            return OUTLINE                                           # 꺾쇠 안쪽 선
        if d == 2:
            return DEEP if lit(s) else NAVY[2] if shaded(s) else NAVY[0]
        return NAVY[1]

    paint(cv, rrect(0, 0, w - 1, h - 1, 2), fn)
    return cv


def spr_panel_inner():
    """판 안의 움푹한 칸: NAVY[2] 테(아래·오른쪽은 빛 받는 턱) · 위·왼쪽 안쪽 그림자 · NAVY[0] 바탕."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return NAVY[3] if shaded(s) else NAVY[2]
        if d == 1 and ("T" in s or "L" in s):
            return DEEP
        return NAVY[0]

    paint(cv, rrect(0, 0, 15, 15, 1), fn)
    return cv


def plate_mask(w=32, h=20, tip=6):
    out = set()
    for y in range(h):
        if y < tip:
            xl = tip - y
        elif y < h - tip:
            xl = 0
        else:
            xl = y - (h - tip - 1)
        for x in range(xl, w - xl):
            out.add((x, y))
    return out


def spr_plate():
    """스테이지 명판: 양 끝이 뾰족한 남색 판, 금 테 2줄(밝은 줄·어두운 줄), 안쪽 어두운 선."""
    w, h, tip = 32, 20, 6
    cv = Canvas(w, h)

    def fn(x, y, d, s):
        if tip <= y < h - tip:
            s = s.replace("T", "").replace("B", "")                  # 세로로 늘어나는 끝부분은 줄마다 같게
        if d == 0:
            return OUTLINE
        if d == 1:
            if s == "T":
                return GOLD[4]
            if lit(s):
                return GOLD[3]
            if s == "B":
                return GOLD[2]
            if shaded(s):
                return GOLD[1]
            return GOLD[2]
        if d == 2:
            return GOLD[2] if lit(s) else GOLD[1]
        if d == 3:
            return OUTLINE
        if d == 4 and "T" in s:
            return NAVY[3]
        if d == 4 and "B" in s:
            return NAVY[1]
        return NAVY[2]

    paint(cv, plate_mask(w, h, tip), fn)
    return cv


def spr_pill():
    """재화 칸: 둥근 캡슐, 반투명 남색(알파 215), 위쪽 1px 하이라이트."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if d == 1 and "T" in s and y <= 2:
            return NAVY[3]
        return NAVY[0] + (A_FILL,)

    paint(cv, rrect(0, 0, 15, 15, 4), fn)
    return cv


def spr_row():
    """능력치 줄 바탕: NAVY[2], 위 1px 밝은 선, 아래 1px 어두운 선, 모서리 2px 둥글게."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if d == 1 and "T" in s:
            return NAVY[3]
        if d == 1 and "B" in s:
            return NAVY[0]
        return NAVY[2]

    paint(cv, rrect(0, 0, 15, 15, 2), fn)
    return cv


def spr_slot():
    """아이콘 칸: 어두운 바닥, GOLD[1] 테, 위·왼쪽 안쪽 그림자 · 아래·오른쪽 빛 받는 턱."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if d == 1:
            return GOLD[2] if shaded(s) else GOLD[1]
        if d == 2:
            if "T" in s or "L" in s:
                return DEEP
            return NAVY[1]
        return NAVY[0]

    paint(cv, rrect(0, 0, 15, 15, 1), fn)
    return cv


def spr_button(ramp):
    """누를 수 있는 버튼: 위 1px 하이라이트 · 밝은 띠 · 몸통 · 왼쪽 밝은 선/오른쪽 어두운 선 · 아래 2px 턱."""
    cv = Canvas(24, 24)
    h = 24

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if y == h - 2:
            return ramp[0]
        if y == h - 3:
            return ramp[1]
        if d == 1 and "T" in s:
            return ramp[4]
        if y <= 5:
            return ramp[3]
        if d == 1 and "L" in s:
            return ramp[3]
        if d == 1 and "R" in s:
            return ramp[1]
        return ramp[2]

    paint(cv, rrect(0, 0, 23, 23, 3), fn)
    return cv


def spr_button_down(ramp):
    """눌린 버튼 (UI v1 다듬기, 2026-12-17): 면이 2px 내려간 모양 — 위 2줄은 비우고 아래 2px 턱이 없다.
    같은 24×24에 그려서 border만 [8, 7, 8, 9]로 바꾸면 늘린 크기가 원래 버튼과 같다 (코드가 누르는 동안 글씨도 2px 내림)."""
    cv = Canvas(24, 24)
    h = 24

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if d == 1 and "T" in s:
            return ramp[4]
        if y <= 7:
            return ramp[3]
        if d == 1 and "B" in s:
            return ramp[1]
        if d == 1 and "L" in s:
            return ramp[3]
        if d == 1 and "R" in s:
            return ramp[1]
        return ramp[2]

    paint(cv, rrect(0, 2, 23, h - 1, 3), fn)
    return cv


def spr_chip_on():
    """선택된 칩: 밝은 금 바탕(진한 글씨용), 위·왼쪽 밝은 테, 아래 어두운 테."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if d == 1:
            if "T" in s:
                return GOLD[4]
            if "B" in s:
                return GOLD[1]
            if "L" in s:
                return GOLD[4]
            return GOLD[2]
        if d == 2 and "B" in s:
            return GOLD[2]
        return GOLD[3]

    paint(cv, rrect(0, 0, 15, 15, 3), fn)
    return cv


def spr_chip_off():
    """선택 안 된 칩: 어두운 남색, 위 밝은 선, 아래 어두운 선."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return OUTLINE
        if d == 1:
            if "T" in s:
                return NAVY[3]
            if "B" in s:
                return NAVY[0]
            return NAVY[2]
        return NAVY[1]

    paint(cv, rrect(0, 0, 15, 15, 3), fn)
    return cv


def spr_tab_bar():
    """아래 탭 바탕: 짙은 가죽/나무, 위에 2px 금 테(밝은 줄 + 금), 그 아래 그림자와 나무 턱."""
    cv = Canvas(16, 16)
    for y in range(16):
        for x in range(16):
            if x in (0, 15) or y in (0, 15):
                c = OUTLINE
            elif y == 1:
                c = GOLD[3]
            elif y == 2:
                c = GOLD[2]
            elif y == 3:
                c = LEATHER[0]
            elif y == 4:
                c = LEATHER[2]
            elif y == 14:
                c = LEATHER[0]
            else:
                c = LEATHER[1]
            cv.set(x, y, c)
    return cv


def spr_tab_on():
    """선택된 탭 테두리: 따뜻한 금빛 2줄, 가운데 투명."""
    cv = Canvas(16, 16)

    def fn(x, y, d, s):
        if d == 0:
            return GOLD[4] if "T" in s and "R" not in s and "L" not in s else GOLD[3]
        if d == 1:
            return GOLD[2]
        return None

    paint(cv, rrect(0, 0, 15, 15, 2), fn)
    return cv


def spr_bar_bg():
    """막대 홈: 불투명 남색 (반투명이면 전투 배경 그림이 홈 안에 비쳐 보임, 2026-12-17)."""
    cv = Canvas(8, 8)

    def fn(x, y, d, s):
        return OUTLINE if d == 0 else NAVY[0] + (255,)

    paint(cv, rrect(0, 0, 7, 7, 1), fn)
    return cv


def spr_bar_fill():
    cv = Canvas(8, 6)
    for y in range(6):
        for x in range(8):
            cv.set(x, y, BAR_TOP if y == 0 else BAR_LOW if y == 5 else BAR_MID)
    return cv


def spr_dim():
    cv = Canvas(4, 4)
    for y in range(4):
        for x in range(4):
            cv.set(x, y, (0, 0, 0, A_DIM))
    return cv


# ================================================================ 아이콘 도우미
def ell(cv, cx, cy, rx, ry=None):
    return mask_ellipse(cv.w, cv.h, cx, cy, rx, rx if ry is None else ry)


def poly(cv, pts):
    return mask_polygon(cv.w, cv.h, pts)


def seg(cv, x0, y0, x1, y1, r):
    return mask_segment(cv.w, cv.h, x0, y0, x1, y1, r)


def draw_coin(cv, cx, cy, r=7.3, hole=2):
    """엽전: 둥근 금화 + 가운데 네모 구멍 + 구멍 둘레 돋은 테 + 글자 자리 4곳 + 테 반짝임.
    cx·cy는 정수 (16x16 칸의 (8, 8) 기준에서 옮긴 만큼 장식도 함께 옮김).
    반지름 7.3: 가장자리 계단이 5·3·2·1·1칸이라 둥글게 보임 (7.0이면 5·4·3·2·1칸 45도 계단이라 팔각형으로 보임)."""
    disk = ell(cv, cx, cy, r)
    for (x, y), (d, s) in rings(disk).items():
        if d == 0:
            c = GOLD[3] if lit(s) else GOLD[1] if shaded(s) else GOLD[2]
        elif d == 1:
            c = GOLD[1] if lit(s) else GOLD[3] if shaded(s) else GOLD[2]      # 테 안쪽 홈 (빛 반대)
        else:
            c = GOLD[2]
        cv.set(x, y, c)
    h0 = int(round(cx - hole))
    h1 = int(round(cx + hole)) - 1
    v0 = int(round(cy - hole))
    v1 = int(round(cy + hole)) - 1
    for y in range(v0 - 1, v1 + 2):
        for x in range(h0 - 1, h1 + 2):
            if h0 <= x <= h1 and v0 <= y <= v1:
                cv.set(x, y, OUTLINE)                                         # 구멍
                continue
            top, left, bot, right = y == v0 - 1, x == h0 - 1, y == v1 + 1, x == h1 + 1
            if (top or left) and not (bot or right):
                c = GOLD[4] if (top and left) else GOLD[3]
            elif (bot or right) and not (top or left):
                c = GOLD[1]
            else:
                c = GOLD[2]
            cv.set(x, y, c)
    ox, oy = int(cx) - 8, int(cy) - 8

    def at(pts):
        return [(x + ox, y + oy) for (x, y) in pts]

    put(cv, at([(4, 4), (5, 3), (3, 5)]), GOLD[3])                   # 앞면 왼쪽 위 밝은 곳
    put(cv, at([(7, 3), (8, 3), (7, 12), (8, 12), (3, 7), (3, 8), (12, 7), (12, 8)]), GOLD[1])   # 글자 자리
    put(cv, at([(3, 2), (2, 3)]), GOLD[4])                           # 테 반짝임 (빛 쪽 45도)
    return disk


def up_arrow(cv, cx, top, bottom, head_w, shaft_w, head_h, ramp=GREEN):
    """위 화살표 (왼쪽 반은 밝게, 오른쪽 반은 어둡게)."""
    hw = head_w / 2
    head = poly(cv, [(cx - hw, top + head_h), (cx, top), (cx + hw, top + head_h)])
    shaft = poly(cv, [(cx - shaft_w / 2, top + head_h - 0.5), (cx + shaft_w / 2, top + head_h - 0.5),
                      (cx + shaft_w / 2, bottom), (cx - shaft_w / 2, bottom)])
    m = head | shaft
    for (x, y) in m:
        left = x + 0.5 < cx
        t = 3 if left else 2
        cv.set(x, y, ramp[t])
    for (x, y), (d, s) in rings(m).items():
        if d == 0:
            if "B" in s:
                cv.set(x, y, ramp[1])
            elif x + 0.5 < cx and ("T" in s or "L" in s):
                cv.set(x, y, ramp[4])
    return m


def diag_sword(cv, s0, tip_t, guard_t, grip_len=8, guard_len=4):
    """45도 칼 (손잡이 왼쪽 아래 → 칼끝 오른쪽 위). s = x+y (칼에 수직인 줄), t = x-y (칼 방향).
    칼날 4줄 (빛 받는 반쪽 흰색·밝은 강철, 그늘 반쪽 어두운 강철), 날밑 2줄 + 가운데 보석, 손잡이 2줄(감은 가죽), 끝 장식."""
    def at(s, t):
        return ((s + t) // 2, (s - t) // 2)

    blade = {s0 - 1: (WHITE, tip_t - 3), s0: (STEEL[4], tip_t), s0 + 1: (STEEL[2], tip_t - 1),
             s0 + 2: (STEEL[1], tip_t - 4)}
    for s, (c, tmax) in blade.items():
        for t in range(guard_t + 1, tmax + 1):
            if (s + t) % 2 == 0:
                cv.set(*at(s, t), c)
    for s in (s0, s0 + 1):                                           # 손잡이
        for t in range(guard_t - grip_len - 1, guard_t - 1):
            if (s + t) % 2:
                continue
            wrap = ((t - guard_t) // 2) % 2 == 0
            c = (LEATHER[3] if not wrap else LEATHER[2]) if s == s0 else (LEATHER[1] if not wrap else LEATHER[0])
            cv.set(*at(s, t), c)
    for t in (guard_t, guard_t - 1):                                 # 날밑
        for s in range(s0 - guard_len, s0 + guard_len + 2):
            if (s + t) % 2:
                continue
            if s <= s0 - guard_len + 1:
                c = GOLD[4]
            elif s >= s0 + guard_len:
                c = GOLD[1]
            else:
                c = GOLD[3] if t == guard_t else GOLD[2]
            cv.set(*at(s, t), c)
    gs = s0 if (s0 + guard_t) % 2 == 0 else s0 + 1
    cv.set(*at(gs, guard_t), RED[3])                                 # 날밑 보석
    tp = guard_t - grip_len - 2                                      # 칼자루 끝 장식 (2x2 + 빛)
    ps = s0 if (s0 + tp) % 2 == 0 else s0 + 1
    px, py = at(ps, tp)
    put(cv, [(px, py)], GOLD[3])
    put(cv, [(px - 1, py)], GOLD[4])
    put(cv, [(px, py + 1)], GOLD[1])
    put(cv, [(px - 1, py + 1)], GOLD[2])


# ================================================================ 아이콘
def ico_coin():
    cv = Canvas(16, 16)
    draw_coin(cv, 8, 8)
    outline(cv)
    return cv


def ico_ruby():
    cv = Canvas(16, 16)
    top, gird, bot = 2.0, 6.0, 15.6
    facets = [
        ([(4, top), (6.5, top), (5, gird), (1, gird)], RED[4]),
        ([(6.5, top), (9.5, top), (11, gird), (5, gird)], RED[3]),
        ([(9.5, top), (12, top), (15, gird), (11, gird)], RED[2]),
        ([(1, gird), (5, gird), (8, bot)], RED[3]),
        ([(5, gird), (11, gird), (8, bot)], RED[2]),
        ([(11, gird), (15, gird), (8, bot)], RED[1]),
    ]
    for pts, c in facets:
        put(cv, poly(cv, pts), c)
    put(cv, [(4, 3), (5, 3), (4, 4)], WHITE)                         # 반짝임
    put(cv, [(7, 3)], RED[4])
    put(cv, [(3, 6), (4, 6)], RED[4])
    put(cv, [(8, 13)], RED[1])
    outline(cv)
    return cv


def star_pts(cx, cy, R, r, n=5, rot=-90.0):
    pts = []
    for i in range(2 * n):
        a = math.radians(rot + i * 180.0 / n)
        rad = R if i % 2 == 0 else r
        pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    return pts


def facet_star(cv, cx, cy, R, r, ramp, n=5, rot=-90.0):
    """면이 나뉜 별: 팔마다 두 면, 빛(왼쪽 위)을 향한 면이 밝다."""
    m = poly(cv, star_pts(cx, cy, R, r, n, rot))
    lx, ly = -0.70, -0.72
    for (x, y) in m:
        ang = math.degrees(math.atan2(y + 0.5 - cy, x + 0.5 - cx))
        rel = (ang - rot) % 360.0
        k = round(rel / (360.0 / n)) % n
        tip = rot + k * 360.0 / n
        diff = ((ang - tip + 180.0) % 360.0) - 180.0
        face = tip + (-36.0 if diff < 0 else 36.0) * 0.5 * (5.0 / n)
        dot = math.cos(math.radians(face)) * lx + math.sin(math.radians(face)) * ly
        t = 4 if dot > 0.55 else 3 if dot > 0.05 else 2 if dot > -0.55 else 1
        cv.set(x, y, ramp[t])
    return m


def ico_sp():
    """SP 별: 파란 버튼(btn_blue) 위에서도 보이도록 하늘색 면 (경험치 막대 색과 같은 계열)."""
    cv = Canvas(16, 16)
    facet_star(cv, 8.0, 8.7, 7.6, 3.4, SKY)
    put(cv, [(7, 5), (6, 7)], WHITE)
    outline(cv, selective=False)
    return cv


def ico_boss():
    cv = Canvas(24, 24)
    horn = set()
    p0, p1, p2 = (7.0, 8.0), (1.0, 8.0), (2.2, 1.2)
    for i in range(25):
        t = i / 24
        x = (1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0]
        y = (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1]
        rr = 2.3 * (1 - t) + 0.55 * t
        horn |= ell(cv, x, y, rr)
    horn |= {(23 - x, y) for (x, y) in horn}
    vol(cv, horn, LEATHER, base=3)
    for (x, y) in horn:                                              # 뿔 마디
        if (x + y) % 4 == 0 and cv.get(x, y)[:3] == LEATHER[3] and y > 2:
            cv.set(x, y, LEATHER[2])
    skull = ell(cv, 12.0, 10.5, 7.5, 7.0) | rrect(7, 14, 16, 20, 2)
    vol(cv, skull, STEEL, base=3, lit_w=1, dark_w=2)
    for (x, y) in skull:
        if y >= 16 and cv.get(x, y)[:3] == STEEL[3]:
            cv.set(x, y, STEEL[2])
    for cx in (8.5, 15.5):                                           # 눈구멍 + 빨간 눈빛
        put(cv, ell(cv, cx, 11.5, 2.4, 2.1), OUTLINE)
    put(cv, [(7, 11), (15, 11)], RED[4])
    put(cv, [(8, 11), (16, 11), (7, 12), (15, 12)], RED[3])
    put(cv, [(8, 12), (16, 12)], RED[2])
    put(cv, [(11, 14), (12, 14), (11, 15), (12, 15)], OUTLINE)     # 코
    for x in range(8, 16):                                           # 이
        cv.set(x, 17, OUTLINE)
        if x in (9, 11, 13, 15) or x == 8:
            cv.set(x, 18, OUTLINE)
    put(cv, [(14, 5), (15, 6), (15, 7)], STEEL[1])                   # 금
    outline(cv)
    return cv


def ico_flag():
    cv = Canvas(16, 16)
    pole = rect(2, 3, 3, 14)
    put(cv, pole, LEATHER[2])
    put(cv, [(2, y) for y in range(3, 15)], LEATHER[3])
    put(cv, [(2, 1), (3, 1), (2, 2), (3, 2)], GOLD[3])
    put(cv, [(2, 1)], GOLD[4])
    put(cv, [(3, 2)], GOLD[1])
    for x in range(4, 15):
        ph = (x - 4) / 10.0 * 2 * math.pi
        w = int(round(1.15 * math.sin(ph)))
        top, bot = 3 - w, 9 - w
        tone = 3 if math.cos(ph) > 0.3 else 2 if math.cos(ph) > -0.5 else 1
        for y in range(top, bot + 1):
            c = RED[tone]
            if y == top:
                c = RED[min(4, tone + 1)]
            if y == bot:
                c = RED[max(0, tone - 1)]
            cv.set(x, y, c)
    outline(cv)
    return cv


def grid_mask(rows, ch="#"):
    return {(x, y) for y, row in enumerate(rows) for x, c in enumerate(row) if c == ch}


def ico_lock():
    cv = Canvas(12, 12)
    rows = [
        "...oooooo...",
        "..o433332o..",
        "..o3oooo2o..",
        "..o3o..o1o..",
        "..o3o..o1o..",
        ".oooooooooo.",
        ".o44444443o.",
        ".o433kk332o.",
        ".o333kk322o.",
        ".o333kk222o.",
        ".o22222111o.",
        "..oooooooo..",
    ]
    legend = {"o": OUTLINE, "k": OUTLINE, "4": STEEL[4], "3": STEEL[3], "2": STEEL[2], "1": STEEL[1]}
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in legend:
                cv.set(x, y, legend[ch])
    put(cv, [(6, 7)], STEEL[1])                                      # 열쇠 구멍 아래쪽 그늘
    return cv


def ico_gear():
    """톱니 8개 (위아래좌우 4칸 폭 · 대각선 3칸), 가운데 둥근 구멍."""
    cv = Canvas(16, 16)
    m = grid_mask([
        "................",
        "......####......",
        "......####......",
        "...##.####.##...",
        "...##########...",
        "....########....",
        ".######..######.",
        ".#####....#####.",
        ".#####....#####.",
        ".######..######.",
        "....########....",
        "...##########...",
        "...##.####.##...",
        "......####......",
        "......####......",
        "................",
    ])
    bevel(cv, m, STEEL, base=3)
    for (x, y) in m:                                                 # 구멍 둘레 한 단계 어둡게 (움푹)
        if (x - 7.5) ** 2 + (y - 7.5) ** 2 <= 3.3 ** 2 and cv.get(x, y)[:3] == STEEL[3]:
            cv.set(x, y, STEEL[2])
    put(cv, [(9, 6), (9, 9), (6, 9)], STEEL[4])                      # 구멍 아래·오른쪽 턱이 빛 받음
    outline(cv)
    return cv


def ico_auto():
    """두 화살표가 원을 이룸 (위 호는 오른쪽에서 아래로, 아래 호는 왼쪽에서 위로)."""
    cv = Canvas(16, 16)
    m = grid_mask([
        "................",
        "................",
        "................",
        "......####......",
        "....########....",
        "....##....##....",
        ".........######.",
        "...##.....####..",
        "..####.....##...",
        ".######.........",
        "....##....##....",
        "....########....",
        "......####......",
        "................",
        "................",
        "................",
    ])
    vol(cv, m, GOLD, base=3, lit_w=1, dark_w=1)
    put(cv, [(6, 3), (7, 3), (4, 4), (5, 4)], GOLD[4])
    put(cv, [(10, 12), (11, 11), (8, 12), (9, 12)], GOLD[1])
    outline(cv)
    return cv


def ico_clock():
    cv = Canvas(12, 12)
    disk = ell(cv, 6.0, 6.0, 5.0)
    for (x, y), (d, s) in rings(disk).items():
        if d == 0:
            c = GOLD[3] if lit(s) else GOLD[1] if shaded(s) else GOLD[2]
        elif d == 1 and ("B" in s or "R" in s):
            c = STEEL[3]
        else:
            c = STEEL[4]
        cv.set(x, y, c)
    put(cv, [(5, 3), (5, 4), (5, 5), (6, 5), (7, 5)], OUTLINE)
    put(cv, [(5, 5)], RED[2])
    outline(cv)
    return cv


def badge():
    cv = Canvas(10, 10)
    disk = ell(cv, 5.0, 5.0, 3.9)
    vol(cv, disk, RED, base=2, lit_w=1, dark_w=1)
    put(cv, [(4, 2), (5, 2), (4, 3), (5, 3), (4, 4), (5, 4), (4, 5), (5, 5), (4, 7), (5, 7)], WHITE)
    put(cv, [(5, 5)], STEEL[3])
    outline(cv, selective=False)
    return cv


# ---------------------------------------------------------------- 능력치 아이콘 24x24
def ico_stat_atk():
    cv = Canvas(24, 24)
    diag_sword(cv, 22, 18, -4, grip_len=8, guard_len=4)
    outline(cv)
    return cv


def ico_stat_hp():
    cv = Canvas(24, 24)
    # 아래 V: 정확히 45도 (줄마다 양쪽 1칸씩)로 내려와 2칸 한 줄로 끝남 (세로 3~20칸, 가운데 정렬).
    # 예전 (2.4,10)-(21.6,10)-(12,21.2)는 끝에 2칸짜리 줄이 두 번 생겨 끝이 뭉툭하게 튀어나왔다.
    heart = ell(cv, 7.6, 8.8, 5.6, 5.3) | ell(cv, 16.4, 8.8, 5.6, 5.3) | poly(cv, [(1.4, 10.0), (22.6, 10.0), (12.0, 20.6)])
    vol(cv, heart, RED, base=2, lit_w=2, dark_w=1)
    put(cv, [(5, 6), (6, 5), (5, 7), (7, 5)], RED[4])
    put(cv, [(5, 6), (6, 5)], WHITE)
    put(cv, [(15, 6)], RED[4])
    outline(cv)
    return cv


def ico_stat_critRate():
    """과녁 + 금색 조준 눈금 4개. 눈금 끝에도 외곽선이 들어가도록 과녁을 3~20칸, 눈금을 1~22칸 안에 둔다
    (눈금이 그림 가장자리 0·23칸까지 닿으면 끝에 외곽선을 둘 자리가 없음)."""
    cv = Canvas(24, 24)
    bands = [(9.45, RED), (7.1, STEEL), (4.6, RED), (2.2, STEEL)]      # 9.45: 3~20칸 안에서 계단 2·1·1·0·1로 둥긂
    for r, ramp in bands:
        m = ell(cv, 12.0, 12.0, r)
        bevel(cv, m, ramp, base=3 if ramp is STEEL else 2)
    for (x0, y0, x1, y1) in ((11, 1, 12, 3), (11, 20, 12, 22), (1, 11, 3, 12), (20, 11, 22, 12)):
        put(cv, rect(x0, y0, x1, y1), GOLD[3])
    put(cv, [(11, 1), (1, 11), (11, 20), (20, 11)], GOLD[4])
    put(cv, [(12, 3), (3, 12), (12, 22), (22, 12)], GOLD[1])
    outline(cv)
    return cv


def burst_pts(cx, cy, n, R, r, rot, jit):
    pts = []
    for i in range(2 * n):
        a = math.radians(rot + i * 180.0 / n)
        rad = (R if i % 2 == 0 else r) * jit[i % len(jit)]
        pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    return pts


def ico_stat_critDmg():
    cv = Canvas(24, 24)
    outer = poly(cv, burst_pts(12.0, 12.2, 8, 11.6, 6.4, -90.0, [1.0, 1.0, 0.9, 1.0, 1.0, 1.0, 0.92, 1.0]))
    vol(cv, outer, RED, base=3, lit_w=1, dark_w=1)
    mid = poly(cv, burst_pts(12.0, 12.2, 8, 8.0, 4.6, -67.5, [1.0]))
    vol(cv, mid, GOLD, base=3, lit_w=1, dark_w=1)
    core = ell(cv, 12.0, 12.2, 3.0)
    put(cv, core, GOLD[4])
    put(cv, [(11, 11), (12, 11), (11, 12)], WHITE)
    outline(cv)
    return cv


def chevron(cv, a, top=4.0, bot=20.0, depth=8.0, thick=4.5):
    mid = (top + bot) / 2
    return poly(cv, [(a, top), (a + thick, top), (a + thick + depth, mid), (a + thick, bot), (a, bot), (a + depth, mid)])


def ico_stat_atkSpeed():
    cv = Canvas(24, 24)
    for a, bright in ((1.5, False), (9.5, True)):
        m = chevron(cv, a)
        for (x, y) in m:
            upper = y + 0.5 < 12.0
            t = (4 if bright else 3) if upper else (2 if bright else 1)
            cv.set(x, y, BLUE[t])
        for (x, y), (d, s) in rings(m).items():
            if d == 0 and "T" in s and y < 12:
                cv.set(x, y, WHITE if bright else BLUE[4])
    outline(cv)
    return cv


def ico_stat_moveSpeed():
    cv = Canvas(24, 24)
    feathers = [
        [(9.5, 5.5), (2.0, 2.0), (3.0, 4.5), (9.5, 8.0)],
        [(9.5, 8.0), (1.0, 6.5), (2.5, 9.0), (9.5, 10.5)],
        [(9.5, 10.5), (2.0, 11.5), (4.0, 13.0), (9.5, 12.5)],
    ]
    for f in feathers:
        bevel(cv, poly(cv, f), STEEL, base=3)
    boot = rect(9, 5, 15, 15) | poly(cv, [(9.0, 13.0), (16.5, 13.0), (20.5, 14.8), (22.0, 17.0), (22.0, 20.0), (9.0, 20.0)])
    vol(cv, boot, LEATHER, base=2, lit_w=1, dark_w=1)
    put(cv, rect(8, 3, 16, 5), GOLD[2])
    put(cv, [(x, 3) for x in range(8, 17)], GOLD[3])
    put(cv, [(8, 3)], GOLD[4])
    put(cv, [(x, 5) for x in range(8, 17)], GOLD[1])
    for x in range(9, 23):
        if (x, 20) in boot:
            cv.set(x, 20, LEATHER[0])
    put(cv, [(x, 19) for x in range(9, 13)], LEATHER[1])
    put(cv, [(17, 15), (18, 15)], LEATHER[3])
    outline(cv)
    for (x0, x1, y) in ((1, 5, 16), (3, 6, 19)):                     # 속도선
        put(cv, [(x, y) for x in range(x0, x1 + 1)], STEEL[3])
    return cv


def ico_stat_wonGain():
    cv = Canvas(24, 24)
    draw_coin(cv, 9, 14)                                             # ico_coin과 같은 동전을 (1, 6)칸 옮김 (14x14, 구멍 가운데)
    up_arrow(cv, 18.0, 1.0, 13.0, 9.0, 4.0, 5.0)
    outline(cv)
    return cv


def ico_stat_expGain():
    cv = Canvas(24, 24)
    cover = poly(cv, [(1.0, 12.0), (10.0, 10.5), (19.0, 12.0), (19.0, 21.0), (10.0, 20.0), (1.0, 21.0)])
    put(cv, cover, BLUE[2])
    for (x, y), (d, s) in rings(cover).items():
        if d == 0:
            cv.set(x, y, BLUE[3] if lit(s) else BLUE[1])
    left = poly(cv, [(2.0, 11.0), (9.5, 9.0), (9.5, 19.0), (2.0, 20.0)])
    right = poly(cv, [(10.5, 9.0), (18.0, 11.0), (18.0, 20.0), (10.5, 19.0)])
    put(cv, left, STEEL[4])
    put(cv, right, STEEL[3])
    for (x, y), (d, s) in rings(left).items():
        if d == 0 and "B" in s:
            cv.set(x, y, STEEL[3])
    for y in (13, 15, 17):
        put(cv, [(x, y) for x in range(4, 9)], STEEL[2])
        put(cv, [(x, y) for x in range(12, 17)], STEEL[2])
    put(cv, [(10, y) for y in range(9, 20)], BLUE[1])
    up_arrow(cv, 18.0, 1.0, 11.0, 9.0, 4.0, 5.0)
    outline(cv)
    return cv


# ---------------------------------------------------------------- 탭 아이콘 24x24
def ico_tab_grow():
    cv = Canvas(24, 24)
    up_arrow(cv, 12.0, 2.0, 22.0, 19.0, 8.0, 9.0)
    outline(cv)
    sparkle(cv, 20, 4, big=True)
    sparkle(cv, 4, 17)
    return cv


def ico_tab_equip():
    cv = Canvas(24, 24)
    diag_sword(cv, 22, 18, -6, grip_len=6, guard_len=3)
    plume = seg(cv, 14.0, 5.5, 11.5, 2.6, 1.7) | seg(cv, 11.5, 2.6, 7.0, 3.2, 1.4) | seg(cv, 7.0, 3.2, 5.0, 6.0, 1.0)
    vol(cv, plume, RED, base=3, lit_w=1, dark_w=1)
    dome = ell(cv, 14.0, 11.5, 6.0, 6.3)
    cheek = poly(cv, [(8.0, 11.0), (20.0, 11.0), (20.0, 18.0), (17.5, 21.6), (10.5, 21.6), (8.0, 18.0)])
    helm = dome | cheek
    vol(cv, helm, STEEL, base=3, lit_w=1, dark_w=2)
    for y in range(6, 13):                                           # 가운데 능선 (왼쪽 밝게·오른쪽 어둡게)
        if (13, y) in helm:
            cv.set(13, y, STEEL[4])
            cv.set(14, y, STEEL[2])
    put(cv, [(x, 13) for x in range(9, 19)], OUTLINE)                # 눈 틈 (T자 투구)
    put(cv, [(x, 14) for x in range(9, 19) if x not in (13, 14)], STEEL[4])
    put(cv, [(13, y) for y in range(14, 19)], OUTLINE)               # 숨구멍
    put(cv, [(14, y) for y in range(14, 19)], OUTLINE)
    for (x, y) in ((10, 17), (17, 17), (10, 19), (17, 19)):          # 뺨 징
        cv.set(x, y, GOLD[3])
    outline(cv)
    return cv


def ico_tab_gacha():
    cv = Canvas(24, 24)
    lid = rrect(2, 6, 21, 12, 3)
    body = rect(2, 12, 21, 21)
    vol(cv, lid, LEATHER, base=3, lit_w=1, dark_w=1)
    vol(cv, body, LEATHER, base=2, lit_w=1, dark_w=1)
    for x0 in (5, 17):
        for y in range(6, 22):
            for x in (x0, x0 + 1):
                if (x, y) in lid or (x, y) in body:
                    cv.set(x, y, GOLD[3] if x == x0 else GOLD[1])
    for x in range(2, 22):
        cv.set(x, 12, GOLD[3])
        cv.set(x, 13, GOLD[1])
    plate = rect(10, 11, 13, 16)
    bevel(cv, plate, GOLD, base=3)
    put(cv, [(11, 13), (12, 13), (11, 14)], OUTLINE)
    outline(cv)
    sparkle(cv, 3, 2, big=False)
    sparkle(cv, 20, 2, big=True)
    return cv


def ico_tab_book():
    cv = Canvas(24, 24)
    pages = rect(6, 3, 19, 21)
    put(cv, pages, GOLD[4])
    put(cv, [(19, y) for y in range(3, 22)], GOLD[3])
    put(cv, [(x, 21) for x in range(6, 20)], GOLD[3])
    cover = rrect(4, 2, 18, 20, 1)
    vol(cv, cover, RED, base=2, lit_w=1, dark_w=1)
    put(cv, [(5, y) for y in range(3, 20)], RED[1])                  # 책등
    for y in (5, 17):
        put(cv, [(x, y) for x in range(4, 7)], GOLD[3])
    gem = poly(cv, [(11.5, 7.0), (15.0, 11.0), (11.5, 15.0), (8.0, 11.0)])
    bevel(cv, gem, GOLD, base=3)
    put(cv, [(11, 10), (11, 11), (12, 11)], BLUE[3])
    put(cv, [(11, 10)], BLUE[4])
    for (x, y) in ((17, 2), (18, 2), (18, 3), (17, 20), (18, 20), (18, 19)):
        cv.set(x, y, GOLD[2])
    ribbon = rect(14, 20, 15, 23) - {(14, 23), (15, 23)}
    put(cv, ribbon, BLUE[2])
    put(cv, [(14, 22)], BLUE[3])
    put(cv, [(15, 22)], BLUE[1])
    outline(cv)
    return cv


def ico_tab_quest():
    cv = Canvas(24, 24)
    paper = rect(6, 4, 17, 19)
    put(cv, paper, GOLD[4])
    put(cv, [(17, y) for y in range(4, 20)], GOLD[3])
    for y, (x0, x1) in ((7, (8, 15)), (9, (8, 13)), (11, (8, 15)), (13, (8, 12))):
        put(cv, [(x, y) for x in range(x0, x1 + 1)], LEATHER[3])
    for y0 in (2, 18):
        roll = rrect(4, y0, 19, y0 + 2, 1)
        vol(cv, roll, LEATHER, base=3, lit_w=1, dark_w=1)
        put(cv, [(3, y0 + 1), (20, y0 + 1)], GOLD[3])
    check = seg(cv, 11.0, 15.5, 13.8, 18.4, 1.6) | seg(cv, 13.8, 18.4, 20.5, 9.2, 1.6)
    vol(cv, check, GREEN, base=3, lit_w=1, dark_w=1)
    outline(cv)
    return cv


# ---------------------------------------------------------------- 초상화 틀 44x44
def portrait_frame():
    cv = Canvas(44, 44)
    octo = chamfer(0, 0, 43, 43, 4)
    hole = rect(4, 4, 39, 39)
    info = rings(octo)
    for (x, y), (d, s) in info.items():
        if (x, y) in hole:
            continue
        if d == 0:
            c = OUTLINE
        elif d == 1:
            c = GOLD[4] if lit(s) else GOLD[1] if shaded(s) else GOLD[2]
        elif d == 2:
            c = GOLD[3] if lit(s) else GOLD[2]
        else:
            top_left = y < 4 or x < 4
            bot_right = y > 39 or x > 39
            c = GOLD[1] if top_left and not bot_right else GOLD[3] if bot_right and not top_left else GOLD[2]
        cv.set(x, y, c)
    gem = {
        (19, 40): OUTLINE, (24, 40): OUTLINE,
        (20, 40): RED[4], (21, 40): RED[4], (22, 40): RED[3], (23, 40): RED[3],
        (18, 41): OUTLINE, (19, 41): RED[4], (20, 41): RED[3], (21, 41): RED[3], (22, 41): RED[2], (23, 41): RED[2],
        (24, 41): RED[1], (25, 41): OUTLINE,
        (19, 42): OUTLINE, (20, 42): RED[2], (21, 42): RED[2], (22, 42): RED[1], (23, 42): RED[1], (24, 42): OUTLINE,
        (18, 40): GOLD[3], (25, 40): GOLD[3],
    }
    for (x, y), c in gem.items():
        cv.set(x, y, c)
    put(cv, [(20, 40)], WHITE)
    for (x, y), c in (((3, 3), WHITE), ((40, 3), GOLD[4]), ((3, 40), GOLD[4]), ((40, 40), GOLD[3])):
        cv.set(x, y, c)                                              # 깎은 모서리의 징
    return cv


# ================================================================ 목록
def build():
    """(이름, 캔버스, border[l,b,r,t]) 목록. 이름·크기는 게임 코드와 맞춘 약속이다."""
    S = []
    S.append(("panel", spr_panel(), [8, 8, 8, 8]))
    S.append(("panel_inner", spr_panel_inner(), [5, 5, 5, 5]))
    S.append(("plate", spr_plate(), [10, 6, 10, 6]))
    S.append(("pill", spr_pill(), [7, 7, 7, 7]))
    S.append(("row", spr_row(), [6, 6, 6, 6]))
    S.append(("slot", spr_slot(), [6, 6, 6, 6]))
    for name, ramp in (("btn_green", GREEN), ("btn_blue", BLUE), ("btn_red", RED), ("btn_gold", GOLD), ("btn_gray", GRAY)):
        S.append((name, spr_button(ramp), [8, 9, 8, 7]))
    for name, ramp in (("btn_green", GREEN), ("btn_blue", BLUE), ("btn_red", RED), ("btn_gold", GOLD), ("btn_gray", GRAY)):
        S.append((name + "_down", spr_button_down(ramp), [8, 7, 8, 9]))
    S.append(("chip_on", spr_chip_on(), [6, 6, 6, 6]))
    S.append(("chip_off", spr_chip_off(), [6, 6, 6, 6]))
    S.append(("tab_bar", spr_tab_bar(), [6, 6, 6, 6]))
    S.append(("tab_on", spr_tab_on(), [6, 6, 6, 6]))
    S.append(("bar_bg", spr_bar_bg(), [3, 3, 3, 3]))
    S.append(("bar_fill", spr_bar_fill(), [2, 2, 2, 2]))
    S.append(("dim", spr_dim(), [1, 1, 1, 1]))
    icons = [
        ("ico_coin", ico_coin), ("ico_ruby", ico_ruby), ("ico_sp", ico_sp), ("ico_boss", ico_boss),
        ("ico_flag", ico_flag), ("ico_lock", ico_lock), ("ico_gear", ico_gear), ("ico_auto", ico_auto),
        ("ico_clock", ico_clock), ("badge", badge),
        ("ico_stat_atk", ico_stat_atk), ("ico_stat_hp", ico_stat_hp), ("ico_stat_critRate", ico_stat_critRate),
        ("ico_stat_critDmg", ico_stat_critDmg), ("ico_stat_atkSpeed", ico_stat_atkSpeed),
        ("ico_stat_moveSpeed", ico_stat_moveSpeed), ("ico_stat_wonGain", ico_stat_wonGain),
        ("ico_stat_expGain", ico_stat_expGain),
        ("ico_tab_grow", ico_tab_grow), ("ico_tab_equip", ico_tab_equip), ("ico_tab_gacha", ico_tab_gacha),
        ("ico_tab_book", ico_tab_book), ("ico_tab_quest", ico_tab_quest),
        ("portrait_frame", portrait_frame),
    ]
    for name, fn in icons:
        S.append((name, fn(), [0, 0, 0, 0]))
    return S


EXPECTED = {
    "panel": (24, 24), "panel_inner": (16, 16), "plate": (32, 20), "pill": (16, 16), "row": (16, 16),
    "slot": (16, 16), "btn_green": (24, 24), "btn_blue": (24, 24), "btn_red": (24, 24), "btn_gold": (24, 24),
    "btn_gray": (24, 24), "chip_on": (16, 16), "chip_off": (16, 16), "tab_bar": (16, 16), "tab_on": (16, 16),
    "btn_green_down": (24, 24), "btn_blue_down": (24, 24), "btn_red_down": (24, 24), "btn_gold_down": (24, 24),
    "btn_gray_down": (24, 24),
    "bar_bg": (8, 8), "bar_fill": (8, 6), "dim": (4, 4),
    "ico_coin": (16, 16), "ico_ruby": (16, 16), "ico_sp": (16, 16), "ico_boss": (24, 24), "ico_flag": (16, 16),
    "ico_lock": (12, 12), "ico_gear": (16, 16), "ico_auto": (16, 16), "ico_clock": (12, 12), "badge": (10, 10),
    "ico_stat_atk": (24, 24), "ico_stat_hp": (24, 24), "ico_stat_critRate": (24, 24), "ico_stat_critDmg": (24, 24),
    "ico_stat_atkSpeed": (24, 24), "ico_stat_moveSpeed": (24, 24), "ico_stat_wonGain": (24, 24),
    "ico_stat_expGain": (24, 24), "ico_tab_grow": (24, 24), "ico_tab_equip": (24, 24), "ico_tab_gacha": (24, 24),
    "ico_tab_book": (24, 24), "ico_tab_quest": (24, 24), "portrait_frame": (44, 44),
}
ALPHA_OK = {"pill": {0, 255, A_FILL}, "dim": {0, A_DIM}}


# ================================================================ 검사
def colours(cv):
    return {c for c in cv.px if c[3] > 0}


def check(sprites):
    problems = []
    names = [n for n, _, _ in sprites]
    if sorted(names) != sorted(EXPECTED):
        problems.append("이름 목록이 약속과 다름")
    for name, cv, (l, b, r, t) in sprites:
        if (cv.w, cv.h) != EXPECTED.get(name):
            problems.append(f"{name}: 크기 {cv.w}x{cv.h} (약속 {EXPECTED.get(name)})")
        alphas = {c[3] for c in cv.px}
        if not alphas <= ALPHA_OK.get(name, {0, 255}):
            problems.append(f"{name}: 허용되지 않은 알파 {sorted(alphas)}")
        if l + r == 0 and t + b == 0:
            continue
        if l + r >= cv.w or t + b >= cv.h:
            problems.append(f"{name}: 테두리가 그림보다 큼")
            continue
        for x in range(l, cv.w - r):                                  # 늘어나는 칸은 모두 같아야 함
            if any(cv.get(x, y) != cv.get(l, y) for y in range(cv.h)):
                problems.append(f"{name}: 가운데 칸 x={x}가 x={l}과 다름")
                break
        for y in range(t, cv.h - b):
            if any(cv.get(x, y) != cv.get(x, t) for x in range(cv.w)):
                problems.append(f"{name}: 가운데 줄 y={y}가 y={t}와 다름")
                break
    if "portrait_frame" in names:
        cv = dict((n, c) for n, c, _ in sprites)["portrait_frame"]
        if any(cv.get(x, y)[3] for y in range(4, 40) for x in range(4, 40)):
            problems.append("portrait_frame: 가운데 36x36이 투명하지 않음")
    return problems


# ================================================================ 검토 그림
def blend_set(dst, x, y, c):
    if not dst.inside(x, y) or c[3] == 0:
        return
    if c[3] == 255:
        dst.px[y * dst.w + x] = c
        return
    d = dst.get(x, y)
    a = c[3]
    dst.px[y * dst.w + x] = tuple((c[i] * a + d[i] * (255 - a) + 127) // 255 for i in range(3)) + (255,)


def draw(dst, spr, ox, oy, scale=3, tint=None):
    for y in range(spr.h):
        for x in range(spr.w):
            c = spr.get(x, y)
            if c[3] == 0:
                continue
            if tint:
                c = (c[0] * tint[0] // 255, c[1] * tint[1] // 255, c[2] * tint[2] // 255, c[3])
            for dy in range(scale):
                for dx in range(scale):
                    blend_set(dst, ox + x * scale + dx, oy + y * scale + dy, c)


def nine(spr, border, W, H):
    """Unity Sliced와 같은 방식: 모서리는 그대로, 가장자리는 한 방향으로, 가운데는 양 방향으로 늘림."""
    l, b, r, t = border
    out = Canvas(W, H)
    cw, ch = spr.w - l - r, spr.h - t - b

    def mx(X):
        if X < l:
            return X
        if X >= W - r:
            return spr.w - (W - X)
        return l + (X - l) * cw // max(1, W - l - r)

    def my(Y):
        if Y < t:
            return Y
        if Y >= H - b:
            return spr.h - (H - Y)
        return t + (Y - t) * ch // max(1, H - t - b)

    for Y in range(H):
        for X in range(W):
            out.px[Y * W + X] = spr.get(mx(X), my(Y))
    return out


def backdrop(dst, x0, y0, w, h, scale=3):
    """투명 칸이 보이도록 어두운 체크 무늬 (그림 1칸 단위)."""
    for y in range(h):
        for x in range(w):
            c = (31, 34, 47) if (x + y) % 2 else (37, 40, 55)
            for dy in range(scale):
                for dx in range(scale):
                    dst.set(x0 + x * scale + dx, y0 + y * scale + dy, c)


MOCK_W, MOCK_H = 200, 330


def compose(sprites):
    S = {n: (c, b) for n, c, b in sprites}
    sc = 3
    W = 1440
    margin, gap = 30, 21
    items = []
    # ① 모든 스프라이트 (흐름 배치)
    x, y, row_h = margin, margin, 0
    for name, cv, _ in sprites:
        w, h = cv.w * sc, cv.h * sc
        if x + w > W - margin:
            x, y = margin, y + row_h + gap
            row_h = 0
        items.append(("sprite", name, x, y))
        x += w + gap
        row_h = max(row_h, h)
    y += row_h + gap * 3
    top2 = y
    # ② 9-slice 늘린 모습 (왼쪽 열) · ③ 조립 예시 (오른쪽 열)
    mock_x = W - margin - MOCK_W * sc
    col_r = mock_x - gap * 2
    samples = [
        ("panel", 120, 64), ("panel_inner", 100, 40), ("plate", 96, 22), ("pill", 72, 18), ("slot", 30, 30),
        ("row", 160, 44), ("chip_on", 40, 18), ("btn_green", 88, 30), ("btn_blue", 88, 30), ("btn_red", 88, 30),
        ("btn_gold", 88, 30), ("btn_gray", 88, 30), ("chip_off", 40, 18), ("tab_bar", 200, 40), ("tab_on", 40, 36),
        ("bars", 100, 8), ("dim", 60, 40),
    ]
    x, row_h = margin, 0
    for name, w0, h0 in samples:
        hh = h0 * sc if name != "bars" else (8 * 3 + 6 * 2) * sc
        ww = w0 * sc
        if x + ww > col_r:
            x, y = margin, y + row_h + gap
            row_h = 0
        items.append(("nine", name, x, y, w0, h0))
        x += ww + gap
        row_h = max(row_h, hh)
    y += row_h
    H = max(y, top2 + MOCK_H * sc) + margin
    sheet = Canvas(W, H, SHEET_BG + (255,))
    for it in items:
        if it[0] == "sprite":
            _, name, x0, y0 = it
            cv = S[name][0]
            backdrop(sheet, x0, y0, cv.w, cv.h, sc)
            draw(sheet, cv, x0, y0, sc)
        else:
            _, name, x0, y0, w0, h0 = it
            if name == "bars":
                for i, (tint, frac) in enumerate((((96, 206, 255), 0.85), ((232, 64, 72), 0.55), ((255, 200, 80), 0.3))):
                    yy = y0 + i * (8 + 6) * sc
                    draw(sheet, nine(S["bar_bg"][0], S["bar_bg"][1], w0, 8), x0, yy, sc)
                    fw = max(4, int((w0 - 2) * frac))
                    draw(sheet, nine(S["bar_fill"][0], S["bar_fill"][1], fw, 6), x0 + sc, yy + sc, sc, tint)
            elif name == "dim":
                draw(sheet, nine(S["panel"][0], S["panel"][1], w0, h0), x0, y0, sc)
                draw(sheet, nine(S["btn_green"][0], S["btn_green"][1], 36, 20), x0 + 12 * sc, y0 + 10 * sc, sc)
                draw(sheet, nine(S["dim"][0], S["dim"][1], w0 - 20, h0), x0 + 20 * sc, y0, sc)
            elif name == "tab_on":
                draw(sheet, nine(S["tab_bar"][0], S["tab_bar"][1], w0, h0), x0, y0, sc)
                draw(sheet, nine(S["tab_on"][0], S["tab_on"][1], w0 - 6, h0 - 6), x0 + 3 * sc, y0 + 4 * sc, sc)
            else:
                spr, border = S[name]
                draw(sheet, nine(spr, border, w0, h0), x0, y0, sc)
    mock(sheet, S, mock_x, top2, sc)
    return sheet


# 조립 예시에만 쓰는 3x5 숫자·기호 글꼴 (게임 글꼴이 아님)
FONT = {
    "0": ["111", "101", "101", "101", "111"], "1": ["01", "11", "01", "01", "01"],
    "2": ["111", "001", "111", "100", "111"], "3": ["111", "001", "011", "001", "111"],
    "4": ["101", "101", "111", "001", "001"], "5": ["111", "100", "111", "001", "111"],
    "6": ["111", "100", "111", "101", "111"], "7": ["111", "001", "001", "010", "010"],
    "8": ["111", "101", "111", "101", "111"], "9": ["111", "101", "111", "001", "111"],
    "K": ["101", "110", "100", "110", "101"], "L": ["100", "100", "100", "100", "111"],
    "v": ["000", "000", "101", "101", "010"], ".": ["0", "0", "0", "0", "1"], "x": ["000", "000", "101", "010", "101"],
    "+": ["000", "010", "111", "010", "000"], "%": ["101", "001", "010", "100", "101"], "-": ["00", "00", "11", "00", "00"],
    "/": ["001", "001", "010", "100", "100"], " ": ["0", "0", "0", "0", "0"],
    "M": ["10001", "11011", "10101", "10001", "10001"], "A": ["010", "101", "111", "101", "101"],
    "X": ["101", "101", "010", "101", "101"],
}


def text_w(s):
    return sum(len(FONT[ch][0]) + 1 for ch in s) - 1


def text(cv, s, x, y, c, shadow=OUTLINE):
    for layer, (ox, oy, col) in enumerate(((1, 1, shadow), (0, 0, c))):
        if col is None:
            continue
        cx = x
        for ch in s:
            g = FONT[ch]
            for gy, row in enumerate(g):
                for gx, bit in enumerate(row):
                    if bit == "1":
                        cv.set(cx + gx + ox, y + gy + oy, col)
            cx += len(g[0]) + 1


def load_art(rel):
    path = os.path.join(ROOT, rel)
    return V.load_png(path) if os.path.exists(path) else None


def mock(sheet, S, x0, y0, sc):
    """조립 예시 (논리 200x304, 게임처럼 3배): 위 정보줄 · 전투 영역 HUD · 능력치 판 · 아래 탭.
    글자는 게임 글꼴 자리라 숫자만 3x5로 찍었다."""
    W, H = MOCK_W, MOCK_H
    scr = Canvas(W, H, NAVY[1] + (255,))
    ground = 164
    for y in range(54, 174):                                         # 전투 영역 (하늘 띠·땅, 임시 배경과 같은 방식)
        for x in range(W):
            c = (92, 148, 206) if y < 96 else (110, 164, 218) if y < 128 else (132, 182, 228)
            if y >= ground:
                c = (86, 150, 70) if y < ground + 2 else (104, 72, 46) if y < ground + 8 else (84, 58, 38)
            scr.set(x, y, c)
    hero = load_art("Art/concept/hero_v2_frame128.png")
    slime = load_art("Art/concept/monster_slime_v2.png")
    if hero:
        draw(scr, hero, 40 - 64, ground - 127, 1)
    if slime:
        draw(scr, slime, 150 - 48, ground - 95, 1)

    def place(name, x, y, w=None, h=None, tint=None):
        spr, border = S[name]
        img = spr if w is None else nine(spr, border, w, h)
        draw(scr, img, x, y, 1, tint)

    # 위 정보줄: 초상화(용사 얼굴) · 레벨 칩 · 경험치 막대 · 재화 칸
    place("panel", -4, -4, W + 8, 60)
    face = Canvas(36, 36, NAVY[3] + (255,))
    if hero:
        draw(face, hero, -46, -50, 1)
    draw(scr, face, 8, 6, 1)
    place("portrait_frame", 4, 2)
    place("chip_on", 6, 40, 40, 15)
    text(scr, "Lv.12", 6 + (40 - text_w("Lv.12")) // 2, 45, (58, 32, 14), shadow=None)
    place("bar_bg", 54, 24, 70, 8)
    place("bar_fill", 55, 25, 44, 6, (96, 206, 255))
    text(scr, "62%", 54, 36, STEEL[3])
    for ico, yy, val, col in (("ico_coin", 6, "12.5K", GOLD[3]), ("ico_ruby", 30, "350", (255, 150, 160))):
        place("pill", 130, yy, 64, 20)
        place(ico, 132, yy + 2)
        text(scr, val, 130 + 64 - 7 - text_w(val), yy + 7, col)
    # 전투 영역 HUD: 자동 보스 칸 · 명판 · 진행 막대 + 보스 해골 · 보스 도전 버튼
    place("slot", 6, 60, 34, 34)
    place("ico_auto", 15, 69)
    place("plate", 52, 60, 96, 24)
    text(scr, "1-5", 100 - text_w("1-5") // 2, 70, WHITE)
    place("bar_bg", 52, 88, 84, 8)
    place("bar_fill", 53, 89, 52, 6, (255, 200, 80))
    place("ico_boss", 128, 80)
    place("btn_red", 154, 60, 40, 40)
    place("ico_boss", 162, 64)
    # 능력치 판
    top = 174
    ty = H - 36
    place("panel", -4, top, W + 8, ty - top + 6)
    for i, (lab, on) in enumerate((("x1", True), ("x10", False), ("x100", False))):
        place("chip_on" if on else "chip_off", 8 + i * 34, top + 7, 30, 15)
        text(scr, lab, 8 + i * 34 + (30 - text_w(lab)) // 2, top + 12, (58, 32, 14) if on else STEEL[2],
             shadow=None if on else OUTLINE)
    place("btn_blue", 150, top + 5, 42, 19)
    place("ico_sp", 154, top + 6)
    text(scr, "3", 174, top + 11, WHITE)
    rows = (("ico_stat_atk", "Lv.15", "+125", "btn_green", "1.2K"),
            ("ico_stat_critDmg", "Lv.40", "+80%", "btn_gold", "MAX"),
            ("ico_stat_hp", "Lv.9", "+900", "btn_gray", "8.8K"))
    for i, (ico, lv, val, btn, cost) in enumerate(rows):
        ry = top + 26 + i * 31
        place("row", 6, ry, 188, 30)
        place("slot", 8, ry + 1, 28, 28)
        place(ico, 10, ry + 3)
        text(scr, lv, 42, ry + 8, WHITE)
        text(scr, val, 42, ry + 17, GREEN[4] if btn != "btn_gray" else STEEL[2])
        place(btn, 130, ry + 3, 60, 24)
        if btn == "btn_gold":
            text(scr, cost, 130 + (60 - text_w(cost)) // 2, ry + 11, (90, 48, 16), shadow=None)
        else:
            place("ico_coin", 134, ry + 7)
            text(scr, cost, 154, ry + 12, WHITE if btn != "btn_gray" else STEEL[2])
    # 아래 탭 (36칸): 선택 테두리 · 아이콘 · 알림 · 잠금
    place("tab_bar", -1, ty, W + 2, 36)
    for i, ico in enumerate(("ico_tab_grow", "ico_tab_equip", "ico_tab_gacha", "ico_tab_book", "ico_tab_quest")):
        cx = i * 40
        if i == 0:
            place("tab_on", cx + 3, ty + 4, 34, 30)
        place(ico, cx + 8, ty + 6, tint=None if i < 3 else (115, 115, 133))
        if i >= 3:
            place("ico_lock", cx + 22, ty + 20)
    place("badge", 2 * 40 + 28, ty + 4)
    draw(sheet, scr, x0, y0, sc)


# ================================================================ 실행
def main():
    # python -I는 PYTHONUTF8·PYTHONIOENCODING을 무시해서, 출력을 파이프로 받으면(도구 실행 결과) cp949로 나가
    # 한글 표 머리글이 깨진다. 콘솔에 바로 찍을 때는 원래도 UTF-8이라 달라지지 않는다.
    if (sys.stdout.encoding or "").lower().replace("-", "") != "utf8":
        sys.stdout.reconfigure(encoding="utf-8")
    sprites = build()
    problems = check(sprites)
    os.makedirs(OUT_DIR, exist_ok=True)
    entries = []
    total = set()
    print(f"{'이름':<20}{'크기':>8}  {'border [l,b,r,t]':<18}{'색 수':>5}")
    for name, cv, border in sprites:
        cv.save(os.path.join(OUT_DIR, name + ".png"))
        cols = colours(cv)
        total |= cols
        entries.append({"name": name, "file": name + ".png", "w": cv.w, "h": cv.h, "border": border})
        print(f"{name:<20}{f'{cv.w}x{cv.h}':>8}  {str(border):<18}{len(cols):>5}")
    print(f"키트 전체 색 수 (알파 포함 서로 다른 RGBA): {len(total)}")
    atlas = {
        "ppu": PPU,
        "note": "UI 키트 v1 (Tools/pixel/ui_v1.py가 생성). border는 Unity 순서 [왼쪽, 아래, 오른쪽, 위], 0이면 늘리지 않는 아이콘. "
                "9-slice 그림은 늘어나는 가운데 줄·칸이 모두 같아 어떤 크기로 늘려도 깨지지 않음. "
                "bar_fill은 흰색 바탕이라 코드에서 색을 곱해 씀. 반투명은 pill 채움(알파 215)과 dim(알파 160)뿐 (bar_bg는 불투명). "
                "portrait_frame은 가운데 36x36이 투명 (얼굴을 아래에 그림).",
        "sprites": entries,
    }
    with open(os.path.join(OUT_DIR, "ui_atlas.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(atlas, f, ensure_ascii=False, indent=1)
        f.write("\n")
    sheet = compose(sprites)
    sheet.save(os.path.join(DOCS_IMG, "ui_kit_v1.png"))
    if problems:
        print("문제:")
        for p in problems:
            print("  -", p)
    else:
        print("검사 통과: 이름·크기·알파·9-slice 가운데 균일·초상화 가운데 투명")
    print("완료")


if __name__ == "__main__":
    main()
