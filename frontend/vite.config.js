import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  // The project's env files use REACT_APP_* names (see .env.example).
  envPrefix: ["VITE_", "REACT_APP_"],
  server: { port: 5173, strictPort: true },
});
