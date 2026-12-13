global using System.IO;
global using Xunit;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

/// <summary>Her test için ayrı, test sonunda silinen geçici klasör.</summary>
public sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GunlukArsivTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Testlerde gerçek Geri Dönüşüm Kutusu'nu kirletmemek için sahte uygulama.</summary>
public sealed class FakeRecycleBin : IRecycleBin
{
    public List<string> Recycled { get; } = [];

    public bool Succeeds { get; set; } = true;

    public bool TryRecycle(string path)
    {
        if (!Succeeds || !File.Exists(path))
        {
            return false;
        }

        Recycled.Add(path);
        File.Delete(path);
        return true;
    }
}
