using Dntc.Attributes;
using DotnetEbpf.Core;
using DotnetEbpf.Core.Maps;

namespace IrqCounter;

public static class IrqCounterEbpf
{
    [BpfLicense(BpfLicenseAttribute.DualBsdGpl)]
    public static string? License;

    [MapType(MapType.RingBuffer)]
    [MaxEntries(256 * 1024)]
    [CustomFieldName("irq_events")]
    public static BpfMap IrqEvents;

    [CustomFunctionName("handle_irq_entry")]
    [BpfSection("tp/irq/irq_handler_entry")]
    public static unsafe int HandleIrqEntry(ref CTypes.CVoid ctx)
    {
        var slot = BpfRingBuffer.Reserve<uint, BpfMap>(ref IrqEvents, 4, 0);
        if (slot == null)
            return 0;

        *slot = BpfUtils.GetSmpProcessorId();
        BpfRingBuffer.Submit(slot, 0);
        return 0;
    }
}
