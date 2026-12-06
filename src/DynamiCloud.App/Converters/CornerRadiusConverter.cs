using System.Globalization;
using System.Windows;
using System.Windows.Data;
using DynamiCloud.Core.Island;

namespace DynamiCloud.App.Converters;

/// <summary>
/// Convierte la altura actual (animada) de la isla en un radio de esquina adaptativo,
/// de modo que el radio se interpola junto con el tamaño.
/// </summary>
public sealed class CornerRadiusConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        new CornerRadius(value is double h ? IslandLayout.CornerRadiusFor(h) : 0);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
