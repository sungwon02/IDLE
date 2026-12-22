#!/usr/bin/env python3
"""용사 v2 애니메이션 초안 v1 — 대기 4 · 달리기 6 · 공격 5 · 피격 2 · 사망 5 (03_art_guide.md §2, 디자인 D58).

실행 (프로젝트 루트에서):  python3 -I Tools/pixel/hero_anim.py
출력
- Art/hero/hero_v2_anim_sheet.png     스프라이트 시트: 칸 128×128, 줄마다 동작 하나 (대기·달리기·공격·피격·사망), 투명 배경
- Art/hero/hero_v2_anim.json          동작별 줄·프레임 수·프레임 시간(ms)·반복 여부·공격 판정 프레임·피벗
- Docs/images/hero_anim_v1.svg        검토용 시트 (2배 확대). PNG는 qlmanage로 변환
- Docs/images/hero_anim_v1_preview.png  움직이는 미리보기 (APNG, 2배, 왼쪽부터 대기·달리기·공격·피격·사망)

그리는 방식 (픽셀 규칙 §3): 완성된 그림을 돌리거나 늘리지 않는다. 머리·몸통·골반은 v2 도형을 자세마다
새 위치에 놓고(쓰러지는 장면만 도형 자체를 기울여 다시 찍음), 팔·다리는 관절 위치를 계산(2관절 IK)해
굵은 선으로 그린 뒤, 프레임마다 명암·디테일·외곽선을 새로 찍는다.
"""
import json
import math
import os
import struct
import sys
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_v2 as V  # noqa: E402  팔레트와 v2 기준 그림
from pixellib import (Canvas, mask_ellipse, mask_polygon, mask_segment,  # noqa: E402
                      outline_sprite, shade_regions)

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "hero")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
W = H = 128
PIVOT = (64, 127)

OUTLINE, SKIN, HAIR, RED, STEEL = V.OUTLINE, V.SKIN, V.HAIR, V.RED, V.STEEL
GOLD, BLUE, LEATHER, PANTS, BLADE = V.GOLD, V.BLUE, V.LEATHER, V.PANTS, V.BLADE
SMEAR_HI, SMEAR_LO = (255, 255, 255), (198, 218, 248)

# ---------------------------------------------------------------- 뼈대 치수 (v2 그림에서 잰 값)
SHOULDER_F, SHOULDER_B = (73.0, 87.5), (53.5, 87.5)     # 몸통 좌표
HIP_F, HIP_B = (68.5, 110.0), (59.0, 110.0)             # 골반 좌표
LU_F, LF_F = 8.7, 9.2                                    # 앞팔: 위팔·아래팔 길이
LU_B, LF_B = 9.5, 10.0                                   # 뒤팔
LT, LS = 6.0, 5.0                                        # 다리: 허벅지·정강이
SWORD_L = 29.8                                           # 칼날 길이 (코등이 → 칼끝)
BOOT = [(-3.5, -2), (4, -2), (6.5, 2), (9.5, 4), (9.5, 7), (-4.5, 7)]       # 발목 기준 장화 (앞쪽 v2)
BOOT_BACK = [(-4, -2), (4, -2), (4.5, 3), (5, 7), (-6.5, 7), (-5.5, 2)]     # 뒤쪽 v2 장화 (서 있을 때)

TORSO = [(55, 80), (71, 80), (75, 85), (75, 97), (71, 102), (57, 102), (53, 97), (53, 85)]
SKIRT = [(53, 103), (74, 103), (77.5, 111.5), (72, 110.5), (67, 112.5), (62, 110.5), (57, 112.5), (51, 111)]
BELT = [(54, 100), (73, 100), (73, 103.5), (54, 103.5)]
POUCH = [(56, 102), (60, 102), (60, 107), (56, 107)]
NECK = [(61, 76), (67, 76), (67, 81), (61, 81)]
SCARF_WRAP = [(55, 78), (71, 77), (73, 80), (72, 83), (64, 85), (56, 84), (54, 81)]
SCARF_TAIL = [(56, 79), (49, 81), (42, 86), (37, 94), (36, 101), (40, 97), (43, 103), (45, 95), (50, 88), (57, 84)]
SCARF_WAVE = [{}, {3: (-1, -1), 4: (-1, -1), 5: (-1, -1), 6: (0, -1), 7: (0, -1)},
              {3: (1, 0), 4: (1, 1), 5: (1, 1), 6: (1, 1), 7: (1, 0)}]
BAND1 = [(52, 60), (45, 61), (40, 65), (46, 64.5), (51, 63)]
BAND2 = [(51, 62), (44, 67), (41, 73), (47, 68.5), (52, 64)]
BAND_WAVE = [{}, {2: (0, -1), 3: (0, -1)}, {1: (0, 1), 2: (1, 1)}]
FACE = [(58, 62), (71, 61), (75, 65), (75, 71), (73, 75), (69, 78), (62, 78), (58, 74), (57, 68)]
HAIR_SIDE = [(55, 61), (60, 61), (60, 67), (58.5, 67.5), (57, 72), (55, 72)]
BANGS = ([(56, 61), (75, 60.5), (76, 64), (73, 63), (71, 66), (68, 63), (65, 66), (62, 63), (59, 65), (57, 63)],
         [(70, 60), (77, 60), (73, 64)])
