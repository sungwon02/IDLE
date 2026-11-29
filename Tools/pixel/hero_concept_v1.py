#!/usr/bin/env python3
"""용사 컨셉 v1 (몸 32x48, 프레임 64x64)과 크기 비교 장면을 만든다.

실행 (프로젝트 루트에서):  python3 Tools/pixel/hero_concept_v1.py
외부 라이브러리 없이 동작한다 (PNG를 직접 작성).

출력
- Art/concept/hero_v1_frame64.png   실제 크기 스프라이트 (64x64, 투명 배경)
- Art/concept/slime_v1.png, golem_v1.png   크기 확인용 임시 몬스터
- Docs/images/hero_concept_v1.svg   설명 글자를 넣은 비교 그림 (PNG 변환은 qlmanage)

그림은 모두 이 프로젝트를 위해 새로 그린 것이다. 참고 이미지(셔터스톡)는 분위기만 참고했고 따라 그리지 않았다.
"""
import base64
import math
import os
import struct
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Art", "concept")
DOCS_IMG = os.path.join(ROOT, "Docs", "images")


# ---------------------------------------------------------------- PNG / 캔버스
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
        self.origin = (0, 0)

    def set(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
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

    def save(self, path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(png_bytes(self.w, self.h, self.px))

    def b64(self):
        return base64.b64encode(png_bytes(self.w, self.h, self.px)).decode()


def sprite_from_spans(spans, palette, outline, w=48, h=52):
    """가로 구간(span) 목록으로 채운 뒤 4방향 외곽선을 두르고 경계 상자로 자른다."""
    cv = Canvas(w, h)
    for (y, x0, x1, k) in spans:
        for x in range(x0, x1 + 1):
            cv.set(x, y, palette[k])
    filled = [[cv.get(x, y)[3] > 0 for x in range(w)] for y in range(h)]
    for y in range(h):
        for x in range(w):
            if filled[y][x]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and filled[ny][nx]:
                    cv.set(x, y, outline)
                    break
    pts = [(x, y) for y in range(h) for x in range(w) if cv.get(x, y)[3] > 0]
    x0, x1 = min(p[0] for p in pts), max(p[0] for p in pts)
    y0, y1 = min(p[1] for p in pts), max(p[1] for p in pts)
    out = Canvas(x1 - x0 + 1, y1 - y0 + 1)
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            out.set(x - x0, y - y0, cv.get(x, y))
    out.origin = (x0, y0)
    return out


# ---------------------------------------------------------------- 용사
HERO_PAL = {
    "h": (122, 74, 42), "H": (84, 50, 32), "y": (170, 112, 64),          # 머리카락
    "s": (246, 200, 162), "S": (216, 160, 126),                          # 피부
    "e": (40, 34, 58), "w": (255, 255, 255),                             # 눈
    "r": (206, 52, 58), "R": (142, 32, 46),                              # 빨간 머리띠·스카프
    "a": (176, 188, 206), "A": (116, 128, 152), "l": (232, 240, 248),    # 갑옷
    "b": (54, 96, 172), "B": (36, 62, 120),                              # 파란 튜닉
    "g": (236, 188, 68), "G": (176, 128, 40),                            # 금색 장식
    "n": (132, 84, 50), "N": (90, 56, 36),                               # 가죽
    "p": (62, 58, 84), "P": (44, 40, 62),                                # 바지
    "m": (226, 234, 242), "M": (150, 162, 180),                          # 칼날
}
OUTLINE = (34, 24, 38)

HERO = []


def S(y, x0, x1, k):
    HERO.append((y, x0, x1, k))


# 1) 뒤쪽: 머리띠 꼬리, 스카프 꼬리, 뒷팔, 뒷다리·뒷발
S(7, 6, 8, "r"); S(8, 5, 7, "r"); S(9, 4, 6, "R"); S(10, 4, 5, "R")
S(18, 8, 10, "r"); S(19, 6, 10, "r"); S(20, 4, 9, "r"); S(21, 3, 8, "R"); S(22, 3, 6, "R"); S(23, 2, 4, "R")
S(20, 9, 12, "A"); S(21, 8, 12, "A"); S(22, 8, 12, "A")
for _y in range(23, 30):
    S(_y, 8, 11, "A")
for _y in range(30, 33):
    S(_y, 8, 11, "N")
for _y in range(37, 43):
    S(_y, 12, 15, "P")
S(39, 12, 15, "A")
S(43, 11, 15, "N"); S(44, 11, 16, "N"); S(45, 11, 17, "N"); S(46, 11, 17, "P")
# 2) 몸통: 흉갑, 벨트, 튜닉
S(20, 13, 21, "a")
for _y in range(21, 30):
    S(_y, 12, 22, "a"); S(_y, 12, 13, "A")
S(22, 18, 19, "l"); S(23, 18, 20, "l"); S(24, 19, 20, "l")
S(25, 16, 17, "g"); S(26, 16, 17, "G")
S(29, 12, 22, "A")
S(30, 11, 23, "n"); S(31, 11, 23, "N"); S(30, 16, 17, "g"); S(31, 16, 17, "G")
for _y in range(32, 36):
    S(_y, 11, 23, "b"); S(_y, 11, 13, "B")
for _y in range(33, 36):
    S(_y, 17, 17, "B")
S(36, 11, 23, "g")
# 3) 앞다리·앞발
for _y in range(37, 43):
    S(_y, 18, 21, "p"); S(_y, 18, 18, "P")
S(39, 18, 21, "a"); S(40, 18, 21, "A")
S(43, 18, 22, "N"); S(44, 18, 23, "n"); S(45, 18, 24, "n"); S(46, 18, 24, "N")
# 4) 앞 어깨·팔·손
S(19, 19, 23, "a"); S(20, 18, 24, "a"); S(20, 20, 22, "l"); S(21, 18, 25, "a"); S(21, 21, 23, "l")
S(22, 18, 25, "A"); S(23, 19, 24, "A")
for _y in range(24, 28):
    S(_y, 20, 23, "a"); S(_y, 20, 20, "A")
S(28, 21, 25, "a"); S(29, 22, 26, "a")
S(30, 23, 27, "N"); S(31, 23, 27, "n"); S(32, 23, 27, "n"); S(33, 24, 27, "N")
# 5) 검 (몸 상자 밖으로 나감)
S(34, 26, 27, "N")
S(35, 24, 30, "g")
for _t in range(11):
    _y, _x = 36 + _t, 27 + _t
    if _t < 10:
        S(_y, _x, _x, "M"); S(_y, _x + 1, _x + 1, "m"); S(_y, _x + 2, _x + 2, "l")
    else:
        S(_y, _x, _x + 1, "M")
# 6) 머리
S(1, 13, 14, "h"); S(1, 18, 19, "h")
S(2, 12, 15, "h"); S(2, 17, 21, "h"); S(2, 23, 23, "h")
S(3, 11, 24, "h"); S(3, 15, 19, "y")
S(4, 10, 25, "h"); S(4, 14, 18, "y")
S(5, 9, 25, "h"); S(5, 9, 11, "H")
S(6, 9, 24, "r"); S(6, 25, 26, "h")
S(7, 9, 24, "R"); S(7, 25, 26, "h")
S(8, 8, 12, "h"); S(8, 13, 17, "s"); S(8, 18, 25, "h"); S(8, 8, 9, "H")
S(9, 8, 12, "h"); S(9, 13, 19, "s"); S(9, 20, 25, "h"); S(9, 8, 9, "H")
S(10, 8, 12, "h"); S(10, 13, 25, "s"); S(10, 20, 23, "H"); S(10, 8, 9, "H")
S(11, 8, 11, "h"); S(11, 12, 25, "s"); S(11, 14, 14, "S"); S(11, 21, 21, "w"); S(11, 22, 22, "e")
S(12, 8, 11, "H"); S(12, 12, 25, "s"); S(12, 14, 14, "S"); S(12, 21, 22, "e")
S(13, 9, 11, "H"); S(13, 12, 25, "s")
S(14, 12, 24, "s"); S(14, 21, 22, "S")
S(15, 13, 23, "s")
S(16, 15, 22, "s"); S(16, 15, 17, "S")
S(17, 16, 19, "S")
S(18, 11, 22, "r")
S(19, 11, 23, "r"); S(19, 11, 14, "R")

# ---------------------------------------------------------------- 크기 확인용 몬스터
SLIME_PAL = {"v": (118, 204, 112), "V": (72, 150, 82), "x": (206, 246, 196), "e": (30, 40, 40)}
SLIME = [
    (1, 5, 9, "v"),
    (2, 3, 11, "v"), (2, 8, 9, "x"),
    (3, 2, 12, "v"), (3, 9, 10, "x"),
    (4, 1, 13, "v"),
    (5, 1, 13, "v"), (5, 4, 4, "e"), (5, 7, 7, "e"),
    (6, 1, 13, "v"), (6, 4, 4, "e"), (6, 7, 7, "e"),
    (7, 1, 13, "v"), (7, 10, 13, "V"),
    (8, 1, 13, "V"),
    (9, 2, 12, "V"),
]

GOLEM_PAL = {"o": (150, 142, 130), "O": (106, 98, 92), "c": (196, 188, 172),
             "z": (110, 226, 255), "u": (98, 152, 82)}
GOLEM = []
for _y in range(12, 29):
    GOLEM.append((_y, 28, 33, "O"))
for _y in range(28, 33):
    GOLEM.append((_y, 27, 34, "O"))
for _y in range(2, 10):
    GOLEM.append((_y, 10, 22, "o")); GOLEM.append((_y, 20, 22, "O"))
GOLEM += [(2, 12, 19, "c"), (5, 11, 12, "z"), (5, 15, 16, "z"), (6, 11, 12, "z"), (6, 15, 16, "z")]
for _y in range(10, 27):
    GOLEM.append((_y, 5, 29, "o")); GOLEM.append((_y, 24, 29, "O"))
for _y in range(11, 14):
    GOLEM.append((_y, 7, 12, "c"))
GOLEM += [(10, 13, 17, "u"), (11, 14, 16, "u")]
for _y in range(27, 31):
    GOLEM.append((_y, 9, 25, "O"))
for _y in range(12, 30):
    GOLEM.append((_y, 1, 6, "o"))
for _y in range(29, 35):
    GOLEM.append((_y, 1, 8, "o")); GOLEM.append((_y, 1, 2, "O"))
GOLEM.append((13, 2, 4, "c"))
for _y in range(31, 40):
    GOLEM.append((_y, 10, 15, "o")); GOLEM.append((_y, 20, 25, "O"))
for _y in range(40, 43):
    GOLEM.append((_y, 9, 16, "o")); GOLEM.append((_y, 19, 26, "O"))


def main():
    hero = sprite_from_spans(HERO, HERO_PAL, OUTLINE)
    slime = sprite_from_spans(SLIME, SLIME_PAL, OUTLINE, 20, 14)
    golem = sprite_from_spans(GOLEM, GOLEM_PAL, OUTLINE, 40, 48)
    print(f"용사 실제 그림 크기 (칼·스카프 포함): {hero.w}x{hero.h}")
    print(f"슬라임 {slime.w}x{slime.h}, 골렘 {golem.w}x{golem.h}")

    # 64x64 프레임: 발밑 중앙(피벗)이 (32, 63)에 오도록
    frame = Canvas(64, 64)
    frame.blit(hero, hero.origin[0] + 14, hero.origin[1] + 16)
    body = [(x, y) for y in range(64) for x in range(64) if frame.get(x, y)[3] > 0]
    print("프레임 안 그림 범위 x", min(p[0] for p in body), "-", max(p[0] for p in body),
          "y", min(p[1] for p in body), "-", max(p[1] for p in body))
    frame.save(os.path.join(ART, "hero_v1_frame64.png"))
    slime.save(os.path.join(ART, "slime_v1.png"))
    golem.save(os.path.join(ART, "golem_v1.png"))

    # ① 8배 확대 (체크무늬 배경, 프레임·몸 상자·피벗 표시)
    big = Canvas(512, 512)
    for y in range(512):
        for x in range(512):
            big.set(x, y, (236, 236, 242) if ((x // 16) + (y // 16)) % 2 else (250, 250, 252))
    big.blit(frame, 0, 0, 8)
    big.frame_rect(0, 0, 511, 511, (69, 123, 157), t=2, dash=12)
    big.frame_rect(128, 128, 383, 511, (230, 57, 70), t=2)
    big.rect(253, 505, 258, 510, (230, 57, 70))

    # ② 전투 영역 360x320 (논리 해상도) → 2배
    scene = Canvas(360, 320)
    for y in range(260):
        t = y / 259
        c = (int(111 + (214 - 111) * t), int(183 + (240 - 183) * t), int(232 + (255 - 232) * t))
        for x in range(360):
            scene.set(x, y, c)
    for x in range(360):
        top = int(205 + 18 * math.sin(x / 41.0) + 9 * math.sin(x / 13.0 + 1.3))
        for y in range(top, 260):
            scene.set(x, y, (156, 195, 217))
    scene.rect(0, 260, 359, 319, (107, 74, 47))
    scene.rect(0, 260, 359, 263, (95, 168, 77))
    for bx in (24, 64):                      # 동료 자리 (같은 규격)
        scene.rect(bx, 212, bx + 31, 259, (205, 222, 245))
        scene.frame_rect(bx, 212, bx + 31, 259, (58, 110, 165), dash=3)
    scene.frame_rect(97, 186, 142, 259, (232, 130, 130), dash=2)   # 이전 예시 46x74
    scene.blit(frame, 88, 196)
    scene.blit(slime, 172, 259 - (slime.h - 1))
    scene.blit(golem, 198, 259 - (golem.h - 1))
    bw2, bh2 = golem.w * 2, golem.h * 2
    bw15, bh15 = round(golem.w * 1.5), round(golem.h * 1.5)
    scene.frame_rect(351 - bw2 + 1, 259 - bh2 + 1, 351, 259, (239, 71, 111), dash=3)
    bx15 = 351 - bw2 + 1 + (bw2 - bw15) // 2
    scene.frame_rect(bx15, 259 - bh15 + 1, bx15 + bw15 - 1, 259, (255, 159, 28), dash=3)
    scene2 = Canvas(720, 640)
    scene2.blit(scene, 0, 0, 2)

    sx = lambda x: 560 + 2 * x
    sy = lambda y: 70 + 2 * y
    boss_label_x = sx(351 - bw2 // 2)
    labels = [
        (sx(40), sy(206), "동료A", "#1e2033"),
        (sx(80), sy(206), "동료B", "#1e2033"),
        (sx(120), sy(206), "용사 32×48", "#c1121f"),
        (sx(120), sy(182), "이전 예시 46×74", "#d1495b"),
        (sx(179), sy(244), f"슬라임 {slime.w}×{slime.h}", "#1e2033"),
        (sx(216), sy(212), f"골렘 {golem.w}×{golem.h}", "#1e2033"),
        (boss_label_x, sy(259 - bh2 - 4), f"보스 2배 {bw2}×{bh2}", "#c9184a"),
        (boss_label_x, sy(259 - bh15 - 4), f"보스 1.5배 {bw15}×{bh15}", "#e85d04"),
    ]
    notes = [
        ("③ 크기 추천", True),
        ("· 참고 이미지 캐릭터의 원본은 약 23×37 픽셀 (측정). 예시로 주신 46×74는 이걸 정확히 2배 한 크기", False),
        ("· 추천: 몸 32×48 + 프레임 64×64, 화면 논리 해상도 가로 360 (1080px 폰에서 3배)", False),
        ("   → 참고 이미지보다 조금 더 세밀하고, UI 픽셀과 같은 3배 크기라 픽셀 크기가 어긋나지 않음", False),
        ("   → 46×74보다 그릴 점이 절반 이하라 애니메이션·동료·몬스터를 혼자 만들 수 있는 양", False),
        ("· 대안 1: 23×37로 그려 2배로 표시 — 참고 이미지와 같은 굵은 픽셀, 대신 전투 화면과 UI의 픽셀 크기가 달라짐", False),
        ("· 대안 2: 46×74 원본 — 가장 세밀하지만 작업량 약 2.2배, 무료 에셋과 크기가 거의 안 맞음", False),
        ("· 보스는 일반 몬스터 그림을 늘리지 않고 큰 크기로 따로 그림 (늘리면 픽셀 크기가 어긋남)", False),
        ("· 용사는 원본 디자인 (빨간 머리띠·스카프, 파란 튜닉). 참고 이미지는 유료 이미지라 따라 그리지 않음", False),
    ]

    svg = []
    svg.append('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1300 1300" width="1300" height="1300" '
               'font-family="Apple SD Gothic Neo, Noto Sans KR, sans-serif">')
    svg.append('<rect width="1300" height="1300" fill="#f4f5f8"/>')
    svg.append('<text x="20" y="36" font-size="22" font-weight="700" fill="#1e2033">용사 컨셉 v1 · 크기 비교</text>')
    svg.append('<text x="20" y="60" font-size="14" font-weight="700" fill="#1e2033">① 용사 32×48 · 8배 확대 (64×64 프레임 안)</text>')
    svg.append(f'<image x="20" y="70" width="512" height="512" href="data:image/png;base64,{big.b64()}"/>')
    svg.append('<text x="20" y="606" font-size="13" fill="#c1121f">빨간 실선 = 몸 32×48 · 빨간 점 = 피벗(발밑 중앙)</text>')
    svg.append('<text x="20" y="626" font-size="13" fill="#457b9d">파란 점선 = 프레임 64×64 (칼·이펙트가 몸 밖으로 나갈 공간)</text>')
    svg.append('<text x="560" y="60" font-size="14" font-weight="700" fill="#1e2033">② 실제 비율: 전투 영역 360×320 (논리 해상도) · 2배 확대</text>')
    svg.append(f'<image x="560" y="70" width="720" height="640" href="data:image/png;base64,{scene2.b64()}"/>')
    for (x, y, text, color) in labels:
        svg.append(f'<text x="{x}" y="{y}" font-size="13" font-weight="700" fill="{color}" text-anchor="middle">{text}</text>')
    y = 760
    for text, bold in notes:
        weight = ' font-weight="700"' if bold else ""
        size = 18 if bold else 15
        svg.append(f'<text x="20" y="{y}" font-size="{size}"{weight} fill="#1e2033">{text}</text>')
        y += 30 if bold else 27
    svg.append("</svg>")
    os.makedirs(DOCS_IMG, exist_ok=True)
    with open(os.path.join(DOCS_IMG, "hero_concept_v1.svg"), "w", encoding="utf-8") as f:
        f.write("\n".join(svg))
    print("완료")


if __name__ == "__main__":
    main()
