import React, { useEffect, useState } from "react";
import { Sun } from "lucide-react";

export const OsdView: React.FC = () => {
  const [brightness, setBrightness] = useState(80);

  useEffect(() => {
    let unlisten: (() => void) | undefined;
    void import("@tauri-apps/api/event").then(async ({ listen }) => {
      unlisten = await listen<{ brightness: number }>("parla-osd", (ev) => {
        setBrightness(ev.payload.brightness);
      });
    });
    return () => {
      if (unlisten) unlisten();
    };
  }, []);

  return (
    <div
      style={{
        height: "100vh",
        display: "flex",
        flexDirection: "column",
        justifyContent: "center",
        padding: "10px 14px",
        background: "var(--bg-window)",
        border: "1px solid var(--border-strong)",
        borderRadius: 14,
        boxSizing: "border-box",
        gap: 8
      }}
    >
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
        <span style={{ display: "flex", alignItems: "center", gap: 6, fontSize: 12.5, fontWeight: 600 }}>
          <Sun size={15} color="var(--accent)" />
          <span>Parla</span>
        </span>
        <span style={{ fontWeight: 700, fontSize: 13.5, color: "var(--accent)" }}>{brightness}%</span>
      </div>
      <div style={{ height: 6, borderRadius: 99, background: "var(--slider-track)", overflow: "hidden" }}>
        <div
          style={{
            width: `${brightness}%`,
            height: "100%",
            background: "var(--accent)",
            transition: "width 120ms ease"
          }}
        />
      </div>
    </div>
  );
};
