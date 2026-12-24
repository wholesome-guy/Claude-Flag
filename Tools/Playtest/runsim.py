"""Monte Carlo model of one Pirate run, built from the game's own numbers.
Time step 0.25 s of game time. Usage: python runsim.py [runs] [variant]
variant 'now' = current values, 'tuned' = proposed values."""
import random, sys, json, statistics as st

V = sys.argv[2] if len(sys.argv) > 2 else "now"
N = int(sys.argv[1]) if len(sys.argv) > 1 else 2000
DT = 0.25
import os
# Calibration (guesses about human play, not game data): enemy hit rate, player hit rate, enemies firing at once, how fast wave ships close while you fight, share of time you have a side on target.
ACC=float(os.environ.get("ACC",0.18)); HIT=float(os.environ.get("HIT",0.65)); SHOOTERS=int(os.environ.get("SH",3)); CLOSE=float(os.environ.get("CL",0.3)); ARC=float(os.environ.get("ARC",0.7))

# ---- game numbers (from code) ----
HULL = {0: dict(hp=220, cps=5, extra=2, cargo=100, speed=16.0),
        1: dict(hp=340, cps=7, extra=2, cargo=130, speed=15.0),
        2: dict(hp=480, cps=9, extra=3, cargo=160, speed=14.0)}
ENEMY_HP = {"S": 120, "M": 190, "L": 300}
ENEMY_CPS = {"S": 4, "M": 6, "L": 8}          # spec.cannonsPerSide - 1
MERCH_CPS = {"S": 2, "M": 2, "L": 3}
XP_KILL = {"S": 50, "M": 80, "L": 120}
NAVY_HP = [1.3, 1.15, 1.0]                      # Lion, Rhino, others
FIRST_MOMENT, INTERVAL = (45, 60) if V == "now" else (30, 60)
FIRST_DIST, NEXT_DIST, RAID_R = 1500, 1100, 380
WAVE_EVERY = 40.0
TIME_LIMIT = 600

def xp_to_next(L):
    return 40 + 18 * (L - 1) + 5 * (L - 1) ** 2

CARDS = [  # id, weight, minLevel, condition(loadout)
    ("guns", 1.2, 1, lambda L: L["extra"] < HULL[L["hull"]]["extra"]),
    ("autobroadside", 1.8, 1, lambda L: not L["autoB"]),
    ("autochase", 1.4, 1, lambda L: not L["autoC"]),
    ("autoswivel", 1.4, 1, lambda L: not L["autoS"]),
    ("automortar", 1.2, 4, lambda L: not L["autoM"] and L["hull"] > 0),
    ("spotter", 1.5, 1, lambda L: not L["spot"] and (L["autoB"] or L["autoC"] or L["autoS"] or L["autoM"])),
    ("longglass", 1, 1, lambda L: L["spot"]),
    ("hooks", 1 if V == "now" else 0.6, 1, lambda L: True),
    ("heavy", 1, 1, lambda L: True),
    ("reload", 1, 1, lambda L: True),
    ("fire", 0.8, 2, lambda L: not L["fire"]),
    ("ram", 1, 1, lambda L: not L["ram"]),
    ("ramplus", 1, 1, lambda L: L["ram"]),
    ("swivel", 1, 1, lambda L: not L["swiv"]),
    ("chase", 1, 2, lambda L: not L["chase"]),
    ("mortar", 1, 4, lambda L: not L["mortar"] and L["hull"] > 0),
    ("mortarrange", 1, 1, lambda L: L["mortar"]),
    ("hull", 1.4, 3, lambda L: L["hull"] < 2),
    ("planks", 1, 1, lambda L: True),
    ("winds", 1, 1, lambda L: True),
    ("rudder", 1 if V == "now" else 0.6, 1, lambda L: True),
    ("carpenter", 1, 1, lambda L: True),
    ("hold", 1 if V == "now" else 0.6, 1, lambda L: True),
    ("sailmaster", 1, 1, lambda L: True),
]

