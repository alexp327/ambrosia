import { fileURLToPath } from "node:url";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

// The dev server proxies /api so `npm run dev` sees the same paths the
// deployed SPA sees through Caddy.
export default defineConfig({
  plugins: [react(), tailwindcss()],
  // `@/` is where shadcn puts and looks for its components.
  resolve: { alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) } },
  // Vitest covers the pure modules only — matching, formatting and value
  // handling. There are no component tests: assertions about markup change
  // whenever the UI does, and Playwright already proves the screen works.
  test: {
    include: ["src/**/*.test.ts"],
    environment: "node",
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
