using Avalonia.Markup.Xaml;

namespace Ylkm.UI;

/// <summary>Text der Oberfläche in der Anzeigesprache: <c>Text="{s:T 'Speichern'}"</c>.</summary>
public sealed class TExtension(string text) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider dienste) => Core.Sprache.T(text);
}
