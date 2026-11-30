#!/usr/bin/env python3
"""챕터 보스 애니메이션 v1 — 5종 × 14프레임 (대기·이동 4, 공격 4, 피격 2, 사망 4) = 70프레임 (D70).

실행 (프로젝트 루트에서):  python3 -I Tools/pixel/boss_anim.py
출력
- Art/bosses/<이름>_anim_sheet.png, <이름>_alt_anim_sheet.png
    칸 160×160, 줄마다 동작 하나 (대기·이동 / 공격 / 피격 / 사망), 투명 배경, 발밑 중앙 = (80, 159), 왼쪽을 봄
- Art/bosses/bosses_anim.json         동작별 프레임 수·시간(ms)·공격 판정 프레임·피벗·쓰는 챕터
- Docs/images/bosses_anim_v1.svg      검토 시트 (1배, 종마다 두 줄). PNG는 qlmanage로 변환
- Docs/images/bosses_anim_v1_preview.png  움직이는 미리보기 (APNG, 2배, 왼쪽부터 슬라임 왕·박쥐 군주·고블린 족장·해골 왕·고대 골렘)

움직임은 일반 몬스터 애니메이션(monster_anim.py)의 자세를 그대로 쓰고(보스 리그는 같은 부위를 키운 것),
보스만의 것을 더한다: 표정(큰 눈에 맞는 > < · X 눈), 사망 때 떨어지는 왕관, 무너지는 망토.
"""
import copy
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bosses_v1 as B  # noqa: E402
import monster_anim as MA  # noqa: E402
from hero_anim import apng_bytes  # noqa: E402
from pixellib import Canvas  # noqa: E402
from rig import line, render  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "bosses")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
STAGE = B.STAGE
EYE_DARK = B.EYE_DARK
CY = B.CY


def thick(*segs, w=2):
    """보스 크기에 맞는 굵은 선 무늬 (기준점 기준 좌표)."""
    out = set()
    for (x0, y0, x1, y1) in segs:
        for (x, y) in line(x0, y0, x1, y1):
            for dx in range(w):
                out.add((x + dx, y))
    return sorted(out)


SQUEEZE = {"near": thick((-2, -3, 1, 0), (1, 0, -2, 3)), "far": thick((2, -3, -1, 0), (-1, 0, 2, 3))}
X_EYE = thick((-2, -2, 2, 2), (-2, 2, 2, -2), w=1) + [(x + 1, y) for (x, y) in thick((-2, -2, 2, 2), w=1)]
FLAT_MOUTH = [(dx, 0) for dx in range(-3, 4)]

# 보스마다 표정 부위: 눈(숨길 부위, 눈 가운데 좌표·면), 입
EXPR = {
    "king_slime": dict(face="body", owners={"body"}, eyes=["eye_n", "eye_f", "eye_n_hi", "eye_f_hi"],
                       eye_at=[(42.5, 86.8, "near"), (49.5, 86.8, "far")], mouth=["mouth", "tongue"],
                       mouth_at=(46, 90.9)),
    "bat_lord": dict(face="body", owners={"body", "belly"}, eyes=["eye_n", "eye_f", "eye_n_hi", "eye_f_hi"],
                     eye_at=[(44.2, CY - 2, "near"), (50.6, CY - 2, "far")], open_mouth=True),
    "goblin_chief": dict(face="head", owners={"head"},
                         eyes=["eye_n_w", "eye_f_w", "eye_n_p", "eye_f_p", "eye_hi"],
                         eye_at=[(42.6, 64.4, "near"), (49.6, 64.4, "far")]),
    "skeleton_king": dict(glow=["glow", "glow_hi"]),
    "golem_titan": dict(glow=["glow", "glow_hi"]),
}

# 보스만의 사망 연출 (프레임 번호 → 자세에 더할 값)
DEATH_EXTRA = {
    "king_slime": {1: {"detach": {"crown": {"dx": 8, "dy": -10, "rot": -25}}},
                   2: {"detach": {"crown": {"dx": 14, "dy": 2, "rot": -70}}},
                   3: {"detach": {"crown": {"dx": 14, "dy": 13, "rot": -95}}}},
    "bat_lord": {1: {"detach": {"crown": {"dx": 16, "dy": 6, "rot": -60}}},
                 2: {"detach": {"crown": {"dx": 35, "dy": 36.5, "rot": -95}}},
                 3: {"detach": {"crown": {"dx": 35, "dy": 36.5, "rot": -95}}}},
    "skeleton_king": {1: {"parts": {"cape": {"dy": 2, "sy": 0.85}}},
                      2: {"parts": {"cape": {"dy": 4, "sy": 0.55}}},
                      3: {"parts": {"cape": {"dy": 2, "sy": 0.28}}}},
}


