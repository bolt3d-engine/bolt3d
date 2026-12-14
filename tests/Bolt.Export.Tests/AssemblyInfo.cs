// Only one Blitz program runs at a time per process (the running runtime and the current statement are process-wide), and
// nearly every test here runs programs, both ways: the tests run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
