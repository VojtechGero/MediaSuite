using System.Runtime.InteropServices;

namespace VideoViewer;

// Read the four numeric Windows properties directly, without activating Shell.Application.
internal sealed class VideoProperties : IDisposable
{
    private static readonly Guid Video = new("64440491-4C8B-11D1-8B70-080036B11A03");
    private static readonly Guid Audio = new("64440490-4C8B-11D1-8B70-080036B11A03");
    private readonly IPropertyStore _store;

    private VideoProperties(IPropertyStore store) => _store = store;

    public static VideoProperties? Open(string path)
    {
        Guid iid = typeof(IPropertyStore).GUID;
        return SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref iid, out var store) >= 0
            ? new VideoProperties(store) : null;
    }

    public double FrameRate => GetUInt(Video, 6) / 1000d;
    public uint Bitrate => GetUInt(Video, 43);
    public uint SampleRate => GetUInt(Audio, 5);
    public uint Channels => GetUInt(Audio, 7);

    private uint GetUInt(Guid group, uint id)
    {
        var key = new PropertyKey(group, id);
        int result = _store.GetValue(ref key, out var value);
        try
        {
            return result >= 0 && value.Type == (ushort)VarEnum.VT_UI4 ? value.Number : 0;
        }
        finally { PropVariantClear(ref value); }
    }

    public void Dispose() => Marshal.ReleaseComObject(_store);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PropertyKey(Guid group, uint id)
    {
        public Guid Group = group;
        public uint Id = id;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public uint Number;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr context,
        uint flags, ref Guid iid, out IPropertyStore store);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);
}
