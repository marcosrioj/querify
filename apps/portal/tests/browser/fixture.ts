import { test as base } from "@playwright/test";
import { createServer } from "vite";

export { expect } from "@playwright/test";

// Exercise the portal's actual Vite plugins and CSS with synthetic entry points.
// No added app routes, environment files, backend or external requests.
export const test = base.extend<object, { origin: string }>({
  origin: [
    async ({}, use) => {
      const server = await createServer({
        envFile: false,
        server: {
          host: "127.0.0.1",
          port: 0,
          strictPort: false,
          watch: null,
          hmr: false,
        },
        optimizeDeps: { entries: ["tests/browser/*.tsx"] },
        plugins: [
          {
            name: "reader-tests",
            transformIndexHtml: {
              order: "pre",
              handler(_, { originalUrl }) {
                const view = originalUrl?.startsWith(
                  "/tests/browser/records.html",
                )
                  ? "records"
                  : "reader";
                return `<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Querify</title></head><body><div id="root"></div><script type="module" src="/tests/browser/${view}.tsx"></script></body></html>`;
              },
            },
          },
        ],
      });
      try {
        await server.listen();
        await use(server.resolvedUrls!.local[0]);
      } finally {
        await server.close();
      }
    },
    { scope: "worker" },
  ],
  baseURL: async ({ origin }, use) => use(origin),
  page: async ({ page, origin }, use) => {
    await page.route("**/*", (route) =>
      route.request().url().startsWith(origin)
        ? route.continue()
        : route.abort(),
    );
    await use(page);
  },
});
