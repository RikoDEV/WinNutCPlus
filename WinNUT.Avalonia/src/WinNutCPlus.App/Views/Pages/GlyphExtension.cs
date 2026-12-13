using Avalonia.Markup.Xaml;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;

namespace WinNutCPlus.App.Views.Pages;

/// <summary>A Segoe Fluent Icons glyph as an icon source. XAML: <c>IconSource="{pages:Glyph &amp;#xE713;}"</c>.</summary>
public sealed class GlyphExtension : MarkupExtension
{
    public GlyphExtension(string glyph) => Glyph = glyph;

    public string Glyph { get; }

    public static FAFontIconSource Source(string glyph) => new()
    {
        Glyph = glyph,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
    };

    public override object ProvideValue(IServiceProvider serviceProvider) => Source(Glyph);
}
