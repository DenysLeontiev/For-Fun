# Game of Life

Conway's Game of Life implemented four ways (Windows), plus a benchmark that compares them.

| Folder | What | Build | Run |
|---|---|---|---|
| `C` | C + raylib | `build.bat` (gcc) | `run.bat` |
| `C-Sharp` | C# + Raylib-cs | `build-standalone.bat` (dotnet) | `publish\C-Sharp.exe` |
| `Odin` | Odin | `build.bat` | `run.bat` |
| `PureC` | C, no CRT, raw Win32 | `build.bat` (gcc) | `GameOfLife_pure.exe` |

Requires: gcc (MinGW), .NET SDK 10, Odin.

## Benchmark

```
cd GameBenchmarks
dotnet run -c Release -- --csv results.csv
```

Launches each exe, samples startup, CPU, RAM and disk I/O, then writes `results.csv` and `plots\benchmarks.svg`.
Don't touch mouse/keyboard while it runs (games may go fullscreen).

Options: `--duration <sec>` `--runs <n>` `--warmup <sec>` `--plots <dir>` `--no-plots` `--exe name=path`
