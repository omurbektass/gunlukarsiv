using System.Security;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

public enum SaveStatus
{
    Saved,
    Removed,
    NothingToSave,
    Failed,
}

public enum DeleteStatus
{
    Deleted,
    RecycleFailed,
    Failed,
}

public readonly record struct DeleteOutcome(DeleteStatus Status, Exception? Error = null);

public readonly record struct SaveOutcome(SaveStatus Status, Exception? Error = null)
{
    public bool Succeeded => Status != SaveStatus.Failed;
}

/// <summary>
/// Açık olan günlüğün metnini ve kaydedilmiş halini izler. Kayıtlar sıraya alınır (aynı anda iki yazma olmaz),
/// hata durumunda metin bellekte korunur ve "kirli" olarak kalır.
/// Arayüzden bağımsızdır, bu nedenle birim testleriyle doğrulanabilir.
/// </summary>
public sealed class EditorSession
{
    private readonly object _lock = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateOnly _date;
    private string _text = string.Empty;
    private string _savedText = string.Empty;
    private bool _isLoaded;
    private int _generation;

    public EditorSession(JournalStore store)
    {
        Store = store;
    }

    public JournalStore Store { get; }

    public DateOnly Date
    {
        get { lock (_lock) { return _date; } }
    }

    public string Text
    {
        get { lock (_lock) { return _text; } }
    }

    public bool IsLoaded
    {
        get { lock (_lock) { return _isLoaded; } }
    }

    public bool IsDirty
    {
        get { lock (_lock) { return _isLoaded && !string.Equals(_text, _savedText, StringComparison.Ordinal); } }
    }

    /// <summary>Tarihe ait günlüğü yükler. Okuma başarısız olursa istisna fırlatır ve oturum değişmez.</summary>
    public void Open(DateOnly date) => Apply(date, Store.Load(date));

    public async Task OpenAsync(DateOnly date)
    {
        var text = await Task.Run(() => Store.Load(date)).ConfigureAwait(false);
        Apply(date, text);
    }

    public void UpdateText(string? text)
    {
        lock (_lock)
        {
            if (!_isLoaded)
            {
                throw new InvalidOperationException("Önce bir günlük açılmalıdır.");
            }

            _text = text ?? string.Empty;
        }
    }

    /// <summary>Silinen günlük için oturumu boş ve kaydedilmiş duruma getirir.</summary>
    public void MarkDeleted()
    {
        lock (_lock)
        {
            _text = string.Empty;
            _savedText = string.Empty;
            _generation++;
        }
    }

    /// <summary>
    /// Açık günlüğü siler. Önce Geri Dönüşüm Kutusu denenir; <paramref name="allowPermanent"/> false ise ve
    /// geri dönüşüm başarısızsa dosyaya dokunulmaz. Silme, bekleyen kayıtlarla aynı sırada çalışır; böylece
    /// silmeden önce başlamış bir kayıt dosyayı yeniden oluşturamaz.
    /// </summary>
    public Task<DeleteOutcome> DeleteAsync(bool allowPermanent) => Task.Run(() =>
    {
        _gate.Wait();
        try
        {
            var date = Date;
            if (Store.Exists(date) && !Store.TryRecycle(date))
            {
                if (!allowPermanent)
                {
                    return new DeleteOutcome(DeleteStatus.RecycleFailed);
                }

                Store.DeletePermanently(date);
            }

            MarkDeleted();
            return new DeleteOutcome(DeleteStatus.Deleted);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return new DeleteOutcome(DeleteStatus.Failed, ex);
        }
        finally
        {
            _gate.Release();
        }
    });

    public SaveOutcome Save()
    {
        var snapshot = Snapshot();
        return snapshot.Loaded ? SaveCore(snapshot) : new SaveOutcome(SaveStatus.NothingToSave);
    }

    public Task<SaveOutcome> SaveAsync()
    {
        var snapshot = Snapshot();
        return snapshot.Loaded
            ? Task.Run(() => SaveCore(snapshot))
            : Task.FromResult(new SaveOutcome(SaveStatus.NothingToSave));
    }

    private void Apply(DateOnly date, string text)
    {
        lock (_lock)
        {
            _date = date;
            _text = text;
            _savedText = text;
            _isLoaded = true;
        }
    }

    private (DateOnly Date, string Text, bool Loaded, int Generation) Snapshot()
    {
        lock (_lock)
        {
            return (_date, _text, _isLoaded, _generation);
        }
    }

    private SaveOutcome SaveCore((DateOnly Date, string Text, bool Loaded, int Generation) snapshot)
    {
        var (date, text, _, generation) = snapshot;
        _gate.Wait();
        try
        {
            lock (_lock)
            {
                // Silme işleminden önce alınmış bir anlık görüntü artık yazılmamalı.
                if (generation != _generation
                    || (_date == date && string.Equals(_savedText, text, StringComparison.Ordinal)))
                {
                    return new SaveOutcome(SaveStatus.NothingToSave);
                }
            }

            var result = Store.Save(date, text);
            lock (_lock)
            {
                if (_date == date)
                {
                    _savedText = text;
                }
            }

            return new SaveOutcome(result switch
            {
                SaveResult.Written => SaveStatus.Saved,
                SaveResult.Removed => SaveStatus.Removed,
                _ => SaveStatus.NothingToSave,
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException)
        {
            return new SaveOutcome(SaveStatus.Failed, ex);
        }
        finally
        {
            _gate.Release();
        }
    }
}
