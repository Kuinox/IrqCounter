using IrqCounter;

var bpfObjectPath = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "irq_counter.bpf.o");

Console.WriteLine($"Loading BPF object from: {bpfObjectPath}");
using var counter = new IrqCounterService(bpfObjectPath);
Console.WriteLine("IRQ counter active. Running CPU-intensive loop. Press Ctrl+C to stop.");

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Environment.Exit(0);
};

long lastPrintTime = Environment.TickCount64;
long prevCount = 0;

while (true)
{
    // CPU-intensive work: compute a sum to keep the CPU busy and trigger IRQs.
    long sum = 0;
    for (long i = 0; i < 50_000_000L; i++)
        sum += i * i;
    GC.KeepAlive(sum);

    long now = Environment.TickCount64;
    if (now - lastPrintTime >= 500)
    {
        long current = counter.GetCount();
        long delta = current - prevCount;
        double elapsed = (now - lastPrintTime) / 1000.0;
        Console.WriteLine($"IRQ count: {current,12}  (+{delta,8} in {elapsed:F2}s  ≈ {delta / elapsed,8:F0}/s)");
        prevCount = current;
        lastPrintTime = now;
    }
}
