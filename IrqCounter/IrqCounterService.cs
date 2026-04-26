using System.Runtime.InteropServices;

namespace IrqCounter;

/// <summary>
/// Loads the eBPF IRQ counter program, attaches it to the irq_handler_entry tracepoint,
/// and counts IRQ events per CPU core via the ring buffer. Requires root.
/// </summary>
public sealed class IrqCounterService : IDisposable
{
    private readonly long[] _countsPerCpu;
    private readonly nint _obj;
    private readonly nint _link;
    private readonly nint _rb;
    private readonly Thread _pollThread;
    private volatile bool _running = true;

    // Delegate must be kept alive for the lifetime of the ring buffer consumer.
    private readonly LibBpf.RingBufferSampleFn _sampleFn;

    public int CpuCount => _countsPerCpu.Length;

    public IrqCounterService(string bpfObjectPath)
    {
        _countsPerCpu = new long[Environment.ProcessorCount];

        _obj = LibBpf.BpfObjectOpen(bpfObjectPath);
        if (_obj == 0)
            throw new InvalidOperationException($"bpf_object__open failed for '{bpfObjectPath}'");

        int err = LibBpf.BpfObjectLoad(_obj);
        if (err != 0)
            throw new InvalidOperationException($"bpf_object__load failed: {err}");

        var prog = LibBpf.BpfObjectFindProgramByName(_obj, "handle_irq_entry");
        if (prog == 0)
            throw new InvalidOperationException("Program 'handle_irq_entry' not found in BPF object");

        _link = LibBpf.BpfProgramAttachTracepoint(prog, "irq", "irq_handler_entry");
        if (_link == 0)
            throw new InvalidOperationException("bpf_program__attach_tracepoint failed for irq/irq_handler_entry");

        var map = LibBpf.BpfObjectFindMapByName(_obj, "irq_events");
        if (map == 0)
            throw new InvalidOperationException("Map 'irq_events' not found in BPF object");

        int mapFd = LibBpf.BpfMapFd(map);

        _sampleFn = (_, data, _) =>
        {
            unsafe
            {
                uint cpuId = *(uint*)data;
                if (cpuId < (uint)_countsPerCpu.Length)
                    Interlocked.Increment(ref _countsPerCpu[cpuId]);
            }
            return 0;
        };

        _rb = LibBpf.RingBufferNew(mapFd, Marshal.GetFunctionPointerForDelegate(_sampleFn), 0, 0);
        if (_rb == 0)
            throw new InvalidOperationException("ring_buffer__new failed");

        _pollThread = new Thread(PollLoop) { IsBackground = true, Name = "irq-rb-poll" };
        _pollThread.Start();
    }

    public long GetCount(int cpuId) => Interlocked.Read(ref _countsPerCpu[cpuId]);

    public long GetTotalCount()
    {
        long total = 0;
        for (int i = 0; i < _countsPerCpu.Length; i++)
            total += Interlocked.Read(ref _countsPerCpu[i]);
        return total;
    }

    private void PollLoop()
    {
        while (_running)
            LibBpf.RingBufferPoll(_rb, 10);
    }

    public void Dispose()
    {
        _running = false;
        _pollThread.Join(500);
        if (_rb != 0) LibBpf.RingBufferFree(_rb);
        if (_link != 0) LibBpf.BpfLinkDestroy(_link);
        if (_obj != 0) LibBpf.BpfObjectClose(_obj);
    }
}
