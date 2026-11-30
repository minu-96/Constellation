#!/usr/bin/env python3
"""실제 밤하늘 데이터 만들기.

d3-celestial(BSD-3-Clause, Copyright (c) 2015 Olaf Frohn)의 별 목록과 별자리 선에서
앱과 서버가 쓰는 파일을 만든다. 외부 라이브러리 없이 표준 라이브러리만 쓴다.

    python3 tools/build_real_sky.py <d3-celestial의 data 폴더>

필요한 파일: stars.6.json, constellations.lines.json
이야기와 한국어 이름은 tools/real_constellations_ko.json에서 읽는다.

만드는 파일
  Assets/Resources/Data/real_stars.json          맨눈 별(6등급까지) [적경, 적위, 등급, 색지수]
  Assets/Resources/Data/real_constellations.json 별자리 36개(앱용)
  worker/src/real_constellations.json            같은 내용(서버의 '진짜 별자리' 페이지용)
"""
import json
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TRACE_MAX = 12  # 따라 잇기에서 쓰는 별의 최대 개수(쉬운 모양)


def ra_of(lon):
    # d3-celestial은 적경을 -180~180도로 둔다.
    return lon + 360.0 if lon < 0 else lon


def angular(a, b):
    (ra1, de1), (ra2, de2) = a, b
    r1, d1, r2, d2 = map(math.radians, (ra1, de1, ra2, de2))
    c = math.sin(d1) * math.sin(d2) + math.cos(d1) * math.cos(d2) * math.cos(r1 - r2)
    return math.degrees(math.acos(max(-1.0, min(1.0, c))))


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    src = sys.argv[1]
    stars = load(os.path.join(src, "stars.6.json"))["features"]
    lines = {f["id"]: f["geometry"]["coordinates"] for f in load(os.path.join(src, "constellations.lines.json"))["features"]}
    meta = load(os.path.join(ROOT, "tools", "real_constellations_ko.json"))

    catalog = []
    for f in stars:
        lon, dec = f["geometry"]["coordinates"]
        mag = float(f["properties"]["mag"])
        try:
            bv = float(f["properties"].get("bv") or 0.6)
        except ValueError:
            bv = 0.6
        catalog.append((round(ra_of(lon), 3), round(dec, 3), round(mag, 2), round(bv, 2)))
    catalog.sort(key=lambda s: s[2])

    def magnitude_at(point):
        # 선의 꼭짓점에 가장 가까운 별의 등급(0.3도 안). 없으면 5.
        best, best_d = 5.0, 0.3
        for ra, dec, mag, _ in catalog[:2500]:
            if abs(dec - point[1]) > best_d:
                continue
            d = angular((ra, dec), point)
            if d < best_d:
                best, best_d = mag, d
        return best

    items = []
    for entry in meta["items"]:
        cid = entry["id"]
        polylines = [[(ra_of(lon), dec) for lon, dec in pl] for pl in lines[cid]]

        # 꼭짓점과 선분(그래프)
        vertices, edges = [], set()

        def vid(p):
            for i, q in enumerate(vertices):
                if angular(p, q) < 0.05:
                    return i
            vertices.append(p)
            return len(vertices) - 1

        for pl in polylines:
            ids = [vid(p) for p in pl]
            for a, b in zip(ids, ids[1:]):
                if a != b:
                    edges.add((min(a, b), max(a, b)))
        full_segments = []
        for a, b in sorted(edges):
            full_segments += [round(vertices[a][0], 3), round(vertices[a][1], 3), round(vertices[b][0], 3), round(vertices[b][1], 3)]

        # 쉬운 모양: 가장 밝은 별에서 시작해 이어진 별을 밝은 순서로 넓혀 가며 최대 N개(별자리마다 따로 정할 수 있다)
        mags = [magnitude_at(v) for v in vertices]
        limit = min(TRACE_MAX, entry.get("traceMax", TRACE_MAX))
        start = entry.get("traceStart")
        if start is not None:
            start = min(range(len(vertices)), key=lambda i: angular(vertices[i], tuple(start)))
        else:
            start = min(range(len(vertices)), key=lambda i: mags[i])
        keep = [start]
        while len(keep) < min(limit, len(vertices)):
            frontier = {b if a in keep else a for a, b in edges if (a in keep) != (b in keep)}
            if not frontier:
                break
            keep.append(min(frontier, key=lambda i: mags[i]))
        sub_edges = sorted((a, b) for a, b in edges if a in keep and b in keep)
        index = {v: i for i, v in enumerate(keep)}

        # 따라 잇기 순서: 끝점(이웃이 하나인 별)에서 시작해 모든 선을 지나는 길. 막다른 곳에서는 이미 이은 별로 되돌아간다.
        adj = {i: [] for i in range(len(keep))}
        for a, b in sub_edges:
            adj[index[a]].append(index[b])
            adj[index[b]].append(index[a])
        ends = [i for i in adj if len(adj[i]) == 1]
        first = ends[0] if ends else 0
        walk, used = [first], set()

        def reach(u, banned):
            # banned 선분을 빼고 u에서 닿는 별 수(가지 크기). 작은 가지부터 돌아야 되돌아가는 일이 적다.
            seen, stack = {u}, [u]
            while stack:
                x = stack.pop()
                for y in adj[x]:
                    if (min(x, y), max(x, y)) != banned and y not in seen:
                        seen.add(y)
                        stack.append(y)
            return len(seen)

        def dfs(u):
            for v in sorted(adj[u], key=lambda v: (reach(v, (min(u, v), max(u, v))), v)):
                e = (min(u, v), max(u, v))
                if e in used:
                    continue
                used.add(e)
                walk.append(v)
                dfs(v)
                walk.append(u)

        dfs(first)
        # 끝에 붙은 불필요한 되돌아가기를 지운다.
        while len(walk) > 1:
            seen = set()
            for a, b in zip(walk, walk[1:]):
                seen.add((min(a, b), max(a, b)))
            trimmed = walk[:-1]
            seen_trim = set((min(a, b), max(a, b)) for a, b in zip(trimmed, trimmed[1:]))
            if seen_trim == seen:
                walk = trimmed
            else:
                break

        trace_stars = []
        for v in keep:
            trace_stars += [round(vertices[v][0], 3), round(vertices[v][1], 3), mags[v]]
        trace_lines = []
        for a, b in sub_edges:
            trace_lines += [index[a], index[b]]

        items.append({
            "id": cid,
            "name": entry["name"],
            "sub": entry.get("sub", ""),
            "en": entry["en"],
            "season": entry["season"],
            "story": entry["story"],
            "stars": trace_stars,
            "lines": trace_lines,
            "trace": walk,
            "figure": full_segments,
        })
        print(f"{cid}: 별 {len(keep)}개, 선 {len(sub_edges)}개, 잇기 {len(walk)}번 (전체 별 {len(vertices)}개)")

    flat = []
    for s in catalog:
        flat += list(s)
    out_res = os.path.join(ROOT, "Assets", "Resources", "Data")
    os.makedirs(out_res, exist_ok=True)
    with open(os.path.join(out_res, "real_stars.json"), "w", encoding="utf-8") as f:
        json.dump({"source": "d3-celestial (BSD-3-Clause, (c) 2015 Olaf Frohn), Hipparcos/Yale BSC to mag 6", "stars": flat}, f, separators=(",", ":"))
    doc = {"source": "d3-celestial (BSD-3-Clause, (c) 2015 Olaf Frohn); stories written for Constellation", "items": items}
    for path in (os.path.join(out_res, "real_constellations.json"), os.path.join(ROOT, "worker", "src", "real_constellations.json")):
        with open(path, "w", encoding="utf-8") as f:
            json.dump(doc, f, ensure_ascii=False, separators=(",", ":"))
    print(f"별 {len(catalog)}개, 별자리 {len(items)}개를 썼다.")


if __name__ == "__main__":
    main()
