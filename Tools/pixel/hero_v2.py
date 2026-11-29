#!/usr/bin/env python3
"""용사 컨셉 v2 — 몸 46x74, 프레임 128x128 (D25·D57).

실행 (프로젝트 루트에서):  python3 Tools/pixel/hero_v2.py
출력
- Art/concept/hero_v2_frame128.png   실제 크기 스프라이트 (128x128, 투명 배경, 발밑 중앙 = (64, 127))
- Docs/images/hero_concept_v2.svg    설명을 넣은 비교 그림 (PNG 변환은 qlmanage)

v1(32x48)의 디자인(빨간 머리띠·스카프, 은색 갑옷, 파란 튜닉, 금색 장식, 장검)을 이어받아
46x74 픽셀로 새로 찍었다 (늘리지 않음). 참고 이미지(셔터스톡)는 따라 그리지 않았다.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pixellib import (Canvas, mask_ellipse, mask_polygon, mask_segment,  # noqa: E402
                      outline_sprite, shade_regions)

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "concept")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")
W = H = 128
BODY = (41, 54, 86, 127)          # 몸 46x74 상자 (x0, y0, x1, y1)

# ---------------------------------------------------------------- 재질별 명암 단계 (0 어두움 → 4 밝음)
OUTLINE = (24, 16, 32)
SKIN = [(110, 56, 62), (176, 98, 84), (226, 148, 116), (250, 190, 150), (255, 222, 186)]
HAIR = [(46, 26, 30), (84, 46, 40), (126, 72, 48), (170, 108, 62), (212, 152, 90)]
RED = [(66, 16, 40), (118, 26, 50), (176, 42, 56), (220, 76, 64), (246, 128, 96)]
STEEL = [(38, 42, 68), (74, 84, 118), (122, 136, 168), (176, 190, 214), (232, 240, 250)]
GOLD = [(92, 50, 26), (156, 96, 32), (212, 150, 46), (246, 204, 94), (255, 240, 172)]
BLUE = [(22, 28, 66), (38, 56, 116), (56, 88, 166), (86, 130, 206), (140, 178, 232)]
LEATHER = [(42, 24, 24), (76, 44, 34), (112, 68, 46), (148, 98, 62), (184, 136, 90)]
PANTS = [(24, 22, 40), (42, 40, 66), (62, 60, 92), (86, 84, 120), (120, 118, 156)]
BLADE = [(56, 62, 92), (118, 130, 160), (180, 192, 216), (224, 232, 246), (255, 255, 255)]
EYE_WHITE, IRIS, IRIS_DARK, PUPIL = (244, 244, 252), (60, 98, 170), (30, 44, 96), (16, 16, 32)
BLUSH = (236, 150, 138)

# 칼 축: 손잡이 끝 P0 → 칼끝 쪽 P1 (위·오른쪽으로 비스듬히 든 자세)
P0, P1 = (89.0, 90.5), (106.0, 66.0)


def unit(dx, dy):
    L = (dx * dx + dy * dy) ** 0.5
    return dx / L, dy / L


U = unit(P1[0] - P0[0], P1[1] - P0[1])      # 칼날 방향
N = (-U[1], U[0])                            # 칼날에 수직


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


def region(name, mask, ramp, base=2, **kw):
    d = dict(name=name, mask=mask, ramp=ramp, base=base)
    d.update(kw)
    return d


def build_regions():
    tip = (P1[0] + 0.6 * U[0], P1[1] + 0.6 * U[1])
    blade_end = (P1[0] - 3.0 * U[0], P1[1] - 3.0 * U[1])
    blade = union(seg(P0[0] + 0.6 * U[0], P0[1] + 0.6 * U[1], blade_end[0], blade_end[1], 1.6),
                  poly([(blade_end[0] - 1.6 * N[0], blade_end[1] - 1.6 * N[1]),
                        (blade_end[0] + 1.6 * N[0], blade_end[1] + 1.6 * N[1]),
                        tip]))
    guard = seg(P0[0] - 4.6 * N[0], P0[1] - 4.6 * N[1], P0[0] + 4.6 * N[0], P0[1] + 4.6 * N[1], 1.25)
    grip = seg(84.0, 96.2, P0[0] - 0.4 * U[0], P0[1] - 0.4 * U[1], 1.2)

    return [
        # 맨 뒤: 스카프 꼬리, 머리띠 꼬리
        region("scarf_tail", poly([(56, 79), (49, 81), (42, 86), (37, 94), (36, 101), (40, 97),
                                   (43, 103), (45, 95), (50, 88), (57, 84)]), RED),
        region("band_tails", union(poly([(52, 60), (45, 61), (40, 65), (46, 64.5), (51, 63)]),
                                   poly([(51, 62), (44, 67), (41, 73), (47, 68.5), (52, 64)])), RED),
        # 뒤쪽 팔·다리
        region("back_arm", union(poly([(50, 86), (56, 86), (56, 97), (50, 97)]),
                                 poly([(49.5, 96), (55.5, 96), (55.5, 105), (49.5, 105)])), STEEL),
        region("back_hand", ell(52.5, 106.5, 3.0, 2.8), LEATHER),
        region("back_thigh", poly([(56, 110), (62, 110), (62, 119.5), (56, 119.5)]), PANTS),
        region("back_knee", ell(59, 116, 3.2, 2.8), STEEL),
        region("back_boot", poly([(54.5, 119), (62.5, 119), (63, 124), (63.5, 128), (52, 128), (53, 123)]),
               LEATHER),
        region("front_thigh", poly([(65, 110), (71, 110), (72, 119.5), (66, 119.5)]), PANTS),
        region("front_knee", ell(69, 116, 3.2, 2.8), STEEL),
        region("front_boot", poly([(65, 119), (72.5, 119), (75, 123), (78, 125), (78, 128), (64, 128)]),
               LEATHER),
        # 몸통
        region("skirt", poly([(53, 103), (74, 103), (77.5, 111.5), (72, 110.5), (67, 112.5),
                              (62, 110.5), (57, 112.5), (51, 111)]), BLUE),
        region("back_pauldron", ell(54.5, 85.5, 5.0, 4.5), STEEL),
        region("torso", poly([(55, 80), (71, 80), (75, 85), (75, 97), (71, 102), (57, 102),
                              (53, 97), (53, 85)]), STEEL),
        region("belt", poly([(54, 100), (73, 100), (73, 103.5), (54, 103.5)]), LEATHER),
        region("pouch", poly([(56, 102), (60, 102), (60, 107), (56, 107)]), LEATHER),
        region("neck", poly([(61, 76), (67, 76), (67, 81), (61, 81)]), SKIN, base=2),
        # 머리
        region("hair_back", union(ell(62.0, 67.0, 12.5, 10.5),
                                  poly([(50, 62), (52, 56), (56, 60)]),
                                  poly([(54, 59), (57, 55), (60, 58)]),
                                  poly([(59, 57), (63, 55), (65, 58)]),
                                  poly([(64, 58), (69, 55), (70, 60)]),
                                  poly([(51, 66), (46, 63), (50, 70)])), HAIR),
        region("band_knot", ell(52, 61.5, 2.3, 2.0), RED),
        region("face", poly([(58, 62), (71, 61), (75, 65), (75, 71), (73, 75), (69, 78), (62, 78),
                             (58, 74), (57, 68)]), SKIN, base=3, lo=1),
        region("ear", ell(58.5, 70.5, 2.0, 2.8), SKIN, base=3),
        region("hair_side", poly([(55, 61), (60, 61), (60, 67), (58.5, 67.5), (57, 72), (55, 72)]), HAIR),
        region("bangs", union(poly([(56, 61), (75, 60.5), (76, 64), (73, 63), (71, 66), (68, 63),
                                    (65, 66), (62, 63), (59, 65), (57, 63)]),
                              poly([(70, 60), (77, 60), (73, 64)])), HAIR, base=2),
        region("headband", poly([(54, 59.5), (75.5, 58.5), (75.5, 61.5), (54, 62.5)]), RED),
        region("scarf_wrap", poly([(55, 78), (71, 77), (73, 80), (72, 83), (64, 85), (56, 84), (54, 81)]),
               RED),
        # 앞쪽 팔과 칼
        region("front_pauldron", ell(73, 84.5, 6.0, 5.0), STEEL),
        region("front_arm", union(poly([(70, 87), (76, 87), (79, 94), (74, 96)]),
                                  poly([(74, 93), (80, 91), (85, 90), (85.5, 95.5), (80, 97), (75, 97.5)])),
               STEEL),
        region("grip", grip, LEATHER),
        region("front_hand", ell(85.5, 93.0, 3.0, 3.0), LEATHER),
        region("guard", guard, GOLD),
        region("pommel", ell(83.6, 96.8, 1.8, 1.8), GOLD),
        region("blade", blade, BLADE, base=2, casts=False),
    ]


def paint_details(cv, regions):
    by = {r["name"]: r["mask"] for r in regions}

    def put(pts, c):
        for (x, y) in pts:
            cv.set(x, y, c)

    # 얼굴: 눈썹·눈·입·코·볼
    put([(68, 65), (69, 64), (70, 64), (71, 64), (72, 65)], HAIR[1])
    put([(61, 65), (62, 64), (63, 64)], HAIR[1])
    put([(68, 66), (69, 66), (70, 66), (71, 66)], HAIR[0])                 # 가까운 눈 윗눈썹(속눈썹)
    put([(69, 67), (69, 68)], EYE_WHITE)
    put([(70, 67), (71, 67), (70, 68), (71, 68)], IRIS)
    put([(70, 69), (71, 69)], IRIS_DARK)
    put([(70, 68)], PUPIL)
    put([(71, 67)], EYE_WHITE)                                             # 눈 반짝임
    put([(61, 66), (62, 66), (63, 66)], HAIR[0])                           # 먼 눈
    put([(62, 67), (63, 67)], IRIS)
    put([(62, 68), (63, 68)], IRIS_DARK)
    put([(68, 75), (69, 75)], SKIN[1])                                     # 입
    put([(76, 69)], SKIN[3])                                               # 코끝
    put([(75, 70)], SKIN[2])
    put([(72, 72)], BLUSH)
    # 가슴판: 가운데 능선(왼쪽 밝게·오른쪽 어둡게)과 배 부분 판 이음새
    for y in range(81, 86):
        if (63, y) in by["torso"]:
            cv.set(63, y, STEEL[3])
            cv.set(64, y, STEEL[1])
    for x in range(55, 74):
        if (x, 94) in by["torso"] and cv.get(x, 94)[3]:
            cv.set(x, 94, STEEL[1])
            if (x, 95) in by["torso"]:
                cv.set(x, 95, STEEL[3] if x < 66 else STEEL[2])
    # 머리카락 결 (빛 받는 쪽 가닥)
    put([(53, 58), (58, 57), (62, 57), (67, 57), (56, 64), (60, 59)], HAIR[3])
    # 가슴판: 금색 문양 + 붉은 보석, 아래 테두리
    put([(64, 87), (63, 88), (65, 88), (64, 90), (62, 89), (66, 89)], GOLD[3])
    put([(64, 88), (63, 89), (65, 89), (64, 89)], RED[3])
    put([(64, 89)], RED[4])
    for x in range(56, 72):
        if (x, 99) in by["torso"]:
            cv.set(x, 99, GOLD[2] if x % 3 else GOLD[3])
    # 어깨 보호대 아래 테두리 금색
    for name in ("front_pauldron", "back_pauldron"):
        m = by[name]
        cols = {}
        for (x, y) in m:
            cols[x] = max(cols.get(x, -1), y)
        for x, y in cols.items():
            if cv.get(x, y)[3] and name == "front_pauldron" or x <= 56:
                cv.set(x, y, GOLD[2])
    # 허리띠 버클
    put([(63, 100), (64, 100), (65, 100), (63, 101), (65, 101), (63, 102), (64, 102), (65, 102)], GOLD[3])
    put([(64, 101)], GOLD[1])
    # 치마 아랫단 금색, 가운데 주름
    cols = {}
    for (x, y) in by["skirt"]:
        cols[x] = max(cols.get(x, -1), y)
    for x, y in cols.items():
        cv.set(x, y, GOLD[2])
    for y in range(105, 111):
        cv.set(64, y, BLUE[1])
        cv.set(69, y + 1, BLUE[1])
    # 장화: 윗단(접힌 부분)과 밑창
    for name in ("back_boot", "front_boot"):
        m = by[name]
        top = min(y for (_, y) in m)
        for (x, y) in m:
            if y in (top, top + 1):
                cv.set(x, y, LEATHER[3] if y == top else LEATHER[2])
            if y == 127:
                cv.set(x, y, LEATHER[0])
    # 칼날: 가운데 홈(어두운 줄), 빛 받는 쪽 날 하이라이트
    t = 2.5
    while t < 24.5:
        x = int(P0[0] + U[0] * t)
        y = int(P0[1] + U[1] * t)
        if (x, y) in by["blade"]:
            cv.set(x, y, BLADE[1])
        t += 0.5
    for (x, y) in by["blade"]:
        if (x - 1, y) not in by["blade"] and (x, y - 1) not in by["blade"]:
            cv.set(x, y, BLADE[4])


def draw_hero():
    regions = build_regions()
    colors, owner = shade_regions(W, H, regions)
    cv = Canvas(W, H)
    for (x, y), c in colors.items():
        cv.set(x, y, c)
    paint_details(cv, regions)
    owner_ramp = {p: regions[i]["ramp"] for p, i in owner.items()}
    outline_sprite(cv, owner_ramp, OUTLINE)
    return cv


def scene_compare(hero_v2):
    """실제 게임 크기(3배)로 v1과 v2를 나란히 놓은 장면."""
    v1_path = os.path.join(ART, "hero_v1_frame64.png")
    v1 = load_png(v1_path) if os.path.exists(v1_path) else None
    sc = Canvas(300, 150)
    for y in range(150):
        t = y / 149
        c = (int(120 + 90 * t), int(186 + 50 * t), int(236 + 18 * t))
        for x in range(300):
            sc.set(x, y, c)
    sc.rect(0, 128, 299, 149, (107, 74, 47))
    sc.rect(0, 128, 299, 131, (95, 168, 77))
    if v1:
        sc.blit(v1, 30, 128 - 64)
    sc.blit(hero_v2, 120, 128 - 128)
    big = Canvas(900, 450)
    big.blit(sc, 0, 0, 3)
    return big


def load_png(path):
    import struct
    import zlib
    data = open(path, "rb").read()
    pos, idat = 8, b""
    while pos < len(data):
        ln, typ = struct.unpack(">I4s", data[pos:pos + 8])
        chunk = data[pos + 8:pos + 8 + ln]
        pos += 12 + ln
        if typ == b"IHDR":
            w, h = struct.unpack(">II", chunk[:8])
        elif typ == b"IDAT":
            idat += chunk
    raw = zlib.decompress(idat)
    stride = w * 4
    cv = Canvas(w, h)
    prev = bytearray(stride)
    i = 0
    for y in range(h):
        f = raw[i]
        i += 1
        line = bytearray(raw[i:i + stride])
        i += stride
        for x in range(stride):
            a = line[x - 4] if x >= 4 else 0
            b = prev[x]
            c = prev[x - 4] if x >= 4 else 0
            if f == 1:
                line[x] = (line[x] + a) & 255
            elif f == 2:
                line[x] = (line[x] + b) & 255
            elif f == 3:
                line[x] = (line[x] + ((a + b) >> 1)) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else (b if pb <= pc else c))) & 255
        for x in range(w):
            cv.px[y * w + x] = tuple(line[x * 4:x * 4 + 4])
        prev = line
    return cv


def main():
    hero = draw_hero()
    pts = [(x, y) for y in range(H) for x in range(W) if hero.get(x, y)[3] > 0]
    print("그림 범위 x", min(p[0] for p in pts), "-", max(p[0] for p in pts),
          "y", min(p[1] for p in pts), "-", max(p[1] for p in pts))
    body = [(x, y) for (x, y) in pts if BODY[0] <= x <= BODY[2]]
    print("몸 상자 안 세로 범위", min(p[1] for p in body), "-", max(p[1] for p in body))
    hero.save(os.path.join(ART, "hero_v2_frame128.png"))

    zoom = Canvas(640, 640)
    zoom.checker(20)
    zoom.blit(hero, 0, 0, 5)
    zoom.frame_rect(0, 0, 639, 639, (69, 123, 157), t=2, dash=15)
    zoom.frame_rect(BODY[0] * 5, BODY[1] * 5, BODY[2] * 5 + 4, BODY[3] * 5 + 4, (230, 57, 70), t=2)
    zoom.rect(64 * 5 - 3, 639 - 6, 64 * 5 + 2, 639, (230, 57, 70))
    scene = scene_compare(hero)
    crop = Canvas(72, 76)
    for y in range(76):
        for x in range(72):
            crop.px[y * 72 + x] = hero.get(34 + x, 52 + y)
    close = Canvas(72 * 8, 76 * 8)
    close.checker(16)
    close.blit(crop, 0, 0, 8)

    notes = [
        ("무엇이 달라졌나", True),
        ("· 몸 46×74 (약 3.4등신)로 새로 찍음 — v1을 늘리지 않음", False),
        ("· 재질마다 5단계 명암 (빛은 왼쪽 위), 그림자 쪽은 색을 차갑게", False),
        ("· 외곽선: 빛 받는 쪽은 재질 색, 그림자 쪽은 짙은 색 (선택적 외곽선)", False),
        ("· 디테일: 두 눈·눈썹·코, 가슴 문양과 보석, 금색 테두리, 버클, 무릎 보호대", False),
        ("· 자세: 칼을 앞으로 비스듬히 든 준비 자세, 스카프·머리띠가 뒤로 날림", False),
        ("다음 단계", True),
        ("· 디자인 확정 후 대기·달리기·공격·피격·사망 애니메이션 (약 22프레임)", False),
        ("· 원본 디자인입니다 (참고 이미지는 분위기만 참고, 따라 그리지 않음)", False),
    ]
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 1600" width="1600" height="1600" '
           'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">',
           '<rect width="1600" height="1600" fill="#f4f5f8"/>',
           '<text x="20" y="40" font-size="26" font-weight="700" fill="#1e2033">용사 컨셉 v2 · 몸 46×74 · 프레임 128×128</text>',
           '<text x="20" y="72" font-size="16" font-weight="700" fill="#1e2033">① 5배 확대 (빨간 실선 = 몸 46×74, 파란 점선 = 프레임 128×128, 빨간 점 = 발밑 중앙)</text>',
           f'<image x="20" y="84" width="640" height="640" href="data:image/png;base64,{zoom.b64()}"/>',
           '<text x="690" y="72" font-size="16" font-weight="700" fill="#1e2033">② 실제 게임 크기 (아이폰에서 3배) — 왼쪽 v1(32×48), 오른쪽 v2(46×74)</text>',
           f'<image x="690" y="84" width="900" height="450" href="data:image/png;base64,{scene.b64()}"/>',
           '<text x="20" y="766" font-size="16" font-weight="700" fill="#1e2033">③ 8배 확대 (그림 부분만)</text>',
           f'<image x="20" y="778" width="576" height="608" href="data:image/png;base64,{close.b64()}"/>']
    y = 600
    for text, bold in notes:
        weight = ' font-weight="700"' if bold else ""
        size = 19 if bold else 16
        svg.append(f'<text x="690" y="{y}" font-size="{size}"{weight} fill="#1e2033">{text}</text>')
        y += 34 if bold else 28
    svg.append("</svg>")
    with open(os.path.join(DOCS_IMG, "hero_concept_v2.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("완료")


if __name__ == "__main__":
    main()
