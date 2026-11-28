using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Relay.Desktop.Motion;

/// <summary>
/// WPF does not clamp corner radii the way CSS does: a radius larger than half the height bends the
/// whole shape into an ellipse. A capsule needs exactly half its height.
/// </summary>
public sealed class CapsuleRadius : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        new CornerRadius(value is double h && h > 0 ? h / 2 : 0);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
