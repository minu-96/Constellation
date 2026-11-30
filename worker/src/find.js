// 내 별자리 찾기(GET /). 체험을 마친 사람이 휴대폰으로 들어와 별자리 이름으로 자기 카드를 찾는다.
// 무인 장기 전시라 헤드셋 밖에 QR이나 모니터가 없다. 헤드셋은 주소(짧은 Pages 주소)와 별자리 이름만 알려 준다.
//  - 검색어가 없으면 최근 별자리를 최신순으로 보여 준다.
//  - 검색어(?q=)가 있으면 이름에 그 글자가 들어간 것, 또는 숫자면 그 번호를 찾는다.
// 스크립트 없이 폼(GET)으로만 동작한다. 링크는 상대 주소라 Pages 주소로 들어와도 그 주소에 머문다.

import { escapeHtml, html } from "./card.js";
import { readIndex, shapeSvg } from "./sky.js";
import { KEYWORDS } from "./rules.js";
import { TAB_STYLE, tabs } from "./real.js";

/** 검색어 없이 보여 주는 최근 별자리 수. 휴대폰 한 화면에서 훑어볼 만큼만. */
export const FIND_RECENT_ITEMS = 15;
export const FIND_RESULT_ITEMS = 50;
const QUERY_MAX = 20;
const CARD_ID_RE = /^[a-z0-9]{6,32}$/;

/** 검색어를 다듬는다. 공백을 빼고 20자로 자른다. */
export function normalizeQuery(value) {
  if (typeof value !== "string") return "";
  return value.replace(/\s+/g, "").slice(0, QUERY_MAX);
}

/** 목록에서 검색어에 맞는 것을 최신순으로 고른다. */
export function searchItems(items, query, limit) {
  const latest = items.slice().reverse();
  if (!query) return latest.slice(0, limit);
  const number = /^\d{1,7}$/.test(query) ? Number(query) : 0;
  return latest
    .filter((item) => (number > 0 && item.n === number) || String(item.name ?? "").replace(/\s+/g, "").includes(query))
    .slice(0, limit);
}

/** GET / */
export async function handleFind(env, url) {
  const index = env.CARDS ? await readIndex(env) : { count: 0, items: [] };
  const query = normalizeQuery(url.searchParams.get("q"));
  const found = searchItems(index.items, query, query ? FIND_RESULT_ITEMS : FIND_RECENT_ITEMS);

  let heading;
  if (!query) heading = index.count > 0 ? `최근 별자리 · 지금까지 <b>${index.count}</b>개` : "아직 별자리가 없어요";
  else heading = found.length > 0 ? `'${escapeHtml(query)}' 찾기 결과 ${found.length}개` : `'${escapeHtml(query)}'(이)라는 별자리를 찾지 못했어요`;

  const rows = found.map(findRow).join("\n");
  const body = `<!doctype html>
<html lang="ko">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex">
<title>내 별자리 찾기 · Constellation</title>
<style>${FIND_STYLE}${TAB_STYLE}</style>
</head>
<body>
<main>
<p class="brand">Constellation</p>
${tabs("own")}
<h1>내 별자리 찾기</h1>
<p class="lead">헤드셋에서 만든 별자리의 이름을 입력해 보세요</p>
<form method="get" action="./" role="search">
<input type="search" name="q" value="${escapeHtml(query)}" maxlength="${QUERY_MAX}" placeholder="예: 바람연자리" aria-label="별자리 이름" enterkeyhint="search" autocomplete="off">
<button type="submit">찾기</button>
</form>
<p class="heading">${heading}</p>
${query && found.length === 0 ? `<p class="empty">이름의 일부만 넣어도 찾을 수 있어요. <a href="./">최근 별자리 보기</a></p>` : ""}
<ul class="list">
${rows}
</ul>
${query ? `<p class="back"><a href="./">최근 별자리 보기</a></p>` : ""}
</main>
<footer>One star, One story</footer>
</body>
</html>`;
  return html(200, body, "no-store");
}

function findRow(item) {
  const name = escapeHtml(String(item.name ?? ""));
  const number = Number.isInteger(item.n) ? item.n : 0;
  const keyword = KEYWORDS[item.keyword] ?? "";
  const meta = `${number > 0 ? `${number}번째` : ""}${keyword ? `${number > 0 ? " · " : ""}${escapeHtml(keyword)}` : ""}`;
  const inner = `${shapeSvg(item)}<span class="text"><span class="name">${name}</span><span class="meta">${meta}</span></span>`;
  // 카드가 있는 것만 누를 수 있다(카드 저장에 실패했거나 보관 기간이 지난 것은 이름만 보인다).
  if (typeof item.id === "string" && CARD_ID_RE.test(item.id)) {
    return `<li><a class="row" href="card/${item.id}">${inner}<span class="go" aria-hidden="true">›</span></a></li>`;
  }
  return `<li><div class="row">${inner}</div></li>`;
}

const FIND_STYLE = `
  * { box-sizing: border-box; }
  html, body { margin: 0; min-height: 100%; }
  body {
    color: #f5f2ff;
    background: radial-gradient(ellipse at 50% 115%, #3a2a78 0%, #130f3a 45%, #030513 100%) fixed;
    font-family: -apple-system, "Apple SD Gothic Neo", "Noto Sans KR", "Malgun Gothic", sans-serif;
  }
  main { max-width: 560px; margin: 0 auto; padding: 36px 16px 24px; }
  .brand { margin: 0; font-size: 13px; letter-spacing: 0.25em; color: #8f89bd; text-align: center; }
  h1 { margin: 6px 0 4px; font-size: 26px; color: #ffe094; text-align: center; font-weight: 700; }
  .lead { margin: 0 0 20px; font-size: 14px; color: #c9c3f0; text-align: center; }
  form { display: flex; gap: 8px; }
  input {
    flex: 1; min-width: 0; padding: 12px 14px; font-size: 17px; color: #fff;
    background: rgba(255, 255, 255, 0.08); border: 1px solid rgba(255, 224, 148, 0.4); border-radius: 12px;
  }
  input::placeholder { color: #8f89bd; }
  button {
    padding: 0 18px; font-size: 16px; font-weight: 700; color: #1a1440;
    background: linear-gradient(90deg, #ffe094, #ffc978); border: 0; border-radius: 12px;
  }
  .heading { margin: 22px 0 10px; font-size: 14px; color: #c9c3f0; }
  .heading b { color: #fff; }
  .empty, .back { font-size: 14px; color: #c9c3f0; }
  a { color: #ffe094; }
  .list { list-style: none; margin: 0; padding: 0; }
  .row {
    display: flex; align-items: center; gap: 12px; padding: 10px 12px; margin-bottom: 8px;
    background: rgba(10, 10, 34, 0.7); border: 1px solid rgba(255, 224, 150, 0.18); border-radius: 14px;
    color: inherit; text-decoration: none;
  }
  a.row:active { background: rgba(255, 224, 148, 0.12); }
  .row svg { width: 54px; height: 54px; flex: none; }
  .row polyline { fill: none; stroke: #ffe094; stroke-width: 2.4; stroke-linecap: round; stroke-linejoin: round; }
  .row circle { fill: #fff; }
  .text { display: flex; flex-direction: column; min-width: 0; flex: 1; }
  .name { font-size: 17px; font-weight: 600; word-break: keep-all; overflow-wrap: anywhere; }
  .meta { font-size: 13px; color: #8f89bd; margin-top: 2px; }
  .go { font-size: 24px; color: #8f89bd; }
  footer { padding: 8px 0 28px; text-align: center; font-size: 12px; letter-spacing: 0.2em; color: #6e689c; }
`;
