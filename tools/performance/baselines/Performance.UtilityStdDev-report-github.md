```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10253)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 11.0.1 (11.0.1, 11.0.126.57004), X64 RyuJIT x86-64-v3
  Job-ZNOLYZ : .NET 11.0.1 (11.0.1, 11.0.126.57004), X64 RyuJIT x86-64-v3


```
| Method | Mean      | Error     | StdDev    | Gen0   | Allocated |
|------- |----------:|----------:|----------:|-------:|----------:|
| StdDev |  2.096 ns | 0.0400 ns | 0.0264 ns | 0.0002 |       3 B |
| StdDev |  4.371 ns | 0.0506 ns | 0.0334 ns | 0.0002 |       3 B |
| StdDev | 23.550 ns | 0.0677 ns | 0.0448 ns | 0.0002 |       3 B |
| StdDev | 97.675 ns | 0.1452 ns | 0.0864 ns | 0.0002 |       3 B |
