import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// В разработке API (FinRag.Api) слушает :5080, Vite проксирует /api туда.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { "/api": { target: "http://localhost:5080", changeOrigin: true } },
  },
});
