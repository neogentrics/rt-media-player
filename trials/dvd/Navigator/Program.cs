// Trial: what Windows' own DirectShow DVD Navigator does with a home-made disc folder.
// It builds the playing graph, says which streams connected and which filters were picked,
// then tries to play for a few seconds. Throw-away code.
using System.Runtime.InteropServices;

var folder = Path.GetFullPath(args[0]);
Console.WriteLine($"{Environment.OSVersion}  {RuntimeInformation.OSDescription}  {RuntimeInformation.ProcessArchitecture}");
foreach (var file in new[] { "qdvd.dll", "msmpeg2vdec.dll", "msmpeg2adec.dll", "quartz.dll", "evr.dll" })
    Console.WriteLine($"  {file}: {(File.Exists(Path.Combine(Environment.SystemDirectory, file)) ? "present" : "missing")}");

var thread = new Thread(Try);
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join(TimeSpan.FromSeconds(60));
if (thread.IsAlive) { Console.WriteLine("The graph did not answer within a minute."); Environment.Exit(0); }

void Try()
{
    try
    {
        var type = Type.GetTypeFromCLSID(new Guid("FCC152B7-F372-11d0-8E00-00C04FD7C08B"), true)!;
        var builder = (IDvdGraphBuilder)Activator.CreateInstance(type)!;
        var hr = builder.RenderDvdVideoVolume(folder, 0, out var status);
        Console.WriteLine($"RenderDvdVideoVolume: 0x{hr:X8}  streams {status.iNumStreams}, failed {status.iNumStreamsFailed} (flags 0x{status.dwFailedStreamsFlag:X}: 1 video, 2 sound, 4 subpicture)  " +
            $"volume invalid {status.bDvdVolInvalid}, unknown {status.bDvdVolUnknown}, VPE 0x{status.hrVPEStatus:X8}");
        if (hr < 0) return;

        builder.GetFiltergraph(out var graph);
        ListFilters(graph);

        var control = (IMediaControl)graph;
        Console.WriteLine($"Run: 0x{control.Run():X8}");
        var infoId = new Guid("34151510-EEC0-11D2-8201-00A0C9D74842");
        Marshal.ThrowExceptionForHR(builder.GetDvdInterface(ref infoId, out var found));
        var info = (IDvdInfo2)found;
        for (var second = 1; second <= 8; second++)
        {
            Thread.Sleep(1000);
            var domainHr = info.GetCurrentDomain(out var domain);
            var placeHr = info.GetCurrentLocation(out var place);
            Console.WriteLine($"  {second}s domain {(domainHr == 0 ? domain : -1)} title {place.TitleNum} chapter {place.ChapterNum} time {place.TimeCode.bHours}:{place.TimeCode.bMinutes:00}:{place.TimeCode.bSeconds:00} (0x{placeHr:X8})");
        }
        control.Stop();
        ListFilters(graph);
    }
    catch (Exception error) { Console.WriteLine($"Failed: {error.GetType().Name} 0x{error.HResult:X8} {error.Message}"); }
}

static void ListFilters(object graph)
{
    var filters = (IFilterGraph)graph;
    if (filters.EnumFilters(out var list) != 0) return;
    var one = new IBaseFilter[1];
    Console.WriteLine("Filters:");
    while (list.Next(1, one, IntPtr.Zero) == 0)
    {
        one[0].QueryFilterInfo(out var info);
        one[0].GetClassID(out var id);
        if (info.pGraph != IntPtr.Zero) Marshal.Release(info.pGraph);
        Console.WriteLine($"  {info.achName}  {id}");
    }
}

[StructLayout(LayoutKind.Sequential)]
struct RenderStatus
{
    public int hrVPEStatus, bDvdVolInvalid, bDvdVolUnknown, bNoLine21In, bNoLine21Out, iNumStreams, iNumStreamsFailed, dwFailedStreamsFlag;
}

[ComImport, Guid("FCC152B6-F372-11d0-8E00-00C04FD7C08B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDvdGraphBuilder
{
    [PreserveSig] int GetFiltergraph([MarshalAs(UnmanagedType.IUnknown)] out object graph);
    [PreserveSig] int GetDvdInterface(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object found);
    [PreserveSig] int RenderDvdVideoVolume([MarshalAs(UnmanagedType.LPWStr)] string path, int flags, out RenderStatus status);
}

[ComImport, Guid("56a8689f-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFilterGraph
{
    [PreserveSig] int AddFilter(IntPtr filter, [MarshalAs(UnmanagedType.LPWStr)] string name);
    [PreserveSig] int RemoveFilter(IntPtr filter);
    [PreserveSig] int EnumFilters(out IEnumFilters list);
}

[ComImport, Guid("56a86893-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEnumFilters
{
    [PreserveSig] int Next(int count, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IBaseFilter[] filters, IntPtr fetched);
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
struct FilterInfo
{
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string achName;
    public IntPtr pGraph;
}

[ComImport, Guid("56a86895-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IBaseFilter
{
    [PreserveSig] int GetClassID(out Guid id);
    [PreserveSig] int Stop();
    [PreserveSig] int Pause();
    [PreserveSig] int Run(long start);
    [PreserveSig] int GetState(int timeout, out int state);
    [PreserveSig] int SetSyncSource(IntPtr clock);
    [PreserveSig] int GetSyncSource(out IntPtr clock);
    [PreserveSig] int EnumPins(out IntPtr pins);
    [PreserveSig] int FindPin([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr pin);
    [PreserveSig] int QueryFilterInfo(out FilterInfo info);
}

[ComImport, Guid("56a868b1-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface IMediaControl
{
    [PreserveSig] int Run();
    [PreserveSig] int Pause();
    [PreserveSig] int Stop();
}

[StructLayout(LayoutKind.Sequential)]
struct TimeCode { public byte bHours, bMinutes, bSeconds, bFrames; }

[StructLayout(LayoutKind.Sequential)]
struct Location { public int TitleNum, ChapterNum; public TimeCode TimeCode; public int TimeCodeFlags; }

[ComImport, Guid("34151510-EEC0-11D2-8201-00A0C9D74842"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDvdInfo2
{
    [PreserveSig] int GetCurrentDomain(out int domain);
    [PreserveSig] int GetCurrentLocation(out Location location);
}