def adapt(key, anim, i, pose):
    """일반 몬스터 자세 → 보스 자세 (표정 부위 바꾸기 + 보스만의 연출)."""
    p = copy.deepcopy(pose)
    ex = EXPR[key]
    hide, show = list(p.get("hide", [])), list(p.get("show", []))
    eyes, mouth = p.get("eyes", "open"), p.get("mouth")
    if "eyes" in ex and eyes in ("squeeze", "x", "none"):
        hide += ex["eyes"]
        p["expr_eyes"] = eyes
    if "glow" in ex:
        if eyes == "off":
            hide += ex["glow"]
        elif eyes == "dim":
            hide.append(ex["glow"][1])
    if "mouth" in ex and mouth in ("flat", "none"):
        hide += ex["mouth"]
        p["expr_mouth"] = mouth
    if ex.get("open_mouth") and mouth == "open":
        hide.append("mouth")
        show.append("mouth_open")
    if anim == "death" and i in DEATH_EXTRA.get(key, {}):
        extra = DEATH_EXTRA[key][i]
        for k2, v in extra.items():
            d = dict(p.get(k2, {}))
            for name, vals in v.items():
                d[name] = dict(d.get(name, {}), **vals)
            p[k2] = d
    p["hide"], p["show"] = hide, show
    return p


def boss_rig(key, rig):
    """보스 리그에 표정 무늬를 더하고, 떨어진 왕관은 바닥 맞춤에서 뺀다."""
    base_details = rig["details"]
    ex = EXPR[key]

    def details(pose, pal):
        ops = list(base_details(pose, pal))
        e = pose.get("expr_eyes")
        if e in ("squeeze", "x"):
            for (cx, cy, side) in ex["eye_at"]:
                pat = SQUEEZE[side] if e == "squeeze" else X_EYE
                ops.append(("stamp", ex["face"], (cx - 0.5, cy - 0.5), [(dx, dy, EYE_DARK) for dx, dy in pat],
                            ex["owners"]))
        if pose.get("expr_mouth") == "flat":
            mx, my = ex["mouth_at"]
            ops.append(("stamp", ex["face"], (mx - 0.5, my - 0.5), [(dx, dy, EYE_DARK) for dx, dy in FLAT_MOUTH],
                        ex["owners"]))
        return ops

    out = dict(rig)
    out["details"] = details
    out["noground"] = list(rig.get("noground", [])) + ["crown", "crown_gem", "gem_c", "gem_l", "gem_r"]
    out["ground_world"] = False                                  # 떨어진 왕관은 정해 둔 자리에
    return out


SPECIES_POSES = {"king_slime": MA.SLIME_POSES, "bat_lord": MA.BAT_POSES, "goblin_chief": MA.GOB_POSES,
                 "skeleton_king": MA.SKEL_POSES, "golem_titan": MA.GOLEM_POSES}
CHAPTERS = {"king_slime": [1, 2], "bat_lord": [3, 4], "goblin_chief": [5, 6], "skeleton_king": [7, 8],
            "golem_titan": [9, 10]}


def frames_of(key, rig, k, dy, pal):
    r = boss_rig(key, rig)
    out = {}
    for n, *_ in MA.ANIM_ORDER:
        out[n] = [render(STAGE, r, adapt(key, n, i, p), B.resolve(pal), B.OUTLINE, base=B.place(k, dy))
                  for i, p in enumerate(SPECIES_POSES[key][n])]
    return out


def bbox(frames):
    xs, ys = [], []
    for f in frames:
        for y in range(f.h):
            for x in range(f.w):
                if f.get(x, y)[3]:
                    xs.append(x)
                    ys.append(y)
    return min(xs), min(ys), max(xs), max(ys)


def stage(frame, box, scale):
    x0, y0, x1, y1 = box
    cw, ch = x1 - x0 + 1, y1 - y0 + 1 + 3
    out = Canvas(cw * scale, ch * scale, B.SKY + (255,))
    gy = (STAGE.ground + 1 - y0) * scale
    out.rect(0, gy, out.w - 1, out.h - 1, B.DIRT)
    out.rect(0, gy, out.w - 1, gy + scale - 1, B.GRASS)
    crop = Canvas(cw, ch)
    for y in range(ch):
        for x in range(cw):
            if 0 <= x0 + x < frame.w and 0 <= y0 + y < frame.h:
                crop.px[y * cw + x] = frame.get(x0 + x, y0 + y)
    out.blit(crop, 0, 0, scale)
    return out


