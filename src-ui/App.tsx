import React, { useCallback, useEffect, useState } from "react";
import {
  CheckSquare,
  Clock,
  Info,
  Keyboard,
  Layers,
  Monitor,
  Play,
  Plus,
  RefreshCw,
  Settings,
  Sun,
  Trash2,
  Zap
} from "lucide-react";
import {
  applyPreset,
  getConfig,
  getDisplays,
  openCalibrationScreen,
  setDisplayValues,
  updateAppRules,
  updateHotkeys,
  updatePresets,
  updateSchedules,
  updateSettings,
  updateTriggers
} from "./api/tauri";
import { CalibrationView } from "./components/CalibrationView";
import { FlyoutView } from "./components/FlyoutView";
import { OsdView } from "./components/OsdView";
import type { DisplayInfo, LanguageId, ParlaConfig, ParlaSettings, ThemeId } from "./types/parla";

type TabId = "displays" | "presets" | "schedules" | "rules" | "triggers" | "hotkeys" | "settings" | "about";

function resolveDomTheme(theme: ThemeId): string {
  if (theme === "system") {
    return window.matchMedia && window.matchMedia("(prefers-color-scheme: light)").matches
      ? "light"
      : "dark";
  }
  return theme;
}

function getWindowLabel(): string {
  try {
    if (typeof window !== "undefined" && "__TAURI_INTERNALS__" in window) {
      const meta = (window as unknown as { __TAURI_INTERNALS__?: { metadata?: { currentWindow?: { label?: string } } } })
        .__TAURI_INTERNALS__?.metadata?.currentWindow?.label;
      if (meta) return meta;
    }
  } catch {
    // ignore
  }
  return "main";
}

