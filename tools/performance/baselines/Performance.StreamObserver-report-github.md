```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.100
  [Host]   : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  ShortRun : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3


```
| Method          | Mean     | Error     | StdDev   |
|---------------- |---------:|----------:|---------:|
| **BarHubOnly**      | **16.60 μs** |  **3.696 μs** | **0.203 μs** |
| **EmaHub**          | **35.29 μs** |  **9.260 μs** | **0.508 μs** |
| **MacdHub**         | **38.44 μs** | **11.206 μs** | **0.614 μs** |
| **MinimalObserver** | **18.07 μs** |  **1.392 μs** | **0.076 μs** |
| **RsiHub**          | **39.72 μs** | **14.865 μs** | **0.815 μs** |
| **SmaHub**          | **37.49 μs** |  **9.795 μs** | **0.537 μs** |
