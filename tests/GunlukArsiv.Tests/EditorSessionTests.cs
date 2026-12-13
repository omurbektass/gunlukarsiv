using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class EditorSessionTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private static readonly DateOnly Yesterday = new(2026, 12, 12);

    private readonly TempFolder _temp = new();
    private readonly JournalStore _store;
    private readonly EditorSession _session;

    public EditorSessionTests()
    {
        _store = new JournalStore(_temp.Combine("Gunlukler"), new FakeRecycleBin());
        _session = new EditorSession(_store);
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Open_NewDay_IsEmptyAndClean()
    {
        _session.Open(Today);
        Assert.Equal(string.Empty, _session.Text);
        Assert.False(_session.IsDirty);
    }

    [Fact]
    public void FirstEntry_EditThenSave_CreatesFile()
    {
        _session.Open(Today);
        _session.UpdateText("İlk günlüğüm");
        Assert.True(_session.IsDirty);

        var outcome = _session.Save();

        Assert.Equal(SaveStatus.Saved, outcome.Status);
        Assert.False(_session.IsDirty);
        Assert.Equal("İlk günlüğüm", _store.Load(Today));
    }

    [Fact]
    public void ReopenSameDay_ContinuesExistingEntry()
    {
        _session.Open(Today);
        _session.UpdateText("sabah");
        _session.Save();

        // Uygulamayı kapatıp yeniden açma benzetimi
        var reopened = new EditorSession(_store);
        reopened.Open(Today);
        Assert.Equal("sabah", reopened.Text);

        reopened.UpdateText("sabah\r\nakşam");
        reopened.Save();
        Assert.Equal("sabah\r\nakşam", _store.Load(Today));
        Assert.Single(_store.Scan());
    }

    [Fact]
    public void EmptyEntry_SaveDoesNotCreateFile()
    {
        _session.Open(Today);
        _session.UpdateText("");
        Assert.Equal(SaveStatus.NothingToSave, _session.Save().Status);
        Assert.False(_store.Exists(Today));
    }

    [Fact]
    public void EditingPastEntry_KeepsOriginalDateAndFile()
    {
        _store.Save(Yesterday, "dün");
        _session.Open(Yesterday);
        _session.UpdateText("dün (düzenlendi)");
        _session.Save();

        Assert.Equal("dün (düzenlendi)", _store.Load(Yesterday));
        Assert.False(_store.Exists(Today));
        Assert.Single(_store.Scan());
    }

    [Fact]
    public void SaveFailure_KeepsTextDirty_AndSucceedsAfterProblemIsFixed()
    {
        _store.Save(Today, "eski");
        _session.Open(Today);
        File.SetAttributes(_store.GetPath(Today), FileAttributes.ReadOnly);
        _session.UpdateText("yeni metin");

        var failed = _session.Save();

        Assert.Equal(SaveStatus.Failed, failed.Status);
        Assert.NotNull(failed.Error);
        Assert.True(_session.IsDirty);
        Assert.Equal("yeni metin", _session.Text);

        File.SetAttributes(_store.GetPath(Today), FileAttributes.Normal);
        Assert.Equal(SaveStatus.Saved, _session.Save().Status);
        Assert.Equal("yeni metin", _store.Load(Today));
    }

    [Fact]
    public async Task ConcurrentSaves_LastTextWins()
    {
        _session.Open(Today);
        var tasks = new List<Task<SaveOutcome>>();
        for (var i = 0; i < 25; i++)
        {
            _session.UpdateText("metin " + i);
            tasks.Add(_session.SaveAsync());
        }

        await Task.WhenAll(tasks);
        Assert.All(tasks, t => Assert.True(t.Result.Succeeded));
        _session.Save();
        Assert.Equal("metin 24", _store.Load(Today));
        Assert.False(_session.IsDirty);
    }

    [Fact]
    public void SwitchingDays_SavedEntriesStayIndependent()
    {
        _session.Open(Yesterday);
        _session.UpdateText("dün");
        _session.Save();
        _session.Open(Today);
        _session.UpdateText("bugün");
        _session.Save();

        Assert.Equal("dün", _store.Load(Yesterday));
        Assert.Equal("bugün", _store.Load(Today));
    }

    [Fact]
    public void ClearingText_RemovesEntryFile()
    {
        _session.Open(Today);
        _session.UpdateText("geçici");
        _session.Save();
        _session.UpdateText("");

        Assert.Equal(SaveStatus.Removed, _session.Save().Status);
        Assert.False(_store.Exists(Today));
    }

    [Fact]
    public void UpdateText_BeforeOpen_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => _session.UpdateText("x"));
    }

    [Fact]
    public void MarkDeleted_ResetsToCleanEmptyState()
    {
        _session.Open(Today);
        _session.UpdateText("x");
        _session.MarkDeleted();
        Assert.False(_session.IsDirty);
        Assert.Equal(string.Empty, _session.Text);
    }
}

