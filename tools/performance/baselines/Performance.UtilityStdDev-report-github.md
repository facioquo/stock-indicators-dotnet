```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  Job-ZNOLYZ : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3


```
| Method | Mean      | Error     | StdDev    | Gen0   | Allocated |
|------- |----------:|----------:|----------:|-------:|----------:|
| StdDev |  2.001 ns | 0.0551 ns | 0.0364 ns | 0.0002 |       3 B |
| StdDev |  4.143 ns | 0.1082 ns | 0.0716 ns | 0.0002 |       3 B |
| StdDev | 22.725 ns | 0.2257 ns | 0.1493 ns | 0.0002 |       3 B |
| StdDev | 94.461 ns | 0.7421 ns | 0.4908 ns | 0.0002 |       3 B |
