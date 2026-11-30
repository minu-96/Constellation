// constellation-vr.pages.dev (짧은 주소) → 중계 Worker로 넘기는 얇은 프록시.
// 체험자가 휴대폰에 치는 주소를 짧게 하려고 둔다. 읽기(GET/HEAD)만 넘기고, 앱 요청(POST)은 받지 않는다.
// 주소창에는 짧은 주소가 그대로 남고, 내 별자리 찾기(/)와 카드 페이지(/card/<id>)가 열린다.
// 배포: 저장소 최상위에서 `npx wrangler pages deploy pages --project-name constellation-vr --branch main`

const RELAY_ORIGIN = "https://constellation-relay.minu83-k.workers.dev";
const ALLOWED = /^\/(card\/[a-z0-9]{6,32})?$/;

export default {
  async fetch(request) {
    const url = new URL(request.url);
    if (request.method !== "GET" && request.method !== "HEAD") {
      return new Response("method not allowed", { status: 405 });
    }
    // 찾기 페이지와 카드 페이지만 넘긴다. 나머지(관리 페이지, API)는 이 주소로 열리지 않게 한다.
    if (!ALLOWED.test(url.pathname)) {
      return Response.redirect(`${url.origin}/`, 302);
    }
    const target = `${RELAY_ORIGIN}${url.pathname}${url.search}`;
    const upstream = await fetch(target, {
      method: request.method,
      headers: { Accept: request.headers.get("Accept") ?? "text/html" },
      redirect: "manual",
    });
    return new Response(upstream.body, { status: upstream.status, headers: upstream.headers });
  },
};
