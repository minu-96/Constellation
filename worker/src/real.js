// 진짜 별자리. 헤드셋에서 진짜 별자리를 따라 이은 기록을 남기고, 휴대폰 페이지('진짜 별자리' 탭)로 보여 준다.
//  - POST /real (앱 토큰 필요): {constellation, direction} → {number, count}. 그 별자리를 몇 번째로 찾았는지
//  - GET /real/found: 한 번이라도 찾은 별자리 id 목록(앱이 대기 화면에 은빛 선으로 그린다)
//  - GET /real: 별자리 도감(36개, 모두가 찾은 수). ?q= 로 이름 찾기
//  - GET /real/<id>: 별자리 페이지(모양, 이야기, 최근에 찾은 사람들)
//  - GET /real/<id>/<n>: n번째로 찾은 사람의 카드(이미지로 저장)
// 별자리 데이터(이름, 이야기, 모양)는 tools/build_real_sky.py가 만든 real_constellations.json을 쓴다(앱과 같은 파일).

import data from "./real_constellations.json" with { type: "json" };
import { SAVE_SCRIPT, escapeHtml, formatDate, html, newNonce, page } from "./card.js";
import { toPositiveInt } from "./claude.js";
import { checkToken, deviceKey, json, readJsonBody } from "./http.js";

export const REAL_KEY = "real:index";
/** 별자리마다 남겨 두는 최근 기록 수(개인 카드는 이 안에서만 열린다). */
export const REAL_RECENT_MAX = 200;
/** 별자리 페이지에 보여 주는 '최근에 찾은 사람' 수. */
export const REAL_PAGE_RECENT = 15;
const DEFAULT_RATE_LIMIT_PER_MINUTE = 6;
const DIRECTIONS = new Set(["북쪽", "북동쪽", "동쪽", "남동쪽", "남쪽", "남서쪽", "서쪽", "북서쪽"]);

export const CONSTELLATIONS = data.items;
const BY_ID = new Map(CONSTELLATIONS.map((c) => [c.id, c]));

export function findConstellation(id) {
  return typeof id === "string" ? BY_ID.get(id) ?? null : null;
}

export async function readRealIndex(env) {
  try {
    const index = JSON.parse((await env.CARDS.get(REAL_KEY)) ?? "null");
    if (index && typeof index.items === "object" && index.items !== null) return index;
  } catch {
    // 손상된 값은 빈 기록으로 다시 시작한다.
  }
  return { total: 0, items: {} };
}

/** POST /real */
export async function handleRealRecord(request, env, { rateLimiter, now }) {
  const denied = checkToken(request, env);
  if (denied) return denied;
  const body = await readJsonBody(request);
  if (!body.ok) return body.response;
  const input = body.value;
  if (input === null || typeof input !== "object" || Array.isArray(input)) return json(400, { error: "invalid_body" });
  const constellation = findConstellation(input.constellation);
  if (!constellation) return json(400, { error: "invalid_constellation" });
  const direction = DIRECTIONS.has(input.direction) ? input.direction : "";

  const limit = toPositiveInt(env.RATE_LIMIT_PER_MINUTE, DEFAULT_RATE_LIMIT_PER_MINUTE);
  if (!rateLimiter.allow(`real:${deviceKey(request)}`, limit, now())) return json(429, { error: "rate_limited" });
  if (!env.CARDS) return json(503, { error: "real_storage_unavailable" });

  try {
    const index = await readRealIndex(env);
    const entry = index.items[constellation.id] ?? { count: 0, recent: [] };
    entry.count += 1;
    entry.recent.push({ n: entry.count, at: new Date(now()).toISOString(), dir: direction });
    if (entry.recent.length > REAL_RECENT_MAX) entry.recent = entry.recent.slice(-REAL_RECENT_MAX);
    index.items[constellation.id] = entry;
    index.total = (Number.isInteger(index.total) ? index.total : 0) + 1;
    await env.CARDS.put(REAL_KEY, JSON.stringify(index));
    return json(200, { number: entry.count, count: entry.count });
  } catch (err) {
    console.error("real_record_failed", err?.message ?? String(err));
    return json(503, { error: "real_storage_unavailable" });
  }
}

/** GET /real/found */
export async function handleRealFound(env) {
  if (!env.CARDS) return json(503, { error: "real_storage_unavailable" });
  const index = await readRealIndex(env);
  const ids = Object.keys(index.items).filter((id) => BY_ID.has(id) && index.items[id]?.count > 0);
  return json(200, { ids });
}

// ---------------------------------------------------------------- 그림