HEADBAND = [(54, 59.5), (75.5, 58.5), (75.5, 61.5), (54, 62.5)]
SPIKES = [[(50, 62), (52, 56), (56, 60)], [(54, 59), (57, 55), (60, 58)], [(59, 57), (63, 55), (65, 58)],
          [(64, 58), (69, 55), (70, 60)], [(51, 66), (46, 63), (50, 70)]]

ORDER = ["scarf_tail", "band_tails", "back_upper", "back_fore", "back_hand",
         "back_thigh", "back_shin", "back_knee", "back_boot",
         "front_thigh", "front_shin", "front_knee", "front_boot",
         "skirt", "back_pauldron", "torso", "belt", "pouch", "neck",
         "hair_back", "band_knot", "face", "ear", "hair_side", "bangs", "headband", "scarf_wrap",
         "front_pauldron", "front_upper", "front_fore", "grip", "front_hand", "guard", "pommel", "blade"]
SWORD_PARTS = ["grip", "guard", "pommel", "blade"]
HEAD_ALL = {"face", "bangs", "hair_side", "hair_back", "ear", "headband", "band_knot"}


# ---------------------------------------------------------------- 좌표 변환·관절
class Xf:
    """(x, y) → (x + dx, y + dy) → 점 pv 기준 rot도 회전(화면에서 반시계 +) → 부모 변환."""

    def __init__(self, dx=0.0, dy=0.0, rot=0.0, pv=(0.0, 0.0), parent=None):
        self.dx, self.dy, self.rot, self.pv, self.parent = dx, dy, rot, pv, parent
        a = math.radians(rot)
        self.c, self.s = math.cos(a), math.sin(a)

    def p(self, x, y):
        x, y = x + self.dx, y + self.dy
        if self.rot:
            u, v = x - self.pv[0], y - self.pv[1]
            x, y = self.pv[0] + u * self.c + v * self.s, self.pv[1] - u * self.s + v * self.c
        return self.parent.p(x, y) if self.parent else (x, y)

    def inv(self, x, y):
        if self.parent:
            x, y = self.parent.inv(x, y)
        if self.rot:
            u, v = x - self.pv[0], y - self.pv[1]
            x, y = self.pv[0] + u * self.c - v * self.s, self.pv[1] + u * self.s + v * self.c
        return x - self.dx, y - self.dy

    def shift_only(self):
        return not self.rot and (self.parent.shift_only() if self.parent else True)


def snap(pt):
    return (round(pt[0] * 2) / 2, round(pt[1] * 2) / 2)


def ik(s, t, l1, l2, sign):
    """2관절 IK: 어깨(엉덩이) s에서 목표 t로. sign +1이면 진행 방향의 오른쪽(화면 기준)으로 굽힘."""
    dx, dy = t[0] - s[0], t[1] - s[1]
    d = math.hypot(dx, dy) or 1e-6
    ux, uy = dx / d, dy / d
    if d >= l1 + l2:
        return (s[0] + ux * l1, s[1] + uy * l1), (s[0] + ux * (l1 + l2), s[1] + uy * (l1 + l2))
    d = max(d, abs(l1 - l2) + 1e-3)
    a = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(0.0, l1 * l1 - a * a))
    px, py = -uy * sign, ux * sign
    return (s[0] + ux * a + px * h, s[1] + uy * a + py * h), t


class Geo:
    def __init__(self, xf):
        self.xf = xf

    def poly(self, pts):
        return mask_polygon(W, H, [self.xf.p(x, y) for x, y in pts])

    def ell(self, cx, cy, rx, ry):
        if self.xf.shift_only():
            x, y = self.xf.p(cx, cy)
            return mask_ellipse(W, H, x, y, rx, ry)
        n = 32
        return self.poly([(cx + rx * math.cos(2 * math.pi * k / n), cy + ry * math.sin(2 * math.pi * k / n))
                          for k in range(n)])

    def seg(self, x0, y0, x1, y1, r):
        a, b = self.xf.p(x0, y0), self.xf.p(x1, y1)
        return mask_segment(W, H, a[0], a[1], b[0], b[1], r)


def union(*ms):
    out = set()
    for m in ms:
        out |= m
    return out


def waved(pts, offsets):
    return [(x + offsets.get(i, (0, 0))[0], y + offsets.get(i, (0, 0))[1]) for i, (x, y) in enumerate(pts)]


def colmax(mask):
    out = {}
    for (x, y) in mask:
        out[x] = max(out.get(x, -1), y)
    return out


