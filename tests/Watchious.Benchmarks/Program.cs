using BenchmarkDotNet.Running;
using Watchious.Benchmarks;

// dotnet run -c Release --project tests/Watchious.Benchmarks -- sizes
if (args is ["sizes"])
{
    await PatchSizes.PrintAsync(Console.Out);
    return;
}

// dotnet run -c Release --project tests/Watchious.Benchmarks, with BenchmarkDotNet's arguments after --, such as --job short.
BenchmarkSwitcher.FromTypes([typeof(ListBenchmarks)]).Run(args.Length == 0 ? ["--filter", "*"] : args);
