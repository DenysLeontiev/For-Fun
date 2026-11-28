# Game of Life

Conway's Game of Life implemented five ways on Windows (four 2D implementations and one 3D implementation), plus a benchmark harness that compares the 2D executables.

## Implementations

| Folder | Mode | Stack | Build | Run |
|---|---|---|---|---|
| [`C`](C/) | 2D | C + raylib (`6.5-dev`, static) | `build.bat` (`gcc`) | `run.bat` or `main.exe` |
| [`C-Sharp`](C-Sharp/) | 2D | C# + Raylib-cs (`8.1.0`, .NET 10 Native AOT) | `build-standalone.bat` (`dotnet`) | `publish\C-Sharp.exe` |
| [`Odin`](Odin/) | 2D | Odin + `vendor:raylib` | `build.bat` (`odin build .`) | `run.bat` or `Odin.exe` |
| [`PureC`](PureC/) | 2D | C, no CRT, raw Win32 (`kernel32`, `user32`, `gdi32`) | `build.bat` (`gcc`) | `GameOfLife_pure.exe` |
| [`3D-Odin`](3D-Odin/) | 3D | Odin + `vendor:raylib` | `odin build .` | `odin run .` |

Requires: Windows, `gcc` (MinGW), `.NET SDK 10` (`C-Sharp`, `GameBenchmarks`), and `Odin` (`Odin`, `3D-Odin`). Prebuilt 2D executables are also checked in.

## Features & Controls

### 2D (`C`, `C-Sharp`, `Odin`, `PureC`)
- Launches in borderless windowed fullscreen (800×600 windowed fallback, resizable, 200×150 min size) at 15 FPS with 5 px cells, ~10% random initial live cells, toroidal grid wrap-around (`B3/S23`), and a generation counter HUD.
- **Left mouse button (click/drag):** draw live cells
- **Space:** pause / resume
- **F11:** toggle borderless fullscreen
- **Esc:** quit

### 3D (`3D-Odin`)
- Simulates a `50 × 50 × 50` toroidal 3D grid in an 800×600 window at 15 FPS using `B5/S45` rules (born with 5 of 26 neighbors; survives with 4 or 5) rendered as cubes.
- **Mouse + WASD:** free camera (`CameraMode.FREE`)
- **Esc:** quit

## Benchmark

[`GameBenchmarks`](GameBenchmarks/) launches each 2D executable (`C\main.exe`, `C-Sharp\publish\C-Sharp.exe`, `Odin\Odin.exe`, `PureC\GameOfLife_pure.exe`), samples startup time, CPU usage, working set / private / virtual memory, and disk I/O, then prints a summary table and writes CSV + SVG plots.

```bat
cd GameBenchmarks
dotnet run -c Release -- --csv results.csv
```

> **Note:** Don't touch mouse or keyboard while it runs (the 2D games launch fullscreen).

Options (defaults: `--duration 10`, `--runs 3`, `--warmup 0`):
- `--duration <sec>` — sampling duration per run
- `--warmup <sec>` — delay after window creation before sampling
- `--runs <n>` — number of runs per executable
- `--csv <file>` — write per-run metrics to CSV
- `--plots <dir>` — output directory for `benchmarks.svg` (defaults to `plots` next to CSV or in cwd)
- `--no-plots` — skip SVG generation
- `--exe name=path` — target custom executable(s) instead of the default four (repeatable)

### Recorded Results

Averages across 3 × 10s runs from [`GameBenchmarks/results.csv`](GameBenchmarks/results.csv) (memory reported in MiB):

| Target | Binary Size | Startup | CPU (10s) | CPU (% core) | Avg RAM (WS) | Peak RAM (avg / max) |
|---|---|---|---|---|---|---|
| `C` | 1.42 MiB (`main.exe`) | 215.6 ms | 1.51 s | 14.95% | 129.8 MB | 151.7 / 157.8 MB |
| `C#` | 908 KiB (`C-Sharp.exe`) + 1.82 MiB (`raylib.dll`) | 215.0 ms | 1.30 s | 12.90% | 125.8 MB | 141.2 / 141.5 MB |
| `Odin` | 949 KiB (`Odin.exe`) | 222.7 ms | 1.79 s | 17.82% | 124.7 MB | 140.3 / 140.4 MB |
| `PureC` | 9.5 KiB (`GameOfLife_pure.exe`) | 31.9 ms | 0.76 s | 7.51% | 17.4 MB | 17.6 / 17.6 MB |

![Benchmark results](GameBenchmarks/plots/benchmarks.svg)