TORSO_LOCAL = mask_polygon(W, H, TORSO)
SKIRT_HEM = sorted(colmax(mask_polygon(W, H, SKIRT)).items())
FP_EDGE = sorted(colmax(mask_ellipse(W, H, 73, 84.5, 6.0, 5.0)).items())
BP_EDGE = [(x, y) for x, y in sorted(colmax(mask_ellipse(W, H, 54.5, 85.5, 5.0, 4.5)).items()) if x <= 56]


# ---------------------------------------------------------------- 한 자세의 도형
def build(pose, root_dy=0, weapon=None):
    root = Xf(0, root_dy)
    pel = Xf(pose["pelvis"][0], pose["pelvis"][1], pose.get("prot", 0.0), pose.get("ppv", (64.0, 110.0)), root)
    tor = Xf(pose["torso"][0], pose["torso"][1], parent=pel)
    hed = Xf(pose["head"][0], pose["head"][1], parent=tor)
    tail = Xf(rot=pose.get("tail", 0.0), pv=(56.0, 80.0), parent=tor)
    bands = Xf(rot=pose.get("bands", 0.0), pv=(52.0, 62.0), parent=hed)
    gp, gt, gh, gtail, gband, gw = Geo(pel), Geo(tor), Geo(hed), Geo(tail), Geo(bands), Geo(root)
    world = Geo(Xf())
    R = {}

    def add(name, mask, ramp, base=2, **kw):
        d = dict(name=name, mask=mask, ramp=ramp, base=base)
        d.update(kw)
        R[name] = d

    # 스카프·머리띠 꼬리 (바람에 흔들림)
    add("scarf_tail", gtail.poly(waved(SCARF_TAIL, SCARF_WAVE[pose.get("tail_wave", 0)])), RED)
    bw = BAND_WAVE[pose.get("band_wave", 0)]
    add("band_tails", union(gband.poly(waved(BAND1, bw)), gband.poly(waved(BAND2, bw))), RED)

    # 팔 (어깨는 몸통에 붙어 있고, 손 위치는 몸통 좌표로 준다)
    sf, sb = tor.p(*SHOULDER_F), tor.p(*SHOULDER_B)
    ef, hf = ik(sf, tor.p(*pose["hand_f"]), LU_F, LF_F, pose.get("elbow_f", 1))
    eb, hb = ik(sb, tor.p(*pose["hand_b"]), LU_B, LF_B, pose.get("elbow_b", 1))
    ef, hf, eb, hb = snap(ef), snap(hf), snap(eb), snap(hb)
    add("back_upper", world.seg(*sb, *eb, 3.0), STEEL)
    add("back_fore", world.seg(*eb, *hb, 2.9), STEEL)
    add("back_hand", world.ell(hb[0], hb[1], 3.0, 2.8), LEATHER)
    add("front_upper", world.seg(*sf, *ef, 3.1), STEEL)
    add("front_fore", world.seg(*ef, *hf, 2.8), STEEL)
    add("front_hand", world.ell(hf[0], hf[1], 3.0, 3.0), LEATHER)

    # 다리 (발목 위치는 화면 좌표로 준다)
    feet = {}
    for side, hip, key in (("front", HIP_F, "f"), ("back", HIP_B, "b")):
        hp = pel.p(*hip)
        kn, an = ik(hp, root.p(*pose["ankle_" + key]), LT, LS, -1)
        kn, an = snap(kn), snap(an)
        fx = Xf(an[0], an[1], pose.get("foot_" + key, 0.0), an)
        shape = BOOT_BACK if pose.get("boot_" + key, "f") == "b" else BOOT
        add(side + "_thigh", world.seg(*hp, *kn, 3.0), PANTS)
        add(side + "_shin", world.seg(*kn, *an, 2.6), PANTS)
        add(side + "_knee", world.ell(kn[0], kn[1], 3.2, 2.8), STEEL)
        add(side + "_boot", Geo(fx).poly(shape), LEATHER)
        feet[side] = fx

    # 골반·몸통·머리
    add("skirt", gp.poly(SKIRT), BLUE)
    add("belt", gp.poly(BELT), LEATHER)
    add("pouch", gp.poly(POUCH), LEATHER)
    add("back_pauldron", gt.ell(54.5, 85.5, 5.0, 4.5), STEEL)
    add("torso", gt.poly(TORSO), STEEL)
    add("neck", gt.poly(NECK), SKIN)
    add("scarf_wrap", gt.poly(SCARF_WRAP), RED)
    add("front_pauldron", gt.ell(73, 84.5, 6.0, 5.0), STEEL)
    add("hair_back", union(gh.ell(62.0, 67.0, 12.5, 10.5), *[gh.poly(s) for s in SPIKES]), HAIR)
    add("band_knot", gh.ell(52, 61.5, 2.3, 2.0), RED)
    add("face", gh.poly(FACE), SKIN, base=3, lo=1)
    add("ear", gh.ell(58.5, 70.5, 2.0, 2.8), SKIN, base=3)
    add("hair_side", gh.poly(HAIR_SIDE), HAIR)
    add("bangs", union(gh.poly(BANGS[0]), gh.poly(BANGS[1])), HAIR, base=2)
    add("headband", gh.poly(HEADBAND), RED)

    # 칼: 손에 쥐었거나(sword 각도) 바닥에 떨어졌거나(sword_free = 손잡이 중심 x, y, 각도)
    if pose.get("sword_free"):
        gx, gy, ang = pose["sword_free"]
        c = root.p(gx, gy)
    else:
        c, ang = hf, pose["sword"]
    th = math.radians(ang)
    U = (math.cos(th), -math.sin(th))
    N = (-U[1], U[0])
    if weapon is None:                       # 기본 칼 (장착한 무기가 없을 때, D58 그대로)
        p0 = (c[0] + 4.3 * U[0], c[1] + 4.3 * U[1])
        be = (p0[0] + (SWORD_L - 3.0) * U[0], p0[1] + (SWORD_L - 3.0) * U[1])
        tip = (p0[0] + (SWORD_L + 0.6) * U[0], p0[1] + (SWORD_L + 0.6) * U[1])
        add("grip", world.seg(c[0] - 3.9 * U[0], c[1] - 3.9 * U[1], p0[0] - 0.4 * U[0], p0[1] - 0.4 * U[1], 1.2),
            LEATHER)
        add("guard", world.seg(p0[0] - 4.6 * N[0], p0[1] - 4.6 * N[1], p0[0] + 4.6 * N[0], p0[1] + 4.6 * N[1], 1.25),
            GOLD)
        add("pommel", world.ell(c[0] - 4.6 * U[0], c[1] - 4.6 * U[1], 1.8, 1.8), GOLD)
        add("blade", union(world.seg(p0[0] + 0.6 * U[0], p0[1] + 0.6 * U[1], be[0], be[1], 1.6),
                           world.poly([(be[0] - 1.6 * N[0], be[1] - 1.6 * N[1]),
                                       (be[0] + 1.6 * N[0], be[1] + 1.6 * N[1]), tip])), BLADE, casts=False)
        back, front = ["grip"], ["guard", "pommel", "blade"]
        wctx = {}
    else:                                    # 장비 무기 (gear_v1.py, D78·D81): 손잡이는 손 뒤, 나머지는 손 앞
        lying = bool(pose.get("sword_free")) and pose.get("sword_z") == "ground"
        parts, wctx = weapon.build(c, U, N, lying)
        back, front = [], []
        for part in parts:
            part = dict(part)
            name, mask, ramp, layer = part.pop("name"), part.pop("mask"), part.pop("ramp"), part.pop("layer", "front")
            add(name, mask, ramp, **part)
            (back if layer == "back" else front).append(name)
        p0, tip = wctx["p0"], wctx["tip"]

    order = [n for n in ORDER if n not in SWORD_PARTS]
    z = pose.get("sword_z", "front")
    if z == "front":
        at = order.index("front_hand")
        order[at:at] = back
        at = order.index("front_hand") + 1
        order[at:at] = front
    else:
        at = order.index("hair_back") if z == "behind_head" else 0
        order[at:at] = back + front
    regions = [R[n] for n in order]
    ctx = dict(hed=hed, tor=tor, pel=pel, feet=feet, p0=p0, U=U, shoulder=sf, tip=tip, root=root,
               weapon=weapon, weapon_parts=set(back + front), wctx=wctx)
    return regions, ctx