/** 별자리 모양(북쪽이 위, 동쪽이 왼쪽인 별지도 방향). viewBox 0~100. */
export function realShapeSvg(constellation, { size = 0, background = false } = {}) {
  const stars = [];
  for (let i = 0; i + 2 < constellation.stars.length; i += 3) stars.push([constellation.stars[i], constellation.stars[i + 1], constellation.stars[i + 2]]);
  const rad = Math.PI / 180;
  let sx = 0, sy = 0, sz = 0;
  const vec = stars.map(([ra, dec]) => [Math.cos(dec * rad) * Math.cos(ra * rad), Math.cos(dec * rad) * Math.sin(ra * rad), Math.sin(dec * rad)]);
  for (const [x, y, z] of vec) { sx += x; sy += y; sz += z; }
  const len = Math.hypot(sx, sy, sz) || 1;
  const c = [sx / len, sy / len, sz / len];
  // 접평면: 동쪽(적경 증가 방향)과 북쪽
  let east = [-c[1], c[0], 0];
  const el = Math.hypot(east[0], east[1]) || 1;
  east = [east[0] / el, east[1] / el, 0];
  const north = [c[1] * east[2] - c[2] * east[1], c[2] * east[0] - c[0] * east[2], c[0] * east[1] - c[1] * east[0]];
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  const pts = vec.map((v) => { const d = Math.max(0.05, dot(v, c)); return [-dot(v, east) / d, dot(v, north) / d]; });
  const xs = pts.map((p) => p[0]), ys = pts.map((p) => p[1]);
  const ext = Math.max(Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys), 1e-6);
  const mx = (Math.max(...xs) + Math.min(...xs)) / 2, my = (Math.max(...ys) + Math.min(...ys)) / 2;
  const at = (p) => [50 + ((p[0] - mx) / ext) * 76, 50 - ((p[1] - my) / ext) * 76];
  const xy = pts.map(at);
  let lines = "";
  for (let i = 0; i + 1 < constellation.lines.length; i += 2) {
    const a = xy[constellation.lines[i]], b = xy[constellation.lines[i + 1]];
    if (a && b) lines += `<line x1="${a[0].toFixed(1)}" y1="${a[1].toFixed(1)}" x2="${b[0].toFixed(1)}" y2="${b[1].toFixed(1)}"/>`;
  }
  const dots = xy.map(([x, y], i) => `<circle cx="${x.toFixed(1)}" cy="${y.toFixed(1)}" r="${(1.4 + Math.max(0, 4.5 - stars[i][2]) * 0.45).toFixed(2)}"/>`).join("");
  const dims = size ? ` width="${size}" height="${size}"` : "";
  const bg = background ? `<rect width="100" height="100" fill="#05061a"/>` : "";
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"${dims} role="img"><g class="real">${bg}<g stroke="#c7dbff" stroke-width="0.9" stroke-linecap="round" opacity="0.9">${lines}</g><g fill="#ffffff">${dots}</g></g></svg>`;
}

function svgDataUri(svg) {
  const bytes = new TextEncoder().encode(svg);
  let binary = "";
  for (const b of bytes) binary += String.fromCharCode(b);
  return `data:image/svg+xml;base64,${btoa(binary)}`;
}

// ---------------------------------------------------------------- 페이지

export function tabs(active) {
  const tab = (href, label, key) => `<a class="tab${active === key ? " on" : ""}" href="${href}">${label}</a>`;
  return `<nav class="tabs">${tab("/", "⭐ 나만의 별자리", "own")}${tab("/real", "🔭 진짜 별자리", "real")}</nav>`;
}

export const TAB_STYLE = `
  .tabs { display: flex; gap: 6px; margin: 0 0 18px; padding: 4px; border-radius: 14px; background: rgba(255, 255, 255, 0.06); }
  .tab { flex: 1; padding: 10px 6px; border-radius: 11px; text-align: center; font-size: 15px; font-weight: 600; color: #c9c3f0; text-decoration: none; }
  .tab.on { color: #1a1440; background: linear-gradient(90deg, #ffe094, #ffc978); }
`;

function normalizeQuery(value) {
  return typeof value === "string" ? value.replace(/\s+/g, "").slice(0, 20) : "";
}

