#!/usr/bin/env python3
"""MVP 밸런스 시뮬레이터.

Docs/01_game_design.md의 수치로 "켜 두고 계속 플레이하는" 플레이어를 흉내 내서
스테이지별 도달 시간, 원·루비 흐름, 스탯·장비 성장을 계산한다.
A = 채택안 (D64, 문서 v5 수치). draft = 이전 문서(v4) 수치, B = 비교용 조정안.

실행 (프로젝트 루트에서):
    python3 -I Tools/balance/sim_mvp.py                          # 채택안 A, 10회
    python3 -I Tools/balance/sim_mvp.py --variant all --runs 20 --max-hours 60 --jobs 8 --json out.json
    python3 -I Tools/balance/sim_mvp.py --variant A --set monster.hp_g=1.17   # 수치 하나 바꿔 보기
    그래프·표: Tools/balance/report_chart.py (보고서 Docs/04_balance_sim.md)

- 수치는 DRAFT(이전 문서 v4)와 VARIANTS(채택안 A·조정안 B)에 있다.
- 문서에 아직 없는 값은 ASSUMPTIONS에 모아 두었다 (보고서에 그대로 싣는다).
- 게임 코드가 아니라 숫자 검증용 도구다. 게임의 공식은 나중에 Unity 쪽 순수 C# 전투 계산에 둔다.
"""
import argparse
import copy
import json
import math
import random
import statistics

GRADES = ["일반", "희귀", "에픽", "유니크", "레전더리", "초월"]
STAT_KO = {"atk": "공격력", "hp": "체력", "crit_rate": "치명타 확률", "crit_dmg": "치명타 피해",
           "atk_speed": "공격 속도", "move_speed": "이동 속도", "won_gain": "원 획득량", "exp_gain": "경험치 획득량"}
COMP_KEY = {"atk": "atk_base", "hp": "hp_base", "crit_rate": "cr", "crit_dmg": "cd", "atk_speed": "aspd",
            "move_speed": "ms", "won_gain": "wg", "exp_gain": "eg"}

# ------------------------------------------------------------------ 이전 초안: 문서 v4 수치 (비교용)
DRAFT = {
    "name": "이전 초안 (문서 v4)",
    "stats": {
        # 기본값, 1레벨당, 첫 강화 비용(원), 비용 증가율, 최대 레벨
        "atk":        {"base": 10.0,  "step": 2.0,   "cost0": 10,  "growth": 1.05,  "max": None},
        "hp":         {"base": 100.0, "step": 20.0,  "cost0": 10,  "growth": 1.05,  "max": None},
        "crit_rate":  {"base": 0.0,   "step": 0.001, "cost0": 100, "growth": 1.052, "max": 1000},
        "crit_dmg":   {"base": 1.5,   "step": 0.01,  "cost0": 100, "growth": 1.052, "max": None},
        "atk_speed":  {"base": 1.0,   "step": 0.02,  "cost0": 100, "growth": 1.10,  "max": 100},
        "move_speed": {"base": 1.0,   "step": 0.01,  "cost0": 100, "growth": 1.10,  "max": 100},
        "won_gain":   {"base": 1.0,   "step": 0.01,  "cost0": 200, "growth": 1.15,  "max": 100},
        "exp_gain":   {"base": 1.0,   "step": 0.01,  "cost0": 200, "growth": 1.15,  "max": 100},
    },
    # 스탯 이름 -> [N, M]: 강화 증가분이 N레벨마다 M배 (초안에는 없음)
    "milestone": {},
    "sp": {"atk": 0.01, "hp": 0.01, "crit_dmg": 0.01},  # D60: 1 SP당 +1%, +1%, +1%p
    "monster": {"hp0": 30.0, "hp_g": 1.12, "atk0": 5.0, "atk_g": 1.10, "won0": 3.0, "won_g": 1.09,
                "exp0": 2.0, "exp_g": 1.08, "boss_hp": 10.0, "boss_atk": 2.0, "boss_won": 5.0,
                "boss_exp": 5.0, "kills": 10, "boss_time": 30.0},
    "exp_need": [20.0, 1.12],
    "equip": {"eq0": 10.0, "eq_g": 1.3, "own_ratio": 0.25, "enh_step": 0.02, "own_mile": 1.5, "enh_max": 500,
              # 등급별 강화 첫 비용은 문서에 없음 (가정)
              "enh_cost0": [100, 400, 1600, 6400, 25600, 102400], "enh_g": 1.06},
    "gacha": {"grade_p": [0.50, 0.30, 0.14, 0.05, 0.009, 0.001], "tier_p": [0.50, 0.30, 0.15, 0.05],
              "cost10": 300,
              # D79 천장 (2026-12-22 시뮬레이터에 추가): 마지막 레전더리 이상 뒤 100번째 뽑기는 레전더리 이상을 원래 비율로
              "pity": 100, "pity_min": 4},
    "ruby": {"start": 300, "stage": 20, "stage10": 100,
             # 아래는 문서에 수치가 없음 (가정)
             "daily": 100, "level_every": 10, "level": 50, "collect": [5, 10, 20, 50, 100, 200]},
    "drop": {"normal": 0.0001, "boss": 0.01, "grade_p": [0.75, 0.25, 0.0, 0.0, 0.0, 0.0]},   # D83 (예전 가정 70/25/5)
}

