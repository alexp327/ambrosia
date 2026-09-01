import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// The dev server proxies /api so `npm run dev` sees the same paths the
// deployed SPA sees through Caddy.
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      "/api": {
        target: process.env.VITE_API_ORIGIN ?? "http://localhost:8080",
        changeOrigin: true,
      },
    },
  },
});
