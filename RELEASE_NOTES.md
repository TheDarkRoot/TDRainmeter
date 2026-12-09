<p align="center"><img src="https://raw.githubusercontent.com/TheDarkRoot/FileStore/master/Images/TheDarkRoot/Banner.png" width="230"></p>

<h2 align="center">TDRainmeter v4.3.1 <sub>(Alpha)</sub></h2>
<h4 align="center">A portable, hacker-style Rainmeter desktop for Windows — download, unzip, run.</h4>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%207%E2%80%9311-0078D6?logo=windows&logoColor=white">
  <img src="https://img.shields.io/badge/built%20with-Rainmeter%204.5.28-0a84ff">
  <img src="https://img.shields.io/badge/install-not%20required-brightgreen">
  <img src="https://img.shields.io/badge/license-GPL--3.0-blue">
</p>

---

TDRainmeter turns a plain Windows desktop into a live, terminal-inspired control panel. Everything the skins need — the Rainmeter runtime, plugins, fonts, language packs and hardware-sensor tools — ships **inside the package**. There is nothing to install: unzip it, run `Rainmeter.exe`, and delete the folder when you're done.

## ✨ Highlights

- 🧳 **100% portable** — runs straight from the folder; no installer, no admin rights, nothing written outside it.
- 🖥️ **Cohesive dark, monitoring-first look** out of the box.
- 🎨 **4 built-in color themes** — **Blue · Green · Orange · Red** across most skins.
- 📦 **Batteries included** — bundled **Rainmeter 4.5.28**, **18 plugins**, **36 language packs**, **28 fonts** and **OpenHardwareMonitor** for live sensors.
- 🧩 **79 ready-to-use skins** across **11 categories** — drop any onto your desktop and go.

## 📂 What's inside

### 🧰 Bundled runtime (portable)
- **Rainmeter 4.5.28** runtime (`Rainmeter.exe`, `Rainmeter.dll`) + `RestartRainmeter.exe` and `SkinInstaller.exe`
- A standalone **Rainmeter 4.5.28 installer** under `Files/` if you ever want a system-wide install
- **OpenHardwareMonitor** for CPU/GPU temperatures, fan speeds and voltages

### 🧩 Skins — 79 across 11 categories
- **Clock** — 4 color variants
- **Fan** — animated gauges in 4 brands (Default · ATI · Razer · ROG), each in 4 colors + **mini** sizes
- **Map** — Map, Planet and rotating **Sphere** styles
- **Net IN / Net OUT** — live up/down bandwidth meters (4 colors each)
- **Player** — now-playing media controls (4 colors; default player **AIMP**, configurable)
- **RSS** — live feed reader (4 colors)
- **Smoke** — animated side decorations
- **Visualizer** & **Visualizador EQ** — real-time audio spectrum visualizers
- **Weather** — current-conditions skin

### 🔌 Plugins (18)
ActionTimer · AdvancedCPU · AudioLevel · CoreTemp · FileView · FolderInfo · InputText · PerfMon · PingPlugin · PowerPlugin · QuotePlugin · ResMon · RunCommand · SpeedFanPlugin · UsageMonitor · Win7AudioPlugin · WindowMessagePlugin · iTunesPlugin

### 🌍 Localization & assets
- **36 language packs** for the Rainmeter UI
- **28 bundled fonts** (Agency, Bebas Neue, DS-Digital, Futura, Fairview and more) so skins look identical on any PC

## ⚙️ Customization

Everything is tunable from one file — `Skins/Files/@Resources/variables.ini`:
- **`Scale`** — resize every skin at once (0.1 small → 1.0 fullscreen)
- **`Color`** — audio-visualizer bar color (RGBA)
- **`PlayerName`** — set your media player (AIMP, Spotify, iTunes, foobar2000, …)
- **Spectrum** — bar width, gap, count and smoothing for the visualizer

Per-skin color is just a matter of loading the Blue / Green / Orange / Red variant.

## 🚀 Installation

1. Download **Source code (zip)** below and extract it anywhere — Desktop, a USB stick, anywhere.
2. Open the folder and run **`Rainmeter.exe`**.
3. Right-click any skin → **Variants / Settings** to switch color or size.

> No setup wizard, no registry changes — fully portable.

## 🖥️ Requirements
- Windows 7 / 8 / 10 / 11 (x64)
- ~65 MB free disk space
- No separate Rainmeter install (bundled)

## ⚠️ Notes
- This is an **Alpha** build — expect rough edges and skins still being polished.
- Sensor skins (temperatures/fan speeds) depend on your hardware being readable by OpenHardwareMonitor — run it once so it can detect sensors.
- Educational / personal-use project. The author is not responsible for misuse.

## 🙏 Credits
Built on **[Rainmeter](https://www.rainmeter.net/)** and **OpenHardwareMonitor**; bundled plugins and fonts belong to their respective authors.
Suite by **[@TheDarkRoot](https://github.com/TheDarkRoot)** — [Telegram](https://t.me/TheDarkRoot) · [Instagram](https://instagram.com/TheDarkRoot) · [Twitter](https://twitter.com/TDarkRoot)

**Full project:** https://github.com/TheDarkRoot/TDRainmeter
