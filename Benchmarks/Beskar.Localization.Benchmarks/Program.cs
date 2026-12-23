using BenchmarkDotNet.Running;
using Beskar.Localization.Benchmarks;

BenchmarkRunner.Run<LocalizationBenchmarks>(args: args);
