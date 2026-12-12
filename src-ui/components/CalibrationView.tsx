import React, { useEffect } from "react";
import { closeCalibrationScreen } from "../api/tauri";

const STEPS = Array.from({ length: 16 }, (_, i) => Math.round((i / 15) * 255));

export const CalibrationView: React.FC = () => {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") void closeCalibrationScreen();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  return (
    <div
      onClick={() => void closeCalibrationScreen()}
      style={{
        height: "100vh",
        width: "100vw",
        background: "#121212",
        color: "#e2e8f0",
        display: "flex",
        flexDirection: "column",
        justifyContent: "center",
        alignItems: "center",
        gap: 24,
        cursor: "pointer"
      }}
    >
      <div style={{ fontSize: 18, fontWeight: 600 }}>Parla Ekran Kalibrasyon Testi (Çıkmak için tıklayın veya ESC)</div>
      <div style={{ display: "flex", width: "80%", height: 120, border: "1px solid #475569" }}>
        {STEPS.map((v) => (
          <div
            key={v}
            style={{
              flex: 1,
              background: `rgb(${v},${v},${v})`,
              display: "flex",
              alignItems: "flex-end",
              justifyContent: "center",
              paddingBottom: 6,
              fontSize: 10,
              color: v > 128 ? "#111" : "#eee"
            }}
          >
            {Math.round((v / 255) * 100)}%
          </div>
        ))}
      </div>
    </div>
  );
};