# ---------------------------------------------------------------- 디테일 (가려진 곳은 칠하지 않음)
def paint_details(cv, regions, owner, ctx, pose):
    name_at = {p: regions[i]["name"] for p, i in owner.items()}
    mask_of = {r["name"]: r["mask"] for r in regions}

    def put(xf, pts, color, owners):
        for (x, y) in pts:
            X, Y = xf.p(x + 0.5, y + 0.5)
            q = (math.floor(X), math.floor(Y))
            if name_at.get(q) in owners:
                cv.set(q[0], q[1], color)

    hed, tor, pel = ctx["hed"], ctx["tor"], ctx["pel"]
    # 얼굴
    put(hed, [(68, 65), (69, 64), (70, 64), (71, 64), (72, 65)], HAIR[1], HEAD_ALL)
    put(hed, [(61, 65), (62, 64), (63, 64)], HAIR[1], HEAD_ALL)
    if pose.get("eyes", "open") == "open":
        put(hed, [(68, 66), (69, 66), (70, 66), (71, 66)], HAIR[0], HEAD_ALL)
        put(hed, [(69, 67), (69, 68)], V.EYE_WHITE, HEAD_ALL)
        put(hed, [(70, 67), (71, 67), (70, 68), (71, 68)], V.IRIS, HEAD_ALL)
        put(hed, [(70, 69), (71, 69)], V.IRIS_DARK, HEAD_ALL)
        put(hed, [(70, 68)], V.PUPIL, HEAD_ALL)
        put(hed, [(71, 67)], V.EYE_WHITE, HEAD_ALL)
        put(hed, [(61, 66), (62, 66), (63, 66)], HAIR[0], HEAD_ALL)
        put(hed, [(62, 67), (63, 67)], V.IRIS, HEAD_ALL)
        put(hed, [(62, 68), (63, 68)], V.IRIS_DARK, HEAD_ALL)
    else:                                                    # 질끈 감은 눈
        put(hed, [(68, 67), (69, 68), (70, 68), (71, 68), (72, 67)], HAIR[0], HEAD_ALL)
        put(hed, [(61, 68), (62, 68), (63, 67)], HAIR[0], HEAD_ALL)
    if pose.get("mouth") == "hurt":
        put(hed, [(67, 75), (68, 75), (69, 75), (68, 76)], SKIN[0], HEAD_ALL)
    else:
        put(hed, [(68, 75), (69, 75)], SKIN[1], HEAD_ALL)
    put(hed, [(76, 69)], SKIN[3], HEAD_ALL)
    put(hed, [(75, 70)], SKIN[2], HEAD_ALL)
    put(hed, [(72, 72)], V.BLUSH, HEAD_ALL)
    # 가슴판 능선·이음새
    ridge = [(63, y) for y in range(81, 86) if (63, y) in TORSO_LOCAL]
    put(tor, ridge, STEEL[3], {"torso"})
    put(tor, [(64, y) for (_, y) in ridge], STEEL[1], {"torso"})
    put(tor, [(x, 94) for x in range(55, 74) if (x, 94) in TORSO_LOCAL], STEEL[1], {"torso"})
    put(tor, [(x, 95) for x in range(55, 66) if (x, 95) in TORSO_LOCAL], STEEL[3], {"torso"})
    put(tor, [(x, 95) for x in range(66, 74) if (x, 95) in TORSO_LOCAL], STEEL[2], {"torso"})
    put(hed, [(53, 58), (58, 57), (62, 57), (67, 57), (56, 64), (60, 59)], HAIR[3], HEAD_ALL)
    # 문양·보석·금색 테두리
    put(tor, [(64, 87), (63, 88), (65, 88), (64, 90), (62, 89), (66, 89)], GOLD[3], {"torso"})
    put(tor, [(64, 88), (63, 89), (65, 89), (64, 89)], RED[3], {"torso"})
    put(tor, [(64, 89)], RED[4], {"torso"})
    put(tor, [(x, 99) for x in range(56, 72) if (x, 99) in TORSO_LOCAL and x % 3], GOLD[2], {"torso"})
    put(tor, [(x, 99) for x in range(56, 72) if (x, 99) in TORSO_LOCAL and not x % 3], GOLD[3], {"torso"})
    put(tor, FP_EDGE, GOLD[2], {"front_pauldron", "front_upper"})
    put(tor, BP_EDGE, GOLD[2], {"back_pauldron", "back_upper"})
    # 버클·치마 단·주름
    put(pel, [(63, 100), (64, 100), (65, 100), (63, 101), (65, 101), (63, 102), (64, 102), (65, 102)],
        GOLD[3], {"belt"})
    put(pel, [(64, 101)], GOLD[1], {"belt"})
    put(pel, SKIRT_HEM, GOLD[2], {"skirt"})
    put(pel, [(64, y) for y in range(105, 111)] + [(69, y + 1) for y in range(105, 111)], BLUE[1], {"skirt"})
    # 장화: 윗단 두 줄, 밑창 (장화 자체 좌표로 판단 — 발이 기울어도 맞게)
    for side, fx in ctx["feet"].items():
        name = side + "_boot"
        for (x, y) in mask_of[name]:
            if name_at.get((x, y)) != name:
                continue
            _, ly = fx.inv(x + 0.5, y + 0.5)
            if ly < -1:
                cv.set(x, y, LEATHER[3])
            elif ly < 0:
                cv.set(x, y, LEATHER[2])
            elif ly > 6:
                cv.set(x, y, LEATHER[0])
    if ctx["weapon"] is not None:
        ctx["weapon"].details(cv, name_at, mask_of, ctx["wctx"])
        return
    # 칼날: 가운데 홈, 빛 받는 쪽 날
    p0, U = ctx["p0"], ctx["U"]
    blade = mask_of["blade"]
    t = 2.5
    while t < 24.5:
        q = (math.floor(p0[0] + U[0] * t), math.floor(p0[1] + U[1] * t))
        if name_at.get(q) == "blade":
            cv.set(q[0], q[1], BLADE[1])
        t += 0.5
    for (x, y) in blade:
        if name_at.get((x, y)) == "blade" and (x - 1, y) not in blade and (x, y - 1) not in blade:
            cv.set(x, y, BLADE[4])