export const App: React.FC = () => {
  const [windowLabel] = useState<string>(() => getWindowLabel());
  const [config, setConfig] = useState<ParlaConfig | null>(null);
  const [displays, setDisplays] = useState<DisplayInfo[]>([]);
  const [tab, setTab] = useState<TabId>("displays");

  const refreshDisplays = useCallback(async () => {
    const list = await getDisplays();
    setDisplays(list);
  }, []);

  const loadAll = useCallback(async () => {
    const [cfg, list] = await Promise.all([getConfig(), getDisplays()]);
    setConfig(cfg);
    setDisplays(list);
    document.documentElement.setAttribute("data-theme", resolveDomTheme(cfg.settings.theme));
  }, []);

  useEffect(() => {
    void loadAll();
    let unlisten: (() => void) | undefined;
    if (typeof window !== "undefined" && "__TAURI_INTERNALS__" in window) {
      void import("@tauri-apps/api/event").then(async ({ listen }) => {
        unlisten = await listen("parla-displays-changed", () => void refreshDisplays());
      });
    }
    return () => {
      if (unlisten) unlisten();
    };
  }, [loadAll, refreshDisplays]);

  if (windowLabel === "osd") return <OsdView />;
  if (windowLabel === "calibration") return <CalibrationView />;
  if (!config) return null;
  if (windowLabel === "flyout") {
    return (
      <FlyoutView
        config={config}
        displays={displays}
        onDisplaysChange={setDisplays}
        onRefresh={() => void refreshDisplays()}
      />
    );
  }

  const lang = config.settings.language;
  const isTr = lang === "tr";

  const saveSettings = async (next: ParlaSettings) => {
    document.documentElement.setAttribute("data-theme", resolveDomTheme(next.theme));
    const saved = await updateSettings(next);
    setConfig({ ...config, settings: saved });
  };

  const navItems: Array<{ id: TabId; label: string; icon: React.ReactNode }> = [
    { id: "displays", label: isTr ? "Ekranlar" : "Displays", icon: <Monitor size={16} /> },
    { id: "presets", label: isTr ? "Ön Ayarlar" : "Presets", icon: <Layers size={16} /> },
    { id: "schedules", label: isTr ? "Zamanlamalar" : "Schedules", icon: <Clock size={16} /> },
    { id: "rules", label: isTr ? "Uygulama Kuralları" : "App Rules", icon: <CheckSquare size={16} /> },
    { id: "triggers", label: isTr ? "Tetikleyiciler" : "Triggers", icon: <Zap size={16} /> },
    { id: "hotkeys", label: isTr ? "Kısayollar" : "Shortcuts", icon: <Keyboard size={16} /> },
    { id: "settings", label: isTr ? "Genel" : "General", icon: <Settings size={16} /> },
    { id: "about", label: isTr ? "Hakkında" : "About", icon: <Info size={16} /> }
  ];

  const toggle = (key: keyof ParlaSettings, label: string) => (
    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
      <span>{label}</span>
      <button
        type="button"
        className={`switch ${config.settings[key] ? "on" : ""}`}
        onClick={() => void saveSettings({ ...config.settings, [key]: !config.settings[key] })}
      >
        <span className="switch-knob" />
      </button>
    </div>
  );

  return (
    <div className="hub-shell">
      <aside className="hub-sidebar">
        <div className="hub-brand">
          <div className="hub-logo-badge" style={{ background: "#eab308" }}>
            <Sun size={18} color="#111827" />
          </div>
          <div>
            <div style={{ fontWeight: 700, fontSize: 13.5, color: "var(--text-strong)" }}>Parla</div>
            <div style={{ fontSize: 11, color: "var(--text-muted)" }}>0.2.3</div>
          </div>
        </div>

        <nav className="hub-nav">
          {navItems.map((n) => (
            <button
              key={n.id}
              type="button"
              className={`nav-item ${tab === n.id ? "active" : ""}`}
              onClick={() => setTab(n.id)}
            >
              <span className="nav-item-left">
                {n.icon}
                <span>{n.label}</span>
              </span>
            </button>
          ))}
        </nav>

        <div style={{ padding: "8px 10px", fontSize: 11, color: "var(--text-muted)" }}>
          tarus.tr · Parla
        </div>
      </aside>

      <main className="hub-main">
        <header className="hub-topbar">
          <span style={{ fontSize: 12.5, color: "var(--text-muted)" }}>
            {isTr ? "Ekran parlaklığı, kontrast ve renk sıcaklığı" : "Screen brightness, contrast & color temperature"}
          </span>
          <div className="hub-topbar-actions">
            <button type="button" className="btn btn-sm" onClick={() => void refreshDisplays()}>
              <RefreshCw size={13} />
              <span>{isTr ? "Yenile" : "Refresh"}</span>
            </button>
          </div>
        </header>

        <div className="hub-content">
          {tab === "displays" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              {displays.map((d) => (
                <div key={d.id} className="card" style={{ display: "flex", flexDirection: "column", gap: 10 }}>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                    <div>
                      <div style={{ fontWeight: 600, fontSize: 14, color: "var(--text-strong)" }}>{d.name}</div>
                      <div style={{ fontSize: 11.5, color: "var(--text-muted)" }}>
                        {d.builtin ? (isTr ? "Dahili Ekran" : "Built-in") : isTr ? "Harici Ekran" : "External"} · {d.mode.toUpperCase()}
                      </div>
                    </div>
                  </div>

                  <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12 }}>
                      <span>{isTr ? "Parlaklık" : "Brightness"}</span>
                      <span style={{ color: "var(--accent)", fontWeight: 600 }}>{d.brightness}%</span>
                    </div>
                    <input
                      type="range"
                      min={0}
                      max={100}
                      value={d.brightness}
                      onChange={(e) => {
                        const b = Number(e.target.value);
                        setDisplays((prev) => prev.map((x) => (x.id === d.id ? { ...x, brightness: b } : x)));
                        void setDisplayValues(d.id, b, d.contrast, d.temperature);
                      }}
                    />
                  </div>

                  <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12 }}>
                      <span>{isTr ? "Kontrast" : "Contrast"}</span>
                      <span style={{ color: "var(--accent)", fontWeight: 600 }}>{d.contrast}%</span>
                    </div>
                    <input
                      type="range"
                      min={0}
                      max={100}
                      value={d.contrast}
                      onChange={(e) => {
                        const c = Number(e.target.value);
                        setDisplays((prev) => prev.map((x) => (x.id === d.id ? { ...x, contrast: c } : x)));
                        void setDisplayValues(d.id, d.brightness, c, d.temperature);
                      }}
                    />
                  </div>

                  <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
                    <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12 }}>
                      <span>{isTr ? "Renk Sıcaklığı" : "Color Temperature"}</span>
                      <span style={{ color: "var(--accent)", fontWeight: 600 }}>{d.temperature} K</span>
                    </div>
                    <input
                      type="range"
                      className="tarus-range temp-range"
                      min={1800}
                      max={6500}
                      step={50}
                      value={d.temperature}
                      onChange={(e) => {
                        const t = Number(e.target.value);
                        setDisplays((prev) => prev.map((x) => (x.id === d.id ? { ...x, temperature: t } : x)));
                        void setDisplayValues(d.id, d.brightness, d.contrast, t);
                      }}
                    />
                  </div>
                </div>
              ))}
            </div>
          )}

          {tab === "presets" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div className="card" style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <div>
                  <div style={{ fontWeight: 600, fontSize: 14, color: "var(--text-strong)" }}>
                    {isTr ? "Ekran kalibrasyon testi" : "Display Calibration Test"}
                  </div>
                  <div style={{ fontSize: 12, color: "var(--text-muted)" }}>
                    {isTr ? "Parlaklık ve siyah seviyesini tam ekranda test edin." : "Test brightness and black levels fullscreen."}
                  </div>
                </div>
                <button type="button" className="btn btn-primary btn-sm" onClick={() => void openCalibrationScreen()}>
                  {isTr ? "Test Ekranını Aç" : "Open Test Screen"}
                </button>
              </div>

              <div style={{ display: "flex", justifyContent: "flex-end" }}>
                <button
                  type="button"
                  className="btn btn-primary btn-sm"
                  onClick={() => {
                    const next = [
                      ...config.presets,
                      {
                        id: `preset_${Date.now()}`,
                        builtInKey: "",
                        name: isTr ? "Yeni Ön Ayar" : "New Preset",
                        targetDisplay: "__ALL__",
                        applyBrightness: true,
                        brightness: 60,
                        applyContrast: true,
                        contrast: 50,
                        applyTemperature: true,
                        temperature: 5000
                      }
                    ];
                    setConfig({ ...config, presets: next });
                    void updatePresets(next);
                  }}
                >
                  <Plus size={14} />
                  <span>{isTr ? "Ön ayar ekle" : "Add Preset"}</span>
                </button>
              </div>

              {config.presets.map((p) => (
                <div key={p.id} className="card" style={{ display: "flex", flexDirection: "column", gap: 10 }}>
                  <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
                    <input
                      type="text"
                      className="tarus-input"
                      value={p.name}
                      onChange={(e) => {
                        const next = config.presets.map((x) => (x.id === p.id ? { ...x, name: e.target.value } : x));
                        setConfig({ ...config, presets: next });
                        void updatePresets(next);
                      }}
                      style={{ flex: 1 }}
                    />
                    <button
                      type="button"
                      className="btn btn-primary btn-sm"
                      onClick={() => void applyPreset(p.id).then(refreshDisplays)}
                    >
                      <Play size={13} />
                      <span>{isTr ? "Şimdi uygula" : "Apply now"}</span>
                    </button>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => {
                        const next = config.presets.filter((x) => x.id !== p.id);
                        setConfig({ ...config, presets: next });
                        void updatePresets(next);
                      }}
                    >
                      <Trash2 size={13} />
                    </button>
                  </div>

                  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr 1fr", gap: 10, fontSize: 12 }}>
                    <label>
                      <div>{isTr ? `Parlaklık (${p.brightness}%)` : `Brightness (${p.brightness}%)`}</div>
                      <input
                        type="range"
                        min={0}
                        max={100}
                        value={p.brightness}
                        onChange={(e) => {
                          const next = config.presets.map((x) =>
                            x.id === p.id ? { ...x, brightness: Number(e.target.value) } : x
                          );
                          setConfig({ ...config, presets: next });
                          void updatePresets(next);
                        }}
                      />
                    </label>
                    <label>
                      <div>{isTr ? `Kontrast (${p.contrast}%)` : `Contrast (${p.contrast}%)`}</div>
                      <input
                        type="range"
                        min={0}
                        max={100}
                        value={p.contrast}
                        onChange={(e) => {
                          const next = config.presets.map((x) =>
                            x.id === p.id ? { ...x, contrast: Number(e.target.value) } : x
                          );
                          setConfig({ ...config, presets: next });
                          void updatePresets(next);
                        }}
                      />
                    </label>
                    <label>
                      <div>{isTr ? `Sıcaklık (${p.temperature} K)` : `Temp (${p.temperature} K)`}</div>
                      <input
                        type="range"
                        min={1800}
                        max={6500}
                        step={50}
                        value={p.temperature}
                        onChange={(e) => {
                          const next = config.presets.map((x) =>
                            x.id === p.id ? { ...x, temperature: Number(e.target.value) } : x
                          );
                          setConfig({ ...config, presets: next });
                          void updatePresets(next);
                        }}
                      />
                    </label>
                  </div>
                </div>
              ))}
            </div>
          )}

          {tab === "schedules" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div className="card" style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <span style={{ fontWeight: 600 }}>{isTr ? "Zamanlamaları Etkinleştir" : "Enable Schedules"}</span>
                <div style={{ display: "flex", gap: 10, alignItems: "center" }}>
                  <button
                    type="button"
                    className={`switch ${config.settings.enableSchedules ? "on" : ""}`}
                    onClick={() =>
                      void saveSettings({ ...config.settings, enableSchedules: !config.settings.enableSchedules })
                    }
                  >
                    <span className="switch-knob" />
                  </button>
                  <button
                    type="button"
                    className="btn btn-primary btn-sm"
                    onClick={() => {
                      const next = [
                        ...config.schedules,
                        {
                          id: `sched_${Date.now()}`,
                          enabled: true,
                          timeHhmm: "22:00",
                          presetId: config.presets[0]?.id ?? "night",
                          targetDisplay: "__ALL__"
                        }
                      ];
                      setConfig({ ...config, schedules: next });
                      void updateSchedules(next);
                    }}
                  >
                    <Plus size={14} />
                    <span>{isTr ? "Zamanlama Ekle" : "Add Schedule"}</span>
                  </button>
                </div>
              </div>

              {config.schedules.map((s) => (
                <div key={s.id} className="card" style={{ display: "flex", alignItems: "center", gap: 10 }}>
                  <button
                    type="button"
                    className={`switch ${s.enabled ? "on" : ""}`}
                    onClick={() => {
                      const next = config.schedules.map((x) =>
                        x.id === s.id ? { ...x, enabled: !x.enabled } : x
                      );
                      setConfig({ ...config, schedules: next });
                      void updateSchedules(next);
                    }}
                  >
                    <span className="switch-knob" />
                  </button>
                  <input
                    type="time"
                    className="tarus-input"
                    value={s.timeHhmm}
                    onChange={(e) => {
                      const next = config.schedules.map((x) =>
                        x.id === s.id ? { ...x, timeHhmm: e.target.value } : x
                      );
                      setConfig({ ...config, schedules: next });
                      void updateSchedules(next);
                    }}
                  />
                  <select
                    className="tarus-select"
                    value={s.presetId}
                    onChange={(e) => {
                      const next = config.schedules.map((x) =>
                        x.id === s.id ? { ...x, presetId: e.target.value } : x
                      );
                      setConfig({ ...config, schedules: next });
                      void updateSchedules(next);
                    }}
                    style={{ flex: 1 }}
                  >
                    {config.presets.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.name}
                      </option>
                    ))}
                  </select>
                  <button
                    type="button"
                    className="btn btn-sm"
                    onClick={() => {
                      const next = config.schedules.filter((x) => x.id !== s.id);
                      setConfig({ ...config, schedules: next });
                      void updateSchedules(next);
                    }}
                  >
                    <Trash2 size={13} />
                  </button>
                </div>
              ))}
            </div>
          )}

          {tab === "rules" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div className="card" style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <span style={{ fontWeight: 600 }}>{isTr ? "Uygulama Kuralları" : "App Rules"}</span>
                <div style={{ display: "flex", gap: 10, alignItems: "center" }}>
                  <button
                    type="button"
                    className={`switch ${config.settings.enableAppRules ? "on" : ""}`}
                    onClick={() =>
                      void saveSettings({ ...config.settings, enableAppRules: !config.settings.enableAppRules })
                    }
                  >
                    <span className="switch-knob" />
                  </button>
                  <button
                    type="button"
                    className="btn btn-primary btn-sm"
                    onClick={() => {
                      const next = [
                        ...config.appRules,
                        {
                          id: `rule_${Date.now()}`,
                          enabled: true,
                          processName: "VLC",
                          presetId: config.presets[0]?.id ?? "movie"
                        }
                      ];
                      setConfig({ ...config, appRules: next });
                      void updateAppRules(next);
                    }}
                  >
                    <Plus size={14} />
                    <span>{isTr ? "Kural Ekle" : "Add Rule"}</span>
                  </button>
                </div>
              </div>

              {config.appRules.map((r) => (
                <div key={r.id} className="card" style={{ display: "flex", alignItems: "center", gap: 10 }}>
                  <button
                    type="button"
                    className={`switch ${r.enabled ? "on" : ""}`}
                    onClick={() => {
                      const next = config.appRules.map((x) =>
                        x.id === r.id ? { ...x, enabled: !x.enabled } : x
                      );
                      setConfig({ ...config, appRules: next });
                      void updateAppRules(next);
                    }}
                  >
                    <span className="switch-knob" />
                  </button>
                  <input
                    type="text"
                    className="tarus-input"
                    value={r.processName}
                    onChange={(e) => {
                      const next = config.appRules.map((x) =>
                        x.id === r.id ? { ...x, processName: e.target.value } : x
                      );
                      setConfig({ ...config, appRules: next });
                      void updateAppRules(next);
                    }}
                    style={{ flex: 1 }}
                  />
                  <select
                    className="tarus-select"
                    value={r.presetId}
                    onChange={(e) => {
                      const next = config.appRules.map((x) =>
                        x.id === r.id ? { ...x, presetId: e.target.value } : x
                      );
                      setConfig({ ...config, appRules: next });
                      void updateAppRules(next);
                    }}
                  >
                    {config.presets.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.name}
                      </option>
                    ))}
                  </select>
                  <button
                    type="button"
                    className="btn btn-sm"
                    onClick={() => {
                      const next = config.appRules.filter((x) => x.id !== r.id);
                      setConfig({ ...config, appRules: next });
                      void updateAppRules(next);
                    }}
                  >
                    <Trash2 size={13} />
                  </button>
                </div>
              ))}
            </div>
          )}

          {tab === "triggers" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div className="card" style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <span style={{ fontWeight: 600 }}>{isTr ? "Güç Tetikleyicileri" : "Power Triggers"}</span>
                <button
                  type="button"
                  className={`switch ${config.settings.enableTriggers ? "on" : ""}`}
                  onClick={() =>
                    void saveSettings({ ...config.settings, enableTriggers: !config.settings.enableTriggers })
                  }
                >
                  <span className="switch-knob" />
                </button>
              </div>
              {config.triggers.map((tr) => (
                <div key={tr.id} className="card" style={{ display: "flex", alignItems: "center", gap: 10 }}>
                  <button
                    type="button"
                    className={`switch ${tr.enabled ? "on" : ""}`}
                    onClick={() => {
                      const next = config.triggers.map((x) =>
                        x.id === tr.id ? { ...x, enabled: !x.enabled } : x
                      );
                      setConfig({ ...config, triggers: next });
                      void updateTriggers(next);
                    }}
                  >
                    <span className="switch-knob" />
                  </button>
                  <span style={{ flex: 1 }}>
                    {tr.kind === "on_battery"
                      ? isTr
                        ? "Pil gücüne geçildiğinde"
                        : "On Battery Power"
                      : isTr
                        ? "Şarja takıldığında"
                        : "On AC Power"}
                  </span>
                  <select
                    className="tarus-select"
                    value={tr.presetId}
                    onChange={(e) => {
                      const next = config.triggers.map((x) =>
                        x.id === tr.id ? { ...x, presetId: e.target.value } : x
                      );
                      setConfig({ ...config, triggers: next });
                      void updateTriggers(next);
                    }}
                  >
                    {config.presets.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.name}
                      </option>
                    ))}
                  </select>
                </div>
              ))}
            </div>
          )}

          {tab === "hotkeys" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
              <div className="card" style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <span style={{ fontWeight: 600 }}>{isTr ? "Kısayolları Etkinleştir" : "Enable Shortcuts"}</span>
                <button
                  type="button"
                  className={`switch ${config.settings.enableHotkeys ? "on" : ""}`}
                  onClick={() =>
                    void saveSettings({ ...config.settings, enableHotkeys: !config.settings.enableHotkeys })
                  }
                >
                  <span className="switch-knob" />
                </button>
              </div>
              {config.hotkeys.map((h) => (
                <div key={h.action} className="card" style={{ display: "flex", alignItems: "center", gap: 10 }}>
                  <button
                    type="button"
                    className={`switch ${h.enabled ? "on" : ""}`}
                    onClick={() => {
                      const next = config.hotkeys.map((x) =>
                        x.action === h.action ? { ...x, enabled: !x.enabled } : x
                      );
                      setConfig({ ...config, hotkeys: next });
                      void updateHotkeys(next);
                    }}
                  >
                    <span className="switch-knob" />
                  </button>
                  <span style={{ flex: 1 }}>{h.action}</span>
                  <input
                    type="text"
                    className="tarus-input"
                    value={h.shortcut}
                    onChange={(e) => {
                      const next = config.hotkeys.map((x) =>
                        x.action === h.action ? { ...x, shortcut: e.target.value } : x
                      );
                      setConfig({ ...config, hotkeys: next });
                      void updateHotkeys(next);
                    }}
                    style={{ width: 200, fontFamily: "monospace", textAlign: "center" }}
                  />
                </div>
              ))}
            </div>
          )}

          {tab === "settings" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
              <div className="card" style={{ display: "flex", flexDirection: "column", gap: 12 }}>
                <div style={{ fontWeight: 600, fontSize: 13.5, color: "var(--text-strong)" }}>
                  {isTr ? "Uygulama davranışı" : "Application Behavior"}
                </div>
                {toggle("startAtLogin", isTr ? "Sistemle birlikte başlat" : "Start at login")}
                {toggle("startInTray", isTr ? "Sistem tepsisinde başlat" : "Start minimized in tray")}
                {toggle("minimizeToTray", isTr ? "Kapatınca simge durumuna küçült" : "Minimize to tray on close")}
                {toggle(
                  "autoHideFlyout",
                  isTr ? "Tepsiden açıldığında dışarı tıklayınca otomatik gizle" : "Auto-hide flyout"
                )}
                {toggle(
                  "showBrieflyOnLevelChange",
                  isTr ? "Seviyeler değiştiğinde Parla bildirimini kısaca göster" : "Show OSD on change"
                )}
                <div style={{ display: "flex", flexDirection: "column", gap: 6, marginTop: 4 }}>
                  <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12.5 }}>
                    <span>{isTr ? "Tepsi İkonu Scroll Adımı" : "Tray Icon Scroll Step"}</span>
                    <span style={{ color: "var(--accent)", fontWeight: 600 }}>{config.settings.trayScrollStep}%</span>
                  </div>
                  <input
                    type="range"
                    min={1}
                    max={20}
                    value={config.settings.trayScrollStep}
                    onChange={(e) =>
                      void saveSettings({ ...config.settings, trayScrollStep: Number(e.target.value) })
                    }
                  />
                </div>
              </div>

              <div className="card" style={{ display: "flex", flexDirection: "column", gap: 12 }}>
                <div style={{ fontWeight: 600, fontSize: 13.5, color: "var(--text-strong)" }}>
                  {isTr ? "Parlaklık davranışı" : "Brightness Behavior"}
                </div>
                {toggle("reapplyOnStartup", isTr ? "Açılışta kayıtlı parlaklığı yeniden uygula" : "Reapply on startup")}
                {toggle("restoreOnExit", isTr ? "Çıkışta donanım/gamma ayarını geri yükle" : "Restore on exit")}
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                  <span>{isTr ? "Dil" : "Language"}</span>
                  <select
                    className="tarus-select"
                    value={config.settings.language}
                    onChange={(e) =>
                      void saveSettings({ ...config.settings, language: e.target.value as LanguageId })
                    }
                  >
                    <option value="tr">Türkçe</option>
                    <option value="en">English</option>
                  </select>
                </div>
              </div>
            </div>
          )}

          {tab === "about" && (
            <div className="card" style={{ display: "flex", flexDirection: "column", gap: 10 }}>
              <div style={{ fontWeight: 700, fontSize: 16, color: "var(--text-strong)" }}>Parla · Tarus</div>
              <div style={{ fontSize: 12.5, color: "var(--text-muted)" }}>
                {isTr ? "Sürüm" : "Version"}: 0.2.3 · macOS (IOAVService + DisplayServices + CoreGraphics)
              </div>
              <div style={{ fontSize: 13, lineHeight: 1.55, color: "var(--text-primary)" }}>
                {isTr
                  ? "Dahili ve harici ekranlar için parlaklık, kontrast, renk sıcaklığı, zamanlama ve uygulama kuralları yönetimi."
                  : "Brightness, contrast, color temperature, schedules and app rules for built-in and external displays."}
              </div>
              <div style={{ fontSize: 12, color: "var(--text-muted)" }}>github.com/tarusatolye/parla · MIT</div>
            </div>
          )}
        </div>
      </main>
    </div>
  );
};
