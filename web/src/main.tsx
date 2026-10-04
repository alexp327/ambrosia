import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "@fontsource-variable/jost";
import "@fontsource/bebas-neue";
import "@fontsource/yellowtail";
import { App } from "./App.tsx";
import "./index.css";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