def paint_smear(cv, ctx, sm):
    """칼이 지나간 자리 (휘두름 잔상). 그림 뒤쪽(투명한 칸)에만 칠한다."""
    cx, cy = ctx["shoulder"]
    r_out = math.hypot(ctx["tip"][0] - cx, ctx["tip"][1] - cy) - 1.0
    a0, a1, w0, w1 = sm["from"], sm["to"], sm["w0"], sm["w1"]
    outer, inner = [], []
    for k in range(25):
        t = k / 24
        a = math.radians(a0 + (a1 - a0) * t)
        w = w0 + (w1 - w0) * t
        outer.append((cx + r_out * math.cos(a), cy - r_out * math.sin(a)))
        inner.append((cx + (r_out - w) * math.cos(a), cy - (r_out - w) * math.sin(a)))
    for (x, y) in mask_polygon(W, H, outer + inner[::-1]):
        if cv.get(x, y)[3] == 0:
            d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            cv.set(x, y, SMEAR_HI if d > r_out - 2.0 else SMEAR_LO)


def render(pose, weapon=None):
    regions, ctx = build(pose, weapon=weapon)
    if pose.get("ground"):                       # 쓰러진 자세: 몸의 가장 낮은 점을 바닥(127)에 맞춤
        skip = {"scarf_tail", "band_tails"} | (ctx["weapon_parts"] if pose.get("sword_free") else set())
        low = max(y for r in regions if r["name"] not in skip for (_, y) in r["mask"])
        regions, ctx = build(pose, root_dy=127 - low, weapon=weapon)
    colors, owner = shade_regions(W, H, regions)
    cv = Canvas(W, H)
    for (x, y), c in colors.items():
        cv.set(x, y, c)
    paint_details(cv, regions, owner, ctx, pose)
    outline_sprite(cv, {p: regions[i]["ramp"] for p, i in owner.items()}, OUTLINE)
    if pose.get("smear"):
        paint_smear(cv, ctx, pose["smear"])
    return cv


