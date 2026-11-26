// Every test works on AudioDevice.Default, which is one per process: run them one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
