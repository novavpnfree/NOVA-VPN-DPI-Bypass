const UPSTREAM_ORIGIN = "https://nova-warp-generator-api.ivanbabov14.workers.dev";
const UPSTREAM_SITE_ORIGIN = "https://novavpnfree.github.io";
const UPSTREAM_TIMEOUT_MS = 20000;
const MAX_BODY_BYTES = 2048;

function json(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store, max-age=0",
      "X-Content-Type-Options": "nosniff",
      "Referrer-Policy": "no-referrer",
      "Cross-Origin-Resource-Policy": "same-origin"
    }
  });
}

function isAllowedBrowserOrigin(request, url) {
  const origin = request.headers.get("Origin");
  return !origin || origin === url.origin;
}

async function proxyApi(request, url) {
  if (!isAllowedBrowserOrigin(request, url)) {
    return json({ ok: false, error: "Источник запроса не разрешён." }, 403);
  }

  if (url.pathname === "/health" && request.method !== "GET") {
    return json({ ok: false, error: "Метод не поддерживается." }, 405);
  }

  if (url.pathname === "/api/register" && request.method !== "POST") {
    return json({ ok: false, error: "Метод не поддерживается." }, 405);
  }

  if (url.pathname !== "/health" && url.pathname !== "/api/register") {
    return json({ ok: false, error: "Маршрут не найден." }, 404);
  }

  const headers = new Headers({
    "Accept": "application/json",
    "Origin": UPSTREAM_SITE_ORIGIN
  });

  if (url.pathname === "/api/register") {
    const contentType = (request.headers.get("Content-Type") || "").toLowerCase();
    if (!contentType.startsWith("text/plain") && !contentType.startsWith("application/json")) {
      return json({ ok: false, error: "Нужен JSON-запрос." }, 415);
    }

    const body = await request.text();
    if (new TextEncoder().encode(body).length > MAX_BODY_BYTES) {
      return json({ ok: false, error: "Слишком большой запрос." }, 413);
    }

    headers.set("Content-Type", contentType.startsWith("application/json")
      ? "application/json; charset=utf-8"
      : "text/plain;charset=UTF-8");

    try {
      JSON.parse(body);
    } catch (_) {
      return json({ ok: false, error: "Некорректный JSON." }, 400);
    }

    return forward(request, url, headers, body);
  }

  return forward(request, url, headers);
}

async function forward(request, url, headers, body) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), UPSTREAM_TIMEOUT_MS);

  try {
    const response = await fetch(UPSTREAM_ORIGIN + url.pathname + url.search, {
      method: request.method,
      headers,
      body,
      redirect: "manual",
      signal: controller.signal
    });

    const responseHeaders = new Headers(response.headers);
    responseHeaders.set("Cache-Control", "no-store, max-age=0");
    responseHeaders.set("Cross-Origin-Resource-Policy", "same-origin");
    responseHeaders.delete("Access-Control-Allow-Origin");
    responseHeaders.delete("Access-Control-Allow-Methods");
    responseHeaders.delete("Access-Control-Allow-Headers");

    return new Response(response.body, {
      status: response.status,
      statusText: response.statusText,
      headers: responseHeaders
    });
  } catch (error) {
    const timedOut = error && (error.name === "AbortError" || error.name === "TimeoutError");
    return json({
      ok: false,
      code: timedOut ? "UPSTREAM_TIMEOUT" : "UPSTREAM_NETWORK",
      error: timedOut
        ? "Внутренний API NOVA не ответил вовремя."
        : "Не удалось связаться с внутренним API NOVA."
    }, timedOut ? 504 : 502);
  } finally {
    clearTimeout(timer);
  }
}

async function serveAssets(request, env, url) {
  const response = await env.ASSETS.fetch(request);
  const contentType = response.headers.get("Content-Type") || "";

  if (request.method !== "GET" || !contentType.toLowerCase().includes("text/html")) {
    return response;
  }

  let html = await response.text();

  // The existing site is kept intact. Its API base URL is rewritten at the edge
  // to this Pages deployment, making browser API calls same-origin.
  html = html.replaceAll(UPSTREAM_ORIGIN, url.origin);

  const headers = new Headers(response.headers);
  headers.delete("Content-Length");
  headers.delete("ETag");
  headers.set("Cache-Control", "no-store, max-age=0");
  headers.set("Cross-Origin-Resource-Policy", "same-origin");

  return new Response(html, {
    status: response.status,
    statusText: response.statusText,
    headers
  });
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    if (url.pathname === "/health" || url.pathname === "/api/register") {
      return proxyApi(request, url);
    }

    return serveAssets(request, env, url);
  }
};