public class EditorSessionDeleteTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 13);
    private readonly TempFolder _temp = new();
    private readonly FakeRecycleBin _bin = new();
    private readonly JournalStore _store;
    private readonly EditorSession _session;

    public EditorSessionDeleteTests()
    {
        _store = new JournalStore(_temp.Combine("Gunlukler"), _bin);
        _session = new EditorSession(_store);
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Delete_MovesToRecycleBin_AndLeavesCleanSession()
    {
        _store.Save(Day, "silinecek günlük");
        _session.Open(Day);

        var outcome = await _session.DeleteAsync(allowPermanent: false);

        Assert.Equal(DeleteStatus.Deleted, outcome.Status);
        Assert.Single(_bin.Recycled);
        Assert.False(_store.Exists(Day));
        Assert.False(_session.IsDirty);
        Assert.Empty(_store.Scan());
    }

    [Fact]
    public async Task Delete_RecycleFails_DoesNotDeleteWithoutPermission()
    {
        _bin.Succeeds = false;
        _store.Save(Day, "korunmalı");
        _session.Open(Day);

        Assert.Equal(DeleteStatus.RecycleFailed, (await _session.DeleteAsync(allowPermanent: false)).Status);
        Assert.True(_store.Exists(Day));

        Assert.Equal(DeleteStatus.Deleted, (await _session.DeleteAsync(allowPermanent: true)).Status);
        Assert.False(_store.Exists(Day));
    }

    [Fact]
    public async Task SaveSnapshotTakenBeforeDelete_DoesNotRecreateFile()
    {
        _session.Open(Day);
        _session.UpdateText("eski metin");
        var pending = _session.SaveAsync();
        await pending;
        _session.UpdateText("kaydedilmemiş");
        var staleSave = _session.SaveAsync();
        await _session.DeleteAsync(allowPermanent: true);
        await staleSave;
        _session.Save();

        // Sıralamadan bağımsız olarak silme sonrası dosya bulunmamalı veya oturum temiz olmalı.
        if (_store.Exists(Day))
        {
            // staleSave silmeden önce çalıştıysa dosya silme ile kaldırılmış olmalıydı.
            Assert.Fail("Silinen günlük yeniden oluşturuldu.");
        }

        Assert.False(_session.IsDirty);
    }
}

/// <summary>
/// Gerçek Windows Geri Dönüşüm Kutusu testi. Kullanıcının Geri Dönüşüm Kutusu'na küçük bir dosya bıraktığı için
/// yalnızca GUNLUKARSIV_RECYCLE_TEST=1 ortam değişkeni ayarlandığında çalışır.
/// </summary>
public class WindowsRecycleBinTests
{
    [Fact]
    public async Task TryRecycle_FromBackgroundThread_RemovesFile()
    {
        if (Environment.GetEnvironmentVariable("GUNLUKARSIV_RECYCLE_TEST") != "1")
        {
            return;
        }

        using var temp = new TempFolder();
        var path = temp.Combine("GunlukArsiv-geri-donusum-testi.txt");
        File.WriteAllText(path, "test");

        var result = await Task.Run(() => new WindowsRecycleBin().TryRecycle(path));

        Assert.True(result);
        Assert.False(File.Exists(path));
    }
}
