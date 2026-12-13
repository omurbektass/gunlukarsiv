namespace GunlukArsiv.Helpers;

/// <summary>
/// Uygulamanın kimliği. Test sürümü (<c>dotnet build -p:TestEdition=true</c>, <c>TEST_EDITION</c> sabiti) kararlı sürümden
/// tamamen ayrı ayar, kurtarma ve günlük klasörü ile ayrı tek örnek kilidi kullanır; böylece gerçek günlüklere varsayılan olarak
/// erişmez ve kararlı sürümle aynı anda çalışabilir.
/// </summary>
public static class AppEdition
{
#if TEST_EDITION
    public static bool IsTest => true;

    /// <summary>%APPDATA%, %LOCALAPPDATA% ve Belgeler altındaki klasör adı.</summary>
    public const string Id = "GunlukArsiv-Test";

    public const string WindowTitle = "GunlukArsiv (TEST)";
#else
    public static bool IsTest => false;

    /// <summary>%APPDATA%, %LOCALAPPDATA% ve Belgeler altındaki klasör adı.</summary>
    public const string Id = "GunlukArsiv";

    public const string WindowTitle = "GunlukArsiv";
#endif

    public const string MutexName = @"Local\" + Id + ".SingleInstance";
}
