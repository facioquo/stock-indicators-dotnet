```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  Job-ZNOLYZ : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3


```
| Method         | Mean      | Error     | StdDev    |
|--------------- |----------:|----------:|----------:|
| **AbsDblNul**      | **0.0055 ns** | **0.0023 ns** | **0.0015 ns** |
| **AbsDblVal**      | **0.0281 ns** | **0.0027 ns** | **0.0018 ns** |
| **NaN2NullDblNul** | **0.0157 ns** | **0.0078 ns** | **0.0052 ns** |
| **NaN2NullDblVal** | **0.0049 ns** | **0.0024 ns** | **0.0016 ns** |
| **NaN2NullNanNul** | **0.0032 ns** | **0.0022 ns** | **0.0013 ns** |
| **NaN2NullNaNVal** | **0.0057 ns** | **0.0020 ns** | **0.0013 ns** |
| **Null2NaNDblNul** | **0.0023 ns** | **0.0032 ns** | **0.0021 ns** |
| **Null2NaNDblVal** | **0.0014 ns** | **0.0021 ns** | **0.0014 ns** |
| **Null2NaNDecNul** | **0.0000 ns** | **0.0001 ns** | **0.0000 ns** |
| **Null2NaNDecVal** | **0.0009 ns** | **0.0014 ns** | **0.0009 ns** |
