```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  Job-ZNOLYZ : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3


```
| Method         | Mean      | Error     | StdDev    | Allocated |
|--------------- |----------:|----------:|----------:|----------:|
| **AbsDblNul**      | **0.0052 ns** | **0.0035 ns** | **0.0023 ns** |         **-** |
| **AbsDblVal**      | **0.0275 ns** | **0.0035 ns** | **0.0023 ns** |         **-** |
| **NaN2NullDblNul** | **0.0063 ns** | **0.0018 ns** | **0.0012 ns** |         **-** |
| **NaN2NullDblVal** | **0.0053 ns** | **0.0041 ns** | **0.0027 ns** |         **-** |
| **NaN2NullNanNul** | **0.0043 ns** | **0.0040 ns** | **0.0026 ns** |         **-** |
| **NaN2NullNaNVal** | **0.0065 ns** | **0.0029 ns** | **0.0019 ns** |         **-** |
| **Null2NaNDblNul** | **0.0004 ns** | **0.0011 ns** | **0.0007 ns** |         **-** |
| **Null2NaNDblVal** | **0.0031 ns** | **0.0026 ns** | **0.0017 ns** |         **-** |
| **Null2NaNDecNul** | **0.0005 ns** | **0.0011 ns** | **0.0007 ns** |         **-** |
| **Null2NaNDecVal** | **0.0001 ns** | **0.0004 ns** | **0.0003 ns** |         **-** |
