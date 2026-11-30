#!/usr/bin/env python3
"""일반 몬스터 애니메이션 v1 — 5종 × 14프레임 (대기·이동 4, 공격 4, 피격 2, 사망 4) = 70프레임 (D67·D68).

실행 (프로젝트 루트에서):  python3 -I Tools/pixel/monster_anim.py
출력
- Art/monsters/<이름>_anim_sheet.png, <이름>_alt_anim_sheet.png
    칸 96×96, 줄마다 동작 하나 (대기·이동 / 공격 / 피격 / 사망), 투명 배경, 발밑 중앙 = (48, 95), 왼쪽을 봄
- Art/monsters/monsters_anim.json      동작별 프레임 수·시간(ms)·공격 판정 프레임·피벗
- Docs/images/monsters_anim_v1.svg     검토 시트 (2배). PNG는 qlmanage로 변환
- Docs/images/monsters_anim_v1_preview.png  움직이는 미리보기 (APNG, 2배, 왼쪽부터 슬라임·박쥐·고블린·해골·골렘)

그리는 방식: 컨셉 v2(monsters_v2.py)와 같은 도형을 부위로 나누고, 자세마다 부위를 옮기거나 기울이거나
늘이고 줄인 "도형"을 새로 찍는다 (완성된 그림을 돌리거나 늘리지 않음, 03_art_guide §3).
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import monsters_v2 as M  # noqa: E402  팔레트·컨셉 기준
from hero_anim import apng_bytes  # noqa: E402
from pixellib import (Canvas, mask_ellipse, mask_polygon, mask_segment,  # noqa: E402
                      outline_sprite, shade_regions)

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "monsters")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
W = H = 96
GROUND = 95
PIVOT = (48, 95)
EYE_DARK, WHITE, BLUSH, OUTLINE = M.EYE_DARK, M.WHITE, M.BLUSH, M.OUTLINE
DUST = [(120, 108, 100), (160, 148, 136), (196, 186, 172), (222, 214, 202), (244, 238, 228)]
ANIM_ORDER = [("idle", "대기·이동", True, [150, 150, 150, 150]),
              ("attack", "공격", False, [110, 80, 120, 150]),
              ("hit", "피격", False, [100, 150]),
              ("death", "사망", False, [110, 110, 130, 600])]
HIT_FRAME = 2                                    # 공격 판정 프레임 (0부터, 모든 종 같음)


# ---------------------------------------------------------------- 좌표 변환·도형
class Xf:
    """(x, y) → pv 기준 (sx, sy)배 → pv 기준 rot도 회전(화면에서 반시계 +) → (dx, dy) 이동 → 부모 변환."""

    def __init__(self, dx=0.0, dy=0.0, rot=0.0, pv=(0.0, 0.0), sx=1.0, sy=1.0, parent=None):
        self.dx, self.dy, self.rot, self.pv, self.sx, self.sy, self.parent = dx, dy, rot, pv, sx, sy, parent
        a = math.radians(rot)
        self.c, self.s = math.cos(a), math.sin(a)

    def p(self, x, y):
        u, v = (x - self.pv[0]) * self.sx, (y - self.pv[1]) * self.sy
        if self.rot:
            u, v = u * self.c + v * self.s, -u * self.s + v * self.c
        x, y = self.pv[0] + u + self.dx, self.pv[1] + v + self.dy
        return self.parent.p(x, y) if self.parent else (x, y)

    def plain(self):
        ok = (not self.rot and self.sx == 1 and self.sy == 1
              and float(self.dx).is_integer() and float(self.dy).is_integer())
        return ok and (self.parent.plain() if self.parent else True)

    def scale(self):
        s = math.sqrt(abs(self.sx * self.sy))
        return s * (self.parent.scale() if self.parent else 1.0)


def shape_mask(xf, s):
    kind = s[0]
    if kind == "poly":
        return mask_polygon(W, H, [xf.p(x, y) for x, y in s[1]])
    if kind == "ell":
        _, cx, cy, rx, ry = s
        if xf.plain():
            x, y = xf.p(cx, cy)
            return mask_ellipse(W, H, x, y, rx, ry)
        n = 32
        return mask_polygon(W, H, [xf.p(cx + rx * math.cos(2 * math.pi * k / n), cy + ry * math.sin(2 * math.pi * k / n))
                                   for k in range(n)])
    _, x0, y0, x1, y1, r = s
    a, b = xf.p(x0, y0), xf.p(x1, y1)
    return mask_segment(W, H, a[0], a[1], b[0], b[1], r * xf.scale())


def evaluate(rig, pose, root_dy=0.0):
    ro = pose.get("root", {})
    root = Xf(ro.get("dx", 0), ro.get("dy", 0) + root_dy, ro.get("rot", 0), rig["root_pv"], ro.get("sx", 1), ro.get("sy", 1))
    world = Xf(0, root_dy)
    defs = {d["name"]: d for d in rig["parts"]}
    over, detach = pose.get("parts", {}), pose.get("detach", {})
    xfs = {}

    def xf_of(name):
        if name not in xfs:
            d = defs[name]
            if name in detach:
                o, parent = detach[name], world
            else:
                o = over.get(name, {})
                parent = world if d.get("world") else (xf_of(d["parent"]) if d.get("parent") else root)
            xfs[name] = Xf(o.get("dx", 0), o.get("dy", 0), o.get("rot", 0), d.get("pivot", (0.0, 0.0)),
                           o.get("sx", 1), o.get("sy", 1), parent)
        return xfs[name]

    for n in defs:
        xf_of(n)
    return xfs


def build(rig, pose, pal, root_dy=0.0, clip=True):
    xfs = evaluate(rig, pose, root_dy)
    show, hide = set(pose.get("show", [])), set(pose.get("hide", []))
    regions = []
    back = pose.get("back", [])
    parts = [d for d in rig["parts"] if d["name"] in back] + [d for d in rig["parts"] if d["name"] not in back]
    for d in parts:
        if not d.get("shapes") or (d.get("hidden") and d["name"] not in show) or d["name"] in hide:
            continue
        m = set()
        for s in d["shapes"]:
            m |= shape_mask(xfs[d["name"]], s)
        if clip:
            m = {p for p in m if p[1] <= GROUND}
        ramp = pal[d["ramp"]] if isinstance(d["ramp"], str) else d["ramp"]
        r = dict(name=d["name"], mask=m, ramp=ramp, base=d.get("base", 2))
        r.update(d.get("kw", {}))
        regions.append(r)
    return regions, xfs


def apply_ops(cv, name_at, xfs, ops):
    def ok(q, owners):
        return owners is None or name_at.get(q) in owners

    for op in ops:
        kind, part = op[0], op[1]
        xf = xfs[part]
        if kind == "pts":
            _, _, pts, color, owners = op
            for (x, y) in pts:
                X, Y = xf.p(x + 0.5, y + 0.5)
                q = (math.floor(X), math.floor(Y))
                if ok(q, owners):
                    cv.set(q[0], q[1], color)
        elif kind == "line":
            _, _, (x0, y0, x1, y1), color, owners = op
            a, b = xf.p(x0 + 0.5, y0 + 0.5), xf.p(x1 + 0.5, y1 + 0.5)
            for q in M.line(math.floor(a[0]), math.floor(a[1]), math.floor(b[0]), math.floor(b[1])):
                if ok(q, owners):
                    cv.set(q[0], q[1], color)
        else:                                                    # stamp: 기준점만 옮기고 무늬는 그대로
            _, _, (ax, ay), pattern, owners = op
            X, Y = xf.p(ax + 0.5, ay + 0.5)
            bx, by = math.floor(X), math.floor(Y)
            for (dx, dy, color) in pattern:
                q = (bx + dx, by + dy)
                if ok(q, owners):
                    cv.set(q[0], q[1], color)


def render(rig, pose, pal):
    if pose.get("ground"):                                       # 쓰러진 자세: 가장 낮은 점을 땅(95)에 맞춤
        regions, _ = build(rig, pose, pal, clip=False)
        skip = set(rig.get("noground", []))
        low = max(y for r in regions if r["name"] not in skip for (_, y) in r["mask"])
        regions, xfs = build(rig, pose, pal, root_dy=GROUND - low)
    else:
        regions, xfs = build(rig, pose, pal)
    colors, owner = shade_regions(W, H, regions)
    cv = Canvas(W, H)
    for (x, y), c in colors.items():
        cv.set(x, y, c)
    apply_ops(cv, {p: regions[i]["name"] for p, i in owner.items()}, xfs, rig["details"](pose, pal))
    outline_sprite(cv, {p: regions[i]["ramp"] for p, i in owner.items()}, OUTLINE)
    return cv


# ---------------------------------------------------------------- 표정 무늬 (기준점 = 눈 맨 위 가운데)
def cute_eye(state, side="near"):
    if state == "open":
        pts = [(0, 0)] + [(dx, dy) for dy in (1, 2) for dx in (-1, 0, 1)] + [(0, 3)]
        return [(dx, dy, EYE_DARK) for dx, dy in pts] + [(0, 1, WHITE)]
    if state == "squeeze":                                      # > <
        pts = [(-1, 1), (0, 2), (-1, 3)] if side == "near" else [(1, 1), (0, 2), (1, 3)]
        return [(dx, dy, EYE_DARK) for dx, dy in pts]
    if state == "x":
        return [(dx, dy, EYE_DARK) for dx, dy in [(-1, 1), (1, 1), (0, 2), (-1, 3), (1, 3)]]
    return []


def wings(l, r):
    return {"wing_l": {"rot": l}, "wing_r": {"rot": r}}


def merge(*ds):
    out = {}
    for d in ds:
        for k, v in d.items():
            out[k] = dict(out.get(k, {}), **v)
    return out


# ---------------------------------------------------------------- 슬라임
def slime_details(pose, pal):
    b = pal["body"]
    eyes = pose.get("eyes", "open")
    mouth = {"smile": [(-1, 0, b[0]), (0, 1, b[0]), (1, 1, b[0]), (2, 0, b[0])],
             "open": [(0, 0, EYE_DARK), (1, 0, EYE_DARK), (0, 1, EYE_DARK), (1, 1, EYE_DARK)],
             "flat": [(0, 0, b[0]), (1, 0, b[0]), (2, 0, b[0])], "none": []}[pose.get("mouth", "smile")]
    return [("pts", "body", [(42, 80), (43, 80), (41, 81), (40, 82), (40, 83)], b[4], {"body"}),
            ("pts", "body", [(42, 81)], WHITE, {"body"}),
            ("stamp", "body", (42, 85), cute_eye(eyes, "near"), {"body"}),
            ("stamp", "body", (49, 85), cute_eye(eyes, "far"), {"body"}),
            ("stamp", "body", (45, 90), mouth, {"body"}),
            ("pts", "body", [(39, 89), (40, 89), (51, 89), (52, 89)], BLUSH, {"body"})]


SLIME_RIG = dict(root_pv=(48, 96), details=slime_details, parts=[
    dict(name="drop1", world=True, hidden=True, shapes=[("ell", 0, 0, 1.7, 1.5)], ramp="body", base=3),
    dict(name="drop2", world=True, hidden=True, shapes=[("ell", 0, 0, 1.5, 1.3)], ramp="body", base=3),
    dict(name="drop3", world=True, hidden=True, shapes=[("ell", 0, 0, 1.3, 1.2)], ramp="body", base=3),
    dict(name="body", pivot=(48, 96), ramp="body",
         shapes=[("ell", 48, 88.5, 11.5, 11.0), ("poly", [(36.5, 88.5), (59.5, 88.5), (60.2, 96), (35.8, 96)]),
                 ("poly", [(46, 80.5), (49.5, 75.2), (51.5, 80.5)])])])


def drops(*xy):
    return {f"drop{i + 1}": {"dx": x, "dy": y} for i, (x, y) in enumerate(xy)}


SLIME_POSES = {
    "idle": [{}, {"root": {"sx": 1.08, "sy": 0.92}}, {"root": {"sx": 0.94, "sy": 1.08, "dy": -2}},
             {"root": {"sx": 1.03, "sy": 0.97}}],
    "attack": [{"root": {"sx": 1.14, "sy": 0.86, "dx": 2}, "mouth": "flat"},
               {"root": {"sx": 0.9, "sy": 1.1, "dx": -5, "dy": -4, "rot": 12}, "mouth": "open"},
               {"root": {"sx": 1.1, "sy": 0.92, "dx": -11, "rot": 6}, "eyes": "squeeze", "mouth": "open"},
               {"root": {"dx": -4, "sx": 1.02, "sy": 0.98}}],
    "hit": [{"root": {"dx": 3, "sx": 1.15, "sy": 0.85}, "eyes": "squeeze", "mouth": "open"},
            {"root": {"dx": 1, "sx": 1.05, "sy": 0.95}}],
    "death": [{"root": {"sx": 1.3, "sy": 0.72}, "eyes": "x", "mouth": "open"},
              {"root": {"sx": 1.55, "sy": 0.45}, "eyes": "x", "mouth": "flat", "show": ["drop1", "drop2"],
               "parts": drops((31, 84), (65, 82))},
              {"root": {"sx": 1.75, "sy": 0.28}, "eyes": "x", "mouth": "none", "show": ["drop1", "drop2", "drop3"],
               "parts": drops((26, 90), (70, 88), (60, 80))},
              {"root": {"sx": 1.6, "sy": 0.16}, "eyes": "none", "mouth": "none", "show": ["drop1", "drop2", "drop3"],
               "parts": drops((24, 94), (73, 94), (64, 93))}],
}


# ---------------------------------------------------------------- 박쥐
CY = M.BAT_CY


def bat_details(pose, pal):
    w = pal["wing"]
    mouth = pose.get("mouth", "closed")
    if mouth == "open":
        m = [(0, 0, WHITE), (1, 0, EYE_DARK), (2, 0, WHITE), (0, 1, EYE_DARK), (1, 1, EYE_DARK), (2, 1, EYE_DARK)]
    else:
        m = [(0, 0, EYE_DARK), (1, 0, EYE_DARK), (2, 0, EYE_DARK), (0, 1, WHITE), (2, 1, WHITE)]
    ops = [("line", "wing_l", (39, CY - 4, 25, CY - 10), w[1], {"wing_l"}),
           ("line", "wing_l", (39, CY - 2, 25, CY - 3), w[1], {"wing_l"}),
           ("line", "wing_l", (40, CY, 31, CY - 1), w[1], {"wing_l"}),
           ("line", "wing_r", (57, CY - 4, 71, CY - 10), w[1], {"wing_r"}),
           ("line", "wing_r", (57, CY - 2, 71, CY - 3), w[1], {"wing_r"}),
           ("line", "wing_r", (56, CY, 65, CY - 1), w[1], {"wing_r"}),
           ("pts", "ears", [(42, CY - 10), (42, CY - 9), (43, CY - 8), (53, CY - 10), (53, CY - 9), (52, CY - 8)],
            pal["inner"], {"ears"}),
           ("stamp", "body", (43, CY - 3), cute_eye(pose.get("eyes", "open"), "near"), {"body"}),
           ("stamp", "body", (50, CY - 3), cute_eye(pose.get("eyes", "open"), "far"), {"body"}),
           ("stamp", "body", (45, CY + 3), m, {"body", "belly"}),
           ("pts", "body", [(41, CY + 1), (52, CY + 1)], BLUSH, {"body"})]
    return ops


BAT_RIG = dict(root_pv=(48, CY), details=bat_details, parts=[
    dict(name="wing_r", parent="body", pivot=(55, CY - 2), ramp="wing",
         shapes=[("poly", [(55, CY - 2), (59, CY - 8), (65, CY - 11.5), (71, CY - 11), (76, CY - 7.5), (74.5, CY - 2),
                           (71, CY - 3.5), (68.5, CY + 1), (65, CY - 1.5), (62, CY + 3), (59, CY), (55, CY + 3)])]),
    dict(name="wing_l", parent="body", pivot=(41, CY - 2), ramp="wing",
         shapes=[("poly", [(41, CY - 2), (37, CY - 8), (31, CY - 11.5), (25, CY - 11), (20, CY - 7.5), (21.5, CY - 2),
                           (25, CY - 3.5), (27.5, CY + 1), (31, CY - 1.5), (34, CY + 3), (37, CY), (41, CY + 3)])]),
    dict(name="feet", parent="body", ramp="fur", base=1,
         shapes=[("seg", 45, CY + 7, 45, CY + 9.5, 0.9), ("seg", 51, CY + 7, 51, CY + 9.5, 0.9)]),
    dict(name="ears", parent="body", pivot=(48, CY - 6), ramp="fur",
         shapes=[("poly", [(40.5, CY - 5), (41.5, CY - 13.5), (46, CY - 7.5)]),
                 ("poly", [(50, CY - 7.5), (54.5, CY - 13.5), (55.5, CY - 5)])]),
    dict(name="body", pivot=(48, CY), ramp="fur", shapes=[("ell", 48, CY, 8.5, 8.0)]),
    dict(name="belly", parent="body", ramp="fur", base=3, shapes=[("ell", 47.5, CY + 3.5, 4.5, 3.5)])])

BAT_POSES = {
    "idle": [{"root": {"dy": 1}, "parts": wings(-32, 32)}, {}, {"root": {"dy": -2}, "parts": wings(28, -28)},
             {"root": {"dy": -1}}],
    "attack": [{"root": {"dx": 4, "dy": -4}, "parts": wings(-40, 40)},
               {"root": {"dx": -6, "dy": 2, "rot": 15}, "parts": wings(-20, 45)},
               {"root": {"dx": -14, "dy": 5, "rot": 10}, "parts": wings(20, -20), "mouth": "open"},
               {"root": {"dx": -5}, "parts": wings(-30, 30)}],
    "hit": [{"root": {"dx": 5, "dy": -3, "rot": -20}, "parts": wings(35, -35), "eyes": "squeeze", "mouth": "open"},
            {"root": {"dx": 2, "dy": -1, "rot": -8}}],
    "death": [{"root": {"rot": -25}, "parts": wings(40, -40), "eyes": "x", "mouth": "open"},
              {"root": {"dy": 14, "rot": -70}, "parts": wings(50, -10), "eyes": "x", "mouth": "open"},
              {"root": {"rot": 180}, "parts": wings(15, -15), "eyes": "x", "ground": True},
              {"root": {"rot": 180}, "parts": wings(4, -4), "eyes": "x", "ground": True}],
}


# ---------------------------------------------------------------- 고블린
def gob_eye(state):
    if state == "open":
        sclera = [(0, 0), (1, 0)] + [(dx, dy) for dy in (1, 2) for dx in (-1, 0, 1, 2)] + [(0, 3), (1, 3)]
        return ([(dx, dy, "eye") for dx, dy in sclera] + [(dx, dy, EYE_DARK) for dx, dy in [(-1, 1), (0, 1), (-1, 2), (0, 2)]]
                + [(0, 1, WHITE)])
    return cute_eye(state)


def goblin_details(pose, pal):
    s, c, wd = pal["skin"], pal["cloth"], pal["wood"]
    eyes = pose.get("eyes", "open")
    mouth = {"grin": [(-1, 0, s[0]), (0, 1, s[0]), (1, 1, WHITE), (2, 1, s[0]), (3, 1, s[0]), (4, 0, s[0])],
             "open": [(0, 0, EYE_DARK), (1, 0, EYE_DARK), (2, 0, EYE_DARK), (0, 1, EYE_DARK), (1, 1, s[0]),
                      (2, 1, EYE_DARK)]}[pose.get("mouth", "grin")]

    def eye(state, side):
        pat = gob_eye(state) if state == "open" else cute_eye(state, side)
        return [(dx, dy, pal["eye"] if col == "eye" else col) for dx, dy, col in pat]
    return [("stamp", "head", (42, 62), eye(eyes, "near"), {"head"}),
            ("stamp", "head", (49, 62), eye(eyes, "far"), {"head"}),
            ("pts", "head", [(41, 60), (42, 60), (43, 61), (49, 61), (50, 60), (51, 60)], s[0], {"head"}),
            ("stamp", "head", (42, 69), mouth, {"head"}),
            ("pts", "ear_n", [(31, 58), (33, 60), (35, 62)], s[1], {"ear_n"}),
            ("pts", "ear_f", [(64, 57), (62, 60)], s[1], {"ear_f"}),
            ("pts", "head", [(38, 67), (52, 67)], BLUSH, {"head"}),
            ("pts", "belt", [(48, 82), (49, 82), (48, 83), (49, 83)], wd[4], {"belt"}),
            ("pts", "tunic", [(44, 78), (45, 79), (53, 77), (54, 78)], c[1], {"tunic"}),
            ("pts", "club", [(27, 65), (29, 68), (26, 69), (32, 75)], wd[1], {"club"})]


GOB_RIG = dict(root_pv=(48, 95), details=goblin_details, parts=[
    dict(name="body", pivot=(48, 90)),
    dict(name="far_foot", pivot=(52.5, 93), ramp="cloth", base=1,
         shapes=[("poly", [(50, 91.5), (56, 91.5), (56.5, 96), (48.5, 96)])]),
    dict(name="far_leg", pivot=(53, 86), ramp="skin", shapes=[("seg", 53, 86, 53, 92, 2.2)]),
    dict(name="far_arm", parent="body", pivot=(55.5, 76), ramp="skin", shapes=[("seg", 55.5, 76, 59, 82.5, 2.0)]),
    dict(name="far_hand", parent="far_arm", ramp="skin", shapes=[("ell", 59.5, 84, 2.4, 2.4)]),
    dict(name="ear_f", parent="head", pivot=(59.5, 63), ramp="skin",
         shapes=[("poly", [(58.5, 61), (68.5, 53.5), (66.5, 60), (59.5, 65.5)])]),
    dict(name="near_leg", pivot=(44, 86), ramp="skin", shapes=[("seg", 44, 86, 44, 92, 2.3)]),
    dict(name="near_foot", pivot=(43, 93), ramp="cloth", base=1,
         shapes=[("poly", [(41, 91.5), (47, 91.5), (47.5, 96), (37.5, 96), (38, 93.5)])]),
    dict(name="tunic", parent="body", ramp="cloth",
         shapes=[("poly", [(41.5, 74), (56.5, 74), (58.5, 79), (59.5, 87), (57, 89.5), (54, 88), (51, 90),
                           (48, 88.5), (45, 90), (42, 88), (39.5, 88.5), (39.5, 80)])]),
    dict(name="belt", parent="body", ramp="wood", shapes=[("poly", [(40, 82), (58.8, 82), (58.8, 84), (40, 84)])]),
    dict(name="head", parent="body", pivot=(49, 73), ramp="skin", shapes=[("ell", 49, 64, 11.5, 10)]),
    dict(name="tuft", parent="head", ramp="skin", base=1, shapes=[("poly", [(46, 55.5), (48.5, 50.5), (51.5, 55)])]),
    dict(name="ear_n", parent="head", pivot=(38.5, 65), ramp="skin",
         shapes=[("poly", [(39.5, 63), (27, 56.5), (30.5, 61.5), (38.5, 68)])]),
    dict(name="nose", parent="head", ramp="skin", shapes=[("poly", [(40, 65.5), (35.5, 68.5), (40.5, 69.5)])]),
    dict(name="club", parent="near_arm", pivot=(37, 80.5), ramp="wood",
         shapes=[("seg", 36.5, 80.5, 30.5, 71, 1.6), ("ell", 28.5, 67.5, 4.2, 5.0)]),
    dict(name="near_arm", parent="body", pivot=(43.5, 76.5), ramp="skin", shapes=[("seg", 43.5, 76.5, 38.5, 80.5, 2.0)]),
    dict(name="near_hand", parent="near_arm", ramp="skin", shapes=[("ell", 37, 80.5, 2.6, 2.6)])])


def gob_swing(arm_deg, club_deg):
    """팔·몽둥이를 화면 기준 각도(위가 +, 0 = 오른쪽)로 두는 회전값. 컨셉의 팔 211.6°, 몽둥이 123.2°."""
    arm_rot = arm_deg - 211.6
    return {"near_arm": {"rot": arm_rot}, "club": {"rot": club_deg - 123.2 - arm_rot}}


GOB_POSES = {
    "idle": [{}, {"parts": {"body": {"dy": 1}, "near_leg": {"sy": 0.67}, "near_foot": {"dy": -2},
                            "ear_n": {"rot": -6}, "ear_f": {"rot": 6}}},
             {},
             {"parts": {"body": {"dy": 1}, "far_leg": {"sy": 0.67}, "far_foot": {"dy": -2},
                        "ear_n": {"rot": 4}, "ear_f": {"rot": -4}}}],
    "attack": [{"parts": merge(gob_swing(75, 95), {"body": {"rot": -6}, "ear_n": {"rot": -8}})},
               {"parts": gob_swing(150, 172), "mouth": "open"},
               {"parts": merge(gob_swing(213, 232), {"body": {"rot": 8, "dx": -2}, "ear_n": {"rot": 8}}),
                "mouth": "open"},
               {"parts": gob_swing(212, 150)}],
    "hit": [{"parts": {"body": {"dx": 3, "rot": -10}, "head": {"rot": -6}}, "eyes": "squeeze", "mouth": "open"},
            {"parts": {"body": {"dx": 1, "rot": -4}}}],
    "death": [{"parts": {"body": {"rot": -12}, "head": {"rot": -10}}, "eyes": "x", "mouth": "open"},
              {"root": {"rot": -45}, "eyes": "x", "mouth": "open"},
              {"root": {"rot": -86}, "eyes": "x", "mouth": "open", "ground": True},
              {"root": {"rot": -90}, "parts": {"near_arm": {"rot": 30}}, "eyes": "x", "mouth": "open", "ground": True}],
}


# ---------------------------------------------------------------- 해골
SK_HAND = (37.0, 78.5)
SK_U = (-0.42, -0.91)                                    # 컨셉의 칼 방향 (114.8°)


def _sk_sword():
    hx, hy = SK_HAND
    ux, uy = SK_U
    nx, ny = -uy, ux
    p0 = (hx + 2.5 * ux, hy + 2.5 * uy)
    tip = (hx + 20 * ux, hy + 20 * uy)
    return dict(
        grip=[("seg", hx - 2.5 * ux, hy - 2.5 * uy, p0[0], p0[1], 1.1)],
        blade=[("seg", p0[0] + 0.8 * ux, p0[1] + 0.8 * uy, tip[0], tip[1], 1.5),
               ("poly", [(tip[0] - 1.5 * nx, tip[1] - 1.5 * ny), (tip[0] + 1.5 * nx, tip[1] + 1.5 * ny),
                         (tip[0] + 3 * ux, tip[1] + 3 * uy)])],
        guard=[("seg", p0[0] - 3.2 * nx, p0[1] - 3.2 * ny, p0[0] + 3.2 * nx, p0[1] + 3.2 * ny, 1.1)])


SKS = _sk_sword()
SOCKET_N = [(x - 42, y - 57) for (x, y) in M.ell(42.5, 57.5, 3.0, 3.6)]
SOCKET_F = [(x - 51, y - 57) for (x, y) in M.ell(51.5, 57.5, 2.4, 3.2)]


def skeleton_details(pose, pal):
    b = pal["bone"]
    eyes = pose.get("eyes", "open")
    glow = {"open": [(0, 0, pal["glow_hi"]), (0, 1, pal["glow"])], "dim": [(0, 1, pal["glow"])], "off": []}[eyes]
    rust = [(round(SK_HAND[0] + t * SK_U[0] - 0.5), round(SK_HAND[1] + t * SK_U[1] - 0.5)) for t in (8, 12, 15)]
    return [("stamp", "skull", (42, 57), [(dx, dy, EYE_DARK) for dx, dy in SOCKET_N] + glow, {"skull"}),
            ("stamp", "skull", (51, 57), [(dx, dy, EYE_DARK) for dx, dy in SOCKET_F] + glow, {"skull"}),
            ("pts", "skull", [(46, 61), (47, 61), (46, 62)], EYE_DARK, {"skull", "jaw"}),
            ("pts", "jaw", [(x, 66) for x in range(43, 54, 2)], b[0], {"jaw"}),
            ("pts", "jaw", [(x, 67) for x in range(43, 54)], b[1], {"jaw"}),
            ("pts", "ribs", [(x, y) for y in (76, 79, 82) for x in range(42, 57) if x not in (48, 49)], b[0], {"ribs"}),
            ("pts", "ribs", [(48, y) for y in range(74, 84)], b[3], {"ribs"}),
            ("pts", "blade", rust, pal["blade"][1], {"blade"}),
            ("pts", "skull", [(40, 63), (52, 63)], b[1], {"skull"})]


SKEL_RIG = dict(root_pv=(48, 95), details=skeleton_details, noground=["grip", "blade", "guard"], parts=[
    dict(name="body", pivot=(49, 88)),
    dict(name="far_leg", pivot=(53, 87), ramp="bone", shapes=[("seg", 53, 87, 53.5, 93, 1.4)]),
    dict(name="far_foot", pivot=(53, 94), ramp="bone", base=1,
         shapes=[("poly", [(50.5, 92.5), (56, 92.5), (56, 96), (49.5, 96)])]),
    dict(name="far_upper", parent="ribs", pivot=(55.5, 75.5), ramp="bone", shapes=[("seg", 55.5, 75.5, 58.5, 81, 1.4)]),
    dict(name="far_fore", parent="far_upper", pivot=(58.5, 81), ramp="bone", shapes=[("seg", 58.5, 81, 59, 86, 1.3)]),
    dict(name="far_hand", parent="far_fore", ramp="bone", shapes=[("ell", 59, 87, 1.9, 1.9)]),
    dict(name="pelvis", parent="body", pivot=(49, 86), ramp="bone",
         shapes=[("poly", [(43, 84.5), (55, 84.5), (56, 88), (51, 89), (49, 87.5), (47, 89), (42, 88)])]),
    dict(name="near_leg", pivot=(45.5, 87.5), ramp="bone", shapes=[("seg", 45.5, 87.5, 45, 93, 1.5)]),
    dict(name="near_foot", pivot=(44, 94), ramp="bone", base=1,
         shapes=[("poly", [(41, 92.5), (47.5, 92.5), (47.5, 96), (39.5, 96)])]),
    dict(name="spine", parent="body", ramp="bone", shapes=[("seg", 49, 69, 49, 85, 1.2)]),
    dict(name="ribs", parent="body", pivot=(49, 84), ramp="bone",
         shapes=[("poly", [(42.5, 73.5), (55.5, 73.5), (56.5, 79), (54, 83.5), (44, 83.5), (41.5, 79)])]),
    dict(name="jaw", parent="skull", pivot=(48, 64), ramp="bone",
         shapes=[("poly", [(41.5, 63.5), (55, 63.5), (54, 69.5), (51, 71), (45, 71), (42.5, 69.5)])]),
    dict(name="skull", parent="ribs", pivot=(49, 68), ramp="bone", base=3, kw={"lo": 1},
         shapes=[("ell", 49, 57, 11.5, 10.5)]),
    dict(name="sword", parent="near_hand", pivot=SK_HAND),
    dict(name="grip", parent="sword", ramp="hilt", shapes=SKS["grip"]),
    dict(name="blade", parent="sword", ramp="blade", shapes=SKS["blade"], kw={"casts": False}),
    dict(name="guard", parent="sword", ramp="hilt", shapes=SKS["guard"]),
    dict(name="near_upper", parent="ribs", pivot=(43, 75.5), ramp="bone", shapes=[("seg", 43, 75.5, 39.5, 80.5, 1.4)]),
    dict(name="near_fore", parent="near_upper", pivot=(39.5, 80.5), ramp="bone",
         shapes=[("seg", 39.5, 80.5, 37.5, 79, 1.3)]),
    dict(name="near_hand", parent="near_fore", pivot=SK_HAND, ramp="bone", shapes=[("ell", 37, 78.5, 2.0, 2.0)])])


def sk_swing(upper_rot, fore_rot, sword_deg):
    """위팔·아래팔 회전과 칼의 화면 기준 각도. 컨셉의 칼은 114.8°."""
    return {"near_upper": {"rot": upper_rot}, "near_fore": {"rot": fore_rot},
            "sword": {"rot": sword_deg - 114.8 - upper_rot - fore_rot}}


SKEL_POSES = {
    "idle": [{}, {"parts": {"body": {"dy": 1}, "jaw": {"dy": 1}, "near_upper": {"rot": 3}}},
             {"parts": {"body": {"dy": 1}, "skull": {"dy": 1}}},
             {"parts": {"jaw": {"dy": 1}, "near_upper": {"rot": -2}}}],
    "attack": [{"parts": merge(sk_swing(-90, 60, 100), {"body": {"rot": -5}})},
               {"parts": sk_swing(-80, 0, 140), "eyes": "open"},
               {"parts": merge(sk_swing(10, 20, 215), {"body": {"rot": 8, "dx": -1}, "jaw": {"dy": 1}})},
               {"parts": sk_swing(0, 0, 130)}],
    "hit": [{"parts": {"skull": {"dx": 3, "dy": -2}, "jaw": {"dy": 1}, "body": {"dx": 2, "rot": -6}}, "eyes": "dim"},
            {"parts": {"skull": {"dx": 1}, "body": {"dx": 1}}}],
    "death": [{"parts": {"body": {"dy": 1}, "skull": {"dy": -4, "rot": 10}, "jaw": {"dy": 2}}, "eyes": "off"},
              {"parts": {"skull": {"dy": -10, "dx": 2, "rot": 25}, "jaw": {"dy": 2}, "ribs": {"dy": 4, "rot": -10},
                         "near_upper": {"rot": 40}, "far_upper": {"rot": -40}, "pelvis": {"dy": 2},
                         "near_leg": {"rot": -15}, "far_leg": {"rot": 15}},
               "detach": {"sword": {"dx": -3, "dy": 8, "rot": 40}}, "hide": ["spine"], "eyes": "off"},
              {"parts": {"skull": {"dy": 4, "dx": 4, "rot": 50}, "jaw": {"dy": 3}, "ribs": {"dy": 7, "rot": -12},
                         "pelvis": {"dy": 4, "rot": 8}, "near_upper": {"rot": 70}, "far_upper": {"rot": -60},
                         "near_leg": {"rot": -50}, "far_leg": {"rot": 50}},
               "detach": {"sword": {"dx": -3, "dy": 13, "rot": 55}}, "hide": ["spine"], "eyes": "off"},
              {"parts": {"skull": {"dy": 14, "dx": 3, "rot": 20}, "ribs": {"dy": 9, "rot": -15},
                         "pelvis": {"dy": 6, "rot": 10}, "near_upper": {"rot": 60}, "far_upper": {"rot": -60},
                         "near_leg": {"rot": -90, "dy": 6}, "far_leg": {"rot": 90, "dy": 6}},
               "detach": {"sword": {"dx": -2, "dy": 15, "rot": 65}, "jaw": {"dx": 14, "dy": 24, "rot": 10}},
               "hide": ["spine"], "eyes": "off"}],
}


# ---------------------------------------------------------------- 골렘
def golem_details(pose, pal):
    st = pal["stone"]
    eyes = pose.get("eyes", "open")
    ops = []
    for (x0, y0) in ((36, 46), (43, 46)):
        pat = [(dx, dy, EYE_DARK) for dx in range(4) for dy in range(4)]
        if eyes in ("open", "bright"):
            pat += [(1, 1, pal["glow"]), (2, 1, pal["glow"]), (1, 2, pal["glow"]), (2, 2, pal["glow"]),
                    (1, 1, pal["glow_hi"])]
            if eyes == "bright":
                pat += [(2, 1, pal["glow_hi"]), (1, 2, pal["glow_hi"])]
        elif eyes == "dim":
            pat += [(1, 2, pal["glow"]), (2, 2, pal["glow"])]
        ops.append(("stamp", "head", (x0, y0), pat, {"head"}))
    ops.append(("pts", "head", [(39, 52), (40, 52), (41, 52), (42, 52)], st[0], {"head"}))
    for part, seg_ in (("body", (60, 61, 63, 65)), ("body", (63, 65, 62, 68)), ("body", (40, 75, 43, 78)),
                       ("body", (56, 78, 59, 80)), ("near_arm", (30, 63, 33, 66)), ("far_arm", (68, 63, 66, 66))):
        ops.append(("line", part, seg_, st[0], {"body", "near_arm", "far_arm"}))
    ops.append(("pts", "core", [(50, 64), (49, 65), (50, 65)], pal["core"][4], {"core"}))
    ops.append(("pts", "near_fist", [(24, 77), (27, 75), (30, 76)], st[1], {"near_fist"}))
    return ops


GOLEM_RIG = dict(root_pv=(48, 95), details=golem_details, noground=["dust1", "dust2", "dust3"], parts=[
    dict(name="torso", pivot=(50, 84)),
    dict(name="far_leg", pivot=(57, 84), ramp="stone", base=1, shapes=[("poly", [(52, 83), (62, 83), (63, 96), (52, 96)])]),
    dict(name="near_leg", pivot=(42, 84), ramp="stone",
         shapes=[("poly", [(36.5, 83), (48, 83), (48.5, 96), (35.5, 96)])]),
    dict(name="far_arm", parent="torso", pivot=(66, 58), ramp="stone", base=1,
         shapes=[("poly", [(63, 57), (71, 58.5), (74, 72), (66, 74)])]),
    dict(name="far_fist", parent="far_arm", ramp="stone", base=1, shapes=[("ell", 72, 79.5, 6.0, 5.5)]),
    dict(name="body", parent="torso", ramp="stone",
         shapes=[("poly", [(30, 60), (36, 52), (50, 49), (64, 52), (70, 60), (71.5, 74), (66, 84), (34, 84),
                           (28.5, 74)])]),
    dict(name="moss_body", parent="torso", ramp="moss",
         shapes=[("poly", [(36, 52.5), (50, 49.5), (62, 52.5), (57, 56), (49, 54.5), (42, 56.5)])]),
    dict(name="core", parent="torso", ramp="core", base=3, shapes=[("poly", [(50, 63), (54.5, 68), (50, 73), (45.5, 68)])]),
    dict(name="head", parent="torso", pivot=(45, 56), ramp="stone",
         shapes=[("poly", [(32.5, 46), (36.5, 40), (46, 38), (54, 41), (56.5, 48), (53, 55.5), (38, 56.5),
                           (32.5, 52.5)])]),
    dict(name="moss_head", parent="head", ramp="moss",
         shapes=[("poly", [(37, 40.5), (46, 38.5), (53.5, 41.5), (48, 43), (41, 43.5)])]),
    dict(name="sprout", parent="head", pivot=(45.5, 38.5), ramp="moss", base=3,
         shapes=[("seg", 45.5, 33.5, 45.5, 38.5, 0.7), ("poly", [(45.5, 35.5), (41, 32), (43.5, 31)]),
                 ("poly", [(45.5, 34.5), (49.5, 30.5), (50.5, 32.5)])]),
    dict(name="near_arm", parent="torso", pivot=(31.5, 58), ramp="stone",
         shapes=[("poly", [(27, 57.5), (36, 57.5), (37, 71), (28, 73.5)])]),
    dict(name="near_fist", parent="near_arm", ramp="stone", shapes=[("ell", 27.5, 79.5, 7.0, 6.0)]),
    dict(name="dust1", world=True, hidden=True, ramp=DUST, base=3, shapes=[("ell", 0, 0, 3.0, 2.2)]),
    dict(name="dust2", world=True, hidden=True, ramp=DUST, base=3, shapes=[("ell", 0, 0, 2.4, 1.8)]),
    dict(name="dust3", world=True, hidden=True, ramp=DUST, base=3, shapes=[("ell", 0, 0, 1.8, 1.5)])])

GOLEM_POSES = {
    "idle": [{}, {"parts": {"torso": {"dy": 1}, "sprout": {"rot": 10}, "near_arm": {"rot": -2}, "far_arm": {"rot": 2}}},
             {"parts": {"torso": {"dy": 1}}, "eyes": "bright"},
             {"parts": {"sprout": {"rot": -10}, "near_arm": {"rot": -1}, "far_arm": {"rot": 1}}}],
    "attack": [{"parts": {"near_arm": {"rot": -150}, "torso": {"rot": -5}, "sprout": {"rot": -12}}, "eyes": "bright"},
               {"parts": {"near_arm": {"rot": -70}, "torso": {"rot": 2}}, "eyes": "bright"},
               {"parts": {"near_arm": {"rot": -28}, "torso": {"rot": 10, "dx": -3, "dy": 3}, "sprout": {"rot": 15}},
                "show": ["dust1", "dust2", "dust3"],
                "parts_world": True},
               {"parts": {"near_arm": {"rot": -8}, "torso": {"rot": 3}}}],
    "hit": [{"parts": {"torso": {"dx": 2, "rot": -6}, "sprout": {"rot": -15}}, "eyes": "off"},
            {"parts": {"torso": {"dx": 1}}, "eyes": "dim"}],
    "death": [{"parts": {"torso": {"rot": -4}}, "eyes": "off"},
              {"parts": {"head": {"dx": 3, "dy": 4, "rot": -15}, "near_arm": {"rot": 25}, "far_arm": {"rot": -25},
                         "torso": {"dy": 3}}, "eyes": "off"},
              {"parts": {"head": {"dx": 6, "dy": 16, "rot": -45}, "torso": {"dy": 9, "sy": 0.85},
                         "near_arm": {"rot": 60, "dy": 6}, "far_arm": {"rot": -60, "dy": 6},
                         "near_leg": {"rot": 15}, "far_leg": {"rot": -15}}, "eyes": "off"},
              {"parts": {"head": {"dy": 26, "dx": 2, "rot": -10}, "torso": {"dy": 16, "sy": 0.6},
                         "near_arm": {"rot": 90, "dy": 14}, "far_arm": {"rot": -90, "dy": 14},
                         "near_leg": {"rot": 30}, "far_leg": {"rot": -30}, "sprout": {"rot": 10}}, "eyes": "off"}],
}
GOLEM_POSES["attack"][2]["parts"].update({"dust1": {"dx": 12, "dy": 92}, "dust2": {"dx": 22, "dy": 93},
                                          "dust3": {"dx": 6, "dy": 93}})

SPECIES = [
    ("slime", "슬라임", SLIME_RIG, SLIME_POSES, M.SLIME, M.SLIME_ALT),
    ("bat", "박쥐", BAT_RIG, BAT_POSES, M.BAT, M.BAT_ALT),
    ("goblin", "고블린", GOB_RIG, GOB_POSES, M.GOB, M.GOB_ALT),
    ("skeleton", "해골", SKEL_RIG, SKEL_POSES, M.SKEL, M.SKEL_ALT),
    ("golem", "골렘", GOLEM_RIG, GOLEM_POSES, M.GOLEM, M.GOLEM_ALT),
]


# ---------------------------------------------------------------- 출력
SKY, GRASS, DIRT = (206, 228, 246), (95, 168, 77), (128, 92, 62)


def stage(frame, box, scale, ground=True):
    x0, y0, x1, y1 = box
    cw, ch = x1 - x0 + 1, y1 - y0 + 1 + (3 if ground else 0)
    out = Canvas(cw * scale, ch * scale, SKY + (255,))
    if ground:
        gy = (GROUND + 1 - y0) * scale
        out.rect(0, gy, out.w - 1, out.h - 1, DIRT)
        out.rect(0, gy, out.w - 1, gy + scale - 1, GRASS)
    crop = Canvas(cw, ch)
    for y in range(ch):
        for x in range(cw):
            if 0 <= x0 + x < W and 0 <= y0 + y < H:
                crop.px[y * cw + x] = frame.get(x0 + x, y0 + y)
    out.blit(crop, 0, 0, scale)
    return out


def bbox(frames):
    xs, ys = [], []
    for f in frames:
        for y in range(H):
            for x in range(W):
                if f.get(x, y)[3]:
                    xs.append(x)
                    ys.append(y)
    return min(xs), min(ys), max(xs), max(ys)


def main(only=None):
    os.makedirs(ART, exist_ok=True)
    rendered, meta = [], {"cell": [W, H], "pivot_px": list(PIVOT), "pivot_unity": [0.5, 0.0], "ppu": 32,
                          "note": "종마다 시트 하나. 줄 = 동작(대기·이동, 공격, 피격, 사망), 왼쪽부터 프레임. 왼쪽을 봄. "
                                  "공격 판정은 hit_frame(0부터)", "animations": [], "species": []}
    for row, (name, ko, loop, durs) in enumerate(ANIM_ORDER):
        a = {"name": name, "label": ko, "row": row, "frames": len(durs), "durations_ms": durs, "loop": loop}
        if name == "attack":
            a["hit_frame"] = HIT_FRAME
        meta["animations"].append(a)
    for key, ko, rig, poses, pal, pal_alt in SPECIES:
        if only and key not in only:
            continue
        frames = {n: [render(rig, p, pal) for p in poses[n]] for n, *_ in ANIM_ORDER}
        for suffix, pl in (("", pal), ("_alt", pal_alt)):
            sheet = Canvas(4 * W, len(ANIM_ORDER) * H)
            for row, (n, *_) in enumerate(ANIM_ORDER):
                fs = frames[n] if not suffix else [render(rig, p, pl) for p in poses[n]]
                for i, fr in enumerate(fs):
                    sheet.blit(fr, i * W, row * H)
            sheet.save(os.path.join(ART, f"{key}{suffix}_anim_sheet.png"))
        allf = [f for n, *_ in ANIM_ORDER for f in frames[n]]
        box = bbox(allf)
        print(f"{ko}: 전체 범위 x {box[0]}-{box[2]}, y {box[1]}-{box[3]}")
        rendered.append((key, ko, frames, box))
        meta["species"].append({"name": key, "label": ko, "sheet": f"{key}_anim_sheet.png",
                                "sheet_alt": f"{key}_alt_anim_sheet.png"})
    with open(os.path.join(ART, "monsters_anim.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    write_review(rendered)
    write_preview(rendered)


def write_review(rendered):
    sc = 2
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 1600" width="1600" height="1600" '
           'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">',
           '<rect width="1600" height="1600" fill="#f4f5f8"/>',
           '<text x="24" y="40" font-size="26" font-weight="700" fill="#1e2033">몬스터 애니메이션 v1 · 5종 × 14프레임 · 2배</text>',
           '<text x="24" y="68" font-size="15" fill="#454860">줄마다 대기·이동 4 | 공격 4 (3번째 = 타격) · 피격 2 | 사망 4 · '
           '종마다 그림 있는 부분만 잘라 보여 줌 · 움직임은 monsters_anim_v1_preview.png</text>']
    y = 84
    for key, ko, frames, box in rendered:
        cw = (box[2] - box[0] + 3) * sc
        ch = (box[3] - box[1] + 2 + 3) * sc
        svg.append(f'<text x="24" y="{y + 18}" font-size="18" font-weight="700" fill="#1e2033">{ko}</text>')
        y += 24
        lines = [[("idle", i) for i in range(4)] + [("attack", i) for i in range(4)],
                 [("hit", i) for i in range(2)] + [("death", i) for i in range(4)]]
        for ln in lines:
            x = 24
            for k, (n, i) in enumerate(ln):
                if k and ln[k - 1][0] != n:
                    x += 14
                img = stage(frames[n][i], (box[0] - 1, box[1] - 1, box[2] + 1, GROUND), sc)
                svg.append(f'<image x="{x}" y="{y}" width="{img.w}" height="{img.h}" '
                           f'href="data:image/png;base64,{img.b64()}"/>')
                tag = "타격" if (n == "attack" and i == HIT_FRAME) else ""
                if i == 0 or tag:
                    label = {"idle": "대기·이동", "attack": "공격", "hit": "피격", "death": "사망"}[n] if i == 0 else tag
                    svg.append(f'<text x="{x + 4}" y="{y + 14}" font-size="12" font-weight="700" fill="#1e2033">'
                               f'{label}{" · " + tag if i == 0 and tag else ""}</text>')
                x += img.w + 6
            y += ch + 8
        y += 6
    svg.append("</svg>")
    with open(os.path.join(DOCS_IMG, "monsters_anim_v1.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("검토 시트 세로", y, "/ 1600")


def write_preview(rendered):
    """모든 종이 같은 순서로: 대기 2번 → 공격 → 대기 → 피격 → 대기 → 사망(멈춤) → 처음부터."""
    sc = 2
    seq = ([("idle", i % 4, 150) for i in range(8)] + [("attack", i, d) for i, d in enumerate([110, 80, 120, 150])]
           + [("idle", i, 150) for i in range(4)] + [("hit", 0, 100), ("hit", 1, 150)]
           + [("idle", i, 150) for i in range(4)] + [("death", i, d) for i, d in enumerate([110, 110, 130, 1400])])
    gap = 8
    width = len(rendered) * (W * sc) + (len(rendered) - 1) * gap
    cells = {}
    frames_out, delays = [], []
    for n, i, d in seq:
        cv = Canvas(width, (H + 3) * sc, (244, 245, 248, 255))
        for j, (key, ko, frames, box) in enumerate(rendered):
            if (key, n, i) not in cells:
                cells[(key, n, i)] = stage(frames[n][i], (0, 0, W - 1, GROUND), sc)
            cv.blit(cells[(key, n, i)], j * (W * sc + gap), 0)
        frames_out.append(cv)
        delays.append(d)
    data = apng_bytes(frames_out, delays)
    with open(os.path.join(DOCS_IMG, "monsters_anim_v1_preview.png"), "wb") as f:
        f.write(data)
    print("미리보기", len(frames_out), "프레임,", len(data) // 1024, "KB,", sum(delays), "ms")


if __name__ == "__main__":
    main(sys.argv[1:] or None)
