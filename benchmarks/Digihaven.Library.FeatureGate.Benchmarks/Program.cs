using BenchmarkDotNet.Running;

// dotnet run -c Release --project benchmarks/Digihaven.Library.FeatureGate.Benchmarks -- --filter "*"
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
