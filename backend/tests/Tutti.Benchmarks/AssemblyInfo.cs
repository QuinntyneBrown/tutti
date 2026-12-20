// One benchmark at a time: they measure CPU and time, and a second one running alongside would skew both.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
