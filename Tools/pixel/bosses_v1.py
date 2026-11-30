#!/usr/bin/env python3
"""챕터 보스 컨셉 v1 — 같은 종의 큰 버전 + 장식 (D67). 슬라임 왕·박쥐 군주·고블린 족장·해골 왕·고대 골렘.

실행 (프로젝트 루트에서):  python3 -I Tools/pixel/bosses_v1.py
출력
- Art/concept/boss_<이름>_v1.png, boss_<이름>_v1_alt.png   칸 160×160, 투명 배경, 발밑 중앙 = (80, 159), 왼쪽을 봄
- Docs/images/bosses_concept_v1.svg   검토 시트 (2배 + 용사·일반 몬스터와 크기 비교 + 챕터 구성안). PNG는 qlmanage로 변환

그리는 방식: 일반 몬스터 리그(monster_anim.py)의 도형을 1.6~2배 "도형으로" 키워 큰 칸에 새로 찍고(그림을 늘리지 않음),
왕관·망토·투구·수정 같은 보스 장식과 큰 칸에 맞는 눈·입을 도형으로 더한다. 나중에 애니메이션도 같은 리그로 만든다.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_v2 as V  # noqa: E402  용사 팔레트(금·빨강·칼날)와 그림
import monster_anim as MA  # noqa: E402  일반 몬스터 리그
import monsters_v2 as M  # noqa: E402  팔레트
from pixellib import Canvas  # noqa: E402
from rig import Stage, Xf, render  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "concept")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
STAGE = Stage(160, 160, 159)
OUTLINE, EYE_DARK, WHITE, BLUSH = M.OUTLINE, M.EYE_DARK, M.WHITE, M.BLUSH


def flat(c):
    return [c] * 5


GOLD = V.GOLD
PURPLE = [(40, 20, 60), (70, 36, 100), (106, 58, 146), (146, 92, 186), (190, 140, 220)]
ERMINE = [(150, 150, 168), (196, 196, 210), (228, 228, 236), (244, 244, 250), (255, 255, 255)]
FUR = [(52, 34, 24), (88, 60, 38), (128, 92, 58), (166, 128, 84), (204, 170, 120)]
IRON = [(40, 42, 54), (70, 74, 92), (106, 112, 132), (148, 156, 176), (196, 204, 220)]
IVORY = [(120, 104, 84), (170, 152, 124), (214, 198, 166), (236, 226, 200), (252, 248, 232)]
CAPE_RED = V.RED
COLLAR_DARK = [(26, 12, 22), (48, 18, 34), (76, 26, 48), (110, 40, 64), (150, 60, 84)]
GEM_RED, GEM_BLUE, PINK = (220, 40, 64), (80, 170, 255), (250, 150, 190)


def part(name, shapes, ramp, parent=None, pivot=(0.0, 0.0), base=2, **kw):
    d = dict(name=name, shapes=shapes, ramp=ramp, base=base, pivot=pivot)
    if parent:
        d["parent"] = parent
    if kw:
        d["kw"] = kw
    return d


def deco(name, shapes, color, parent):
    """눈·입·보석처럼 단색이고 그림자를 드리우지 않는 부위."""
    return part(name, shapes, color if isinstance(color, str) else flat(color), parent, casts=False)


def boss_rig(base, details, remove=(), after=None, before=None, replace=None, ramps=None, first=(), noground=()):
    parts = [dict(d) for d in base["parts"] if d["name"] not in remove]
    for name, shapes in (replace or {}).items():
        for d in parts:
            if d["name"] == name:
                d["shapes"] = shapes
    for name, ramp in (ramps or {}).items():
        for d in parts:
            if d["name"] == name:
                d["ramp"] = ramp
    for ref, new in (after or {}).items():
        i = [d["name"] for d in parts].index(ref)
        parts[i + 1:i + 1] = new
    for ref, new in (before or {}).items():
        i = [d["name"] for d in parts].index(ref)
        parts[i:i] = new
    parts = list(first) + parts
    return dict(root_pv=base["root_pv"], parts=parts, details=details, noground=list(noground))


def place(k, dy=0.0):
    """일반 몬스터 칸(96, 발밑 48·95)을 보스 칸(160, 발밑 80·159)으로 k배 — 도형을 키워 새로 찍는다."""
    return Xf(80 - 48, 159 - 95 + dy, 0, (48, 95), k, k)


# ---------------------------------------------------------------- 슬라임 왕
def king_slime_details(pose, pal):
    return []


KING_SLIME = boss_rig(MA.SLIME_RIG, king_slime_details, after={"body": [
    deco("gloss", [("poly", [(40.2, 83.5), (40.8, 81), (42.5, 79.8), (44.2, 79.5), (42.3, 80.9), (41.3, 83.3)])],
         (236, 252, 224), "body"),
    deco("eye_n", [("ell", 42.5, 86.8, 1.7, 2.2)], EYE_DARK, "body"),
    deco("eye_f", [("ell", 49.5, 86.8, 1.5, 2.1)], EYE_DARK, "body"),
    deco("eye_n_hi", [("ell", 43.0, 85.9, 0.65, 0.7)], WHITE, "body"),
    deco("eye_f_hi", [("ell", 49.9, 85.9, 0.6, 0.65)], WHITE, "body"),
    deco("mouth", [("poly", [(44.2, 90), (47.8, 90), (47, 91.8), (45, 91.8)])], EYE_DARK, "body"),
    deco("tongue", [("ell", 46, 91.4, 0.9, 0.5)], (240, 120, 140), "body"),
    deco("blush_n", [("ell", 39.7, 89.4, 1.3, 0.75)], BLUSH, "body"),
    deco("blush_f", [("ell", 52.4, 89.4, 1.2, 0.7)], BLUSH, "body"),
    part("crown", [("poly", [(43, 79.6), (43.4, 73.8), (45.6, 76.6), (47.6, 70.8), (49.6, 76), (51.6, 71.2),
                             (53.4, 76.4), (55.4, 73.6), (55.6, 79.8), (49.4, 78.8)])], GOLD, "body", pivot=(49.3, 75.5)),
    deco("gem_c", [("ell", 49.6, 77.4, 1.0, 1.0)], GEM_RED, "crown"),
    deco("gem_l", [("ell", 45.3, 77.9, 0.7, 0.7)], GEM_BLUE, "crown"),
    deco("gem_r", [("ell", 53.8, 78.1, 0.7, 0.7)], GEM_BLUE, "crown")]})


# ---------------------------------------------------------------- 박쥐 군주
CY = MA.CY


def bat_lord_details(pose, pal):
    w = pal["wing"]
    return [("line", "wing_l", (39, CY - 4, 25, CY - 10), w[1], {"wing_l"}),
            ("line", "wing_l", (39, CY - 2, 25, CY - 3), w[1], {"wing_l"}),
            ("line", "wing_l", (40, CY, 31, CY - 1), w[1], {"wing_l"}),
            ("line", "wing_r", (57, CY - 4, 71, CY - 10), w[1], {"wing_r"}),
            ("line", "wing_r", (57, CY - 2, 71, CY - 3), w[1], {"wing_r"}),
            ("line", "wing_r", (56, CY, 65, CY - 1), w[1], {"wing_r"})]


BAT_LORD = boss_rig(MA.BAT_RIG, bat_lord_details, after={
    "wing_l": [part("cape", [("poly", [(39.5, CY - 6), (56.5, CY - 6), (59.5, CY + 8), (55.5, CY + 5.5), (48, CY + 10.5),
                                       (40.5, CY + 5.5), (36.5, CY + 8)])], CAPE_RED, "body"),
               part("collar", [("poly", [(40, CY - 2), (36.5, CY - 11.5), (43.5, CY - 6.5)]),
                               ("poly", [(56, CY - 2), (59.5, CY - 11.5), (52.5, CY - 6.5)])], COLLAR_DARK, "body")],
    "belly": [deco("ear_in", [("poly", [(41.9, CY - 5.8), (42.3, CY - 10.4), (44.3, CY - 6.8)]),
                              ("poly", [(51.7, CY - 6.8), (53.7, CY - 10.4), (54.1, CY - 5.8)])], (236, 150, 170), "ears"),
              deco("eye_n", [("ell", 44.2, CY - 2, 1.5, 1.9)], EYE_DARK, "body"),
              deco("eye_f", [("ell", 50.6, CY - 2, 1.35, 1.8)], EYE_DARK, "body"),
              deco("eye_n_hi", [("ell", 44.6, CY - 2.8, 0.55, 0.6)], (255, 96, 116), "body"),
              deco("eye_f_hi", [("ell", 51.0, CY - 2.8, 0.5, 0.55)], (255, 96, 116), "body"),
              deco("mouth", [("poly", [(44.7, CY + 2.6), (48.8, CY + 2.6), (48.2, CY + 3.6), (45.3, CY + 3.6)])],
                   EYE_DARK, "body"),
              dict(deco("mouth_open", [("poly", [(44.6, CY + 2.4), (48.9, CY + 2.4), (48.1, CY + 5.4), (45.4, CY + 5.4)])],
                        EYE_DARK, "body"), hidden=True),
              deco("fangs", [("poly", [(45.1, CY + 3.3), (46.1, CY + 3.3), (45.6, CY + 5.4)]),
                             ("poly", [(47.4, CY + 3.3), (48.4, CY + 3.3), (47.9, CY + 5.4)])], WHITE, "body"),
              deco("blush", [("ell", 41.6, CY + 1.4, 1.1, 0.65), ("ell", 52.4, CY + 1.4, 1.0, 0.6)], BLUSH, "body"),
              part("crown", [("poly", [(44.2, CY - 7), (44.5, CY - 11.2), (46.1, CY - 9.4), (48, CY - 12.8),
                                       (49.9, CY - 9.4), (51.5, CY - 11.2), (51.8, CY - 7)])], GOLD, "body",
                   pivot=(48, CY - 9.5)),
              deco("crown_gem", [("ell", 48, CY - 8.4, 0.8, 0.8)], GEM_RED, "crown")]})


# ---------------------------------------------------------------- 고블린 족장
def spikes(cx, cy, rx, ry, angles, length=2.4, half=11):
    out = []
    for a in angles:
        t0, t1, t = math.radians(a - half), math.radians(a + half), math.radians(a)
        out.append(("poly", [(cx + rx * math.cos(t0), cy + ry * math.sin(t0)), (cx + (rx + length) * math.cos(t),
                                                                              cy + (ry + length) * math.sin(t)),
                             (cx + rx * math.cos(t1), cy + ry * math.sin(t1))]))
    return out


def goblin_chief_details(pose, pal):
    s = pal["skin"]
    return [("line", "head", (39, 67, 41, 66), (210, 50, 50), {"head"}),
            ("line", "head", (39, 68, 41, 67), (210, 50, 50), {"head"}),
            ("line", "head", (53, 66, 55, 67), (210, 50, 50), {"head"}),
            ("line", "head", (53, 67, 55, 68), (210, 50, 50), {"head"}),
            ("line", "ear_n", (31, 58, 35, 62), s[1], {"ear_n"})]


GOBLIN_CHIEF = boss_rig(
    MA.GOB_RIG, goblin_chief_details, remove=("tuft",),
    replace={"club": [("seg", 36.5, 80.5, 29.5, 69.5, 1.9), ("ell", 27.3, 65.8, 5.0, 6.0)]},
    before={"tunic": [part("fur_cape", [("poly", [(40.5, 73.5), (58, 73), (61.5, 88.5), (55.5, 86.5), (49.5, 89.5),
                                                  (43.5, 86.5), (37, 88.5)])], FUR, "body")]},
    after={
        "head": [part("helmet", [("poly", [(38, 60.5), (39.5, 56.5), (44, 53.5), (49, 52.6), (54, 53.5), (58.5, 56.5),
                                           (60, 60.5), (55, 59.2), (49, 58.6), (43, 59.2)])], IRON, "head"),
                 part("horns", [("poly", [(40.5, 57.5), (35.5, 52), (33.5, 46), (36.6, 49.5), (39, 52.5), (42.5, 55.5)]),
                                ("poly", [(57.5, 56.5), (61.5, 51), (63, 45), (64.5, 50), (61.5, 55), (59, 58)])],
                      IVORY, "head", base=3),
                 part("helmet_rim", [("poly", [(37.6, 60.4), (60.4, 60.4), (60, 62.2), (38, 62.2)])], GOLD, "head"),
                 deco("eye_n_w", [("ell", 42.6, 64.4, 2.1, 2.1)], (250, 240, 170), "head"),
                 deco("eye_f_w", [("ell", 49.6, 64.4, 2.0, 2.0)], (250, 240, 170), "head"),
                 deco("eye_n_p", [("ell", 42.0, 64.8, 1.15, 1.3)], EYE_DARK, "head"),
                 deco("eye_f_p", [("ell", 49.0, 64.8, 1.1, 1.25)], EYE_DARK, "head"),
                 deco("eye_hi", [("ell", 42.4, 64.0, 0.45, 0.45), ("ell", 49.4, 64.0, 0.45, 0.45)], WHITE, "head"),
                 deco("brows", [("poly", [(40.3, 62.3), (44.6, 63.2), (44.6, 63.8), (40.3, 63.0)]),
                                ("poly", [(47.4, 63.2), (51.7, 62.3), (51.7, 63.0), (47.4, 63.8)])], (34, 60, 34), "head"),
                 deco("mouth", [("poly", [(41.6, 69.2), (47.2, 69.2), (46.4, 70.9), (42.4, 70.9)])], EYE_DARK, "head"),
                 deco("tusks", [("poly", [(42.4, 70.9), (43.4, 70.9), (42.9, 68.5)]),
                                ("poly", [(45.4, 70.9), (46.4, 70.9), (45.9, 68.7)])], (250, 244, 220), "head")],
        "ear_f": [deco("earring", [("ell", 61.4, 62.8, 0.9, 0.9)], GOLD[3], "ear_f")],
        "club": [part("club_spikes", spikes(27.3, 65.8, 5.0, 6.0, [150, 195, 240, 285, 330, 105]), IRON, "club")],
        "near_hand": [part("pad", [("ell", 42.5, 75.3, 3.7, 2.9)], FUR, "body", base=3),
                      deco("buckle", [("ell", 48.5, 83, 1.5, 1.1)], GOLD[3], "body")]})


# ---------------------------------------------------------------- 해골 왕
def _greatsword():
    hx, hy = MA.SK_HAND
    ux, uy = MA.SK_U
    nx, ny = -uy, ux
    p0 = (hx + 2.8 * ux, hy + 2.8 * uy)
    tip = (hx + 26 * ux, hy + 26 * uy)
    return dict(
        grip=[("seg", hx - 3.0 * ux, hy - 3.0 * uy, p0[0], p0[1], 1.15), ("ell", hx - 3.6 * ux, hy - 3.6 * uy, 1.3, 1.3)],
        blade=[("seg", p0[0] + 0.8 * ux, p0[1] + 0.8 * uy, tip[0], tip[1], 1.7),
               ("poly", [(tip[0] - 1.7 * nx, tip[1] - 1.7 * ny), (tip[0] + 1.7 * nx, tip[1] + 1.7 * ny),
                         (tip[0] + 3.4 * ux, tip[1] + 3.4 * uy)])],
        guard=[("seg", p0[0] - 4.2 * nx, p0[1] - 4.2 * ny, p0[0] + 4.2 * nx, p0[1] + 4.2 * ny, 1.1)],
        gem=(p0[0], p0[1]))


GS = _greatsword()


def skeleton_king_details(pose, pal):
    b = pal["bone"]
    ops = [("line", "jaw", (x, 65, x, 67), b[0], {"jaw"}) for x in (44, 46, 48, 50, 52)]
    ops.append(("line", "jaw", (43, 67, 53, 67), b[1], {"jaw"}))
    for y in (76, 79, 82):
        ops += [("line", "ribs", (42, y, 47, y), b[0], {"ribs"}), ("line", "ribs", (50, y, 56, y), b[0], {"ribs"})]
    ops.append(("line", "ribs", (48, 74, 48, 83), b[3], {"ribs"}))
    spot = [(0, 0, (40, 36, 48)), (0, 1, (40, 36, 48))]
    for xy in ((41.5, 72.2), (45.5, 73.6), (52.5, 73.6), (56.5, 72.2), (49, 74.4)):
        ops.append(("stamp", "collar", xy, spot, {"collar"}))
    ops.append(("line", "blade", (round(MA.SK_HAND[0] - 5), round(MA.SK_HAND[1] - 11),
                                  round(MA.SK_HAND[0] - 9.5), round(MA.SK_HAND[1] - 21)), V.BLADE[1], {"blade"}))
    return ops


SKELETON_KING = boss_rig(
    MA.SKEL_RIG, skeleton_king_details, noground=("grip", "blade", "guard"),
    first=[part("cape", [("poly", [(41.5, 72.5), (56.5, 72.5), (61.5, 93), (55, 90.5), (49, 94), (43, 90.5),
                                   (36.5, 93)])], PURPLE, "body", pivot=(49, 93))],
    replace={"grip": GS["grip"], "blade": GS["blade"], "guard": GS["guard"]}, ramps={"guard": GOLD},
    after={"ribs": [part("collar", [("poly", [(39.5, 70.2), (58.5, 70.2), (59.5, 74.8), (49, 76.2), (38.5, 74.8)])],
                         ERMINE, "ribs", base=3)],
           "skull": [deco("sock_n", [("ell", 42.5, 57.5, 3.0, 3.6)], EYE_DARK, "skull"),
                     deco("sock_f", [("ell", 51.5, 57.5, 2.4, 3.2)], EYE_DARK, "skull"),
                     deco("glow", [("ell", 42.3, 57.9, 1.05, 1.3), ("ell", 51.3, 57.9, 0.9, 1.15)], "glow", "skull"),
                     deco("glow_hi", [("ell", 42.0, 57.3, 0.4, 0.4), ("ell", 51.0, 57.3, 0.35, 0.35)], "glow_hi",
                          "skull"),
                     deco("nose", [("poly", [(46.2, 60.9), (47.8, 60.9), (47, 62.6)])], EYE_DARK, "skull"),
                     part("crown", [("poly", [(41, 50.4), (41.4, 44.4), (44, 47.4), (46.6, 41.8), (49.2, 47),
                                              (51.8, 41.8), (54.4, 47.4), (57, 44.4), (57.4, 50.4)])], GOLD, "skull",
                          pivot=(49.2, 46.5)),
                     deco("crown_gems", [("ell", 49.2, 48.6, 1.0, 1.1)], GEM_RED, "crown"),
                     deco("crown_gems2", [("ell", 44.6, 48.9, 0.7, 0.7), ("ell", 53.8, 48.9, 0.7, 0.7)], GEM_BLUE,
                          "crown")],
           "guard": [deco("sword_gem", [("ell", GS["gem"][0], GS["gem"][1], 0.8, 0.8)], GEM_RED, "sword")]})


# ---------------------------------------------------------------- 고대 골렘
def golem_titan_details(pose, pal):
    st = pal["stone"]
    g = pal["glow"][0] if isinstance(pal["glow"], list) else pal["glow"]        # resolve()가 단색을 5단계로 바꿔 둠
    ops = [("line", "head", (39, 52, 42, 52), st[0], {"head"})]
    for part_, seg_ in (("body", (60, 61, 63, 65)), ("body", (63, 65, 62, 68)), ("body", (40, 75, 43, 78)),
                        ("body", (56, 78, 59, 80)), ("far_arm", (68, 63, 66, 66))):
        ops.append(("line", part_, seg_, st[0], {"body", "near_arm", "far_arm"}))
    for seg_ in ((43, 61, 40, 64), (57, 61, 60, 64), (40, 72, 43, 75), (60, 72, 57, 75)):
        ops.append(("line", "body", seg_, g, {"body"}))                                 # 빛나는 룬
    for seg_ in ((29, 61, 32, 63), (32, 63, 29, 65), (29, 65, 32, 67)):
        ops.append(("line", "near_arm", seg_, g, {"near_arm"}))
    flower = [(0, -1, PINK), (-1, 0, PINK), (1, 0, PINK), (0, 1, PINK), (0, 0, (255, 230, 120))]
    for part_, xy in (("moss_body", (40, 53)), ("moss_body", (57, 52)), ("moss_head", (41, 41)),
                      ("moss_head", (50, 41))):
        ops.append(("stamp", part_, xy, flower, {"moss_body", "moss_head"}))
    return ops


GOLEM_TITAN = boss_rig(
    MA.GOLEM_RIG, golem_titan_details, noground=("dust1", "dust2", "dust3"),
    replace={"core": [("poly", [(50, 61), (56, 68), (50, 75), (44, 68)])]},
    before={"body": [part("back_crystals", [("poly", [(54, 53), (57.5, 39.5), (61.5, 51)]),
                                            ("poly", [(45, 51), (48.5, 40.5), (52, 49.5)]),
                                            ("poly", [(60.5, 54.5), (66, 45), (66.5, 56)])], "core", "torso", base=3)]},
    after={"far_arm": [part("spikes_far", [("poly", [(64, 57), (66.5, 48), (68.5, 56.5)]),
                                            ("poly", [(68, 58.5), (72, 51), (71.5, 60)])], "core", "far_arm", base=3)],
           "head": [deco("sock", [("poly", [(35.5, 45.5), (39.5, 45.5), (39.5, 49.5), (35.5, 49.5)]),
                                  ("poly", [(42.5, 45.5), (46.5, 45.5), (46.5, 49.5), (42.5, 49.5)])], EYE_DARK, "head"),
                    deco("glow", [("ell", 37.5, 47.5, 1.15, 1.15), ("ell", 44.5, 47.5, 1.15, 1.15)], "glow", "head"),
                    deco("glow_hi", [("ell", 37.1, 47.1, 0.45, 0.45), ("ell", 44.1, 47.1, 0.45, 0.45)], "glow_hi",
                         "head")],
           "sprout": [deco("flower", [("ell", 45.5, 30.6, 2.0, 1.7)], PINK, "sprout"),
                      deco("flower_c", [("ell", 45.5, 30.6, 0.8, 0.7)], (255, 230, 120), "sprout")],
           "near_arm": [part("spikes_near", [("poly", [(27, 58.5), (25, 50.5), (29.5, 56.5)]),
                                             ("poly", [(29.5, 57.5), (31, 48.5), (33.5, 57)]),
                                             ("poly", [(33.5, 58), (36.5, 51.5), (36.5, 59)])], "core", "near_arm",
                             base=3)]})


def pal_with(p, **extra):
    d = dict(p)
    d.update(extra)
    return d


def resolve(pal):
    """팔레트 값이 이름(예: "glow")인 단색 장식을 위해, 단색 이름도 5단계로 쓸 수 있게."""
    out = dict(pal)
    for k, v in pal.items():
        if isinstance(v, tuple):
            out[k] = flat(v)
    return out


BOSSES = [
    ("king_slime", "슬라임 왕", KING_SLIME, 2.0, 0, M.SLIME, M.SLIME_ALT),
    ("bat_lord", "박쥐 군주", BAT_LORD, 1.7, 10, M.BAT, M.BAT_ALT),
    ("goblin_chief", "고블린 족장", GOBLIN_CHIEF, 1.7, 0, M.GOB, M.GOB_ALT),
    ("skeleton_king", "해골 왕", SKELETON_KING, 1.7, 0, pal_with(M.SKEL, blade=V.BLADE, hilt=PURPLE),
     pal_with(M.SKEL_ALT, blade=V.BLADE, hilt=PURPLE)),
    ("golem_titan", "고대 골렘", GOLEM_TITAN, 1.6, 0, M.GOLEM, M.GOLEM_ALT),
]

CHAPTERS = [
    (1, "초원", "슬라임(초록) · 박쥐(보라)", "슬라임 왕 (초록)"),
    (2, "호숫가", "슬라임(파랑) · 박쥐(보라)", "슬라임 왕 (파랑)"),
    (3, "동굴", "박쥐(보라) · 고블린(초록)", "박쥐 군주 (보라)"),
    (4, "깊은 동굴", "박쥐(빨강) · 슬라임(파랑)", "박쥐 군주 (빨강)"),
    (5, "고블린 마을", "고블린(초록) · 슬라임(초록)", "고블린 족장 (초록)"),
    (6, "화산 기슭", "고블린(빨강) · 박쥐(빨강)", "고블린 족장 (빨강)"),
    (7, "묘지", "해골(흰색) · 박쥐(보라)", "해골 왕 (흰색)"),
    (8, "저주받은 성", "해골(어두운색) · 고블린(빨강)", "해골 왕 (어두운색)"),
    (9, "바위 산", "골렘(회색) · 해골(흰색)", "고대 골렘 (회색)"),
    (10, "용암 지대", "골렘(용암) · 고블린(빨강)", "고대 골렘 (용암)"),
]


def draw(key, rig, k, dy, pal):
    return render(STAGE, rig, {}, resolve(pal), OUTLINE, base=place(k, dy))


def bbox(cv):
    pts = [(x, y) for y in range(cv.h) for x in range(cv.w) if cv.get(x, y)[3]]
    return min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts)


SKY, GRASS, DIRT = (206, 228, 246), (95, 168, 77), (128, 92, 62)


def cell(spr, box, scale):
    x0, y0, x1, y1 = box
    cw, ch = x1 - x0 + 1, y1 - y0 + 1 + 3
    out = Canvas(cw * scale, ch * scale, SKY + (255,))
    gy = (STAGE.ground + 1 - y0) * scale
    out.rect(0, gy, out.w - 1, out.h - 1, DIRT)
    out.rect(0, gy, out.w - 1, gy + scale - 1, GRASS)
    crop = Canvas(cw, ch)
    for y in range(ch):
        for x in range(cw):
            if 0 <= x0 + x < spr.w and 0 <= y0 + y < spr.h:
                crop.px[y * cw + x] = spr.get(x0 + x, y0 + y)
    out.blit(crop, 0, 0, scale)
    return out


def scene(hero, pairs, scale=2):
    """용사(128 칸)와 일반 몬스터(96)·보스(160)를 같은 땅에 실제 비율로."""
    width = 128 + sum(96 + 160 for _ in pairs) - 40 * len(pairs)
    sc = Canvas(width, 172, SKY + (255,))
    sc.rect(0, 160, width - 1, 171, DIRT)
    sc.rect(0, 160, width - 1, 161, GRASS)
    sc.blit(hero, 0, 160 - 128)
    x = 112
    for mon, boss in pairs:
        sc.blit(mon, x, 160 - 96)
        sc.blit(boss, x + 56, 0)
        x += 96 + 160 - 40
    big = Canvas(sc.w * scale, sc.h * scale)
    big.blit(sc, 0, 0, scale)
    return big


def main():
    base_imgs, alt_imgs, sizes = [], [], []
    for key, ko, rig, k, dy, pal, pal_alt in BOSSES:
        a, b = draw(key, rig, k, dy, pal), draw(key, rig, k, dy, pal_alt)
        a.save(os.path.join(ART, f"boss_{key}_v1.png"))
        b.save(os.path.join(ART, f"boss_{key}_v1_alt.png"))
        x0, y0, x1, y1 = bbox(a)
        sizes.append((ko, x1 - x0 + 1, y1 - y0 + 1, STAGE.ground - y1, k))
        print(f"{ko}: {x1 - x0 + 1}×{y1 - y0 + 1} (x {x0}-{x1}, y {y0}-{y1}), 땅에서 {STAGE.ground - y1}px 위, {k}배")
        base_imgs.append(a)
        alt_imgs.append(b)
    box_all = [bbox(i) for i in base_imgs + alt_imgs]
    box = (min(b[0] for b in box_all) - 2, min(b[1] for b in box_all) - 12, max(b[2] for b in box_all) + 2, STAGE.ground)
    sc = 2
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 1600" width="1600" height="1600" '
           'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">',
           '<rect width="1600" height="1600" fill="#f4f5f8"/>',
           '<text x="24" y="42" font-size="27" font-weight="700" fill="#1e2033">챕터 보스 컨셉 v1 · 같은 종의 큰 버전 + 장식 · 칸 160×160</text>',
           '<text x="24" y="72" font-size="16" fill="#454860">일반 몬스터 도형을 1.6~2배 도형으로 키워 새로 찍고 (그림을 늘리지 않음) '
           '왕관·망토·투구·수정을 더함 · 왼쪽을 봄 · 땅선 = 발밑</text>']
    y = 92
    for title, row in (("① 기본 색 (2배)", base_imgs), ("② 다른 챕터 색 (2배)", alt_imgs)):
        svg.append(f'<text x="24" y="{y + 18}" font-size="18" font-weight="700" fill="#1e2033">{title}</text>')
        y += 26
        x = 24
        for i, img in enumerate(row):
            c = cell(img, box, sc)
            svg.append(f'<image x="{x}" y="{y}" width="{c.w}" height="{c.h}" href="data:image/png;base64,{c.b64()}"/>')
            ko, w, h, lift, k = sizes[i]
            svg.append(f'<text x="{x + 6}" y="{y + 18}" font-size="14" font-weight="700" fill="#1e2033">'
                       f'{ko} {w}×{h} ({k}배)</text>')
            x += c.w + 8
        y += c.h + 14
    hero = V.load_png(os.path.join(ART, "hero_v2_frame128.png"))
    pairs = [(MA.render(MA.SLIME_RIG, {}, M.SLIME), base_imgs[0]), (MA.render(MA.GOLEM_RIG, {}, M.GOLEM), base_imgs[4])]
    big = scene(hero, pairs)
    svg.append(f'<text x="24" y="{y + 18}" font-size="18" font-weight="700" fill="#1e2033">③ 크기 비교 (2배) — '
               f'용사 · 슬라임 · 슬라임 왕 · 골렘 · 고대 골렘</text>')
    y += 26
    svg.append(f'<image x="24" y="{y}" width="{big.w}" height="{big.h}" href="data:image/png;base64,{big.b64()}"/>')
    y += big.h + 30
    svg.append(f'<text x="24" y="{y}" font-size="18" font-weight="700" fill="#1e2033">④ 챕터 구성안 📝 '
               f'(종마다 보스 1종을 두 챕터에 색만 바꿔 씀)</text>')
    y += 30
    for ch, theme, mobs, boss in CHAPTERS:
        svg.append(f'<text x="34" y="{y}" font-size="15" fill="#1e2033">{ch}챕터 · {theme}</text>'
                   f'<text x="250" y="{y}" font-size="15" fill="#1e2033">일반: {mobs}</text>'
                   f'<text x="720" y="{y}" font-size="15" fill="#1e2033">보스: {boss}</text>')
        y += 25
    svg.append("</svg>")
    with open(os.path.join(DOCS_IMG, "bosses_concept_v1.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("검토 시트 세로", y, "/ 1600")


if __name__ == "__main__":
    main()
