using System.Runtime.InteropServices;

namespace IrqCounter;

internal static class LibBpf
{
    private const string Lib = "libbpf";

    [DllImport(Lib, EntryPoint = "bpf_object__open")]
    public static extern nint BpfObjectOpen(string path);

    [DllImport(Lib, EntryPoint = "bpf_object__load")]
    public static extern int BpfObjectLoad(nint obj);

    [DllImport(Lib, EntryPoint = "bpf_object__close")]
    public static extern void BpfObjectClose(nint obj);

    [DllImport(Lib, EntryPoint = "bpf_object__find_program_by_name")]
    public static extern nint BpfObjectFindProgramByName(nint obj, string name);

    [DllImport(Lib, EntryPoint = "bpf_object__find_map_by_name")]
    public static extern nint BpfObjectFindMapByName(nint obj, string name);

    [DllImport(Lib, EntryPoint = "bpf_map__fd")]
    public static extern int BpfMapFd(nint map);

    [DllImport(Lib, EntryPoint = "bpf_program__attach_tracepoint")]
    public static extern nint BpfProgramAttachTracepoint(nint prog, string tp_category, string tp_name);

    [DllImport(Lib, EntryPoint = "bpf_link__destroy")]
    public static extern int BpfLinkDestroy(nint link);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int RingBufferSampleFn(nint ctx, nint data, nuint size);

    [DllImport(Lib, EntryPoint = "ring_buffer__new")]
    public static extern nint RingBufferNew(int map_fd, nint sample_cb, nint ctx, nint opts);

    [DllImport(Lib, EntryPoint = "ring_buffer__poll")]
    public static extern int RingBufferPoll(nint rb, int timeout_ms);

    [DllImport(Lib, EntryPoint = "ring_buffer__free")]
    public static extern void RingBufferFree(nint rb);
}
