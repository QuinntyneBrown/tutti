# 15 · Stay in sync through network drops

When the network splits, two computers can have different views of the same queue. Follow one missing update.

Start on Computers. This factory has just one member. In a larger factory, look for changes in each peer’s status.

Imagine a desktop loses contact with a laptop. Both can accept local jobs, keep running work and coordinate with peers they can reach.

When the laptop wakes or changes networks, Tutti reopens its network connections, rejoins the multicast group and announces itself immediately.

Each announcement lists the sequence reached without gaps for each source. The desktop sees it is one behind and asks for event forty two.

If both computers claimed the same job, the earlier claim wins. The node identifier breaks a tie. The losing computer stops its run.

Check the ring for the returning computer. Then open the job history to see how the run ended.
