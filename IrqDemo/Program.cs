using IrqCounter;

var bpfObjectPath = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "irq_counter.bpf.o");

Console.WriteLine($"Loading BPF object from: {bpfObjectPath}");
using var counter = new IrqCounterService(bpfObjectPath);
Console.WriteLine($"IRQ counter active ({counter.CpuCount} CPUs). Running CPU-intensive loop. Press Ctrl+C to stop.");

Console.CancelKeyPress += (_, e) => { e.Cancel = true; Environment.Exit(0); };

var prevPerCpu = new long[counter.CpuCount];
long lastPrintTime = Environment.TickCount64;

while (true)
{
    // CPU-intensive work: keep all cores busy.
    long sum = 0;
    for (long i = 0; i < 50_000_000L; i++)
        sum += i * i;
    GC.KeepAlive(sum);

    long now = Environment.TickCount64;
    if (now - lastPrintTime >= 500)
    {
        double elapsed = (now - lastPrintTime) / 1000.0;

        Console.WriteLine($"--- {DateTime.Now:HH:mm:ss}  elapsed {elapsed:F2}s ---");
        for (int cpu = 0; cpu < counter.CpuCount; cpu++)
        {
            long current = counter.GetCount(cpu);
            long delta = current - prevPerCpu[cpu];
            Console.WriteLine($"  CPU {cpu,2}: {current,10} total  +{delta,7} ({delta / elapsed,7:F0}/s)");
            prevPerCpu[cpu] = current;
        }
        long total = counter.GetTotalCount();
        Console.WriteLine($"  Total: {total,10}");

        lastPrintTime = now;
    }
}
