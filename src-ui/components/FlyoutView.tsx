import React from "react";
import { Settings, Sun, X } from "lucide-react";
import { applyPreset, hideFlyout, openMainWindow, setDisplayValues } from "../api/tauri";
import type { DisplayInfo, ParlaConfig } from "../types/parla";

interface Props {
  config: ParlaConfig;
  displays: DisplayInfo[];
  onDisplaysChange: React.Dispatch<React.SetStateAction<DisplayInfo[]>>;
  onRefresh: () => void;
}

export const FlyoutView: React.FC<Props> = ({ config, displays, onDisplaysChange, onRefresh }) => {
  const isTr = config.settings.language === "tr";
  const opacity = Math.max(0.6, Math.min(1, config.settings.flyoutOpacity / 100));

  const updateDisp = (d: DisplayInfo, b: number, c: number, t: number) => {
    onDisplaysChange((prev) =>
      prev.map((x) => (x.id === d.id ? { ...x, brightness: b, contrast: c, temperature: t } : x))
    );
    void setDisplayValues(d.id, b, c, t);
  };

  return (
    <div
      className="flyout-shell"
      style={{
        opacity,
        height: "100vh",
        display: "flex",
        flexDirection: "column",
        padding: 12,
        background: "var(--bg-window)",
        border: "1px solid var(--border-strong)",
        borderRadius: 14,
        boxSizing: "border-box",
        gap: 10
      }}
    >
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
        <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
          <Sun size={16} color="var(--accent)" />
          <span style={{ fontWeight: 700, fontSize: 13.5, color: "var(--text-strong)" }}>Parla</span>
        </div>
        <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
          <button
            type="button"
            className="btn btn-sm"
            onClick={() => void openMainWindow()}
            title={isTr ? "Ayarlar" : "Settings"}
          >
            <Settings size={13} />
          </button>
          <button
            type="button"
            className="btn btn-sm"
            onClick={() => void hideFlyout()}
            title={isTr ? "Kapat" : "Close"}
          >
            <X size={13} />
          </button>
        </div>
      </div>

      <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
        {config.presets.slice(0, 4).map((p) => (
          <button
            key={p.id}
            type="button"
            className={`btn btn-sm ${config.activePresetId === p.id ? "btn-primary" : ""}`}
            onClick={() => void applyPreset(p.id).then(onRefresh)}
          >
            {p.name}
          </button>
        ))}
      </div>

      <div style={{ flex: 1, overflowY: "auto", display: "flex", flexDirection: "column", gap: 10 }}>
        {displays.map((d) => (
          <div key={d.id} className="card" style={{ padding: 10, display: "flex", flexDirection: "column", gap: 8 }}>
            <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12.5, fontWeight: 600 }}>
              <span>{d.name}</span>
              <span style={{ fontSize: 11, color: "var(--text-muted)" }}>{d.mode.toUpperCase()}</span>
            </div>

            <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
              <div style={{ display: "flex", justifyContent: "space-between", fontSize: 11.5 }}>
                <span>{isTr ? "Parlaklık" : "Brightness"}</span>
                <span style={{ color: "var(--accent)", fontWeight: 600 }}>{d.brightness}%</span>
              </div>
              <input
                type="range"
                min={0}
                max={100}
                value={d.brightness}
                onChange={(e) => updateDisp(d, Number(e.target.value), d.contrast, d.temperature)}
              />
            </div>

            <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
              <div style={{ display: "flex", justifyContent: "space-between", fontSize: 11.5 }}>
                <span>{isTr ? "Kontrast" : "Contrast"}</span>
                <span style={{ color: "var(--accent)", fontWeight: 600 }}>{d.contrast}%</span>
              </div>
              <input
                type="range"
                min={0}
                max={100}
                value={d.contrast}
                onChange={(e) => updateDisp(d, d.brightness, Number(e.target.value), d.temperature)}
              />
            </div>

            <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
              <div style={{ display: "flex", justifyContent: "space-between", fontSize: 11.5 }}>
                <span>{isTr ? "Renk Sıcaklığı" : "Color Temp"}</span>
                <span style={{ color: "var(--accent)", fontWeight: 600 }}>{d.temperature} K</span>
              </div>
              <input
                type="range"
                className="tarus-range temp-range"
                min={1800}
                max={6500}
                step={50}
                value={d.temperature}
                onChange={(e) => updateDisp(d, d.brightness, d.contrast, Number(e.target.value))}
              />
            </div>
          </div>
        ))}
      </div>
    </div>
  );
};