# ---------------------------------------------------------------- 자세
NEUTRAL = dict(pelvis=(0, 0), torso=(0, 0), head=(0, 0),
               hand_f=(85.5, 93.0), hand_b=(52.5, 106.5), sword=55.2,
               ankle_f=(68.5, 121.0), ankle_b=(58.5, 121.0), foot_f=0.0, foot_b=0.0, boot_b="b",
               tail=0.0, tail_wave=0, bands=0.0, band_wave=0, eyes="open", mouth="calm")


def P(**kw):
    d = dict(NEUTRAL)
    d.update(kw)
    return d


def run_pose(i):
    near = [(5, 120, 12), (1, 121, 0), (-4, 120, -25), (-6, 117, -30), (-4, 114, -45), (4, 116, -5)]
    far = near[3:] + near[:3]
    n, f = near[i], far[i]
    return P(pelvis=(0, [0, 1, -1, 0, 1, -1][i]), torso=(1, 0), head=(1, 0),
             hand_f=[(84, 94), (84, 95), (85, 93), (84, 94), (84, 95), (85, 93)][i], sword=[40, 37, 43][i % 3],
             hand_b=[(59, 101), (56, 103), (50, 103), (46, 100), (49, 103), (55, 103)][i],
             ankle_f=(68.5 + n[0], n[1]), foot_f=n[2], ankle_b=(58.5 + f[0], f[1]), foot_b=f[2], boot_b="f",
             tail=-35, tail_wave=i % 3, bands=-25, band_wave=(i + 1) % 3)


ANIMS = [
    ("idle", "대기", True, [220, 220, 220, 220], [
        P(),
        P(torso=(0, 1), tail_wave=1, band_wave=1),
        P(torso=(0, 1), tail_wave=2, band_wave=2),
        P(tail_wave=1, band_wave=1)]),
    ("run", "달리기", True, [90] * 6, [run_pose(i) for i in range(6)]),
    ("attack", "공격", False, [90, 70, 60, 100, 120], [
        P(torso=(-1, 0), head=(-1, 0), hand_f=(80, 74), sword=115, sword_z="behind_head", hand_b=(57, 99),
          ankle_f=(69.5, 121), tail_wave=1, band_wave=1),
        P(hand_f=(78, 71), sword=80, hand_b=(56, 100), ankle_f=(70, 121), tail_wave=2, band_wave=2),
        P(pelvis=(1, 1), torso=(2, 1), head=(1, 1), hand_f=(87, 90), sword=-15, hand_b=(47, 100),
          ankle_f=(72, 121), ankle_b=(58, 121), tail=-15, tail_wave=1, smear={"from": 80, "to": -9, "w0": 3, "w1": 18}),
        P(pelvis=(1, 1), torso=(2, 1), head=(1, 1), hand_f=(84, 98), sword=-45, hand_b=(48, 102),
          ankle_f=(72, 121), ankle_b=(58, 121), tail=-10, tail_wave=2),
        P(torso=(1, 0), hand_f=(85, 94), sword=25, hand_b=(51, 105), ankle_f=(70, 121))]),
    ("hit", "피격", False, [90, 150], [
        P(pelvis=(-1, 0), torso=(-2, 0), head=(-1, -1), hand_f=(82, 95), sword=75, hand_b=(49, 103),
          ankle_f=(67.5, 121), eyes="closed", mouth="hurt", tail=10, tail_wave=2, band_wave=2),
        P(torso=(-1, 0), head=(-1, 0), hand_f=(84, 94), sword=63, hand_b=(51, 105), tail=5, tail_wave=1,
          band_wave=1)]),
    ("death", "사망", False, [100, 110, 110, 110, 900], [
        P(pelvis=(-1, 0), torso=(-3, 0), head=(-1, -1), hand_f=(80, 92), sword=82, hand_b=(48, 101),
          ankle_f=(67.5, 121), eyes="closed", mouth="hurt", tail=12, tail_wave=2, band_wave=2),
        P(prot=14, ppv=(63, 122), torso=(-1, 0), head=(-1, 0), hand_f=(81, 86), sword=105, hand_b=(46, 97),
          foot_f=8, eyes="closed", mouth="hurt", tail=20, tail_wave=1, band_wave=1),
        P(prot=42, ppv=(63, 122), hand_f=(80, 84), sword=130, hand_b=(47, 95), ankle_f=(70, 120), foot_f=20,
          ankle_b=(60, 121), foot_b=10, boot_b="f", eyes="closed", mouth="hurt", tail=35, tail_wave=2,
          band_wave=2),
        P(pelvis=(7.25, 7), prot=80, ppv=(71, 117), hand_f=(78, 92), hand_b=(55, 104), sword_free=(93, 112, 35),
          ankle_f=(83, 117), foot_f=70, ankle_b=(82, 122), foot_b=80, boot_b="f", eyes="closed", tail=-60,
          tail_wave=1, bands=-40, band_wave=1, ground=True),
        P(pelvis=(7.25, 11), prot=90, ppv=(71, 121), hand_f=(72, 100), hand_b=(55, 104),
          sword_free=(90, 124.5, 0), sword_z="ground", ankle_f=(82, 120), foot_f=90, ankle_b=(81, 124),
          foot_b=90, boot_b="f", eyes="closed", tail=-100, bands=-80, ground=True)]),
]
HIT_FRAME = {"attack": 2}