def score(cid, L, hp_frac, cargo_frac, level):
    """What the card is worth *to a player in this situation* (0..10)."""
    autos = L["autoB"] or L["autoC"] or L["autoS"] or L["autoM"]
    return {
        "autobroadside": 9, "automortar": 7.5, "autochase": 6.5, "autoswivel": 6,
        "hull": 7.5 if level >= 3 else 5, "heavy": 6, "reload": 6, "guns": 6,
        "planks": 9.5 if hp_frac < 0.5 else 5, "carpenter": 6.5 if hp_frac < 0.6 else 4.5,
        "fire": 5, "spotter": 3.5 if autos else 0, "longglass": 1,
        "hold": 6 if cargo_frac > 0.75 else 2.5, "hooks": 2, "winds": 3.5, "rudder": 2.5,
        "sailmaster": 3, "ram": 3, "ramplus": 3.5, "swivel": 2.5, "chase": 3, "mortar": 3,
        "mortarrange": 2.5,
    }[cid]

def roll(L, level, k=3):
    pool = [c for c in CARDS if level >= c[2] and c[3](L)]
    out = []
    while len(out) < k and pool:
        tot = sum(c[1] for c in pool)
        r = random.random() * tot
        for i, c in enumerate(pool):
            r -= c[1]
            if r <= 0 or i == len(pool) - 1:
                out.append(c[0]); pool.pop(i); break
    return out

def apply(cid, L):
    if cid == "guns": L["extra"] += 1
    elif cid == "autobroadside": L["autoB"] = True
    elif cid == "autochase": L["autoC"] = L["chase"] = True
    elif cid == "autoswivel": L["autoS"] = L["swiv"] = True
    elif cid == "automortar": L["autoM"] = L["mortar"] = True
    elif cid == "spotter": L["spot"] = True
    elif cid == "heavy": L["dmg"] *= 1.2
    elif cid == "reload": L["reload"] *= 0.85
    elif cid == "fire": L["fire"] = True
    elif cid == "ram": L["ram"] = True
    elif cid == "swivel": L["swiv"] = True
    elif cid == "chase": L["chase"] = True
    elif cid == "mortar": L["mortar"] = True
    elif cid == "hull": L["hull"] += 1
    elif cid == "planks": L["hpMul"] *= 1.2
    elif cid == "winds": L["speed"] *= 1.08
    elif cid == "carpenter": L["regen"] += 3
    elif cid == "hold": L["cargoBonus"] += 30
    elif cid == "sailmaster": L["trim"] *= 1.35; L["boost"] *= 1.15

def player_dps(L, n_enemies_close):
    """Expected hull damage per second the player deals while engaged."""
    h = HULL[L["hull"]]
    cannons = h["cps"] + L["extra"]
    hit = HIT                                   # balls that land, mid range, human aim
    reload = 3.2 * L["reload"]
    # A human keeps one side on target ~45% of the time; a gun crew fires both sides whenever abeam.
    arc = min(0.95, ARC * 1.6) if L["autoB"] else ARC
    dps = cannons * 9 * L["dmg"] * hit * arc / reload
    if L["chase"]: dps += (14 * L["dmg"] * 0.5 * (0.35 if L["autoC"] else 0.2)) / (1.6 * L["reload"])
    if L["swiv"]: dps += (22 * L["dmg"] * 0.5 * (0.4 if L["autoS"] else 0.15)) / (1.0 * L["reload"])
    if L["mortar"]: dps += (35 * L["dmg"] * 0.6 * (0.5 if L["autoM"] else 0.25) * min(2, n_enemies_close)) / (7 * L["reload"])
    if L["fire"]: dps *= 1.15
    if L["ram"]: dps += 1.2
    return dps

def enemy_dps(e):
    cps = MERCH_CPS[e["size"]] if e["merchant"] else ENEMY_CPS[e["size"]]
    per_volley = cps * 5 * (0.65 * ACC + 0.35 * 0.04)
    return per_volley * 0.5 / 7.0               # in arc about half the time, 7 s reload

