import { execSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import type { Plugin } from "vite";
import { defineConfig } from "vitest/config";

/**
 * Which build this is, for the footer's catalogue number. The image build has
 * no .git, so CI passes the commit in as APP_COMMIT; a build from a checkout
 * asks git; anything else is a dev build.
 */
function buildCommit(): string {
  if (process.env.APP_COMMIT) return process.env.APP_COMMIT.slice(0, 7);
  try {
    return execSync("git rev-parse --short=7 HEAD", { stdio: ["ignore", "pipe", "ignore"] })
      .toString()
      .trim();
  } catch {
    return "dev";
  }
}

/**
 * Serves `/config.js` to `npm run dev` the way nginx serves it in the image,
 * from the shell's environment: `CLERK_PUBLISHABLE_KEY=pk_test_… npm run dev`.
 */
function runtimeConfig(): Plugin {
  return {
    name: "ambrosia-runtime-config",
    configureServer(server) {
      server.middlewares.use("/config.js", (_request, response) => {
        const config = { clerkPublishableKey: process.env.CLERK_PUBLISHABLE_KEY ?? "" };
        response.setHeader("content-type", "application/javascript");
        response.end(`window.__AMBROSIA_CONFIG__ = ${JSON.stringify(config)};\n`);
      });
    },
  };
}

const { version } = JSON.parse(
  readFileSync(new URL("./package.json", import.meta.url), "utf8"),
) as { version: string };

// The dev server proxies /api so `npm run dev` sees the same paths the
// deployed SPA sees through Caddy.
export default defineConfig({
  plugins: [react(), tailwindcss(), runtimeConfig()],
  define: {
    __APP_VERSION__: JSON.stringify(version),
    __APP_COMMIT__: JSON.stringify(buildCommit()),
  },
  // `@/` is where shadcn puts and looks for its components.
  resolve: { alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) } },
  // Vitest covers the pure modules only — matching, formatting and value
  // handling. There are no component tests: assertions about markup change
  // whenever the UI does, and Playwright already proves the screen works.
  test: {
    include: ["src/**/*.test.ts"],
    environment: "node",
    // West of Greenwich, where reading a `YYYY-MM-DD` as UTC moves the day:
    // on a UTC runner the date tests would pass without testing anything.
    env: { TZ: "America/Los_Angeles" },
  },
  server: {
    proxy: {
      "/api": {
        target: process.env.VITE_API_ORIGIN ?? "http://localhost:8080",
        changeOrigin: true,
      },
    },
  },
});
