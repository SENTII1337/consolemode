namespace ConsoleMode.Tests;

/// <summary>Keep process-wide setup, diagnostics and the other allocation probes
/// out of the measured intervals. All byte counts still have to be exactly zero.</summary>
[CollectionDefinition(nameof(AllocationMeasurements), DisableParallelization = true)]
public sealed class AllocationMeasurements { }
