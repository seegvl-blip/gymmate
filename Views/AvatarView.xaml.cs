using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GymMate.Services;

namespace GymMate.Views;

public partial class AvatarView : UserControl
{
    public static readonly DependencyProperty AvatarPathProperty = DependencyProperty.Register(
        nameof(AvatarPath), typeof(string), typeof(AvatarView),
        new PropertyMetadata("", OnAvatarPathChanged));

    public static readonly DependencyProperty InitialProperty = DependencyProperty.Register(
        nameof(Initial), typeof(string), typeof(AvatarView),
        new PropertyMetadata("?", OnInitialChanged));

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(AvatarView),
        new PropertyMetadata(46d, OnSizeChanged));

    public AvatarView()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplySize();
        ApplySize();
    }

    public string AvatarPath
    {
        get => (string)GetValue(AvatarPathProperty);
        set => SetValue(AvatarPathProperty, value);
    }

    public string Initial
    {
        get => (string)GetValue(InitialProperty);
        set => SetValue(InitialProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    private static void OnAvatarPathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((AvatarView)d).ApplyPhoto();

    private static void OnInitialChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((AvatarView)d).InitialText.Text = (string)e.NewValue;

    private static void OnSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((AvatarView)d).ApplySize();

    private void ApplyPhoto()
    {
        var source = AvatarStorage.Load(AvatarPath);
        Photo.Source = source;
        Photo.Visibility = source is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplySize()
    {
        var size = Size > 0 ? Size : 46;

        Circle.Width = size;
        Circle.Height = size;
        Circle.CornerRadius = new CornerRadius(size / 2);

        Photo.Width = size;
        Photo.Height = size;
        Photo.Clip = new EllipseGeometry(new Point(size / 2, size / 2), size / 2, size / 2);
        InitialText.FontSize = Math.Max(10, size * 0.36);

        ApplyPhoto();
    }
}
