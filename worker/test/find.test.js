import { describe, expect, it } from "vitest";
import { FIND_RECENT_ITEMS, normalizeQuery, searchItems } from "../src/find.js";
import { GOOD_STORY, TEST_ENV, fakeJpegBase64, fakeKv, setup, storyRequest } from "./helpers.js";

const POINTS = [[0.1, 0.2], [0.5, 0.9], [0.9, 0.3]];
const cardBody = (overrides = {}) => ({ keyword: "wish", ...GOOD_STORY, image: fakeJpegBase64(), points: POINTS, ...overrides });
const post = (body, i = 0) => storyRequest(body, { path: "/card", deviceId: `quest-${i}` });
const get = (path) => new Request(`https://relay.test${path}`);

describe("normalizeQuery / searchItems", () => {
  it("공백을 빼고 20자로 자른다", () => {
    expect(normalizeQuery(" 바람 연자리 ")).toBe("바람연자리");
    expect(normalizeQuery("가".repeat(30))).toHaveLength(20);
    expect(normalizeQuery(null)).toBe("");
  });

  const items = [
    { n: 1, name: "소원나무별" },
    { n: 2, name: "바람연자리" },
    { n: 3, name: "바람 고래자리" },
    { n: 12, name: "등불자리" },
  ];
  it("검색어가 없으면 최신순", () => {
    expect(searchItems(items, "", 3).map((i) => i.n)).toEqual([12, 3, 2]);
  });
  it("이름 일부로 찾고, 이름 속 공백은 무시한다", () => {
    expect(searchItems(items, "바람", 10).map((i) => i.n)).toEqual([3, 2]);
    expect(searchItems(items, "바람고래", 10).map((i) => i.n)).toEqual([3]);
  });
  it("숫자면 번호로도 찾는다", () => {
    expect(searchItems(items, "12", 10).map((i) => i.n)).toEqual([12]);
  });
});

describe("GET / (내 별자리 찾기)", () => {
  it("최근 별자리를 최신순으로 보여 주고 카드로 가는 상대 링크를 단다", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    const first = await (await t.send(post(cardBody(), 1), env)).json();
    await t.send(post(cardBody({ name: "바람연자리", keyword: "adventure" }), 2), env);
    const res = await t.send(get("/"), env);
    expect(res.status).toBe(200);
    expect(res.headers.get("Content-Type")).toContain("text/html");
    expect(res.headers.get("Content-Security-Policy")).toContain("default-src 'none'");
    const page = await res.text();
    expect(page).toContain("내 별자리 찾기");
    expect(page).toContain("지금까지 <b>2</b>개");
    expect(page.indexOf("바람연자리")).toBeLessThan(page.indexOf(GOOD_STORY.name));
    expect(page).toContain(`href="card/${first.id}"`);
    expect(page).toContain("2번째 · 모험을 떠나는 별자리");
    expect(page).not.toContain("<script");
    expect(page).not.toContain(TEST_ENV.APP_SHARED_TOKEN);
  });

  it("이름으로 찾는다", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    await t.send(post(cardBody(), 1), env);
    await t.send(post(cardBody({ name: "바람연자리" }), 2), env);
    const page = await (await t.send(get(`/?q=${encodeURIComponent("바람")}`), env)).text();
    expect(page).toContain("찾기 결과 1개");
    expect(page).toContain("바람연자리");
    expect(page).not.toContain(GOOD_STORY.name);
  });

  it("못 찾으면 안내하고, 검색어는 이스케이프한다", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    const page = await (await t.send(get(`/?q=${encodeURIComponent("<b>x")}`), env)).text();
    expect(page).toContain("찾지 못했어요");
    expect(page).toContain("&lt;b&gt;x");
    expect(page).not.toContain("<b>x");
  });

  it("검색어가 없으면 최근 15개까지만 보여 준다", async () => {
    const t = setup();
    const CARDS = fakeKv();
    const items = Array.from({ length: 40 }, (_, i) => ({ n: i + 1, name: `별${i + 1}`, keyword: "wish", points: POINTS, id: "abcdefgh2345" }));
    CARDS.store.set("sky:index", JSON.stringify({ count: 40, items }));
    const page = await (await t.send(get("/"), { ...TEST_ENV, CARDS })).text();
    expect(page.match(/<li>/g)).toHaveLength(FIND_RECENT_ITEMS);
    expect(page).toContain("별40");
    expect(page).not.toContain(">별10<");
  });

  it("저장소가 없어도 빈 페이지를 보여 준다", async () => {
    const t = setup();
    const res = await t.send(get("/"));
    expect(res.status).toBe(200);
    expect(await res.text()).toContain("아직 별자리가 없어요");
  });

  it("카드 페이지에 '다른 별자리 찾기' 링크가 있다", async () => {
    const t = setup();
    const env = { ...TEST_ENV, CARDS: fakeKv() };
    const card = await (await t.send(post(cardBody(), 1), env)).json();
    const page = await (await t.send(get(`/card/${card.id}`), env)).text();
    expect(page).toContain('href="../"');
  });
});