def ship(size, mission, merchant=False, encounter=True):
    tough = 1 + 0.2 * (mission - 1)
    hp = ENEMY_HP[size] * (0.75 if merchant else random.choice(NAVY_HP)) * tough
    xp = XP_KILL[size] * (0.7 if merchant else 1) * tough
    return dict(size=size, hp=hp, xp=xp, merchant=merchant, enc=encounter, dist=0.0)

def encounter(mission):
    kind = random.choice(["Convoy", "Fleet", "Fort"])
    esc = "L" if mission >= 3 else "M" if mission == 2 else "S"
    if kind == "Convoy":
        es = [ship("L", mission, True), ship("M", mission, True), ship("S", mission, True),
              ship(esc, mission), ship("M", mission), ship("S", mission)]
    elif kind == "Fleet":
        es = [ship("L", mission), ship("M", mission), ship("M", mission), ship("S", mission)]
        if mission >= 2: es.append(ship("S", mission))
    else:
        tough = 1 + 0.2 * (mission - 1)
        fort = dict(size="L", hp=600 * tough, xp=200 * tough, merchant=False, enc=True, dist=0, fort=True)
        es = [fort, ship(esc, mission), ship("S", mission)]
    return kind, es

def run(policy_escape_after):
    L = dict(hull=0, extra=0, autoB=False, autoC=False, autoS=False, autoM=False, spot=False, fire=False,
             ram=False, swiv=False, chase=False, mortar=False, dmg=1.0, reload=1.0, hpMul=1.0, speed=1.0,
             regen=0, cargoBonus=0, trim=1.0, boost=1.0)
    maxhp = lambda: HULL[L["hull"]]["hp"] * L["hpMul"]
    hp = maxhp()
    level, xp, pending = 1, 0.0, 0
    t, mission, missions_done = 0.0, 1, 0
    dist_to_target = FIRST_DIST
    phase = "outbound"
    targets, wave_ships = [], []
    next_wave, next_moment = WAVE_EVERY, FIRST_MOMENT
    last_hit = -99
    between_until = -1
    cargo = 0
    gust_t = random.uniform(1.5, 3.5) + 2.9
    boost_until, boost_mul = -1, 1.0
    S = dict(sail=0, combat=0, low=0, crit=0, quiet=0, longest_quiet=0, longest_combat=0, first_combat=-1,
             first_level=-1, levels=[], moments=0, empty=0, wait=0.0, picks=[], dead=0, xp_combat=0, xp_skill=0,
             xp_loot=0, sunk=0, dmg_taken=0, outcome="", duration=0, missions=0, stretches=0, mission_times=[],
             level_at_end=1, peak_banked=0, hull_at_end=0, choose_time=0)
    q_run = c_run = 0.0
    pend_since = []
    mission_start = 0.0
    while True:
        t += DT
        # ---- movement / phase ----
        speed = HULL[L["hull"]]["speed"] * L["speed"] * (boost_mul if t < boost_until else 1.0)
        engaged = [e for e in targets + wave_ships if e["dist"] < 220]
        fighting = bool(engaged) or t - last_hit < 4
        escaping = missions_done >= policy_escape_after
        if phase == "outbound":
            dist_to_target -= speed * DT * (0.55 if engaged else 1.0)   # fighting wave ships slows the trip
            if dist_to_target <= RAID_R:
                phase = "raid"
                kind, targets = encounter(mission)
                for e in targets: e["dist"] = RAID_R
        elif phase == "raid":
            for e in targets: e["dist"] = max(120.0, e["dist"] - (speed + 8) * DT)
            if not targets:
                missions_done += 1
                S["mission_times"].append(round(t - mission_start))
                mission_start = t
                if escaping or missions_done >= policy_escape_after:
                    phase, dist_to_target = "home", 650 + random.uniform(-100, 200)
                else:
                    mission += 1
                    phase, dist_to_target = "outbound", NEXT_DIST
                    between_until = t + 5
        elif phase == "home":
            dist_to_target -= speed * DT * (0.5 if engaged else 1.0)
            # The haven is locked while pursuers are alive and close.
            if dist_to_target <= 90 and not any(w["dist"] < 300 for w in wave_ships):
                S["outcome"] = "escaped"; break
        # ---- waves ----
        if t >= next_wave:
            next_wave += WAVE_EVERY
            m = t / 60
            alive = len(targets) + len(wave_ships)
            n = min(1 + int(m / (2 if V == "now" else 3)) + random.randint(0, 1), 5 if V == "now" else 4, 18 - alive)
            for _ in range(max(0, n)):
                size = "M" if random.random() < min(1, m / (8 if V == "now" else 10)) else "S"
                w = ship(size, mission, encounter=False); w["dist"] = random.uniform(260, 340)
                w["closing"] = random.uniform(-1.5, 3.0)   # some catch up, some lose the scent
                wave_ships.append(w)
        if t > TIME_LIMIT and int(t / DT) % int(30 / DT) == 0:
            for _ in range(2):
                w = ship("M", mission, encounter=False); w["dist"] = 300; w["closing"] = 4.0
                wave_ships.append(w)
        for w in wave_ships:
            w["dist"] = max(110.0, w["dist"] - w["closing"] * DT - (speed * CLOSE * DT if fighting else 0))
        wave_ships = [w for w in wave_ships if w["dist"] < 700]
        # ---- combat ----
        engaged = [e for e in targets + wave_ships if e["dist"] < 220]
        if engaged:
            focus = min(engaged, key=lambda e: e["hp"])
            dealt = player_dps(L, len(engaged)) * DT
            focus["hp"] -= dealt
            if focus["hp"] <= 0:
                S["sunk"] += 1
                xp += focus["xp"]; S["xp_combat"] += focus["xp"]
                if focus in targets:
                    targets.remove(focus)
                    loot = {"L": 4, "M": 3, "S": 2}[focus["size"]] if focus["merchant"] else 1
                    if focus.get("fort"): loot = 8
                else:
                    wave_ships.remove(focus); loot = 0
                cap = HULL[L["hull"]]["cargo"] + L["cargoBonus"]
                got = min(cap - cargo, loot * random.randint(6, 14))
                cargo += got; xp += 3 * loot; S["xp_loot"] += 3 * loot
            incoming = sum(enemy_dps(e) for e in engaged[:SHOOTERS]) * DT
            if engaged and any(e.get("fort") for e in engaged): incoming += 8 * 0.45 / 5 * DT
            if incoming > 0:
                hp -= incoming; S["dmg_taken"] += incoming; last_hit = t
        if t - last_hit > 6:
            hp = min(maxhp(), hp + (4 + L["regen"]) * DT)
        if hp <= 0:
            S["outcome"] = "sunk"; break
        # ---- sailing skill: gust cycle + human trim ----
        gust_t -= DT
        if gust_t <= 0:
            gust_t = random.uniform(1.5, 3.5) + 1.3 + 0.6 * L["trim"] + 1.0
            if random.random() > (0.35 if fighting else 0.10):
                r = random.random()
                p_perfect = min(0.85, 0.6 * L["trim"])
                if r < p_perfect:
                    xp += 15; S["xp_skill"] += 15; boost_mul, boost_until = 1 + 0.3 * L["boost"], t + 5
                elif r < p_perfect + 0.3:
                    xp += 5; S["xp_skill"] += 5; boost_mul, boost_until = 1 + 0.12 * L["boost"], t + 3
                else:
                    boost_mul, boost_until = 0.85, t + 1.5
        # ---- levels ----
        while xp >= xp_to_next(level):
            xp -= xp_to_next(level); level += 1; pending += 1
            pend_since.append(t); S["levels"].append(round(t))
            if S["first_level"] < 0: S["first_level"] = round(t)
        S["peak_banked"] = max(S["peak_banked"], pending)
        if t >= next_moment:
            next_moment += INTERVAL
            S["moments"] += 1
            if pending == 0: S["empty"] += 1
            while pending > 0:
                offer = roll(L, level - pending + 1)
                frac = hp / maxhp()
                scores = [(score(c, L, frac, cargo / (HULL[L['hull']]['cargo'] + L['cargoBonus']), level), c) for c in offer]
                best = max(scores)
                if best[0] <= 3: S["dead"] += 1
                S["picks"].append((best[1], [c for _, c in scores]))
                hpfrac = hp / maxhp()
                apply(best[1], L)
                if best[1] in ("hull", "planks"): hp = maxhp() if best[1] == "planks" else hp + (maxhp() - hp) * 0.5
                pending -= 1
                S["wait"] += t - pend_since.pop(0)
                S["choose_time"] += 3.5
        # ---- timers ----
        frac = hp / maxhp()
        if fighting:
            S["combat"] += DT
            if S["first_combat"] < 0: S["first_combat"] = round(t)
            if c_run == 0: S["stretches"] += 1
            c_run += DT; S["longest_combat"] = max(S["longest_combat"], c_run)
        else:
            S["sail"] += DT; c_run = 0
        quiet = not any(e["dist"] < 400 for e in targets + wave_ships) and t - last_hit > 8
        if quiet:
            S["quiet"] += DT; q_run += DT; S["longest_quiet"] = max(S["longest_quiet"], q_run)
        else:
            q_run = 0
        if frac < 0.35: S["low"] += DT
        if frac < 0.15: S["crit"] += DT
        if t > 1500: S["outcome"] = "timeout"; break
    S["duration"] = round(t); S["missions"] = missions_done; S["level_at_end"] = level; S["hull_at_end"] = L["hull"]
    S["cargo"] = cargo
    return S