# ---------------------------------------------------------------- 출력
def apng_bytes(frames, delays_ms):
    w, h = frames[0].w, frames[0].h

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    def data(cv):
        raw = bytearray()
        for y in range(h):
            raw.append(0)
            for px in cv.px[y * w:(y + 1) * w]:
                raw.extend(px)
        return zlib.compress(bytes(raw), 9)

    out = [b"\x89PNG\r\n\x1a\n", chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)),
           chunk(b"acTL", struct.pack(">II", len(frames), 0))]
    seq = 0
    for i, (cv, d) in enumerate(zip(frames, delays_ms)):
        out.append(chunk(b"fcTL", struct.pack(">IIIIIHHBB", seq, w, h, 0, 0, int(d), 1000, 0, 0)))
        seq += 1
        if i == 0:
            out.append(chunk(b"IDAT", data(cv)))
        else:
            out.append(chunk(b"fdAT", struct.pack(">I", seq) + data(cv)))
            seq += 1
    out.append(chunk(b"IEND", b""))
    return b"".join(out)


SKY, GRASS, DIRT = (206, 228, 246), (95, 168, 77), (128, 92, 62)


def stage_cell(frame, x0, y0, cw, ch, scale, ground=True):
    """배경(하늘·땅) 위에 프레임 일부(x0, y0부터 cw×ch)를 scale배로."""
    out = Canvas(cw * scale, ch * scale, SKY + (255,))
    if ground:
        gy = (128 - y0) * scale
        out.rect(0, gy, cw * scale - 1, ch * scale - 1, DIRT)
        out.rect(0, gy, cw * scale - 1, gy + scale - 1, GRASS)
    crop = Canvas(cw, ch)
    for y in range(ch):
        for x in range(cw):
            if 0 <= x0 + x < W and 0 <= y0 + y < H:
                crop.px[y * cw + x] = frame.get(x0 + x, y0 + y)
    out.blit(crop, 0, 0, scale)
    return out


def review_svg(rendered, box):
    x0, y0, x1, y1 = box
    cw, ch = x1 - x0 + 1, y1 - y0 + 1 + 6
    sc = 2
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 1600" width="1600" height="1600" '
           'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">',
           '<rect width="1600" height="1600" fill="#f4f5f8"/>',
           '<text x="24" y="44" font-size="28" font-weight="700" fill="#1e2033">용사 v2 애니메이션 초안 v1 · 22프레임 · 2배 확대</text>',
           '<text x="24" y="76" font-size="17" fill="#454860">칸 128×128에서 그림 있는 부분만 잘라 보여 줌 · 땅선 = 발밑 (피벗) · '
           '움직임은 hero_anim_v1_preview.png (APNG)</text>']
    y = 100
    for name, ko, loop, durs, frames in rendered:
        svg.append(f'<text x="24" y="{y + 22}" font-size="21" font-weight="700" fill="#1e2033">{ko}'
                   f'<tspan font-size="15" font-weight="400" fill="#454860">   {len(frames)}프레임 · '
                   f'{"반복" if loop else "한 번"} · {sum(durs)}ms</tspan></text>')
        y += 32
        for i, fr in enumerate(frames):
            cell = stage_cell(fr, x0, y0, cw, ch, sc)
            x = 24 + i * (cw * sc + 10)
            svg.append(f'<image x="{x}" y="{y}" width="{cw * sc}" height="{ch * sc}" '
                       f'href="data:image/png;base64,{cell.b64()}"/>')
            label = f"{i + 1}" + (" · 타격" if HIT_FRAME.get(name) == i else "")
            svg.append(f'<text x="{x + 6}" y="{y + 20}" font-size="15" font-weight="700" fill="#1e2033">{label}</text>')
        y += ch * sc + 16
    svg.append("</svg>")
    return "\n".join(svg), y


