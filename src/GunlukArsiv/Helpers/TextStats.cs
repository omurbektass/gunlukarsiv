using System.Globalization;

namespace GunlukArsiv.Helpers;

public static class TextStats
{
    /// <summary>Boşluklarla ayrılmış kelime sayısı.</summary>
    public static int CountWords(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var count = 0;
        var inWord = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Kullanıcının gördüğü karakter sayısı: emojiler ve birleşik karakterler tek karakter sayılır,
    /// satır sonları sayılmaz.
    /// </summary>
    public static int CountCharacters(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var count = 0;
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            var element = (string)enumerator.Current;
            if (element is "\r" or "\n" or "\r\n")
            {
                continue;
            }

            count++;
        }

        return count;
    }
}