/** GET /real */
export async function handleRealList(env, url) {
  const index = env.CARDS ? await readRealIndex(env) : { total: 0, items: {} };
  const query = normalizeQuery(url.searchParams.get("q"));
  const foundCount = CONSTELLATIONS.filter((c) => index.items[c.id]?.count > 0).length;
  const list = CONSTELLATIONS.filter((c) => !query || `${c.name}${c.sub}${c.en}`.replace(/\s+/g, "").toLowerCase().includes(query.toLowerCase()));
  const cells = list.map((c) => {
    const count = index.items[c.id]?.count ?? 0;
    return `<a class="cell${count > 0 ? " found" : ""}" href="/real/${c.id}">${realShapeSvg(c)}<span class="name">${escapeHtml(c.name)}</span><span class="meta">${count > 0 ? `${count}명이 찾았어요` : "아직 아무도 못 찾았어요"}</span></a>`;
  }).join("\n");
  const body = `<!doctype html>
<html lang="ko">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex">
<title>진짜 별자리 · Constellation</title>
<style>${LIST_STYLE}${TAB_STYLE}</style>
</head>
<body>
<main>
<p class="brand">Constellation</p>
${tabs("real")}
<p class="progress">모두가 찾은 별자리 <b>${foundCount}</b> / ${CONSTELLATIONS.length}</p>
<div class="bar"><span style="width:${Math.round((foundCount / CONSTELLATIONS.length) * 100)}%"></span></div>
<form method="get" action="/real" role="search">
<input type="search" name="q" value="${escapeHtml(query)}" maxlength="20" placeholder="예: 오리온자리" aria-label="별자리 이름" enterkeyhint="search" autocomplete="off">
<button type="submit">찾기</button>
</form>
${query && list.length === 0 ? `<p class="empty">'${escapeHtml(query)}'(이)라는 별자리가 없어요. <a href="/real">전체 보기</a></p>` : ""}
<div class="grid">
${cells}
</div>
</main>
<footer>One star, One story</footer>
</body>
</html>`;
  return html(200, body, "no-store");
}

/** GET /real/<id> */
export async function handleRealPage(env, id) {
  const c = findConstellation(id);
  if (!c) return html(404, page("Constellation", `<p class="empty">그런 별자리는 없어요.</p><p><a class="more" href="/real">진짜 별자리 전체 보기</a></p>`));
  const index = env.CARDS ? await readRealIndex(env) : { total: 0, items: {} };
  const entry = index.items[c.id] ?? { count: 0, recent: [] };
  const recent = (entry.recent ?? []).slice(-REAL_PAGE_RECENT).reverse();
  const rows = recent.map((r) => `<li><a href="/real/${c.id}/${r.n}">${r.n}번째 · ${escapeHtml(formatDate(r.at))}${r.dir ? ` · ${escapeHtml(r.dir)} 하늘` : ""}</a></li>`).join("");
  return html(200, page(
    `${c.name} · Constellation`,
    `${tabs("real")}
${c.sub ? `<p class="keyword">${escapeHtml(c.sub)} · ${escapeHtml(c.en)}</p>` : `<p class="keyword">${escapeHtml(c.en)}</p>`}
<div class="frame"><div class="shape">${realShapeSvg(c, { background: true })}</div></div>
<h1>${escapeHtml(c.name)}</h1>
<div class="rule"></div>
<p class="story">${escapeHtml(c.story)}</p>
<p class="date">${escapeHtml(c.season)}철 저녁에 잘 보여요 · ${entry.count > 0 ? `지금까지 ${entry.count}명이 찾았어요` : "아직 아무도 찾지 못했어요"}</p>
${rows ? `<p class="list-title">최근에 찾은 사람</p><ul class="finds">${rows}</ul>` : ""}`,
    `<a class="more" href="/real">다른 별자리 보기</a>`,
  ).replace("</style>", `${TAB_STYLE}${DETAIL_STYLE}</style>`), "no-store");
}

