```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.100
  [Host]   : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  ShortRun : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3


```
| Method              | Mean           | Error        | StdDev       |
|-------------------- |---------------:|-------------:|-------------:|
| **Aggregate**           |    **55,732.3 ns** |  **10,369.1 ns** |    **568.36 ns** |
| **RemoveWarmupPeriods** |     **7,740.4 ns** |   **1,442.9 ns** |     **79.09 ns** |
| **ToCandleResults**     |     **8,614.7 ns** |   **1,847.1 ns** |    **101.25 ns** |
| **ToListBarD**          |     **6,225.9 ns** |   **4,105.8 ns** |    **225.05 ns** |
| **ToReusableClose**     |     **8,460.4 ns** |   **2,756.0 ns** |    **151.06 ns** |
| **ToReusableOhlc4**     |    **13,428.0 ns** |   **2,121.5 ns** |    **116.29 ns** |
| **ToSortedList**        |     **4,767.7 ns** |     **275.9 ns** |     **15.12 ns** |
| **ToStringOutList**     |   **340,466.9 ns** | **554,214.3 ns** | **30,378.36 ns** |
| **ToStringOutType**     | **4,120,646.4 ns** | **447,817.1 ns** | **24,546.37 ns** |
| **Validate**            |       **448.4 ns** |     **305.7 ns** |     **16.76 ns** |
