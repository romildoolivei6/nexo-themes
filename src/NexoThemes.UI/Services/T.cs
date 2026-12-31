using System.Windows.Markup;
using NexoThemes.Core.Localization;

namespace NexoThemes.UI.Services;

/// <summary>Tradução em XAML: <c>{s:T 'Papéis de parede'}</c>.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class T(string text) : MarkupExtension
{
    [ConstructorArgument("text")] public string Text { get; set; } = text;
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Text);
}