/** GET /real/<id>/<n> */
export async function handleRealCard(env, id, numberText) {
  const c = findConstellation(id);
  const n = Number(numberText);
  if (!c || !Number.isInteger(n) || n < 1) return html(404, page("Constellation", `<p class="empty">기록을 찾을 수 없어요.</p><p><a class="more" href="/real">진짜 별자리 보기</a></p>`));
  const index = env.CARDS ? await readRealIndex(env) : { total: 0, items: {} };
  const record = (index.items[c.id]?.recent ?? []).find((r) => r.n === n);
  if (!record) return html(404, page("Constellation", `<p class="empty">기록을 찾을 수 없어요.<br>오래된 기록은 별자리 페이지에서 지워졌을 수 있어요.</p><p><a class="more" href="/real/${c.id}">${escapeHtml(c.name)} 보기</a></p>`));
  const nonce = newNonce();
  const image = svgDataUri(realShapeSvg(c, { size: 512, background: true }));
  const date = formatDate(record.at);
  const body = page(
    `${c.name} · Constellation`,
    `<p class="number" id="number">${n}번째로 찾은 별자리</p>
<p class="keyword" id="keyword">${escapeHtml(c.sub ? `${c.sub} · ` : "")}${escapeHtml(record.dir ? `${record.dir} 하늘` : `${c.season}철 하늘`)}</p>
<div class="frame"><img id="image" src="${image}" alt="${escapeHtml(c.name)} 모양"></div>
<h1 id="name">${escapeHtml(c.name)}</h1>
<div class="rule"></div>
<p class="story" id="story">${escapeHtml(c.story)}</p>
${date ? `<p class="date" id="date">${date}</p>` : ""}`,
    `<button class="save" id="save" type="button">카드 이미지로 저장</button>
<p class="tip" id="tip"></p>
<a class="more" href="/real/${c.id}">${escapeHtml(c.name)} 페이지로</a>
<script nonce="${nonce}">${SAVE_SCRIPT}</script>`,
  );
  return html(200, body, "private, max-age=600", nonce);
}

const LIST_STYLE = `
  * { box-sizing: border-box; }
  html, body { margin: 0; min-height: 100%; }
  body {
    color: #f5f2ff;
    background: radial-gradient(ellipse at 50% 115%, #3a2a78 0%, #130f3a 45%, #030513 100%) fixed;
    font-family: -apple-system, "Apple SD Gothic Neo", "Noto Sans KR", "Malgun Gothic", sans-serif;
  }
  main { max-width: 560px; margin: 0 auto; padding: 28px 16px 24px; }
  .brand { margin: 0 0 12px; font-size: 13px; letter-spacing: 0.25em; color: #8f89bd; text-align: center; }
  .progress { margin: 0 0 6px; font-size: 15px; color: #c9c3f0; text-align: center; }
  .progress b { color: #ffe094; font-size: 20px; }
  .bar { height: 6px; margin: 0 0 16px; border-radius: 3px; background: rgba(255, 255, 255, 0.08); overflow: hidden; }
  .bar span { display: block; height: 100%; background: linear-gradient(90deg, #c7dbff, #ffe094); }
  form { display: flex; gap: 8px; margin-bottom: 16px; }
  input {
    flex: 1; min-width: 0; padding: 12px 14px; font-size: 17px; color: #fff;
    background: rgba(255, 255, 255, 0.08); border: 1px solid rgba(199, 219, 255, 0.4); border-radius: 12px;
  }
  input::placeholder { color: #8f89bd; }
  button { padding: 0 18px; font-size: 16px; font-weight: 700; color: #1a1440; background: linear-gradient(90deg, #ffe094, #ffc978); border: 0; border-radius: 12px; }
  .empty { font-size: 14px; color: #c9c3f0; }
  a { color: #ffe094; }
  .grid { display: grid; grid-template-columns: repeat(3, 1fr); gap: 8px; }
  .cell {
    display: flex; flex-direction: column; align-items: center; padding: 10px 6px 12px; border-radius: 14px; text-decoration: none;
    color: #8f89bd; background: rgba(10, 10, 34, 0.6); border: 1px solid rgba(255, 255, 255, 0.06); opacity: 0.6;
  }
  .cell.found { color: inherit; opacity: 1; border-color: rgba(199, 219, 255, 0.3); }
  .cell svg { width: 100%; max-width: 110px; aspect-ratio: 1 / 1; }
  .cell:not(.found) svg g g:first-child { stroke: #6e689c; }
  .cell .name { margin-top: 4px; font-size: 14px; font-weight: 600; word-break: keep-all; text-align: center; }
  .cell .meta { margin-top: 2px; font-size: 11px; color: #8f89bd; text-align: center; }
  .cell.found .meta { color: #c7dbff; }
  footer { padding: 8px 0 28px; text-align: center; font-size: 12px; letter-spacing: 0.2em; color: #6e689c; }
  @media (min-width: 520px) { .grid { grid-template-columns: repeat(4, 1fr); } }
`;

const DETAIL_STYLE = `
  .shape svg { width: 100%; aspect-ratio: 1 / 1; display: block; border-radius: 17px; }
  .list-title { margin: 22px 0 6px; font-size: 13px; color: #a8a2d6; }
  .finds { list-style: none; margin: 0; padding: 0; text-align: left; max-height: 220px; overflow: auto; }
  .finds li { border-top: 1px solid rgba(255, 255, 255, 0.07); }
  .finds a { display: block; padding: 9px 4px; font-size: 14px; color: #f5f2ff; text-decoration: none; }
`;
