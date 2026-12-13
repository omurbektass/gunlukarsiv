using System.Runtime.InteropServices;

namespace GunlukArsiv.Services;

public interface IRecycleBin
{
    /// <summary>Dosyayı Geri Dönüşüm Kutusu'na taşımayı dener. Başarılıysa true döner.</summary>
    bool TryRecycle(string path);
}

/// <summary>Windows Kabuk API'si (SHFileOperation) ile Geri Dönüşüm Kutusu'na taşır.</summary>
public sealed class WindowsRecycleBin : IRecycleBin
{
    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;

    public bool TryRecycle(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        var operation = new ShFileOpStruct
        {
            wFunc = FoDelete,
            pFrom = Path.GetFullPath(path) + "\0\0",
            fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi,
        };

        try
        {
            var result = SHFileOperation(ref operation);
            return result == 0 && !operation.fAnyOperationsAborted && !File.Exists(path);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or COMException)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct fileOp);
}
