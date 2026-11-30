"""부위로 나눈 그림(리그)을 자세마다 다시 찍는 공용 도구 — 몬스터·보스 그림이 함께 쓴다.

리그 = 부위 목록 (그리는 순서 = 목록 순서). 부위마다 도형(다각형·타원·굵은 선)과 재질 명암 단계, 회전·크기 기준점,
부모 부위를 둔다. 자세(pose)는 부위마다 옮기기·회전·늘이기 값을 준다. 완성된 그림을 돌리거나 늘리지 않고,
옮긴 "도형"을 새로 찍은 뒤 명암·디테일·외곽선을 칠한다 (03_art_guide §3).
"""
import math

from pixellib import (Canvas, mask_ellipse, mask_polygon, mask_segment,
                      outline_sprite, shade_regions)


class Stage:
    """그림 칸 크기와 땅 높이 (발밑 줄)."""

    def __init__(self, w, h, ground):
        self.w, self.h, self.ground = w, h, ground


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

    def with_parent(self, parent):
        return Xf(self.dx, self.dy, self.rot, self.pv, self.sx, self.sy, parent)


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


def shape_mask(st, xf, s):
    kind = s[0]
    if kind == "poly":
        return mask_polygon(st.w, st.h, [xf.p(x, y) for x, y in s[1]])
    if kind == "ell":
        _, cx, cy, rx, ry = s
        if xf.plain():
            x, y = xf.p(cx, cy)
            return mask_ellipse(st.w, st.h, x, y, rx, ry)
        n = 32
        return mask_polygon(st.w, st.h, [xf.p(cx + rx * math.cos(2 * math.pi * k / n),
                                              cy + ry * math.sin(2 * math.pi * k / n)) for k in range(n)])
    _, x0, y0, x1, y1, r = s
    a, b = xf.p(x0, y0), xf.p(x1, y1)
    return mask_segment(st.w, st.h, a[0], a[1], b[0], b[1], r * xf.scale())


def evaluate(rig, pose, shift=0.0, base=None):
    """부위마다 변환을 만든다. base: 리그 전체를 옮기고 키우는 변환 (보스처럼 큰 칸에 다시 그릴 때).
    shift: 쓰러진 자세를 땅에 맞추는 세로 이동. 리그에 ground_world=False면 떨어져 나간 부위(detach)·world 부위는
    이 이동을 받지 않는다 (떨어진 왕관처럼 정해 둔 자리에 그대로 두기 위해)."""
    ro = pose.get("root", {})
    wshift = shift if rig.get("ground_world", True) else 0.0
    if base is None:
        root = Xf(ro.get("dx", 0), ro.get("dy", 0) + shift, ro.get("rot", 0), rig["root_pv"], ro.get("sx", 1),
                  ro.get("sy", 1))
        world = Xf(0, wshift)
    else:
        world = base.with_parent(Xf(0, wshift))
        root = Xf(ro.get("dx", 0), ro.get("dy", 0), ro.get("rot", 0), rig["root_pv"], ro.get("sx", 1),
                  ro.get("sy", 1), base.with_parent(Xf(0, shift)))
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


def build(st, rig, pose, pal, shift=0.0, clip=True, base=None):
    xfs = evaluate(rig, pose, shift, base)
    show, hide = set(pose.get("show", [])), set(pose.get("hide", []))
    regions = []
    back = pose.get("back", [])
    parts = [d for d in rig["parts"] if d["name"] in back] + [d for d in rig["parts"] if d["name"] not in back]
    for d in parts:
        if not d.get("shapes") or (d.get("hidden") and d["name"] not in show) or d["name"] in hide:
            continue
        m = set()
        for s in d["shapes"]:
            m |= shape_mask(st, xfs[d["name"]], s)
        if clip:
            m = {p for p in m if p[1] <= st.ground}
        ramp = pal[d["ramp"]] if isinstance(d["ramp"], str) else d["ramp"]
        r = dict(name=d["name"], mask=m, ramp=ramp, base=d.get("base", 2))
        r.update(d.get("kw", {}))
        regions.append(r)
    return regions, xfs


def apply_ops(cv, name_at, xfs, ops):
    """디테일: pts(점마다 옮김) · line(끝점만 옮겨 선) · stamp(기준점만 옮기고 무늬는 그대로). 가려진 곳은 칠하지 않음."""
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
            for q in line(math.floor(a[0]), math.floor(a[1]), math.floor(b[0]), math.floor(b[1])):
                if ok(q, owners):
                    cv.set(q[0], q[1], color)
        else:
            _, _, (ax, ay), pattern, owners = op
            X, Y = xf.p(ax + 0.5, ay + 0.5)
            bx, by = math.floor(X), math.floor(Y)
            for (dx, dy, color) in pattern:
                q = (bx + dx, by + dy)
                if ok(q, owners):
                    cv.set(q[0], q[1], color)


def render(st, rig, pose, pal, outline, base=None):
    if pose.get("ground"):                                       # 쓰러진 자세: 가장 낮은 점을 땅에 맞춤
        regions, _ = build(st, rig, pose, pal, clip=False, base=base)
        skip = set(rig.get("noground", []))
        low = max(y for r in regions if r["name"] not in skip for (_, y) in r["mask"])
        regions, xfs = build(st, rig, pose, pal, shift=st.ground - low, base=base)
    else:
        regions, xfs = build(st, rig, pose, pal, base=base)
    colors, owner = shade_regions(st.w, st.h, regions)
    cv = Canvas(st.w, st.h)
    for (x, y), c in colors.items():
        cv.set(x, y, c)
    apply_ops(cv, {p: regions[i]["name"] for p, i in owner.items()}, xfs, rig["details"](pose, pal))
    outline_sprite(cv, {p: regions[i]["ramp"] for p, i in owner.items()}, outline)
    return cv
