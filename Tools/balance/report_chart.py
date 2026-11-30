#!/usr/bin/env python3
"""sim_mvp.py --json 결과로 "스테이지별 도달 시간" 그래프(SVG)를 그린다.

    python3 -I Tools/balance/sim_mvp.py --variant all --runs 20 --max-hours 60 --jobs 8 --json /tmp/r.json
    python3 -I Tools/balance/report_chart.py /tmp/r.json Docs/images/balance_sim_v1.svg
    python3 -I Tools/balance/report_chart.py --table /tmp/r.json          # 문서용 표
    qlmanage -t -s 1600 -o <폴더> Docs/images/balance_sim_v1.svg   # PNG로 바꾸기 (macOS)

조정안마다 한 칸씩(작은 그림 여러 개) 같은 축으로 그린다. 선은 중앙값, 연한 띠는 가장 빠른~가장 느린 회차.
"""
import json
import math
import statistics
import sys

W, H = 1200, 1200                      # qlmanage 썸네일이 잘리지 않게 정사각형
LEFT, RIGHT, TOP = 112, 56, 150
PANEL_H, PLOT_H, GAP = 318, 236, 14
YMAX, TARGET = 10.0, 5.0
FONT = "-apple-system, 'Apple SD Gothic Neo', 'Helvetica Neue', sans-serif"
INK, INK2, MUTED = "#0b0b0b", "#52514e", "#898781"
GRID, AXIS, SURFACE, SERIES = "#e1e0d9", "#c3c2b7", "#fcfcfb", "#2a78d6"


def per_stage(results, max_stage):
    rows = []
    for s in range(1, max_stage + 1):
        hs = [r["first_clear"][str(s)] / 3600 if str(s) in r["first_clear"] else math.inf for r in results]
        done = [h for h in hs if h != math.inf]
        rows.append((s, statistics.median(hs), min(done) if done else math.inf, max(hs), len(done)))
    return rows


def fmt(h):
    return f"{math.floor(h * 10 + 0.5) / 10:.1f}"   # 반올림 (파이썬 기본은 짝수 쪽으로 반올림)


def text(x, y, s, size=17, fill=INK2, anchor="start", weight=400):
    return (f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}" '
            f'font-weight="{weight}">{s}</text>')


def panel(i, title, rows, n, max_stage, note_lines):
    top = TOP + i * PANEL_H
    y0 = top + 46                       # 그림 위쪽
    pw = W - LEFT - RIGHT
    X = lambda s: LEFT + pw * s / max_stage
    Y = lambda h: y0 + PLOT_H * (1 - min(h, YMAX * 1.2) / YMAX)
    out = [text(LEFT, top + 26, title, 23, INK, weight=600)]
    # 격자 (가로 hairline) + 눈금
    for h in range(0, int(YMAX) + 1, 2):
        y = Y(h)
        out.append(f'<line x1="{LEFT}" y1="{y:.1f}" x2="{W - RIGHT}" y2="{y:.1f}" stroke="{GRID if h else AXIS}" stroke-width="1"/>')
        out.append(text(LEFT - 12, y + 6, f"{h}", 17, MUTED, "end"))
    out.append(text(LEFT - 12, y0 - 14, "시간", 16, MUTED, "end"))
    for s in range(0, max_stage + 1, 10):
        out.append(text(X(s), y0 + PLOT_H + 26, f"{s}", 16, MUTED, "middle"))
    # 목표선
    yt = Y(TARGET)
    out.append(f'<line x1="{LEFT}" y1="{yt:.1f}" x2="{W - RIGHT}" y2="{yt:.1f}" stroke="{MUTED}" stroke-width="1.5"/>')
    out.append(text(LEFT + 8, yt - 8, f"목표 {TARGET:g}시간", 16, INK2))
    # 띠 + 중앙값 (그림 영역 밖은 잘라냄)
    cid = f"clip{i}"
    out.append(f'<clipPath id="{cid}"><rect x="{LEFT}" y="{y0}" width="{pw}" height="{PLOT_H}"/></clipPath>')
    top_pts = [(X(s), Y(mx if mx != math.inf else YMAX * 1.2)) for s, md, mn, mx, _ in rows]
    bot_pts = [(X(s), Y(mn if mn != math.inf else YMAX * 1.2)) for s, md, mn, mx, _ in rows]
    poly = " ".join(f"{x:.1f},{y:.1f}" for x, y in top_pts + bot_pts[::-1])
    out.append(f'<g clip-path="url(#{cid})"><polygon points="{poly}" fill="{SERIES}" fill-opacity="0.12"/>')
    d, started = [], False
    for s, md, mn, mx, _ in rows:
        if md == math.inf:
            break
        d.append(("M" if not started else "L") + f"{X(s):.1f},{Y(md):.1f}")
        started = True
    out.append(f'<path d="{" ".join(d)}" fill="none" stroke="{SERIES}" stroke-width="2.5" '
               f'stroke-linejoin="round" stroke-linecap="round"/></g>')
    s, md, mn, mx, reached = rows[-1]
    if md <= YMAX:
        x, y = X(s), Y(md)
        # 끝 라벨은 띠와 겹치지 않게 오른쪽 위 빈칸에 두고 가는 선으로 끝점과 잇는다
        ly = Y(YMAX * 0.93)
        out.append(f'<line x1="{x:.1f}" y1="{ly + 34:.1f}" x2="{x:.1f}" y2="{y - 8:.1f}" stroke="{MUTED}" stroke-width="1"/>')
        out.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="5" fill="{SERIES}" stroke="{SURFACE}" stroke-width="2"/>')
        out.append(text(x - 10, ly, f"100스테이지 중앙값 {fmt(md)}시간", 18, INK, "end", 600))
        slow = "못 감" if mx == math.inf else f"{fmt(mx)}시간"
        out.append(text(x - 10, ly + 24, f"가장 빠름 {fmt(mn)}시간 · 가장 느림 {slow}", 16, INK2, "end"))
    for k, line in enumerate(note_lines):
        out.append(text(LEFT + 8, y0 + 26 + 24 * k, line, 17 if k == 0 else 16, INK if k == 0 else INK2,
                        weight=600 if k == 0 else 400))
    return out


