using System.Windows.Input;

namespace GunlukArsiv.Services;

/// <summary>
/// Daktilo modunun ne zaman başlayıp biteceğini izler. Saat dışarıdan verilir (birim testlenebilir);
/// görsel uygulama <see cref="Entered"/> ve <see cref="Exited"/> olaylarını dinler.
/// </summary>
public sealed class TypewriterModeTracker
{
    private bool _enabled = true;
    private DateTime _lastTyping;

    public event EventHandler? Entered;

    public event EventHandler? Exited;

    /// <summary>Kapatılınca mod etkinse hemen biter.</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value)
            {
                Cancel();
            }
        }
    }

    /// <summary>Son yazmadan sonra modun bitmesi için geçmesi gereken süre.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(20);

    public bool IsActive { get; private set; }

    /// <summary>Kullanıcı yazdı: mod kapalı değilse başlar ve bekleme süresi yeniden başlar.</summary>
    public void NotifyTyping(DateTime now)
    {
        if (!_enabled)
        {
            return;
        }

        _lastTyping = now;
        if (!IsActive)
        {
            IsActive = true;
            Entered?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Bekleme süresi dolduysa modu bitirir.</summary>
    public void Tick(DateTime now)
    {
        if (IsActive && now - _lastTyping >= IdleTimeout)
        {
            Cancel();
        }
    }

    /// <summary>Modu hemen bitirir (Esc, tıklama, başka güne geçiş...).</summary>
    public void Cancel()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        Exited?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Mod açıkken ok tuşlarıyla gezinmek bekleme süresini sıfırlar (modu başlatmaz).</summary>
    public void NotifyNavigation(DateTime now)
    {
        if (IsActive)
        {
            _lastTyping = now;
        }
    }

    /// <summary>İmleci hareket ettiren gezinme tuşları.</summary>
    public static bool IsNavigationKey(Key key) =>
        key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown;

    /// <summary>Sayfadaki bütün yazı silinince mod biter.</summary>
    public void NotifyTextLength(int length)
    {
        if (length == 0)
        {
            Cancel();
        }
    }

    /// <summary>Boş sayfada silme tuşları yazma sayılmaz (silinecek bir şey yok).</summary>
    public static bool IsTypingKey(Key key, ModifierKeys modifiers, int textLength) =>
        IsTypingKey(key, modifiers) && !(textLength == 0 && key is Key.Back or Key.Delete);

    /// <summary>
    /// Metni değiştiren tuşlar (harfler ayrıca metin girişi olarak gelir). Ok tuşları, gezinme ve kısayollar modu başlatmaz.
    /// </summary>
    public static bool IsTypingKey(Key key, ModifierKeys modifiers) =>
        key switch
        {
            Key.Enter or Key.Back or Key.Delete or Key.Tab => modifiers is ModifierKeys.None or ModifierKeys.Shift,
            Key.V => modifiers == ModifierKeys.Control,
            _ => false,
        };
}
