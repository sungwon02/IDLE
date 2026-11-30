#!/usr/bin/env python3
"""일반 몬스터 컨셉 v2 — 슬라임·박쥐·고블린·해골·골렘 (D67: 5종 + 챕터마다 색 바꾸기, 귀엽게, 컨셉 먼저).

실행 (프로젝트 루트에서):  python3 -I Tools/pixel/monsters_v2.py
출력
- Art/concept/monster_<이름>_v2.png      기본 색 (칸 96×96, 투명 배경, 발밑 중앙 = (48, 95), 왼쪽을 봄)
- Art/concept/monster_<이름>_v2_alt.png  색 바꾸기 예시
- Docs/images/monsters_concept_v2.svg    검토용 (3배 확대 + 용사와 크기 비교). PNG는 qlmanage로 변환

용사(hero_v2.py)와 같은 방식: 재질마다 5단계 명암(빛은 왼쪽 위) + 선택적 외곽선.
몬스터는 오른쪽에서 다가와 용사를 향해 왼쪽을 본다. 박쥐는 땅에서 떠 있다.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_v2 as V  # noqa: E402  외곽선 색, 용사 그림(크기 비교용)
from pixellib import (Canvas, mask_ellipse, mask_polygon, mask_segment,  # noqa: E402
                      outline_sprite, shade_regions)

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "concept")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
W = H = 96
GROUND = 95
OUTLINE = V.OUTLINE
WHITE = (255, 255, 255)
EYE_DARK = (28, 22, 44)
BLUSH = (240, 140, 150)


def poly(pts):
    return mask_polygon(W, H, pts)


def ell(cx, cy, rx, ry):
    return mask_ellipse(W, H, cx, cy, rx, ry)


def seg(x0, y0, x1, y1, r):
    return mask_segment(W, H, x0, y0, x1, y1, r)


def union(*ms):
    out = set()
    for m in ms:
        out |= m
    return out


def on_ground(m):
    return {(x, y) for (x, y) in m if y <= GROUND}


def region(name, mask, ramp, base=2, **kw):
    d = dict(name=name, mask=mask, ramp=ramp, base=base)
    d.update(kw)
    return d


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


class Painter:
    def __init__(self, cv, name_at):
        self.cv, self.name_at = cv, name_at

    def put(self, pts, color, owners=None):
        for (x, y) in pts:
            if owners is None or self.name_at.get((x, y)) in owners:
                self.cv.set(x, y, color)


def render(build, pal):
    regions, details = build(pal)
    colors, owner = shade_regions(W, H, regions)
    cv = Canvas(W, H)
    for (x, y), c in colors.items():
        cv.set(x, y, c)
    details(Painter(cv, {p: regions[i]["name"] for p, i in owner.items()}))
    outline_sprite(cv, {p: regions[i]["ramp"] for p, i in owner.items()}, OUTLINE)
    return cv


def cute_eye(cx, cy, tall=4):
    """둥근 검은 눈 (가로 3, 세로 tall) — 가운데 위에 하이라이트."""
    pts = [(cx, cy)] + [(cx + dx, cy + dy) for dy in range(1, tall - 1) for dx in (-1, 0, 1)] + [(cx, cy + tall - 1)]
    return pts, (cx, cy + 1)


# ---------------------------------------------------------------- 슬라임
SLIME = {"body": [(22, 66, 50), (36, 112, 62), (70, 164, 76), (126, 206, 102), (194, 240, 164)]}
SLIME_ALT = {"body": [(22, 40, 92), (34, 72, 152), (58, 120, 208), (110, 172, 238), (186, 224, 252)]}


def slime(pal):
    body = on_ground(union(ell(48, 88.5, 11.5, 11.0), poly([(36.5, 88.5), (59.5, 88.5), (60.2, 96), (35.8, 96)]),
                           poly([(46, 80.5), (49.5, 75.2), (51.5, 80.5)])))
    regions = [region("body", body, pal["body"])]

    def details(p):
        b = pal["body"]
        p.put([(42, 80), (43, 80), (41, 81), (40, 82), (40, 83)], b[4], {"body"})      # 젤리 광택
        p.put([(42, 81)], WHITE, {"body"})
        for cx in (42, 49):
            eye, hi = cute_eye(cx, 85)
            p.put(eye, EYE_DARK, {"body"})
            p.put([hi], WHITE, {"body"})
        p.put([(44, 90), (45, 91), (46, 91), (47, 90)], b[0], {"body"})                  # 웃는 입
        p.put([(39, 89), (40, 89), (51, 89), (52, 89)], BLUSH, {"body"})
    return regions, details


# ---------------------------------------------------------------- 박쥐 (떠 있음)
BAT = {"fur": [(36, 22, 52), (66, 40, 92), (102, 66, 138), (146, 106, 180), (196, 162, 220)],
       "wing": [(28, 16, 42), (52, 30, 74), (84, 52, 114), (122, 86, 154), (168, 130, 194)],
       "inner": (236, 150, 170)}
BAT_ALT = {"fur": [(52, 22, 22), (94, 36, 34), (142, 60, 50), (188, 98, 76), (228, 152, 120)],
           "wing": [(40, 16, 18), (72, 28, 30), (112, 46, 44), (156, 76, 66), (200, 120, 100)],
           "inner": (250, 178, 150)}
BAT_CY = 58


def bat(pal):
    cy = BAT_CY
    wing_l = poly([(41, cy - 2), (37, cy - 8), (31, cy - 11.5), (25, cy - 11), (20, cy - 7.5), (21.5, cy - 2),
                   (25, cy - 3.5), (27.5, cy + 1), (31, cy - 1.5), (34, cy + 3), (37, cy), (41, cy + 3)])
    wing_r = poly([(55, cy - 2), (59, cy - 8), (65, cy - 11.5), (71, cy - 11), (76, cy - 7.5), (74.5, cy - 2),
                   (71, cy - 3.5), (68.5, cy + 1), (65, cy - 1.5), (62, cy + 3), (59, cy), (55, cy + 3)])
    ears = union(poly([(40.5, cy - 5), (41.5, cy - 13.5), (46, cy - 7.5)]),
                 poly([(50, cy - 7.5), (54.5, cy - 13.5), (55.5, cy - 5)]))
    regions = [region("wing_r", wing_r, pal["wing"]), region("wing_l", wing_l, pal["wing"]),
               region("feet", union(seg(45, cy + 7, 45, cy + 9.5, 0.9), seg(51, cy + 7, 51, cy + 9.5, 0.9)),
                      pal["fur"], base=1),
               region("ears", ears, pal["fur"]),
               region("body", ell(48, cy, 8.5, 8.0), pal["fur"]),
               region("belly", ell(47.5, cy + 3.5, 4.5, 3.5), pal["fur"], base=3)]

    def details(p):
        w = pal["wing"]
        for (x0, y0, x1, y1) in ((39, cy - 4, 25, cy - 10), (39, cy - 2, 25, cy - 3), (40, cy, 31, cy - 1),
                                 (57, cy - 4, 71, cy - 10), (57, cy - 2, 71, cy - 3), (56, cy, 65, cy - 1)):
            p.put(line(x0, y0, x1, y1), w[1], {"wing_l", "wing_r"})                       # 날개 뼈
        p.put([(42, cy - 10), (42, cy - 9), (43, cy - 8), (53, cy - 10), (53, cy - 9), (52, cy - 8)],
              pal["inner"], {"ears"})
        for cx in (43, 50):
            eye, hi = cute_eye(cx, cy - 3)
            p.put(eye, EYE_DARK, {"body"})
            p.put([hi], WHITE, {"body"})
        p.put([(45, cy + 3), (46, cy + 3), (47, cy + 3)], EYE_DARK, {"body", "belly"})       # 입
        p.put([(45, cy + 4), (47, cy + 4)], WHITE, {"body", "belly"})                       # 송곳니
        p.put([(41, cy + 1), (52, cy + 1)], BLUSH, {"body"})
    return regions, details


# ---------------------------------------------------------------- 고블린
GOB = {"skin": [(30, 58, 36), (52, 94, 48), (84, 134, 64), (128, 176, 90), (180, 216, 134)],
       "cloth": [(56, 30, 26), (92, 52, 36), (132, 80, 48), (170, 114, 66), (206, 152, 96)],
       "wood": [(48, 28, 20), (84, 52, 32), (122, 82, 48), (160, 116, 70), (198, 156, 100)],
       "eye": (250, 240, 170)}
GOB_ALT = dict(GOB, skin=[(70, 24, 26), (118, 40, 38), (170, 66, 52), (212, 108, 82), (240, 164, 130)],
               cloth=[(34, 34, 60), (54, 56, 96), (80, 84, 136), (114, 120, 176), (160, 166, 214)])


def goblin(pal):
    s, c, wd = pal["skin"], pal["cloth"], pal["wood"]
    regions = [
        region("far_foot", poly([(50, 91.5), (56, 91.5), (56.5, 96), (48.5, 96)]), c, base=1),
        region("far_leg", seg(53, 86, 53, 92, 2.2), s),
        region("far_arm", seg(55.5, 76, 59, 82.5, 2.0), s),
        region("far_hand", ell(59.5, 84, 2.4, 2.4), s),
        region("ear_f", poly([(58.5, 61), (68.5, 53.5), (66.5, 60), (59.5, 65.5)]), s),
        region("near_leg", seg(44, 86, 44, 92, 2.3), s),
        region("near_foot", poly([(41, 91.5), (47, 91.5), (47.5, 96), (37.5, 96), (38, 93.5)]), c, base=1),
        region("tunic", poly([(41.5, 74), (56.5, 74), (58.5, 79), (59.5, 87), (57, 89.5), (54, 88), (51, 90),
                              (48, 88.5), (45, 90), (42, 88), (39.5, 88.5), (39.5, 80)]), c),
        region("belt", poly([(40, 82), (58.8, 82), (58.8, 84), (40, 84)]), wd),
        region("head", ell(49, 64, 11.5, 10), s),
        region("tuft", poly([(46, 55.5), (48.5, 50.5), (51.5, 55)]), s, base=1),
        region("ear_n", poly([(39.5, 63), (27, 56.5), (30.5, 61.5), (38.5, 68)]), s),
        region("nose", poly([(40, 65.5), (35.5, 68.5), (40.5, 69.5)]), s),
        region("club", union(seg(36.5, 80.5, 30.5, 71, 1.6), ell(28.5, 67.5, 4.2, 5.0)), wd),
        region("near_arm", seg(43.5, 76.5, 38.5, 80.5, 2.0), s),
        region("near_hand", ell(37, 80.5, 2.6, 2.6), s),
    ]

    def details(p):
        sclera = [(x, y) for cx in (42.5, 49.5) for (x, y) in
                  [(int(cx - 0.5), 62), (int(cx + 0.5), 62)] +
                  [(int(cx) + dx, yy) for yy in (63, 64) for dx in (-1, 0, 1, 2)] +
                  [(int(cx - 0.5), 65), (int(cx + 0.5), 65)]]
        p.put(sclera, pal["eye"], {"head"})
        p.put([(41, 63), (42, 63), (41, 64), (42, 64), (48, 63), (49, 63), (48, 64), (49, 64)], EYE_DARK, {"head"})
        p.put([(42, 63), (49, 63)], WHITE, {"head"})
        p.put([(41, 60), (42, 60), (43, 61), (49, 61), (50, 60), (51, 60)], s[0], {"head"})          # 장난스러운 눈썹
        p.put([(41, 69), (42, 70), (43, 70), (44, 70), (45, 70), (46, 69)], s[0], {"head"})          # 씩 웃는 입
        p.put([(43, 70)], WHITE, {"head"})
        p.put([(31, 58), (33, 60), (35, 62), (64, 57), (62, 60)], s[1], {"ear_n", "ear_f"})        # 귀 안쪽
        p.put([(38, 67), (52, 67)], BLUSH, {"head"})
        p.put([(48, 82), (49, 82), (48, 83), (49, 83)], wd[4], {"belt"})                             # 매듭
        p.put([(44, 78), (45, 79), (53, 77), (54, 78)], c[1], {"tunic"})                              # 기운 자국
        p.put([(27, 65), (29, 68), (26, 69), (32, 75)], wd[1], {"club"})                              # 옹이
    return regions, details


# ---------------------------------------------------------------- 해골
SKEL = {"bone": [(70, 66, 82), (122, 118, 128), (180, 176, 172), (222, 218, 206), (250, 248, 238)],
        "glow": (110, 228, 255), "glow_hi": (226, 252, 255),
        "blade": [(56, 50, 52), (100, 88, 84), (150, 134, 122), (196, 182, 168), (236, 226, 214)],
        "hilt": [(44, 26, 22), (82, 48, 32), (120, 76, 46), (158, 108, 66), (196, 146, 96)]}
SKEL_ALT = dict(SKEL, bone=[(46, 38, 50), (84, 74, 86), (130, 120, 128), (176, 168, 164), (220, 214, 204)],
                glow=(255, 92, 92), glow_hi=(255, 214, 200))


def skeleton(pal):
    b = pal["bone"]
    hand = (37.0, 78.5)
    ux, uy = -0.42, -0.91                    # 칼 방향 (위·왼쪽)
    p0 = (hand[0] + 2.5 * ux, hand[1] + 2.5 * uy)
    tip = (hand[0] + 20 * ux, hand[1] + 20 * uy)
    nx, ny = -uy, ux
    regions = [
        region("far_leg", seg(53, 87, 53.5, 93, 1.4), b),
        region("far_foot", poly([(50.5, 92.5), (56, 92.5), (56, 96), (49.5, 96)]), b, base=1),
        region("far_arm", union(seg(55.5, 75.5, 58.5, 81, 1.4), seg(58.5, 81, 59, 86, 1.3)), b),
        region("far_hand", ell(59, 87, 1.9, 1.9), b),
        region("pelvis", poly([(43, 84.5), (55, 84.5), (56, 88), (51, 89), (49, 87.5), (47, 89), (42, 88)]), b),
        region("near_leg", seg(45.5, 87.5, 45, 93, 1.5), b),
        region("near_foot", poly([(41, 92.5), (47.5, 92.5), (47.5, 96), (39.5, 96)]), b, base=1),
        region("spine", seg(49, 69, 49, 85, 1.2), b),
        region("ribs", poly([(42.5, 73.5), (55.5, 73.5), (56.5, 79), (54, 83.5), (44, 83.5), (41.5, 79)]), b),
        region("jaw", poly([(41.5, 63.5), (55, 63.5), (54, 69.5), (51, 71), (45, 71), (42.5, 69.5)]), b),
        region("skull", ell(49, 57, 11.5, 10.5), b, base=3, lo=1),
        region("grip", seg(hand[0] - 2.5 * ux, hand[1] - 2.5 * uy, p0[0], p0[1], 1.1), pal["hilt"]),
        region("blade", union(seg(p0[0] + 0.8 * ux, p0[1] + 0.8 * uy, tip[0], tip[1], 1.5),
                              poly([(tip[0] - 1.5 * nx, tip[1] - 1.5 * ny), (tip[0] + 1.5 * nx, tip[1] + 1.5 * ny),
                                    (tip[0] + 3 * ux, tip[1] + 3 * uy)])), pal["blade"], casts=False),
        region("guard", seg(p0[0] - 3.2 * nx, p0[1] - 3.2 * ny, p0[0] + 3.2 * nx, p0[1] + 3.2 * ny, 1.1), pal["hilt"]),
        region("near_arm", union(seg(43, 75.5, 39.5, 80.5, 1.4), seg(39.5, 80.5, 37.5, 79, 1.3)), b),
        region("near_hand", ell(hand[0], hand[1], 2.0, 2.0), b),
    ]

    def details(p):
        p.put(list(ell(42.5, 57.5, 3.0, 3.6)), EYE_DARK, {"skull"})                             # 눈구멍
        p.put(list(ell(51.5, 57.5, 2.4, 3.2)), EYE_DARK, {"skull"})
        p.put([(42, 57), (42, 58), (51, 57), (51, 58)], pal["glow"], {"skull"})              # 빛나는 눈동자
        p.put([(42, 57), (51, 57)], pal["glow_hi"], {"skull"})
        p.put([(46, 61), (47, 61), (46, 62)], EYE_DARK, {"skull", "jaw"})                     # 코 구멍
        p.put([(x, 66) for x in range(43, 54, 2)], b[0], {"jaw"})                            # 이빨 사이
        p.put([(x, 67) for x in range(43, 54)], b[1], {"jaw"})
        for y in (76, 79, 82):                                                               # 갈비뼈 사이
            p.put([(x, y) for x in range(42, 57) if x not in (48, 49)], b[0], {"ribs"})
        p.put([(48, y) for y in range(74, 84)], b[3], {"ribs"})                                # 척추
        p.put([(38, 66), (37, 68), (39, 70)], pal["blade"][1], {"blade"})                      # 녹 자국
        p.put([(40, 63), (52, 63)], b[1], {"skull"})                                         # 광대
    return regions, details


# ---------------------------------------------------------------- 골렘
GOLEM = {"stone": [(46, 44, 58), (78, 76, 92), (116, 112, 124), (158, 154, 160), (200, 196, 194)],
         "moss": [(30, 62, 34), (50, 98, 46), (78, 138, 60), (120, 178, 82), (170, 214, 122)],
         "glow": (255, 214, 90), "glow_hi": (255, 248, 200),
         "core": [(20, 70, 110), (30, 120, 170), (70, 180, 220), (150, 226, 246), (220, 250, 255)]}
GOLEM_ALT = {"stone": [(40, 22, 24), (72, 40, 36), (110, 62, 50), (150, 90, 64), (196, 132, 90)],
             "moss": [(140, 40, 10), (200, 80, 20), (240, 130, 40), (255, 190, 80), (255, 236, 160)],
             "glow": (255, 120, 60), "glow_hi": (255, 226, 180),
             "core": [(110, 20, 20), (170, 40, 30), (230, 80, 50), (255, 150, 100), (255, 220, 190)]}


def golem(pal):
    st, ms = pal["stone"], pal["moss"]
    regions = [
        region("far_leg", poly([(52, 83), (62, 83), (63, 96), (52, 96)]), st, base=1),
        region("near_leg", poly([(36.5, 83), (48, 83), (48.5, 96), (35.5, 96)]), st),
        region("far_arm", poly([(63, 57), (71, 58.5), (74, 72), (66, 74)]), st, base=1),
        region("far_fist", ell(72, 79.5, 6.0, 5.5), st, base=1),
        region("body", poly([(30, 60), (36, 52), (50, 49), (64, 52), (70, 60), (71.5, 74), (66, 84), (34, 84),
                             (28.5, 74)]), st),
        region("moss_body", poly([(36, 52.5), (50, 49.5), (62, 52.5), (57, 56), (49, 54.5), (42, 56.5)]), ms),
        region("core", poly([(50, 63), (54.5, 68), (50, 73), (45.5, 68)]), pal["core"], base=3),
        region("head", poly([(32.5, 46), (36.5, 40), (46, 38), (54, 41), (56.5, 48), (53, 55.5), (38, 56.5),
                             (32.5, 52.5)]), st),
        region("moss_head", poly([(37, 40.5), (46, 38.5), (53.5, 41.5), (48, 43), (41, 43.5)]), ms),
        region("sprout", union(seg(45.5, 33.5, 45.5, 38.5, 0.7), poly([(45.5, 35.5), (41, 32), (43.5, 31)]),
                               poly([(45.5, 34.5), (49.5, 30.5), (50.5, 32.5)])), ms, base=3),
        region("near_arm", poly([(27, 57.5), (36, 57.5), (37, 71), (28, 73.5)]), st),
        region("near_fist", ell(27.5, 79.5, 7.0, 6.0), st),
    ]

    def details(p):
        for (x0, y0) in ((36, 46), (43, 46)):                                               # 눈: 어두운 홈 + 빛
            p.put([(x0 + dx, y0 + dy) for dx in range(4) for dy in range(4)], EYE_DARK, {"head"})
            p.put([(x0 + 1, y0 + 1), (x0 + 2, y0 + 1), (x0 + 1, y0 + 2), (x0 + 2, y0 + 2)], pal["glow"], {"head"})
            p.put([(x0 + 1, y0 + 1)], pal["glow_hi"], {"head"})
        p.put([(39, 52), (40, 52), (41, 52), (42, 52)], st[0], {"head"})                       # 입
        for pts in (line(60, 61, 63, 65), line(63, 65, 62, 68), line(40, 75, 43, 78), line(56, 78, 59, 80),
                    line(30, 63, 33, 66), line(68, 63, 66, 66)):
            p.put(pts, st[0], {"body", "near_arm", "far_arm"})                               # 금
        p.put([(50, 64), (49, 65), (50, 65)], pal["core"][4], {"core"})
        p.put([(24, 77), (27, 75), (30, 76)], st[1], {"near_fist"})                            # 손가락 마디
    return regions, details


MONSTERS = [
    ("slime", "슬라임", slime, SLIME, SLIME_ALT),
    ("bat", "박쥐", bat, BAT, BAT_ALT),
    ("goblin", "고블린", goblin, GOB, GOB_ALT),
    ("skeleton", "해골", skeleton, SKEL, SKEL_ALT),
    ("golem", "골렘", golem, GOLEM, GOLEM_ALT),
]


# ---------------------------------------------------------------- 검토 그림
SKY, GRASS, DIRT = (206, 228, 246), (95, 168, 77), (128, 92, 62)


def bbox(cv):
    pts = [(x, y) for y in range(cv.h) for x in range(cv.w) if cv.get(x, y)[3]]
    return min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts)


def cell(sprite, scale, bg=SKY, ground_row=None):
    out = Canvas(sprite.w * scale, (sprite.h + (4 if ground_row is not None else 0)) * scale, bg + (255,))
    if ground_row is not None:
        gy = ground_row * scale
        out.rect(0, gy, out.w - 1, out.h - 1, DIRT)
        out.rect(0, gy, out.w - 1, gy + scale - 1, GRASS)
    out.blit(sprite, 0, 0, scale)
    return out


def scene(hero, sprites, scale=2):
    """용사(128 칸)와 몬스터(96 칸)를 같은 땅 위에 실제 비율로."""
    width = 128 + 96 * len(sprites) + 8
    sc = Canvas(width, 140, SKY + (255,))
    sc.rect(0, 128, width - 1, 139, DIRT)
    sc.rect(0, 128, width - 1, 129, GRASS)
    sc.blit(hero, 0, 0)
    for i, s in enumerate(sprites):
        sc.blit(s, 128 + i * 96, 128 - 96)
    big = Canvas(width * scale, 140 * scale)
    big.blit(sc, 0, 0, scale)
    return big


def main():
    base, alt, sizes = [], [], []
    for key, ko, fn, pal, pal_alt in MONSTERS:
        a, b = render(fn, pal), render(fn, pal_alt)
        a.save(os.path.join(ART, f"monster_{key}_v2.png"))
        b.save(os.path.join(ART, f"monster_{key}_v2_alt.png"))
        x0, y0, x1, y1 = bbox(a)
        sizes.append((ko, x1 - x0 + 1, y1 - y0 + 1, 95 - y1))
        print(f"{ko}: 그림 {x1 - x0 + 1}×{y1 - y0 + 1} (x {x0}-{x1}, y {y0}-{y1}), 땅에서 {95 - y1}px 위")
        base.append(a)
        alt.append(b)
    hero = V.load_png(os.path.join(ART, "hero_v2_frame128.png"))
    sc = 3
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 1600" width="1600" height="1600" '
           'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">',
           '<rect width="1600" height="1600" fill="#f4f5f8"/>',
           '<text x="24" y="44" font-size="28" font-weight="700" fill="#1e2033">몬스터 컨셉 v2 · 일반 몬스터 5종 · 귀엽게 · 칸 96×96</text>',
           '<text x="24" y="76" font-size="17" fill="#454860">용사를 향해 왼쪽을 봄 · 빛은 왼쪽 위 · 땅선 = 발밑 (피벗) · 박쥐는 떠 있음</text>']
    y = 100
    for title, row in (("① 기본 색 (3배)", base), ("② 색 바꾸기 예시 (3배) — 챕터마다 이렇게 색을 바꿔 씀", alt)):
        svg.append(f'<text x="24" y="{y + 20}" font-size="19" font-weight="700" fill="#1e2033">{title}</text>')
        y += 30
        for i, spr in enumerate(row):
            x = 24 + i * (96 * sc + 10)
            img = cell(spr, sc, ground_row=96)
            svg.append(f'<image x="{x}" y="{y}" width="{img.w}" height="{img.h}" '
                       f'href="data:image/png;base64,{img.b64()}"/>')
            ko, w, h, lift = sizes[i]
            label = f"{ko} {w}×{h}" + (f" · 땅에서 {lift}px 위" if lift > 0 else "")
            svg.append(f'<text x="{x + 8}" y="{y + 24}" font-size="16" font-weight="700" fill="#1e2033">{label}</text>')
        y += 100 * sc + 18
    svg.append(f'<text x="24" y="{y + 20}" font-size="19" font-weight="700" fill="#1e2033">'
               f'③ 용사와 크기 비교 (실제 비율, 2배) — 아이폰에서는 이보다 1.5배 크게 보임</text>')
    y += 30
    big = scene(hero, base)
    svg.append(f'<image x="24" y="{y}" width="{big.w}" height="{big.h}" href="data:image/png;base64,{big.b64()}"/>')
    y += big.h + 30
    notes = ["· 5종 모두 둥근 실루엣과 큰 눈으로 귀엽게 (용사와 같은 5단계 명암·선택적 외곽선)",
             "· 보스는 같은 종을 1.5~2배 크기로 새로 그리고 왕관·갑옷 같은 장식을 더함 (다음 단계)",
             "· 디자인이 정해지면 종마다 대기·이동 4, 공격 4, 피격 2, 사망 4프레임 (5종 × 14 = 70프레임)"]
    for t in notes:
        svg.append(f'<text x="24" y="{y}" font-size="16" fill="#1e2033">{t}</text>')
        y += 28
    svg.append("</svg>")
    with open(os.path.join(DOCS_IMG, "monsters_concept_v2.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("검토 시트 세로", y, "/ 1600")


if __name__ == "__main__":
    main()
