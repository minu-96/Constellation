// Constellation 중계 서버 (Cloudflare Worker)
// Quest 앱 → 이 Worker → Claude API. API 키는 Worker 시크릿에만 둔다.
// 처리 순서(docs/spec.md): 요청 검증 → 호출 제한 → Claude 호출 → 응답 검증.

import { handleCardUpload, handleCardView } from "./card.js";
import { createAnthropicClient, requestStoryText, parseModelJson, toPositiveInt } from "./claude.js";
import { checkToken, deviceKey, json, readJsonBody } from "./http.js";
import { handleSkyList, handleWall, readIndex } from "./sky.js";
import { handleFind } from "./find.js";
import { handleRealCard, handleRealFound, handleRealList, handleRealPage, handleRealRecord } from "./real.js";
import { handleTts } from "./tts.js";
import { handleAdmin } from "./admin.js";
import { createRateLimiter } from "./rateLimit.js";
import { validateStory, validateStoryRequest } from "./validate.js";

const DEFAULT_RATE_LIMIT_PER_MINUTE = 6;

/**
 * 의존성을 주입할 수 있는 핸들러 생성기. 테스트에서 Claude 클라이언트와 시계를 바꿔 끼운다.
 * @param {{createClient?: (env: any) => any, rateLimiter?: ReturnType<typeof createRateLimiter>, now?: () => number}} [deps]
 */
const RECENT_NAME_COUNT = 12;

async function readRecentNames(env) {
  if (!env.CARDS) return [];
  try {
    const index = await readIndex(env);
    const names = index.items.slice(-RECENT_NAME_COUNT).map((item) => item.name);
    return [...new Set(names)];
  } catch {
    return [];
  }
}

export function createHandler(deps = {}) {
  const createClient = deps.createClient ?? createAnthropicClient;
  const rateLimiter = deps.rateLimiter ?? createRateLimiter();
  const now = deps.now ?? (() => Date.now());
  const fetchImpl = deps.fetchImpl;

  async function handleStory(request, env) {
    const denied = checkToken(request, env);
    if (denied) return denied;

    // 1. 요청 검증
    const body = await readJsonBody(request);
    if (!body.ok) return body.response;
    const checked = validateStoryRequest(body.value);
    if (!checked.ok) return json(checked.status, { error: checked.error });

    // 2. 호출 횟수 제한
    const limit = toPositiveInt(env.RATE_LIMIT_PER_MINUTE, DEFAULT_RATE_LIMIT_PER_MINUTE);
    if (!rateLimiter.allow(deviceKey(request), limit, now())) {
      return json(429, { error: "rate_limited" });
    }

    // 3. Claude 호출
    if (!env.ANTHROPIC_API_KEY) return json(500, { error: "server_misconfigured" });
    // 최근 이름을 알려 주어 다른 사람과 같은 이름이 나오지 않게 한다(목록이 없으면 생략).
    const recentNames = await readRecentNames(env);
    let text;
    const started = Date.now();
    try {
      text = await requestStoryText(createClient(env), env, { ...checked.value, recentNames });
      // 응답 시간을 남겨 두어 `npx wrangler tail`로 10초 안에 오는지 볼 수 있게 한다.
      console.log("claude_ok_ms", Date.now() - started);
    } catch (err) {
      console.error("claude_call_failed", Date.now() - started, err?.status ?? "", err?.message ?? String(err));
      return json(502, { error: "upstream_failed" });
    }

    // 4~5. 응답 검증. 파싱 실패나 규칙 위반이면 502(앱은 폴백으로 넘어간다).
    const story = validateStory(parseModelJson(text));
    if (!story.ok) {
      console.warn("model_output_rejected", story.error);
      return json(502, { error: "invalid_model_output" });
    }
    return json(200, story.value);
  }

  return {
    async fetch(request, env) {
      const url = new URL(request.url);
      const { pathname } = url;
      // GET / 는 휴대폰으로 들어오는 '내 별자리 찾기' 페이지. 앱의 이야기 요청은 POST라 겹치지 않는다.
      if (pathname === "/" && (request.method === "GET" || request.method === "HEAD")) {
        return handleFind(env, url);
      }
      if (pathname === "/" || pathname === "/story") {
        if (request.method !== "POST") return json(405, { error: "method_not_allowed" });
        return handleStory(request, env);
      }
      if (pathname === "/admin" || pathname.startsWith("/admin/")) {
        return handleAdmin(request, env, pathname, { rateLimiter, now });
      }
      if (pathname === "/tts") {
        if (request.method !== "POST") return json(405, { error: "method_not_allowed" });
        return handleTts(request, env, { rateLimiter, now, fetchImpl });
      }
      if (pathname === "/card") {
        if (request.method !== "POST") return json(405, { error: "method_not_allowed" });
        return handleCardUpload(request, env, { rateLimiter, now });
      }
      if (pathname.startsWith("/card/")) {
        if (request.method !== "GET" && request.method !== "HEAD") return json(405, { error: "method_not_allowed" });
        return handleCardView(pathname.slice("/card/".length), env);
      }
      // 진짜 별자리: 기록 남기기(POST), 찾은 목록(앱), 도감·별자리·개인 카드 페이지
      if (pathname === "/real" && request.method === "POST") {
        return handleRealRecord(request, env, { rateLimiter, now });
      }
      const realMatch = pathname.match(/^\/real(?:\/([A-Za-z]{2,5})(?:\/(\d{1,7}))?)?$/);
      if (realMatch) {
        if (request.method !== "GET" && request.method !== "HEAD") return json(405, { error: "method_not_allowed" });
        if (realMatch[1] === "found" && !realMatch[2]) return handleRealFound(env);
        if (!realMatch[1]) return handleRealList(env, url);
        if (!realMatch[2]) return handleRealPage(env, realMatch[1]);
        return handleRealCard(env, realMatch[1], realMatch[2]);
      }
      if (pathname === "/sky" || pathname === "/wall") {
        if (request.method !== "GET" && request.method !== "HEAD") return json(405, { error: "method_not_allowed" });
        return pathname === "/sky" ? handleSkyList(env) : handleWall(env, url.origin);
      }
      return json(404, { error: "not_found" });
    },
  };
}

export default createHandler();