# ------------------------------------------------------------------ 시뮬레이터 가정 (문서에 아직 없는 값·행동)
def _grade_rates(ps):
    names = ("일반", "희귀", "에픽", "유니크", "레전더리", "초월")
    return " · ".join(f"{n} {p * 100:g}%" for n, p in zip(names, ps) if p > 0)


# 뽑기·드롭 줄은 위 설정값에서 만든다 (설정을 바꾸면 보고서 글도 따라 바뀌게 — 2026-12-22 검토)
ASSUMPTIONS = [
    "계속 켜 두고 플레이한다 (오프라인 보상 없음). 시간은 실제 플레이 시간",
    "몬스터·보스는 1초에 1번 공격, 한 번에 1마리와 싸운다. 치명타는 운 대신 평균값으로 계산",
    "몬스터 사이 이동 시간: 이동 속도 100%일 때 1.5초",
    "스테이지를 시작할 때 체력 가득. 사망하면 2초 뒤 그 스테이지 처음부터",
    "자동 보스 도전: 10마리를 잡으면 도전, 실패하면 자동 사냥하다가 이길 수 있을 때 다시 도전",
    "원 쓰는 방식: 다음 보스를 잡는 데 가장 도움이 되는 것(+원·경험치 획득량, 이동 속도)을 비용 대비로 골라 산다. "
    "더 좋은 것을 사려고 모으기도 한다. 100레벨 보상·구간 배율이 있으면 그 지점까지 한꺼번에 사는 것도 비교한다",
    "SP는 공격력 → 체력 → 치명타 피해 순서로 하나씩",
    f"루비는 {DRAFT['gacha']['cost10']}개가 모이면 바로 10회 뽑기 (천장: 마지막 레전더리 이상 뒤 {DRAFT['gacha']['pity']}번째 뽑기는 "
    f"레전더리 이상, D79). 같은 장비 4개는 바로 합성 (장착 중인 장비도 재료로 씀 — 게임은 1개를 남김, D83), 가장 센 장비를 장착",
    "장비 강화 첫 비용(등급별): 100 · 400 · 1,600 · 6,400 · 25,600 · 102,400원, 증가율 ×1.06",
    f"드롭: 일반 몬스터 {DRAFT['drop']['normal'] * 100:g}%, 보스 {DRAFT['drop']['boss'] * 100:g}% (임시값 D50), "
    f"드롭 등급 {_grade_rates(DRAFT['drop']['grade_p'])} (D83)",
    "루비: 일일 퀘스트 24시간마다 100, 레벨 10마다 50, 도감 첫 등록 등급별 5·10·20·50·100·200. "
    "업적(전체 퀘스트) 루비는 수치가 없어 넣지 않음",
]
W_WON, W_EXP, W_MS = 0.6, 0.2, 0.3      # 원 쓰는 방식의 경제 가중치
SOFTMIN_K = 4.0
DEATH_PENALTY = 2.0
WON_CAP = 1e52                           # 원 상한 9,999극… (10⁵² − 1, D65). double로는 1e52와 같음
TRAVEL_BASE = 1.5
MOB_HIT_PER_SEC = 1.0