def table(rep, names):
    """문서에 넣을 표 (그래프와 같은 계산). 칸: 중앙값 (가장 빠름~가장 느림), 단위 시간."""
    variants = rep["variants"]
    max_stage = rep.get("max_stage", 100)
    cols = {nm: per_stage(variants[nm]["results"], max_stage) for nm in names}
    lines = ["| 스테이지 | " + " | ".join(variants[nm]["config"]["name"] for nm in names) + " |",
             "|---|" + "---|" * len(names)]
    for s in range(10, max_stage + 1, 10):
        cells = []
        for nm in names:
            _, md, mn, mx, reached = cols[nm][s - 1]
            n = len(variants[nm]["results"])
            cell = f"{'못 감' if md == math.inf else fmt(md)} ({fmt(mn)}~{'못 감' if mx == math.inf else fmt(mx)})"
            if reached < n:
                cell += f", {n - reached}/{n}회 못 감"
            cells.append(cell)
        lines.append(f"| {s} | " + " | ".join(cells) + " |")
    return "\n".join(lines)


def main():
    if sys.argv[1] == "--table":
        rep = json.load(open(sys.argv[2], encoding="utf-8"))
        print(table(rep, sys.argv[3].split(",") if len(sys.argv) > 3 else list(rep["variants"])))
        return
    src, dst = sys.argv[1], sys.argv[2]
    names = sys.argv[3].split(",") if len(sys.argv) > 3 else None
    rep = json.load(open(src, encoding="utf-8"))
    max_stage = rep.get("max_stage", 100)
    max_hours = rep.get("max_hours", 48)
    variants = rep["variants"]
    names = names or list(variants)
    n = len(variants[names[0]]["results"])
    body = []
    for i, nm in enumerate(names):
        v = variants[nm]
        rows = per_stage(v["results"], max_stage)
        notes = []
        s, md, mn, mx, reached = rows[-1]
        if md > YMAX:
            notes = [f"100스테이지 중앙값 {'못 감' if md == math.inf else fmt(md) + '시간'} (그래프 위로 벗어남)",
                     f"{n}회 중 {n - reached}회는 {max_hours:g}시간 안에 100스테이지에 못 감 · 가장 빠름 {fmt(mn)}시간"]
        body += panel(i, v["config"]["name"], rows, n, max_stage, notes)
    last_axis_y = TOP + (len(names) - 1) * PANEL_H + 46 + PLOT_H + 56
    body.append(text(W - RIGHT, last_axis_y, "스테이지", 17, MUTED, "end"))
    head = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" font-family="{FONT}">',
        "<title>100스테이지까지 걸리는 시간</title>",
        f"<desc>밸런스 시뮬레이션 {n}회. 조정안마다 스테이지별 도달 시간의 중앙값(선)과 가장 빠른~느린 회차(띠).</desc>",
        f'<rect width="{W}" height="{H}" fill="{SURFACE}"/>',
        text(LEFT, 58, "100스테이지까지 걸리는 시간", 32, INK, weight=700),
        text(LEFT, 96, f"밸런스 시뮬레이션 {n}회 · 선은 중앙값, 연한 띠는 가장 빠른~가장 느린 회차 (뽑기 운 차이)", 18, INK2),
        text(LEFT, 122, "앱을 켜 두고 계속 플레이한다고 가정 (오프라인 보상 제외) · 세로축 10시간 위는 잘림", 18, INK2),
    ]
    with open(dst, "w", encoding="utf-8") as f:
        f.write("\n".join(head + body + ["</svg>"]))


if __name__ == "__main__":
    main()
