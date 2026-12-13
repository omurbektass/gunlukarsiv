using System.Windows;
using System.Windows.Input;
using GunlukArsiv.Services;

namespace GunlukArsiv.Views;

/// <summary>Salt okunur metin penceresi (lisans metni için).</summary>
public partial class TextViewerWindow : Window
{
    public TextViewerWindow(string title, string text)
    {
        InitializeComponent();
        Title = title;
        Body.Text = text;
        SourceInitialized += (_, _) => ThemeService.ApplyTitleBar(this);
    }

    private void OnClose(object sender, ExecutedRoutedEventArgs e) => Close();
}