def derive(base, name, changes):
    """base를 복사해서 changes({"monster.atk_g": 1.08, ...})를 적용한다."""
    cfg = copy.deepcopy(base)
    cfg["name"] = name
    for path, value in changes.items():
        node = cfg
        keys = path.split(".")
        for k in keys[:-1]:
            node = node.setdefault(k, {})
        node[keys[-1]] = value
    return cfg


# 보고서(Docs/04_balance_sim.md)와 함께 본다. A는 채택안 (D64) = 지금 문서(v5) 수치
_MILESTONE = {"milestone.atk": [10, 1.3], "milestone.hp": [10, 1.3], "milestone.crit_dmg": [10, 1.3]}
VARIANTS = {
    "draft": DRAFT,
    # 채택 (D64): 원 스탯 구간 배율 + 장비 등급 차이 줄이기 + 몬스터 성장 올리기
    "A": derive(DRAFT, "조정안 A (채택, D64)", {**_MILESTONE, "equip.eq_g": 1.2,
                                       "monster.hp_g": 1.16, "monster.atk_g": 1.13}),
    # 장비 등급 차이는 그대로 두는 안
    "B": derive(DRAFT, "조정안 B (장비 그대로)", {**_MILESTONE, "monster.hp_g": 1.18, "monster.atk_g": 1.15}),
}


def softmin(a, b, k=SOFTMIN_K):
    m = min(a, b)
    return m - math.log(math.exp(-k * (a - m)) + math.exp(-k * (b - m))) / k


