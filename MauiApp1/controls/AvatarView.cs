using Microsoft.Maui.Controls.Shapes;

namespace WTS.Controls;

public sealed class AvatarView : Grid
{
    public static readonly BindableProperty AvatarAssetProperty = BindableProperty.Create(nameof(AvatarAsset), typeof(string), typeof(AvatarView), "a.png", propertyChanged: OnAppearanceChanged);

    public static readonly BindableProperty AvatarRowProperty = BindableProperty.Create(nameof(AvatarRow), typeof(int), typeof(AvatarView), 0, propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty AvatarColProperty = BindableProperty.Create(nameof(AvatarCol), typeof(int), typeof(AvatarView), 0, propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty TileSizeProperty = BindableProperty.Create(nameof(TileSize), typeof(double), typeof(AvatarView), 48d, propertyChanged: OnAppearanceChanged);

    private readonly Image _atlas;

    public AvatarView()
    {
        _atlas = new Image
        {
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        Children.Add(_atlas);
        UpdateAppearance();
    }

    public string AvatarAsset
    {
        get => (string)GetValue(AvatarAssetProperty);
        set => SetValue(AvatarAssetProperty, value);
    }

    public int AvatarRow
    {
        get => (int)GetValue(AvatarRowProperty);
        set => SetValue(AvatarRowProperty, value);
    }

    public int AvatarCol
    {
        get => (int)GetValue(AvatarColProperty);
        set => SetValue(AvatarColProperty, value);
    }

    public double TileSize
    {
        get => (double)GetValue(TileSizeProperty);
        set => SetValue(TileSizeProperty, value);
    }

    private static void OnAppearanceChanged(BindableObject bindable, object? oldValue, object? newValue)
    {
        if (bindable is AvatarView avatar)
            avatar.UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        double size = Math.Max(32, TileSize);
        WidthRequest = size;
        HeightRequest = size;
        Clip = new RectangleGeometry(new Rect(0, 0, size, size));
        _atlas.Source = AvatarAsset;
        _atlas.WidthRequest = size;
        _atlas.HeightRequest = size;
        _atlas.TranslationX = 0;
        _atlas.TranslationY = 0;
    }
}
