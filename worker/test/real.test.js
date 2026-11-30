import { describe, expect, it } from "vitest";
import { CONSTELLATIONS, REAL_RECENT_MAX, findConstellation, realShapeSvg } from "../src/real.js";
import { TEST_ENV, fakeKv, setup, storyRequest } from "./helpers.js";

const post = (body, i = 0, token) => storyRequest(body, { path: "/real", deviceId: `quest-${i}`, ...(token === undefined ? {} : { token }) });
const get = (path) => new Request(`https://relay.test${path}`);

describe("별자리 데이터", () => {
  it("36개이고 모두 이름·이야기·모양·따라 잇기 순서가 있다", () => {
    expect(CONSTELLATIONS).toHaveLength(36);
    for (const c of CONSTELLATIONS) {
      expect(c.name.length).toBeGreaterThan(1);
      expect(c.story.length).toBeGreaterThanOrEqual(80);
      expect(c.story.length).toBeLessThanOrEqual(260); // /tts 한도
      const stars = c.stars.length / 3;
      expect(stars).toBeGreaterThanOrEqual(2);
      expect(stars).toBeLessThanOrEqual(12);
      // 따라 잇기 순서는 모든 선을 지나고, 이웃한 별끼리만 걷는다.
      const edges = new Set();
      for (let i = 0; i < c.lines.length; i += 2) edges.add([c.lines[i], c.lines[i + 1]].sort((a, b) => a - b).join("-"));
      const walked = new Set();
      for (let i = 1; i < c.trace.length; i++) {
        const key = [c.trace[i - 1], c.trace[i]].sort((a, b) => a - b).join("-");
        expect(edges.has(key)).toBe(true);
        walked.add(key);
      }
      expect(walked.size).toBe(edges.size);
    }
  });

  it("모양 그림은 SVG이고 선과 별이 있다", () => {
    const svg = realShapeSvg(findConstellation("Ori"));
    expect(svg).toContain("<svg");
    expect(svg.match(/<circle/g).length).toBe(findConstellation("Ori").stars.length / 3);
    expect(svg).toContain("<line");
  });
});

describe("POST /real", () => {
  it("찾을 때마다 그 별자리의 번호가 올라가고, /real/found에 나온다", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    const first = await (await t.send(post({ constellation: "Ori", direction: "동쪽" }, 1), env)).json();
    const second = await (await t.send(post({ constellation: "Ori", direction: "남동쪽" }, 2), env)).json();
    const other = await (await t.send(post({ constellation: "Cas" }, 3), env)).json();
    expect(first.number).toBe(1);
    expect(second.number).toBe(2);
    expect(other.number).toBe(1);
    const found = await (await t.send(get("/real/found"), env)).json();
    expect(found.ids.sort()).toEqual(["Cas", "Ori"]);
  });

  it("토큰이 없거나, 없는 별자리면 거절한다", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    expect((await t.send(post({ constellation: "Ori" }, 1, null), env)).status).toBe(401);
    expect((await t.send(post({ constellation: "Xyz" }, 1), env)).status).toBe(400);
    expect((await t.send(post({ constellation: "Ori" }, 1), { ...TEST_ENV })).status).toBe(503);
  });

  it("최근 기록은 별자리마다 200개까지만 남긴다", async () => {
    const t = setup();
    const CARDS = fakeKv();
    const recent = Array.from({ length: REAL_RECENT_MAX }, (_, i) => ({ n: i + 1, at: "2026-11-30T12:00:00.000Z", dir: "" }));
    CARDS.store.set("real:index", JSON.stringify({ total: REAL_RECENT_MAX, items: { Ori: { count: REAL_RECENT_MAX, recent } } }));
    const res = await (await t.send(post({ constellation: "Ori" }, 1), { ...TEST_ENV, CARDS })).json();
    expect(res.number).toBe(REAL_RECENT_MAX + 1);
    const index = JSON.parse(CARDS.store.get("real:index"));
    expect(index.items.Ori.recent).toHaveLength(REAL_RECENT_MAX);
    expect(index.items.Ori.recent[0].n).toBe(2);
  });
});

describe("진짜 별자리 페이지", () => {
  it("도감: 36개, 찾은 수, 탭, 검색", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    await t.send(post({ constellation: "Ori", direction: "동쪽" }, 1), env);
    const page = await (await t.send(get("/real"), env)).text();
    expect(page).toContain("모두가 찾은 별자리 <b>1</b> / 36");
    expect(page.match(/class="cell/g)).toHaveLength(36);
    expect(page).toContain("1명이 찾았어요");
    expect(page).toContain('href="/real"');
    expect(page).toContain("🔭 진짜 별자리");
    const searched = await (await t.send(get(`/real?q=${encodeURIComponent("오리온")}`), env)).text();
    expect(searched.match(/class="cell/g)).toHaveLength(1);
  });

  it("별자리 페이지와 개인 카드", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    await t.send(post({ constellation: "Ori", direction: "동쪽" }, 1), env);
    const detail = await (await t.send(get("/real/Ori"), env)).text();
    expect(detail).toContain("오리온자리");
    expect(detail).toContain("삼태성");
    expect(detail).toContain('href="/real/Ori/1"');
    const res = await t.send(get("/real/Ori/1"), env);
    expect(res.status).toBe(200);
    const card = await res.text();
    expect(card).toContain("1번째로 찾은 별자리");
    expect(card).toContain("동쪽 하늘");
    expect(card).toContain('id="image" src="data:image/svg+xml;base64,');
    expect(res.headers.get("Content-Security-Policy")).toMatch(/script-src 'nonce-[0-9a-f]+'/);
    expect((await t.send(get("/real/Ori/9"), env)).status).toBe(404);
    expect((await t.send(get("/real/Xyz"), env)).status).toBe(404);
  });

  it("찾기 페이지에도 탭이 있다", async () => {
    const t = setup();
    const page = await (await t.send(get("/"), { ...TEST_ENV, CARDS: fakeKv() })).text();
    expect(page).toContain("⭐ 나만의 별자리");
    expect(page).toContain('class="tab on" href="/"');
  });
});
