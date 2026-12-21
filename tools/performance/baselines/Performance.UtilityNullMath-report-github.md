```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10253)
13th Gen Intel Core i9-13900H 2.60GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 11.0.1 (11.0.1, 11.0.126.57004), X64 RyuJIT x86-64-v3
  Job-ZNOLYZ : .NET 11.0.1 (11.0.1, 11.0.126.57004), X64 RyuJIT x86-64-v3


```
| Method         | Mean      | Error     | StdDev    | Allocated |
|--------------- |----------:|----------:|----------:|----------:|
| **AbsDblNul**      | **0.0060 ns** | **0.0016 ns** | **0.0010 ns** |         **-** |
| **AbsDblVal**      | **0.0320 ns** | **0.0032 ns** | **0.0019 ns** |         **-** |
| **NaN2NullDblNul** | **0.0061 ns** | **0.0027 ns** | **0.0018 ns** |         **-** |
| **NaN2NullDblVal** | **0.0049 ns** | **0.0018 ns** | **0.0012 ns** |         **-** |
| **NaN2NullNanNul** | **0.0057 ns** | **0.0039 ns** | **0.0026 ns** |         **-** |
| **NaN2NullNaNVal** | **0.0046 ns** | **0.0027 ns** | **0.0018 ns** |         **-** |
| **Null2NaNDblNul** | **0.0009 ns** | **0.0019 ns** | **0.0013 ns** |         **-** |
| **Null2NaNDblVal** | **0.0017 ns** | **0.0025 ns** | **0.0017 ns** |         **-** |
| **Null2NaNDecNul** | **0.0007 ns** | **0.0012 ns** | **0.0008 ns** |         **-** |
| **Null2NaNDecVal** | **0.0006 ns** | **0.0017 ns** | **0.0011 ns** |         **-** |