def main():
    os.makedirs(ART, exist_ok=True)
    meta = {"cell": [STAGE.w, STAGE.h], "pivot_px": [80, 159], "pivot_unity": [0.5, 0.0], "ppu": 32,
            "note": "보스마다 시트 하나. 줄 = 동작(대기·이동, 공격, 피격, 사망), 왼쪽부터 프레임. 왼쪽을 봄. "
                    "공격 판정은 hit_frame(0부터). 시간은 일반 몬스터와 같음 (📝)",
            "animations": [], "bosses": []}
    for row, (name, ko, loop, durs) in enumerate(MA.ANIM_ORDER):
        a = {"name": name, "label": ko, "row": row, "frames": len(durs), "durations_ms": durs, "loop": loop}
        if name == "attack":
            a["hit_frame"] = MA.HIT_FRAME
        meta["animations"].append(a)
    rendered = []
    for key, ko, rig, k, dy, pal, pal_alt in B.BOSSES:
        frames = frames_of(key, rig, k, dy, pal)
        alt = frames_of(key, rig, k, dy, pal_alt)
        for suffix, fs in (("", frames), ("_alt", alt)):
            sheet = Canvas(4 * STAGE.w, len(MA.ANIM_ORDER) * STAGE.h)
            for row, (n, *_) in enumerate(MA.ANIM_ORDER):
                for i, fr in enumerate(fs[n]):
                    sheet.blit(fr, i * STAGE.w, row * STAGE.h)
            sheet.save(os.path.join(ART, f"{key}{suffix}_anim_sheet.png"))
        box = bbox([f for n, *_ in MA.ANIM_ORDER for f in frames[n]])
        print(f"{ko}: 전체 범위 x {box[0]}-{box[2]}, y {box[1]}-{box[3]}")
        rendered.append((key, ko, frames, box))
        meta["bosses"].append({"name": key, "label": ko, "sheet": f"{key}_anim_sheet.png",
                               "sheet_alt": f"{key}_alt_anim_sheet.png", "chapters": CHAPTERS[key]})
    with open(os.path.join(ART, "bosses_anim.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    write_review(rendered)
    write_preview(rendered)


def write_review(rendered):
    sc = 1
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 1600" width="1600" height="1600" '
           'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">',
           '<rect width="1600" height="1600" fill="#f4f5f8"/>',
           '<text x="24" y="40" font-size="26" font-weight="700" fill="#1e2033">보스 애니메이션 v1 · 5종 × 14프레임 · 실제 크기(1배)</text>',
           '<text x="24" y="68" font-size="15" fill="#454860">종마다 위 줄 = 대기·이동 4 | 공격 4 (3번째 = 타격), 아래 줄 = 피격 2 | 사망 4 · '
           '움직임은 bosses_anim_v1_preview.png (2배)</text>']
    y = 86
    for key, ko, frames, box in rendered:
        b = (box[0] - 2, box[1] - 2, box[2] + 2, STAGE.ground)
        svg.append(f'<text x="24" y="{y + 18}" font-size="18" font-weight="700" fill="#1e2033">{ko}</text>')
        y += 26
        lines = [[("idle", i) for i in range(4)] + [("attack", i) for i in range(4)],
                 [("hit", i) for i in range(2)] + [("death", i) for i in range(4)]]
        for ln in lines:
            x = 24
            hmax = 0
            for kk, (n, i) in enumerate(ln):
                if kk and ln[kk - 1][0] != n:
                    x += 16
                img = stage(frames[n][i], b, sc)
                svg.append(f'<image x="{x}" y="{y}" width="{img.w}" height="{img.h}" '
                           f'href="data:image/png;base64,{img.b64()}"/>')
                tag = "타격" if (n == "attack" and i == MA.HIT_FRAME) else ""
                if i == 0 or tag:
                    label = {"idle": "대기·이동", "attack": "공격", "hit": "피격", "death": "사망"}[n] if i == 0 else tag
                    svg.append(f'<text x="{x + 4}" y="{y + 13}" font-size="11" font-weight="700" fill="#1e2033">'
                               f'{label}</text>')
                x += img.w + 6
                hmax = max(hmax, img.h)
            y += hmax + 6
        y += 8
    svg.append("</svg>")
    with open(os.path.join(DOCS_IMG, "bosses_anim_v1.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("검토 시트 세로", y, "/ 1600")


def write_preview(rendered):
    sc = 2
    seq = ([("idle", i % 4, 150) for i in range(8)] + [("attack", i, d) for i, d in enumerate([110, 80, 120, 150])]
           + [("idle", i, 150) for i in range(4)] + [("hit", 0, 100), ("hit", 1, 150)]
           + [("idle", i, 150) for i in range(4)] + [("death", i, d) for i, d in enumerate([110, 110, 130, 1400])])
    gap = 8
    width = len(rendered) * (STAGE.w * sc) + (len(rendered) - 1) * gap
    cells, out, delays = {}, [], []
    for n, i, d in seq:
        cv = Canvas(width, (STAGE.h + 3) * sc, (244, 245, 248, 255))
        for j, (key, ko, frames, box) in enumerate(rendered):
            if (key, n, i) not in cells:
                cells[(key, n, i)] = stage(frames[n][i], (0, 0, STAGE.w - 1, STAGE.ground), sc)
            cv.blit(cells[(key, n, i)], j * (STAGE.w * sc + gap), 0)
        out.append(cv)
        delays.append(d)
    data = apng_bytes(out, delays)
    with open(os.path.join(DOCS_IMG, "bosses_anim_v1_preview.png"), "wb") as f:
        f.write(data)
    print("미리보기", len(out), "프레임,", len(data) // 1024, "KB,", sum(delays), "ms")


if __name__ == "__main__":
    main()