def summarize(rs, label):
    def med(k): return round(st.median(r[k] for r in rs), 1)
    def mean(k): return round(st.mean(r[k] for r in rs), 1)
    esc = sum(r["outcome"] == "escaped" for r in rs) / len(rs)
    picks, offered = {}, {}
    for r in rs:
        for p, off in r["picks"]:
            picks[p] = picks.get(p, 0) + 1
            for c in off: offered[c] = offered.get(c, 0) + 1
    out = dict(
        label=label, runs=len(rs), escape_rate=round(esc, 3),
        duration_med=med("duration"), missions_mean=mean("missions"),
        sail_med=med("sail"), combat_med=med("combat"), combat_share=round(st.median(r["combat"] / r["duration"] for r in rs), 2),
        quiet_med=med("quiet"), longest_quiet_med=med("longest_quiet"), longest_combat_med=med("longest_combat"),
        low_hp_med=med("low"), crit_hp_med=med("crit"), first_combat_med=med("first_combat"),
        first_level_med=med("first_level"), level_end_med=med("level_at_end"),
        moments_mean=mean("moments"), empty_moments_mean=mean("empty"), dead_offers_mean=mean("dead"),
        cards_mean=round(st.mean(len(r["picks"]) for r in rs), 1), peak_banked_med=med("peak_banked"),
        level_wait_per_level=round(st.mean(r["wait"] / max(1, len(r["picks"])) for r in rs), 1),
        xp_combat_mean=mean("xp_combat"), xp_skill_mean=mean("xp_skill"), xp_loot_mean=mean("xp_loot"),
        sunk_mean=mean("sunk"), dmg_taken_mean=mean("dmg_taken"), cargo_mean=mean("cargo"),
        hull_upgraded=round(sum(r["hull_at_end"] > 0 for r in rs) / len(rs), 2),
        mission_time_med=round(st.median(x for r in rs for x in r["mission_times"]), 0) if any(r["mission_times"] for r in rs) else None,
        pick_rate={k: round(picks.get(k, 0) / offered[k], 2) for k in sorted(offered, key=lambda k: -offered[k])},
        offered_count={k: offered[k] for k in sorted(offered, key=lambda k: -offered[k])},
        first_level_gaps=[round(st.median(r["levels"][i] for r in rs if len(r["levels"]) > i)) for i in range(8)
                          if sum(len(r["levels"]) > i for r in rs) > len(rs) / 2],
    )
    return out

random.seed(7)
res = [summarize([run(3) for _ in range(N)], f"{V} cautious (3 targets)"),
       summarize([run(5) for _ in range(N)], f"{V} greedy (5 targets)")]
print(json.dumps(res, indent=1))