def preview_frames(rendered):
    """5칸을 나란히 놓은 움직이는 미리보기. 공격·피격 사이에는 대기 자세를 넣는다."""
    sc = 2
    x0, y0, cw, ch = 0, 8, 128, 128
    cells = {}
    for name, _, _, _, frames in rendered:
        for i, fr in enumerate(frames):
            cells[(name, i)] = stage_cell(fr, x0, y0, cw, ch, sc)
    idle = next(f for n, _, _, _, f in rendered if n == "idle")
    durs = {n: d for n, _, _, d, _ in rendered}
    loop_ms = 2400

    def timeline(name):
        if name in ("idle", "run"):
            seq = [(name, i, d) for i, d in enumerate(durs[name])]
        elif name in ("attack", "hit"):
            seq = [(name, i, d) for i, d in enumerate(durs[name])]
            rest = 800 - sum(durs[name])
            seq.append(("idle", 0, rest))
        else:
            seq = [(name, i, d) for i, d in enumerate(durs[name][:-1])]
            seq.append((name, len(durs[name]) - 1, loop_ms - sum(durs[name][:-1])))
        out, t = [], 0
        while t < loop_ms:
            for item in seq:
                if t >= loop_ms:
                    break
                out.append((t, item[0], item[1]))
                t += item[2]
        return out

    order = ["idle", "run", "attack", "hit", "death"]
    tls = {n: timeline(n) for n in order}
    times = sorted({t for n in order for (t, _, _) in tls[n]})
    gap = 8
    width = len(order) * cw * sc + (len(order) - 1) * gap
    frames, delays = [], []
    for k, t in enumerate(times):
        cv = Canvas(width, ch * sc, (244, 245, 248, 255))
        for j, n in enumerate(order):
            cur = [e for e in tls[n] if e[0] <= t][-1]
            cv.blit(cells[(cur[1], cur[2])], j * (cw * sc + gap), 0)
        frames.append(cv)
        delays.append((times[k + 1] if k + 1 < len(times) else loop_ms) - t)
    return frames, delays


def main():
    os.makedirs(ART, exist_ok=True)
    rendered = []
    boxes = []
    for name, ko, loop, durs, poses in ANIMS:
        frames = [render(p) for p in poses]
        rendered.append((name, ko, loop, durs, frames))
        for i, fr in enumerate(frames):
            pts = [(x, y) for y in range(H) for x in range(W) if fr.get(x, y)[3]]
            bx = (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))
            boxes.append(bx)
            print(f"{name}[{i}] 범위 x {bx[0]}-{bx[2]}, y {bx[1]}-{bx[3]}")
    # 스프라이트 시트 + 메타데이터
    cols = max(len(f) for *_, f in rendered)
    sheet = Canvas(cols * W, len(rendered) * H)
    meta = {"cell": [W, H], "pivot_px": list(PIVOT), "pivot_unity": [0.5, 0.0], "ppu": 32,
            "note": "줄마다 동작 하나, 왼쪽부터 프레임. 피벗은 발밑 중앙. 공격 판정은 hit_frame(0부터)",
            "animations": []}
    for row, (name, ko, loop, durs, frames) in enumerate(rendered):
        for i, fr in enumerate(frames):
            sheet.blit(fr, i * W, row * H)
        a = {"name": name, "label": ko, "row": row, "frames": len(frames), "durations_ms": durs, "loop": loop}
        if name in HIT_FRAME:
            a["hit_frame"] = HIT_FRAME[name]
        meta["animations"].append(a)
    sheet.save(os.path.join(ART, "hero_v2_anim_sheet.png"))
    with open(os.path.join(ART, "hero_v2_anim.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    # 검토용 시트
    box = (min(b[0] for b in boxes) - 1, min(b[1] for b in boxes) - 1, max(b[2] for b in boxes), 127)
    svg, used = review_svg(rendered, box)
    with open(os.path.join(DOCS_IMG, "hero_anim_v1.svg"), "w", encoding="utf-8") as f:
        f.write(svg)
    print("검토 시트 세로", used, "/ 1600, 잘라 낸 범위", box)
    # 움직이는 미리보기
    frames, delays = preview_frames(rendered)
    data = apng_bytes(frames, delays)
    with open(os.path.join(DOCS_IMG, "hero_anim_v1_preview.png"), "wb") as f:
        f.write(data)
    print("미리보기", len(frames), "프레임,", len(data) // 1024, "KB")


if __name__ == "__main__":
    main()