class Player:
    def __init__(self, cfg, rng):
        self.cfg, self.rng = cfg, rng
        self.pity = 0   # 마지막 레전더리 이상 뒤 뽑은 횟수 (D79)
        self.S, self.mile, self.E = cfg["stats"], cfg["milestone"], cfg["equip"]
        self.lv = {k: 0 for k in self.S}
        self.sp = {k: 0 for k in cfg["sp"]}
        self.sp_order = list(cfg["sp"])
        self.level, self.exp, self.sp_next = 1, 0.0, 0
        self.won, self.ruby = 0.0, cfg["ruby"]["start"]
        # unlocked는 등록 순서를 지키는 dict (set은 실행마다 순서가 달라져 결과가 미세하게 바뀔 수 있음)
        self.count, self.enh, self.unlocked = {}, {}, {}
        self.ver, self._cache = 0, None
        self.wait_cost, self.wait_ver = 0.0, -1
        self.boss_hp = self.boss_atk = 1.0
        self.log = {"won_earned": 0.0, "won_spent": {}, "ruby_in": {}, "pulls": 0, "drops": 0, "merges": 0,
                    "deaths": 0, "boss_fail": 0, "boss_fail_reason": {"time": 0, "hp": 0}, "max_won": 0.0}

    def changed(self):
        self.ver += 1

    # -------------------------------------------------- 스탯·장비 공식
    def val(self, name, lv=None):
        s = self.S[name]
        lv = self.lv[name] if lv is None else lv
        inc = s["step"] * lv
        m = self.mile.get(name)
        if m:
            inc *= m[1] ** (lv // m[0])
        return s["base"] + inc

    def stat_cost(self, name, lv, n=1):
        s = self.S[name]
        r = s["growth"]
        return s["cost0"] * r ** lv * (r ** n - 1) / (r - 1)

    def equip_pct(self, r, e):
        E = self.E
        return E["eq0"] * E["eq_g"] ** r * (1 + E["enh_step"] * e) / 100.0

    def own_pct(self, r, e):
        E = self.E
        return (E["eq0"] * E["eq_g"] ** r * E["own_ratio"] * (1 + E["enh_step"] * e)
                * E["own_mile"] ** (e // 100) / 100.0)

    def enh_cost(self, r, e, n=1):
        g = self.E["enh_g"]
        return self.E["enh_cost0"][r // 4] * g ** e * (g ** n - 1) / (g - 1)

    def equipped(self, slot):
        best = None
        for (sl, r), c in self.count.items():
            if sl == slot and c > 0:
                v = self.equip_pct(r, self.enh.get((sl, r), 0))
                if best is None or v > best[1]:
                    best = (r, v)
        return best

    def comp(self):
        ew, ea = self.equipped("weapon"), self.equipped("armor")
        own = {"weapon": 0.0, "armor": 0.0}
        for (sl, r) in self.unlocked:
            own[sl] += self.own_pct(r, self.enh.get((sl, r), 0))
        sp = self.cfg["sp"]
        return {
            "atk_base": self.val("atk"), "hp_base": self.val("hp"),
            "sp_atk": self.sp["atk"] * sp["atk"], "sp_hp": self.sp["hp"] * sp["hp"],
            "cd": self.val("crit_dmg"), "sp_cd": self.sp["crit_dmg"] * sp["crit_dmg"],
            "cr": min(1.0, self.val("crit_rate")), "aspd": self.val("atk_speed"), "ms": self.val("move_speed"),
            "wg": self.val("won_gain"), "eg": self.val("exp_gain"),
            "eq_w": ew[1] if ew else 0.0, "eq_a": ea[1] if ea else 0.0,
            "eq_w_r": ew[0] if ew else -1, "eq_a_r": ea[0] if ea else -1,
            "own_w": own["weapon"], "own_a": own["armor"]}

    @staticmethod
    def derived(c):
        atk = c["atk_base"] * (1 + c["sp_atk"]) * (1 + c["eq_w"]) * (1 + c["own_w"])
        hp = c["hp_base"] * (1 + c["sp_hp"]) * (1 + c["eq_a"]) * (1 + c["own_a"])
        crit = 1 + c["cr"] * (c["cd"] + c["sp_cd"] - 1)
        hit = atk * crit
        return {"atk": atk, "hp": hp, "crit": crit, "hit": hit, "dps": hit * c["aspd"]}

    def state(self):
        if self._cache is None or self._cache[0] != self.ver:
            c = self.comp()
            self._cache = (self.ver, c, self.derived(c))
        return self._cache[1], self._cache[2]

    # -------------------------------------------------- 원 쓰기
    def utility(self, c):
        d = self.derived(c)
        bt = self.cfg["monster"]["boss_time"]
        a = math.log(bt * d["dps"] / self.boss_hp)                       # 제한 시간 안에 잡을 여유
        b = math.log(d["hp"] * d["dps"] / (self.boss_atk * self.boss_hp))  # 잡는 동안 버틸 여유
        return softmin(a, b) + W_WON * math.log(c["wg"]) + W_EXP * math.log(c["eg"]) + W_MS * math.log(c["ms"])

    def candidates(self, c):
        out = []
        for name, s in self.S.items():
            lv = self.lv[name]
            if s["max"] is not None and lv >= s["max"]:
                continue
            steps = [1]
            m = self.mile.get(name)
            if m and m[0] - lv % m[0] > 1:
                steps.append(m[0] - lv % m[0])
            key = COMP_KEY[name]
            for n in steps:
                if s["max"] is not None:
                    n = min(n, s["max"] - lv)
                c2 = dict(c)
                c2[key] = c[key] + self.val(name, lv + n) - self.val(name, lv)
                if name == "crit_rate":
                    c2[key] = min(1.0, c2[key])
                out.append((("stat", name, n), self.stat_cost(name, lv, n), c2))
        emax = self.E["enh_max"]
        for (slot, r) in self.unlocked:
            e = self.enh.get((slot, r), 0)
            if e >= emax:
                continue
            steps = [1]
            if 100 - e % 100 > 1:
                steps.append(100 - e % 100)
            ok, ek, rk = ("own_w", "eq_w", "eq_w_r") if slot == "weapon" else ("own_a", "eq_a", "eq_a_r")
            for n in steps:
                n = min(n, emax - e)
                c2 = dict(c)
                c2[ok] = c[ok] + self.own_pct(r, e + n) - self.own_pct(r, e)
                new_eq = self.equip_pct(r, e + n)
                if c[rk] == r or (self.count.get((slot, r), 0) > 0 and new_eq > c[ek]):
                    c2[ek] = new_eq
                out.append((("enh", (slot, r), n), self.enh_cost(r, e, n), c2))
        return out

    def spend(self):
        if self.wait_ver == self.ver and self.won < self.wait_cost:
            return
        while True:
            c, _ = self.state()
            u0 = self.utility(c)
            best = None
            for key, cost, c2 in self.candidates(c):
                gain = self.utility(c2) - u0
                if gain > 0 and (best is None or gain / cost > best[0]):
                    best = (gain / cost, key, cost)
            if best is None or best[2] > self.won:
                self.wait_ver, self.wait_cost = self.ver, (best[2] if best else float("inf"))
                return
            _, key, cost = best
            self.won -= cost
            if key[0] == "stat":
                self.lv[key[1]] += key[2]
                cat = key[1]
            else:
                self.enh[key[1]] = self.enh.get(key[1], 0) + key[2]
                cat = "equip_enh"
            self.log["won_spent"][cat] = self.log["won_spent"].get(cat, 0.0) + cost
            self.changed()

    # -------------------------------------------------- 보상
    def add_won(self, amount):
        amount *= self.val("won_gain")
        self.log["won_earned"] += amount
        self.won = min(WON_CAP, self.won + amount)
        self.log["max_won"] = max(self.log["max_won"], self.won)

    def add_ruby(self, n, src):
        self.ruby += n
        self.log["ruby_in"][src] = self.log["ruby_in"].get(src, 0) + n

    def add_exp(self, amount):
        self.exp += amount * self.val("exp_gain")
        need0, g = self.cfg["exp_need"]
        R = self.cfg["ruby"]
        while self.exp >= need0 * g ** (self.level - 1):
            self.exp -= need0 * g ** (self.level - 1)
            self.level += 1
            self.sp[self.sp_order[self.sp_next % len(self.sp_order)]] += 1
            self.sp_next += 1
            if self.level % R["level_every"] == 0:
                self.add_ruby(R["level"], "level")
            self.changed()

    def register(self, slot, r):
        if (slot, r) not in self.unlocked:
            self.unlocked[(slot, r)] = True
            self.add_ruby(self.cfg["ruby"]["collect"][r // 4], "collection")

    def gain_item(self, slot, r):
        self.count[(slot, r)] = self.count.get((slot, r), 0) + 1
        self.register(slot, r)
        changed = True
        while changed:
            changed = False
            for (sl, rr), n in list(self.count.items()):
                if n >= 4 and rr < 23:
                    self.count[(sl, rr)] = n - 4
                    self.count[(sl, rr + 1)] = self.count.get((sl, rr + 1), 0) + 1
                    self.register(sl, rr + 1)
                    self.log["merges"] += 1
                    changed = True
        self.changed()

    def random_item(self, grade_p):
        return self.item_of_grade(self.rng.choices(range(6), weights=grade_p)[0])

    def item_of_grade(self, g):
        step = self.rng.choices(range(4), weights=self.cfg["gacha"]["tier_p"])[0]   # 0 = 4단계(낮음)
        return self.rng.choice(["weapon", "armor"]), g * 4 + step

    def gacha(self):
        """10회씩 뽑는다. 천장(D79)은 한 번씩 센다 — GameSession.Gacha·PickAtLeast와 같은 규칙."""
        G = self.cfg["gacha"]
        pity, low = G.get("pity", 0), G.get("pity_min", 4)
        while self.ruby >= G["cost10"]:
            self.ruby -= G["cost10"]
            self.log["pulls"] += 10
            for _ in range(10):
                self.pity += 1
                if pity > 0 and self.pity >= pity:
                    g = self.rng.choices(range(low, 6), weights=G["grade_p"][low:])[0]
                    self.log["pity"] = self.log.get("pity", 0) + 1
                else:
                    g = self.rng.choices(range(6), weights=G["grade_p"])[0]
                if g >= low:
                    self.pity = 0
                self.gain_item(*self.item_of_grade(g))


def monster(cfg, s, boss=False):
    M = cfg["monster"]
    hp = M["hp0"] * M["hp_g"] ** (s - 1)
    atk = M["atk0"] * M["atk_g"] ** (s - 1)
    won = M["won0"] * M["won_g"] ** (s - 1)
    exp = M["exp0"] * M["exp_g"] ** (s - 1)
    if boss:
        return hp * M["boss_hp"], atk * M["boss_atk"], won * M["boss_won"], exp * M["boss_exp"]
    return hp, atk, won, exp


def snapshot(p, t):
    c, d = p.state()
    best = {}
    for (slot, r) in p.unlocked:
        best[slot] = max(best.get(slot, -1), r)
    name = lambda r: f"{GRADES[r // 4]} {4 - r % 4}단계"
    return {
        "hours": t / 3600, "level": p.level, "won": p.won, "ruby": p.ruby,
        "stat_lv": dict(p.lv), "sp": dict(p.sp),
        "atk": d["atk"], "hp": d["hp"], "dps": d["dps"],
        # 공격력·체력이 어디서 왔는지 (곱하는 배수)
        "atk_parts": {"stat": c["atk_base"], "sp": 1 + c["sp_atk"], "equip": 1 + c["eq_w"], "own": 1 + c["own_w"],
                      "crit": d["crit"], "aspd": c["aspd"]},
        "hp_parts": {"stat": c["hp_base"], "sp": 1 + c["sp_hp"], "equip": 1 + c["eq_a"], "own": 1 + c["own_a"]},
        "crit_rate": c["cr"], "crit_dmg": c["cd"] + c["sp_cd"],
        "best_owned": {k: name(v) for k, v in best.items()},
        "equipped": {"weapon": name(c["eq_w_r"]) if c["eq_w_r"] >= 0 else None,
                     "armor": name(c["eq_a_r"]) if c["eq_a_r"] >= 0 else None},
        "kinds": len(p.unlocked),
        "enh_max": max(p.enh.values(), default=0),
        "enh_total": sum(p.enh.values()),
        "next_cost": {k: p.stat_cost(k, p.lv[k]) for k in ("atk", "hp", "crit_rate", "crit_dmg")},
    }


def simulate(cfg, seed, max_stage=100, max_hours=48.0):
    rng = random.Random(seed)
    p = Player(cfg, rng)
    M, R = cfg["monster"], cfg["ruby"]
    t, next_daily = 0.0, 0.0
    stage, kills, farming, hp_now = 1, 0, False, None
    first_clear, snaps = {}, {}
    fails, deaths = {}, {}

    def enter(s):
        p.boss_hp, p.boss_atk = monster(cfg, s, boss=True)[:2]
        p.changed()

    enter(stage)
    while stage <= max_stage and t < max_hours * 3600:
        if t >= next_daily:
            p.add_ruby(R["daily"], "daily")
            next_daily += 86400
        p.gacha()
        p.spend()
        c, d = p.state()
        if hp_now is None:
            hp_now = d["hp"]
        travel = TRAVEL_BASE / c["ms"]
        bhp, batk, bwon, bexp = monster(cfg, stage, boss=True)
        boss_t = bhp / d["dps"]
        can_beat = boss_t <= M["boss_time"] and d["hp"] > batk * MOB_HIT_PER_SEC * boss_t
        if (not farming and kills >= M["kills"]) or (farming and can_beat):
            t += travel
            if can_beat:
                t += boss_t
                p.add_won(bwon)
                p.add_exp(bexp)
                if rng.random() < cfg["drop"]["boss"]:
                    p.log["drops"] += 1
                    p.gain_item(*p.random_item(cfg["drop"]["grade_p"]))
                if stage not in first_clear:
                    first_clear[stage] = t
                    p.add_ruby(R["stage10"] if stage % 10 == 0 else R["stage"], "stage")
                    if stage % 10 == 0:
                        snaps[stage] = snapshot(p, t)
                stage += 1
                enter(stage)
                farming = False
            else:
                t += min(M["boss_time"], d["hp"] / (batk * MOB_HIT_PER_SEC))
                p.log["boss_fail"] += 1
                # 실패 이유: 제한 시간 안에 못 잡음(time) / 잡기 전에 쓰러짐(hp)
                p.log["boss_fail_reason"]["time" if boss_t > M["boss_time"] else "hp"] += 1
                fails[stage] = fails.get(stage, 0) + 1
                farming = True
            kills, hp_now = 0, None
            continue
        mhp, matk, mwon, mexp = monster(cfg, stage)
        hits = max(1, math.ceil(mhp / d["hit"]))
        fight = hits / c["aspd"]
        t += travel + fight
        hp_now -= matk * MOB_HIT_PER_SEC * max(0.0, fight - 1.0 / c["aspd"])
        if hp_now <= 0:
            p.log["deaths"] += 1
            deaths[stage] = deaths.get(stage, 0) + 1
            t += DEATH_PENALTY
            kills, hp_now = 0, None
            continue
        kills += 1
        p.add_won(mwon)
        p.add_exp(mexp)
        if rng.random() < cfg["drop"]["normal"]:
            p.log["drops"] += 1
            p.gain_item(*p.random_item(cfg["drop"]["grade_p"]))
    return {"seed": seed, "hours": t / 3600, "reached": stage - 1, "first_clear": first_clear,
            "snapshots": snaps, "final": snapshot(p, t), "log": p.log, "boss_fail_by_stage": fails,
            "deaths_by_stage": deaths}


def median_inf(xs):
    """못 간 회차는 무한대로 보고 중앙값을 낸다 (못 간 회차를 빼면 결과가 좋게 보이므로)."""
    return statistics.median(xs)


def summarize(name, results, max_stage):
    out = {"name": name, "runs": len(results), "checkpoints": {}}
    for s in range(10, max_stage + 1, 10):
        hs = [r["first_clear"][s] / 3600 if s in r["first_clear"] else math.inf for r in results]
        done = [h for h in hs if h != math.inf]
        out["checkpoints"][s] = {"reached": len(done), "median": median_inf(hs),
                                 "min": min(done) if done else math.inf, "max": max(hs)}
    out["reached_median"] = statistics.median(r["reached"] for r in results)
    return out


def fmt_h(h):
    return "못 감" if h == math.inf else f"{h:.2f}"


def print_summary(cfg, results, max_stage, max_hours):
    sm = summarize(cfg["name"], results, max_stage)
    n = len(results)
    print(f"\n== {cfg['name']} ({n}회, 최대 {max_hours:g}시간) ==")
    print("  스테이지  도달   중앙값(시간)  가장 빠름~가장 느림")
    for s, v in sm["checkpoints"].items():
        print(f"  {s:>6}  {v['reached']:>2}/{n}  {fmt_h(v['median']):>10}  {fmt_h(v['min'])}~{fmt_h(v['max'])}")
    med = lambda xs: statistics.median(xs)
    print(f"  {max_hours:g}시간 안에 도달한 스테이지 중앙값 {sm['reached_median']}")
    print(f"  보스 실패 {med([r['log']['boss_fail'] for r in results]):.0f}회, "
          f"사망 {med([r['log']['deaths'] for r in results]):.0f}회, "
          f"뽑기 {med([r['log']['pulls'] for r in results]):.0f}회 (중앙값)")
    return sm


def parse_set(items):
    changes = {}
    for it in items or []:
        k, v = it.split("=", 1)
        changes[k] = json.loads(v)
    return changes


def _job(args):
    name, changes, seed, max_stage, max_hours = args
    return name, simulate(config_for(name, changes), seed, max_stage, max_hours)


def config_for(name, changes):
    cfg = VARIANTS[name]
    if changes:
        cfg = derive(cfg, cfg["name"] + " + " + ", ".join(f"{k}={v}" for k, v in changes.items()), changes)
    return cfg


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--variant", default="A", help="A(채택안), draft(이전 v4), B 또는 all")
    ap.add_argument("--runs", type=int, default=10, help="회차 수 (뽑기 운이 회차마다 다름)")
    ap.add_argument("--max-stage", type=int, default=100)
    ap.add_argument("--max-hours", type=float, default=48.0)
    ap.add_argument("--set", action="append", help='수치 바꿔 보기: 예) --set monster.atk_g=1.08 --set milestone.atk=[25,2]')
    ap.add_argument("--jobs", type=int, default=1, help="동시에 돌릴 프로세스 수 (예: 8)")
    ap.add_argument("--json", default=None, help="결과를 JSON으로 저장 (report_chart.py 입력)")
    args = ap.parse_args()
    names = list(VARIANTS) if args.variant == "all" else [args.variant]
    changes = parse_set(args.set)
    jobs = [(nm, changes, seed, args.max_stage, args.max_hours) for nm in names for seed in range(1, args.runs + 1)]
    if args.jobs > 1:
        from multiprocessing import Pool   # macOS는 spawn 방식이라 이 파일이 다시 import됨 → main 보호 필수
        with Pool(args.jobs) as pool:
            out = pool.map(_job, jobs, chunksize=1)
    else:
        out = [_job(j) for j in jobs]
    report = {"assumptions": ASSUMPTIONS, "max_stage": args.max_stage, "max_hours": args.max_hours, "variants": {}}
    for nm in names:
        cfg = config_for(nm, changes)
        results = [r for k, r in out if k == nm]
        sm = print_summary(cfg, results, args.max_stage, args.max_hours)
        report["variants"][nm] = {"config": cfg, "summary": sm, "results": results}
    if args.json:
        with open(args.json, "w", encoding="utf-8") as f:
            json.dump(report, f, ensure_ascii=False, default=str)


if __name__ == "__main__":
    main()
