using System.Windows.Input;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

public enum TypingSoundKind
{
    None,
    Key,
    Space,
    Return,
    Delete,
}

/// <summary>
/// Hangi kullanıcı girişinin hangi daktilo sesini çalacağına karar verir. Yalnızca gerçek yazma etkileşimleri ses çıkarır:
/// tek başına değiştirici tuşlar, yön ve işlev tuşları, kısayollar (kopyala/yapıştır), salt okunur alan ve programın
/// yaptığı değişiklikler sessizdir.
/// </summary>
public static class TypingSoundRules
{
    /// <summary>Yazı alanına gelen karakter girişi (klavye veya IME).</summary>
    public static TypingSoundKind ForText(string? text, bool readOnly)
    {
        if (readOnly || string.IsNullOrEmpty(text) || text.Any(char.IsControl))
        {
            return TypingSoundKind.None; // Enter/Tab/Ctrl+harf denetim karakteridir; Enter tuş olayından ele alınır
        }

        return text == " " ? TypingSoundKind.Space : TypingSoundKind.Key;
    }

    /// <summary>Karakter üretmeyen düzenleme tuşları; durum, tuşun etkisinden önceki hâlidir.</summary>
    public static TypingSoundKind ForKey(Key key, ModifierKeys modifiers, bool readOnly, int caretIndex, int selectionLength, int textLength)
    {
        if (readOnly || (modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0)
        {
            return TypingSoundKind.None;
        }

        return key switch
        {
            Key.Enter when (modifiers & ModifierKeys.Control) == 0 => TypingSoundKind.Return,
            Key.Back when selectionLength > 0 || caretIndex > 0 => TypingSoundKind.Delete,
            Key.Delete when modifiers == ModifierKeys.None || modifiers == ModifierKeys.Control
                => selectionLength > 0 || caretIndex < textLength ? TypingSoundKind.Delete : TypingSoundKind.None,
            _ => TypingSoundKind.None,
        };
    }

    /// <summary>Ayarları uygular: ana anahtar kapalıysa veya ses %0 ise hiçbir ses; alt seçenekler korunur.</summary>
    public static TypingSoundKind Allowed(TypingSoundKind kind, AppSettings settings)
    {
        if (!settings.TypewriterSound || settings.TypewriterSoundVolume <= 0)
        {
            return TypingSoundKind.None;
        }

        return kind switch
        {
            TypingSoundKind.Space when !settings.TypewriterSoundSpace => TypingSoundKind.None,
            TypingSoundKind.Return when !settings.TypewriterSoundReturn => TypingSoundKind.None,
            TypingSoundKind.Delete when !settings.TypewriterSoundDelete => TypingSoundKind.None,
            _ => kind,
        };
    }
}
